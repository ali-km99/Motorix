using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Periods;

namespace Motorix.Modules.Finance.Exchanges;

/// <summary>
/// عمليات الصرافة (07 §3 — قاعدة منع الازدواج):
/// - اللوت يحمل قيمة العملة المدفوعة فقط؛ العمولة لا تُضاف إليه أبداً (مصروف افتراضياً أو مكوّن CapitalizedCommission استثناءً — OD-1).
/// - فرق السعر المضمّن (فعلي مقابل مرجعي) memo فقط — لا قيد ولا تكلفة.
/// - التخصيصات تتبّع اقتصادي حصراً — لا تُنشأ منها أي مكوّنات تكلفة.
/// - العكس بعد استهلاك اللوت مرفوض (SC-32).
/// </summary>
public sealed class ExchangeDealService : IExchangeDealService
{
    /// <summary>طرق دفع العمولة: 0 ضمن المدفوع، 1 منفصلة، 2 محسومة من المستلم.</summary>
    private const int MethodIncluded = 0;
    private const int MethodSeparate = 1;
    private const int MethodDeducted = 2;

    private const int TreatmentExpense = 0;
    private const int TreatmentCapitalize = 1;

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyValidator _currencies;
    private readonly ITenantProfile _tenantProfile;
    private readonly IPeriodService _periods;
    private readonly IJournalBuilder _journals;
    private readonly IDocumentNumbering _numbering;
    private readonly IDocumentEngine _documents;

    public ExchangeDealService(
        IAppDbContext db,
        IClock clock,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ICurrencyValidator currencies,
        ITenantProfile tenantProfile,
        IPeriodService periods,
        IJournalBuilder journals,
        IDocumentNumbering numbering,
        IDocumentEngine documents)
    {
        _db = db;
        _clock = clock;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _currencies = currencies;
        _tenantProfile = tenantProfile;
        _periods = periods;
        _journals = journals;
        _numbering = numbering;
        _documents = documents;
    }

