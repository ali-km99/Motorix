using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Modules.Finance.Payments;

/// <summary>
/// أقساط (OD-5): جدول استحقاقات على مستند مرحّل (شراء/بيع) — مجموعها ≤ مبلغ المستند (400).
/// لا أثر نقدي أو محاسبي — طبقة جدولة فقط.
/// </summary>
public sealed class InstallmentService : IInstallmentService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;

    public InstallmentService(IAppDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public async Task<IReadOnlyList<InstallmentDto>> CreateAsync(CreateInstallmentsRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = _tenantContext.RequireTenant();
        if (request.Entries is null || request.Entries.Count == 0)
        {
            throw new AppValidationException("installment schedule requires entries");
        }

        var document = _db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == request.TargetDocumentId && d.TenantId == tenantId)
            ?? throw new NotFoundException("document not found");
        if (document.Status != (int)DocumentStatus.Posted)
        {
            throw new AppException(ErrorCodes.Conflict, HttpStatus.Conflict, "installments require a posted document");
        }

        if (!PurchasesLedger.ObligationDocTypes.Contains(document.DocType) && document.DocType != (int)DocType.Sale)
        {
            throw new AppValidationException("installments apply to obligation or sale documents only");
        }

        foreach (var entry in request.Entries)
        {
            if (entry.OriginalAmount <= 0 || !FinancialPrecision.HasScale(entry.OriginalAmount, FinancialPrecision.AmountScale))
            {
                throw new AppValidationException("installment amount must be positive (4dp max)");
            }
        }

        var existing = _db.Set<InstallmentSchedules>()
            .Where(i => i.TargetDocumentId == request.TargetDocumentId)
            .Select(i => (decimal?)i.OriginalAmount)
            .Sum() ?? 0;
        if (existing + request.Entries.Sum(e => e.OriginalAmount) > document.OriginalAmount)
        {
            throw new AppValidationException("installment schedule exceeds the document amount (OD-5)");
        }

        var averageRate = document.OriginalAmount == 0 ? 0 : FinancialPrecision.RoundRate(document.FunctionalAmount / document.OriginalAmount);
        var lineNo = _db.Set<InstallmentSchedules>()
            .Where(i => i.TargetDocumentId == request.TargetDocumentId)
            .Select(i => (int?)i.LineNo)
            .Max() ?? 0;
        var created = new List<InstallmentDto>();
        foreach (var entry in request.Entries.OrderBy(e => e.DueDate))
        {
            lineNo += 1;
            var row = new InstallmentSchedules
            {
                TenantId = tenantId,
                TargetDocumentId = document.Id,
                LineNo = lineNo,
                DueDate = entry.DueDate,
                OriginalAmount = FinancialPrecision.RoundAmount(entry.OriginalAmount),
                FunctionalAmount = MwaCalculator.BookValue(entry.OriginalAmount, averageRate),
                Notes = entry.Notes,
            };
            _db.Add(row);
            created.Add(new InstallmentDto(0, row.TargetDocumentId, row.LineNo, row.DueDate, row.OriginalAmount, row.FunctionalAmount, row.Notes));
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(request.TargetDocumentId, cancellationToken);
    }

    public async Task<IReadOnlyList<InstallmentDto>> GetAsync(long targetDocumentId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        return _db.Set<InstallmentSchedules>()
            .Where(i => i.TargetDocumentId == targetDocumentId)
            .OrderBy(i => i.LineNo)
            .ToList()
            .Select(i => new InstallmentDto(i.Id, i.TargetDocumentId, i.LineNo, i.DueDate, i.OriginalAmount, i.FunctionalAmount, i.Notes))
            .ToList();
    }
}