    public async Task<ExchangeDealDto> CreateAsync(CreateExchangeDealRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        var (paidBox, receivedBox) = ValidateRequest(request, out var commission, out var allocations);

        var occurredAt = request.OccurredAt ?? _clock.UtcNow;
        var paidRate = paidBox.CurrencyCode == _tenantProfile.FunctionalCurrencyCode
            ? 1
            : CurrentMwaRate(paidBox.Id);
        if (paidRate <= 0)
        {
            throw new AppValidationException("paid cashbox has no lots to value the deal");
        }

        var effectiveRate = FinancialPrecision.RoundRate(request.PaidAmount / request.ReceivedAmount);
        var totalOutflow = request.PaidAmount + (commission is not null && commission.PaymentMethod == MethodSeparate ? commission.Amount : 0);
        var netUnits = commission is not null && commission.PaymentMethod == MethodDeducted
            ? FinancialPrecision.RoundAmount(request.ReceivedAmount - commission.Amount)
            : request.ReceivedAmount;
        var paidFunctional = MwaCalculator.BookValue(request.PaidAmount, paidRate);
        var commissionFunctional = ComputeCommissionFunctional(commission, effectiveRate, paidRate);
        var lotValue = commission is not null && commission.PaymentMethod != MethodSeparate
            ? FinancialPrecision.RoundAmount(paidFunctional - commissionFunctional)
            : paidFunctional;
        var lotRate = FinancialPrecision.RoundRate(lotValue / netUnits);

        Entities.FinancialDocuments document = null!;
        await _db.ExecuteInTransactionAsync(
            async ct =>
            {
                var firstId = Math.Min(paidBox.Id, receivedBox.Id);
                var secondId = Math.Max(paidBox.Id, receivedBox.Id);
                await using var firstLock = await _db.AcquireLockAsync("cashbox:" + firstId, ct);
                await using var secondLock = await _db.AcquireLockAsync("cashbox:" + secondId, ct);

                if (DerivedBalance(paidBox.Id, null) < totalOutflow)
                {
                    throw new AppException(ErrorCodes.InsufficientBalance, HttpStatus.BadRequest, "insufficient balance in paid cashbox (no overdraft)");
                }

                document = await CreatePostedDocumentAsync(paidBox, request, paidRate, effectiveRate, occurredAt, ct);

                // الحركات النقدية الحقيقية فقط (قاعدة: لا حركة بلا تحرك نقدي)
                await AddEntryAsync(paidBox, document, CashboxEntryDirection.Out, request.PaidAmount, occurredAt, request.Notes, ct);
                if (commission is not null && commission.PaymentMethod == MethodSeparate)
                {
                    await AddEntryAsync(paidBox, document, CashboxEntryDirection.Out, commission.Amount, occurredAt, "commission", ct);
                }

                await AddEntryAsync(receivedBox, document, CashboxEntryDirection.In, netUnits, occurredAt, request.Notes, ct);
                await AddLotAsync(receivedBox, document, netUnits, lotRate, lotValue, occurredAt, ct);

                var cashAccountId = RequireAccountIdByCode(AccountCodes.Cash);
                var lines = new List<JournalLineSpec>
                {
                    new(cashAccountId, lotValue, 0, receivedBox.CurrencyCode, netUnits, request.Notes, receivedBox.Id, null, null, null),
                };

                if (commission is not null && commission.Amount > 0)
                {
                    if (commission.Treatment == TreatmentExpense)
                    {
                        var expenseAccountId = RequireAccountIdByCode(AccountCodes.ExchangeCommissions);
                        lines.Add(new JournalLineSpec(expenseAccountId, commissionFunctional, 0, commission.CurrencyCode!, commission.Amount, "commission expense (OD-1)", null, null, null, null));
                    }
                    else
                    {
                        var inventoryAccountId = RequireAccountIdByCode(AccountCodes.VehicleInventory);
                        foreach (var share in SplitFunctional(commission, commissionFunctional, allocations))
                        {
                            lines.Add(new JournalLineSpec(inventoryAccountId, share.Functional, 0, commission.CurrencyCode!, share.Original, "capitalized commission (OD-1)", null, null, null, share.CarId));
                        }
                    }
                }

                if (commission is not null && commission.PaymentMethod == MethodSeparate)
                {
                    lines.Add(new JournalLineSpec(cashAccountId, 0, paidFunctional, paidBox.CurrencyCode, request.PaidAmount, request.Notes, paidBox.Id, null, null, null));
                    lines.Add(new JournalLineSpec(cashAccountId, 0, commissionFunctional, commission.CurrencyCode!, commission.Amount, "commission", paidBox.Id, null, null, null));
                }
                else
                {
                    lines.Add(new JournalLineSpec(cashAccountId, 0, paidFunctional, paidBox.CurrencyCode, request.PaidAmount, request.Notes, paidBox.Id, null, null, null));
                }

                await _journals.CreateEntryAsync(
                    document.TenantId,
                    document,
                    occurredAt,
                    "exchange deal " + paidBox.CurrencyCode + " → " + receivedBox.CurrencyCode,
                    false,
                    null,
                    lines,
                    ct);

                // مكوّنات الترأيس الاستثنائية (OD-1) — مرة واحدة فقط، واللوت لا يشملها
                if (commission is not null && commission.Treatment == TreatmentCapitalize && commission.Amount > 0)
                {
                    foreach (var share in SplitFunctional(commission, commissionFunctional, allocations))
                    {
                        _db.Add(new VehicleCostComponents
                        {
                            TenantId = tenantId,
                            CarId = share.CarId,
                            ComponentClass = 3,
                            SourceDocumentId = document.Id,
                            CurrencyCode = commission.CurrencyCode!,
                            OriginalAmount = share.Original,
                            RecognitionRate = FinancialPrecision.RoundRate(commissionFunctional / commission.Amount),
                            FunctionalAmount = share.Functional,
                            RecognizedAt = occurredAt,
                        });
                    }
                }

                // التفاصيل + التخصيصات (تتبّع اقتصادي — لا تكلفة)
                _db.Add(new ExchangeDealDetails
                {
                    DealDocumentId = document.Id,
                    TenantId = tenantId,
                    PaidCashboxId = paidBox.Id,
                    ReceivedCashboxId = receivedBox.Id,
                    EffectiveRate = effectiveRate,
                    ReferenceRate = request.ReferenceRate.HasValue ? FinancialPrecision.RoundRate(request.ReferenceRate.Value) : null,
                    CommissionAmount = commission?.Amount ?? 0,
                    CommissionCurrencyCode = commission?.CurrencyCode,
                    CommissionTreatment = commission?.Treatment ?? TreatmentExpense,
                    CapitalizeJustification = commission?.Justification,
                    CommissionPaymentMethod = commission?.PaymentMethod ?? MethodIncluded,
                    CounterpartyName = request.CounterpartyName,
                    CounterpartyContact = request.CounterpartyContact,
                });

                foreach (var allocation in allocations)
                {
                    _db.Add(new ExchangeDealAllocations
                    {
                        TenantId = tenantId,
                        DealDocumentId = document.Id,
                        TargetType = allocation.TargetType,
                        TargetCarId = allocation.CarId,
                        TargetDocumentId = allocation.TargetDocumentId,
                        AllocatedReceivedUnits = FinancialPrecision.RoundAmount(allocation.Units),
                        Notes = allocation.Notes,
                    });
                }

                await _db.SaveChangesAsync(ct);
            },
            cancellationToken);

        return await GetAsync(document.Id, cancellationToken);
    }

    public async Task<ExchangeDealDto> GetAsync(long documentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        var document = RequireDocument(documentId);
        var details = RequireDetails(documentId);
        var paidBox = RequireCashbox(details.PaidCashboxId);
        var receivedBox = RequireCashbox(details.ReceivedCashboxId);
        var allocations = _db.Set<ExchangeDealAllocations>()
            .Where(a => a.DealDocumentId == documentId)
            .OrderBy(a => a.Id)
            .ToList()
            .Select(a => new ExchangeAllocationDto(a.Id, a.TargetType, a.TargetCarId, a.TargetDocumentId, a.AllocatedReceivedUnits, a.Notes))
            .ToList();
        var lot = _db.Set<CurrencyLots>().FirstOrDefault(l => l.SourceDocumentId == documentId);
        var netUnits = NetUnits(documentId);
        var receivedGross = ReceivedGross(details, netUnits);

        return new ExchangeDealDto(
            document.Id,
            document.DocNumber,
            document.DocDate,
            document.Status,
            details.PaidCashboxId,
            details.ReceivedCashboxId,
            paidBox.CurrencyCode,
            receivedBox.CurrencyCode,
            document.OriginalAmount,
            receivedGross,
            details.EffectiveRate,
            details.ReferenceRate,
            details.CommissionAmount,
            details.CommissionCurrencyCode,
            details.CommissionPaymentMethod,
            details.CommissionTreatment,
            details.CapitalizeJustification,
            details.CounterpartyName,
            details.CounterpartyContact,
            netUnits,
            lot?.BookCostFunctional ?? 0,
            allocations);
    }

    public async Task<DocumentDto> ReverseAsync(long documentId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new AppValidationException("correction reason is required");
        }

        var document = RequireDocument(documentId);
        if (document.DocType != (int)DocType.ExchangeDeal)
        {
            throw new AppValidationException("not an exchange deal");
        }

        var details = RequireDetails(documentId);
        var netUnits = NetUnits(documentId);

        // SC-32: اللوت المستهلك غير قابل للإغلاق — الاستهلاك يُنسب بأول-يخرج-أول على مستوى الخزينة
        var remaining = RemainingLotUnits(details.ReceivedCashboxId, documentId);
        if (remaining < netUnits)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "received units already consumed — lot cannot be closed (SC-32)");
        }

        var reversal = await _documents.ReverseAsync(documentId, reason, cancellationToken);
        return DocumentDto.From(reversal);
    }

    public async Task<ExchangeAllocationDto> AddAllocationAsync(long documentId, AddAllocationRequest request, CancellationToken cancellationToken = default)
    {
        var document = RequireDocument(documentId);
        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "allocations require a posted deal");
        }

        var details = RequireDetails(documentId);
        if (request.Units <= 0 || !FinancialPrecision.HasScale(request.Units, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("allocated units must be positive (4dp max)");
        }

        if (request.TargetType == 0)
        {
            if (!request.TargetCarId.HasValue || request.TargetCarId.Value <= 0)
            {
                throw new AppValidationException("car allocation requires a car id (CarId stays a plain FK across modules)");
            }
        }
        else if (request.TargetType == 1)
        {
            if (!request.TargetDocumentId.HasValue || !_db.Set<Entities.FinancialDocuments>().Any(d => d.Id == request.TargetDocumentId.Value))
            {
                throw new AppValidationException("liability allocation requires an existing document");
            }
        }
        else
        {
            throw new AppValidationException("unknown allocation target type");
        }

        var netUnits = NetUnits(documentId);
        var allocated = _db.Set<ExchangeDealAllocations>()
            .Where(a => a.DealDocumentId == documentId)
            .Select(a => a.AllocatedReceivedUnits)
            .ToList()
            .Sum();
        if (allocated + request.Units > netUnits)
        {
            throw new AppValidationException("allocation exceeds received units (SC-10)");
        }

        var row = new ExchangeDealAllocations
        {
            TenantId = document.TenantId,
            DealDocumentId = documentId,
            TargetType = request.TargetType,
            TargetCarId = request.TargetCarId,
            TargetDocumentId = request.TargetDocumentId,
            AllocatedReceivedUnits = FinancialPrecision.RoundAmount(request.Units),
            Notes = request.Notes,
        };
        _db.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return new ExchangeAllocationDto(row.Id, row.TargetType, row.TargetCarId, row.TargetDocumentId, row.AllocatedReceivedUnits, row.Notes);
    }

    private (Entities.Cashboxes Paid, Entities.Cashboxes Received) ValidateRequest(
        CreateExchangeDealRequest request,
        out CommissionSpec? commission,
        out List<ExchangeAllocationSpec> allocations)
    {
        commission = request.Commission;
        allocations = request.Allocations?.ToList() ?? new List<ExchangeAllocationSpec>();

        var paidBox = RequireCashbox(request.PaidCashboxId);
        var receivedBox = RequireCashbox(request.ReceivedCashboxId);
        if (paidBox.Id == receivedBox.Id)
        {
            throw new AppValidationException("paid and received cashboxes must differ");
        }

        if (paidBox.CurrencyCode == receivedBox.CurrencyCode)
        {
            throw new AppValidationException("same-currency deal is a transfer, not an exchange");
        }

        if (request.PaidAmount <= 0 || request.ReceivedAmount <= 0)
        {
            throw new AppValidationException("amounts must be positive");
        }

        if (!FinancialPrecision.HasScale(request.PaidAmount, FinancialPrecision.AmountScale)
            || !FinancialPrecision.HasScale(request.ReceivedAmount, FinancialPrecision.AmountScale))
        {
            throw new AppValidationException("amounts exceed 4 decimal places");
        }

        if (request.ReferenceRate.HasValue && request.ReferenceRate.Value <= 0)
        {
            throw new AppValidationException("reference rate must be positive");
        }

        if (commission is not null)
        {
            if (commission.Amount < 0 || !FinancialPrecision.HasScale(commission.Amount, FinancialPrecision.AmountScale))
            {
                throw new AppValidationException("commission amount invalid");
            }

            if (commission.Amount > 0)
            {
                if (string.IsNullOrWhiteSpace(commission.CurrencyCode) || !_currencies.IsSupported(commission.CurrencyCode))
                {
                    throw new AppValidationException("commission currency required and supported");
                }

                if (commission.PaymentMethod is < MethodIncluded or > MethodDeducted)
                {
                    throw new AppValidationException("invalid commission payment method");
                }

                var expectedCurrency = commission.PaymentMethod == MethodDeducted
                    ? receivedBox.CurrencyCode
                    : paidBox.CurrencyCode;
                if (commission.CurrencyCode != expectedCurrency)
                {
                    throw new AppValidationException("commission currency must match the " + (commission.PaymentMethod == MethodDeducted ? "received" : "paid") + " cashbox currency");
                }

                if (commission.PaymentMethod == MethodSeparate && commission.Amount > request.PaidAmount)
                {
                    throw new AppValidationException("commission cannot exceed the paid amount");
                }

                if (commission.PaymentMethod == MethodDeducted && commission.Amount >= request.ReceivedAmount)
                {
                    throw new AppValidationException("commission must be smaller than the received amount");
                }

                if (commission.Treatment is < TreatmentExpense or > TreatmentCapitalize)
                {
                    throw new AppValidationException("invalid commission treatment");
                }

                if (commission.Treatment == TreatmentCapitalize)
                {
                    // OD-1: الترأيس يتطلب تبريراً + تخصيص سيارة — بلاهما 400
                    if (string.IsNullOrWhiteSpace(commission.Justification))
                    {
                        throw new AppValidationException("capitalized commission requires a documented justification (OD-1)");
                    }

                    if (!allocations.Any(a => a.TargetType == 0 && a.CarId.HasValue && a.Units > 0))
                    {
                        throw new AppValidationException("capitalized commission requires car allocations (OD-1)");
                    }
                }
            }
        }

        foreach (var allocation in allocations)
        {
            if (allocation.Units <= 0 || !FinancialPrecision.HasScale(allocation.Units, FinancialPrecision.AmountScale))
            {
                throw new AppValidationException("allocated units must be positive (4dp max)");
            }

            if (allocation.TargetType == 0)
            {
                if (!allocation.CarId.HasValue || allocation.CarId.Value <= 0)
                {
                    throw new AppValidationException("car allocation requires a car id (CarId stays a plain FK across modules)");
                }
            }
            else if (allocation.TargetType == 1)
            {
                if (!allocation.TargetDocumentId.HasValue || !_db.Set<Entities.FinancialDocuments>().Any(d => d.Id == allocation.TargetDocumentId.Value))
                {
                    throw new AppValidationException("liability allocation requires an existing document");
                }
            }
            else
            {
                throw new AppValidationException("unknown allocation target type");
            }
        }

        var netUnits = commission is not null && commission.PaymentMethod == MethodDeducted
            ? request.ReceivedAmount - commission.Amount
            : request.ReceivedAmount;
        if (allocations.Sum(a => a.Units) > netUnits)
        {
            throw new AppValidationException("allocation exceeds received units (SC-10)");
        }

        return (paidBox, receivedBox);
    }

    private static decimal ComputeCommissionFunctional(CommissionSpec? commission, decimal effectiveRate, decimal paidRate)
    {
        if (commission is null || commission.Amount <= 0)
        {
            return 0;
        }

        return commission.PaymentMethod == MethodDeducted
            ? MwaCalculator.BookValue(MwaCalculator.BookValue(commission.Amount, effectiveRate), paidRate)
            : MwaCalculator.BookValue(commission.Amount, paidRate);
    }

    /// <summary>توزيع الترأيس على السيارات (أكبر باقٍ 4dp — دلتا صفرية) — للتقرير والقيود والمكوّنات.</summary>
    private static List<(long CarId, decimal Original, decimal Functional)> SplitFunctional(
        CommissionSpec commission,
        decimal commissionFunctional,
        List<ExchangeAllocationSpec> allocations)
    {
        var carAllocations = allocations
            .Where(a => a.TargetType == 0 && a.CarId.HasValue)
            .GroupBy(a => a.CarId!.Value)
            .Select(g => (CarId: g.Key, Units: g.Sum(x => x.Units)))
            .OrderByDescending(x => x.Units)
            .ThenBy(x => x.CarId)
            .ToList();
        var totalUnits = carAllocations.Sum(x => x.Units);
        if (totalUnits <= 0)
        {
            return new List<(long, decimal, decimal)>();
        }

        var result = new List<(long CarId, decimal Original, decimal Functional)>();
        var assignedOriginal = 0m;
        var assignedFunctional = 0m;
        for (var i = 0; i < carAllocations.Count; i++)
        {
            decimal original;
            decimal functional;
            if (i == carAllocations.Count - 1)
            {
                original = FinancialPrecision.RoundAmount(commission.Amount - assignedOriginal);
                functional = FinancialPrecision.RoundAmount(commissionFunctional - assignedFunctional);
            }
            else
            {
                original = FinancialPrecision.RoundAmount(commission.Amount * carAllocations[i].Units / totalUnits);
                functional = FinancialPrecision.RoundAmount(commissionFunctional * carAllocations[i].Units / totalUnits);
                assignedOriginal += original;
                assignedFunctional += functional;
            }

            result.Add((carAllocations[i].CarId, original, functional));
        }

        return result;
    }

    private async Task<Entities.FinancialDocuments> CreatePostedDocumentAsync(
        Entities.Cashboxes paidBox,
        CreateExchangeDealRequest request,
        decimal paidRate,
        decimal effectiveRate,
        DateTime occurredAt,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenantContext.RequireTenant();
        var now = _clock.UtcNow;
        var period = await _periods.ResolveOrCreateOpenAsync(tenantId, occurredAt, cancellationToken);
        var number = await _numbering.GetNextAsync(tenantId, DocType.ExchangeDeal, cancellationToken);
        var document = new Entities.FinancialDocuments
        {
            TenantId = tenantId,
            DocType = (int)DocType.ExchangeDeal,
            DocNumber = DocNumbers.Format(DocType.ExchangeDeal, number),
            DocDate = occurredAt,
            Status = (int)DocumentStatus.Posted,
            CurrencyCode = paidBox.CurrencyCode,
            OriginalAmount = FinancialPrecision.RoundAmount(request.PaidAmount),
            RecognitionRate = FinancialPrecision.RoundRate(paidRate),
            FunctionalAmount = MwaCalculator.BookValue(request.PaidAmount, paidRate),
            AccountingPeriodId = period.Id,
            Notes = request.Notes,
            CreatedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required"),
            PostedAt = now,
            PostedByUserId = _currentUser.UserId ?? throw new AppValidationException("authenticated user required"),
            CreatedAt = now,
            UpdatedAt = now,
        };
        _db.Add(document);
        await _db.SaveChangesAsync(cancellationToken);
        return document;
    }

    private async Task<Entities.CashboxEntries> AddEntryAsync(
        Entities.Cashboxes box,
        Entities.FinancialDocuments document,
        CashboxEntryDirection direction,
        decimal amount,
        DateTime occurredAt,
        string? notes,
        CancellationToken cancellationToken)
    {
        var maxSequence = _db.Set<CashboxEntries>().Where(e => e.CashboxId == box.Id).Select(e => (long?)e.SequenceNo).Max() ?? 0;
        var entry = new CashboxEntries
        {
            TenantId = document.TenantId,
            CashboxId = box.Id,
            DocumentId = document.Id,
            Direction = (int)direction,
            Amount = FinancialPrecision.RoundAmount(amount),
            SequenceNo = maxSequence + 1,
            OccurredAt = occurredAt,
            Notes = notes,
        };
        _db.Add(entry);
        box.CachedBalance = FinancialPrecision.RoundAmount(
            box.CachedBalance + (direction == CashboxEntryDirection.In ? amount : -amount));
        box.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return entry;
    }

    private async Task AddLotAsync(
        Entities.Cashboxes receivedBox,
        Entities.FinancialDocuments document,
        decimal netUnits,
        decimal lotRate,
        decimal lotValue,
        DateTime occurredAt,
        CancellationToken cancellationToken)
    {
        _db.Add(new CurrencyLots
        {
            TenantId = document.TenantId,
            CashboxId = receivedBox.Id,
            SourceDocumentId = document.Id,
            LotDate = occurredAt,
            UnitsReceived = FinancialPrecision.RoundAmount(netUnits),
            EffectiveRate = lotRate,
            BookCostFunctional = lotValue,
            Notes = "exchange deal " + document.DocNumber,
        });
        await _db.SaveChangesAsync(cancellationToken);

        receivedBox.MwaBookRate = CurrentMwaRate(receivedBox.Id);
        receivedBox.UpdatedAt = _clock.UtcNow;
    }

    /// <summary>الوحدات الصافية = رصيد اللوت المنشأ (المستلم مطروحاً منه المحسوم — طريقة 2).</summary>
    private decimal NetUnits(long documentId) =>
        _db.Set<CurrencyLots>().Where(l => l.SourceDocumentId == documentId).Select(l => (decimal?)l.UnitsReceived).FirstOrDefault() ?? 0;

    private static decimal ReceivedGross(ExchangeDealDetails details, decimal netUnits) =>
        details.CommissionPaymentMethod == MethodDeducted
            ? FinancialPrecision.RoundAmount(netUnits + details.CommissionAmount)
            : netUnits;

    /// <summary>
    /// وحدات لوت هذه العملية المتبقية في الخزينة حسب أول-يخرج-أول:
    /// المنصرف يُنسب إلى أقدم الواردات أولاً — والواردات اللاحقة لا تحمي اللوت القديم.
    /// </summary>
    private decimal RemainingLotUnits(long cashboxId, long dealDocumentId)
    {
        var entries = _db.Set<CashboxEntries>()
            .Where(e => e.CashboxId == cashboxId)
            .OrderBy(e => e.SequenceNo)
            .ToList();
        var inflows = entries.Where(e => e.Direction == (int)CashboxEntryDirection.In).ToList();
        var remaining = inflows.Select(e => e.Amount).ToArray();
        foreach (var outflow in entries.Where(e => e.Direction == (int)CashboxEntryDirection.Out))
        {
            var amount = outflow.Amount;
            for (var i = 0; i < inflows.Count && amount > 0; i++)
            {
                var take = Math.Min(remaining[i], amount);
                remaining[i] -= take;
                amount -= take;
            }
        }

        var targetIndex = inflows.FindIndex(e => e.DocumentId == dealDocumentId);
        return targetIndex < 0 ? 0 : remaining[targetIndex];
    }

    private decimal DerivedBalance(long cashboxId, DateTime? asOf)
    {
        var query = _db.Set<CashboxEntries>().Where(e => e.CashboxId == cashboxId);
        if (asOf.HasValue)
        {
            query = query.Where(e => e.OccurredAt <= asOf.Value);
        }

        var inflow = query.Where(e => e.Direction == (int)CashboxEntryDirection.In).Select(e => (decimal?)e.Amount).Sum() ?? 0;
        var outflow = query.Where(e => e.Direction == (int)CashboxEntryDirection.Out).Select(e => (decimal?)e.Amount).Sum() ?? 0;
        return FinancialPrecision.RoundAmount(inflow - outflow);
    }

    private decimal CurrentMwaRate(long cashboxId)
    {
        var activeLots = _db.Set<CurrencyLots>()
            .Where(l => l.CashboxId == cashboxId && _db.Set<Entities.FinancialDocuments>().Any(d => d.Id == l.SourceDocumentId && d.Status != (int)DocumentStatus.Reversed))
            .ToList();
        return MwaCalculator.ComputeRate(activeLots);
    }

    private Entities.FinancialDocuments RequireDocument(long documentId) =>
        _db.Set<Entities.FinancialDocuments>().FirstOrDefault(d => d.Id == documentId)
            ?? throw new NotFoundException("document not found");

    private ExchangeDealDetails RequireDetails(long documentId) =>
        _db.Set<ExchangeDealDetails>().FirstOrDefault(d => d.DealDocumentId == documentId)
            ?? throw new NotFoundException("exchange deal details not found");

    private Entities.Cashboxes RequireCashbox(long cashboxId) =>
        _db.Set<Entities.Cashboxes>().FirstOrDefault(c => c.Id == cashboxId)
            ?? throw new NotFoundException("cashbox not found");

    private long RequireAccountIdByCode(string code) =>
        _db.Set<ChartOfAccounts>().Where(a => a.Code == code && a.IsActive).Select(a => a.Id).FirstOrDefault() is long id && id > 0
            ? id
            : throw new NotFoundException("account not found in chart of accounts: " + code);
}
