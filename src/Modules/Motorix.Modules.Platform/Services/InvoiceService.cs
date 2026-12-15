using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.BuildingBlocks.Subscriptions;
using Motorix.Modules.Platform.Dtos;
using Motorix.Modules.Platform.Entities;

namespace Motorix.Modules.Platform.Services;

/// <summary>
/// فوترة الاشتراكات (docs/01 §3.6): فواتير بأرقام تسلسلية لكل مستأجر + دفعات بسبع طرق
/// عبر IPaymentGatewayProvider + **تفعيل الاشتراك تلقائياً بعد السداد الكامل**.
/// </summary>
public sealed class InvoiceService(
    IAppDbContext db,
    IClock clock,
    ITenantContext tenant,
    ICurrentUser currentUser,
    IEnumerable<IPaymentGatewayProvider> gateways,
    ISubscriptionService subscriptions) : IInvoiceService
{
    public async Task<InvoiceDto> CreateAsync(CreateInvoiceRequest request, CancellationToken ct)
    {
        if (request.Amount <= 0)
        {
            throw new AppValidationException("amount must be positive");
        }

        if (string.IsNullOrWhiteSpace(request.Currency))
        {
            throw new AppValidationException("currency is required");
        }

        var plan = db.Set<SubscriptionPlans>().FirstOrDefault(p => p.Id == request.PlanId)
            ?? throw new NotFoundException("plan not found");

        var invoice = new SubscriptionInvoices
        {
            InvoiceNumber = NextInvoiceNumber(request.TenantId),
            TenantId = request.TenantId,
            PlanId = plan.Id,
            Amount = request.Amount,
            Currency = request.Currency.Trim().ToUpperInvariant(),
            Status = InvoiceStatus.Unpaid,
            DueDate = request.DueDate,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = clock.UtcNow,
            UpdatedAt = clock.UtcNow,
        };
        db.Add(invoice);
        await db.SaveChangesAsync(ct);
        return Map(invoice);
    }

    public Task<InvoiceDto?> GetAsync(long invoiceId, CancellationToken ct)
    {
        var invoice = FindVisible(invoiceId);
        return Task.FromResult(invoice is null ? null : Map(invoice));
    }

    public Task<IReadOnlyList<InvoiceDto>> ListAsync(long? tenantId, int? status, CancellationToken ct)
    {
        var query = db.Set<SubscriptionInvoices>().AsQueryable();
        if (tenantId is not null)
        {
            query = query.Where(i => i.TenantId == tenantId);
        }

        if (status is not null)
        {
            query = query.Where(i => i.Status == status);
        }

        var rows = query.OrderByDescending(i => i.CreatedAt).ToList();
        return Task.FromResult<IReadOnlyList<InvoiceDto>>(rows.Select(Map).ToList());
    }

    public async Task<InvoiceDto> CancelAsync(long invoiceId, CancellationToken ct)
    {
        var invoice = RequireVisible(invoiceId);
        if (invoice.Status != InvoiceStatus.Unpaid)
        {
            throw new ConflictException("only unpaid invoices can be cancelled");
        }

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Map(invoice);
    }

    public async Task<InvoiceDto> RefundAsync(long invoiceId, CancellationToken ct)
    {
        var invoice = RequireVisible(invoiceId);
        if (invoice.Status != InvoiceStatus.Paid)
        {
            throw new ConflictException("only paid invoices can be refunded");
        }

        invoice.Status = InvoiceStatus.Refunded;
        invoice.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return Map(invoice);
    }

    public async Task<PaymentDto> RecordPaymentAsync(long invoiceId, RecordPaymentRequest request, CancellationToken ct)
    {
        var invoice = RequireVisible(invoiceId);
        if (invoice.Status != InvoiceStatus.Unpaid)
        {
            throw new ConflictException("invoice is not payable");
        }

        if (!PaymentMethod.IsValid(request.Method))
        {
            throw new AppValidationException("invalid payment method");
        }

        if (request.Amount <= 0)
        {
            throw new AppValidationException("amount must be positive");
        }

        var paidSoFar = db.Set<SubscriptionPayments>()
            .Where(p => p.InvoiceId == invoice.Id && p.Status == PaymentStatus.Success)
            .Sum(p => p.Amount);
        if (paidSoFar + request.Amount > invoice.Amount)
        {
            throw new AppValidationException("payment exceeds invoice amount");
        }

        var gateway = gateways.FirstOrDefault(g => g.Supports(request.Method))
            ?? throw new AppValidationException("no payment gateway supports this method");
        var charge = await gateway.ChargeAsync(
            new GatewayChargeRequest(
                invoice.Id,
                invoice.TenantId,
                request.Method,
                request.Amount,
                invoice.Currency,
                request.TransactionReference),
            ct);

        var payment = new SubscriptionPayments
        {
            InvoiceId = invoice.Id,
            Method = request.Method,
            Amount = request.Amount,
            Status = charge.Success ? PaymentStatus.Success : PaymentStatus.Failed,
            TransactionReference = charge.TransactionReference,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            RecordedByUserId = currentUser.UserId,
            CreatedAt = clock.UtcNow,
        };
        db.Add(payment);
        await db.SaveChangesAsync(ct);

        if (charge.Success && paidSoFar + request.Amount >= invoice.Amount)
        {
            invoice.Status = InvoiceStatus.Paid;
            invoice.PaidAt = clock.UtcNow;
            invoice.UpdatedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            await subscriptions.ActivateForTenantAsync(invoice.TenantId, invoice.PlanId, ct);
        }

        return Map(payment);
    }

    public Task<IReadOnlyList<PaymentDto>> ListPaymentsAsync(long invoiceId, CancellationToken ct)
    {
        _ = RequireVisible(invoiceId);
        var rows = db.Set<SubscriptionPayments>()
            .Where(p => p.InvoiceId == invoiceId)
            .OrderByDescending(p => p.CreatedAt)
            .ToList();
        return Task.FromResult<IReadOnlyList<PaymentDto>>(rows.Select(Map).ToList());
    }

    /// <summary>رقم تسلسلي لكل مستأجر (UNIQUE TenantId+InvoiceNumber) — يبدأ من 1.</summary>
    private string NextInvoiceNumber(long tenantId)
    {
        var count = db.Set<SubscriptionInvoices>().Count(i => i.TenantId == tenantId);
        return "INV-" + (count + 1).ToString("D6");
    }

    /// <summary>فلتر المستأجر يقيّد الرؤية تلقائياً؛ المنصة (بلا مستأجر) ترى الكل.</summary>
    private SubscriptionInvoices? FindVisible(long invoiceId) =>
        db.Set<SubscriptionInvoices>().FirstOrDefault(i => i.Id == invoiceId);

    private SubscriptionInvoices RequireVisible(long invoiceId) =>
        FindVisible(invoiceId) ?? throw new NotFoundException("invoice not found");

    private static InvoiceDto Map(SubscriptionInvoices invoice) => new(
        invoice.Id,
        invoice.InvoiceNumber,
        invoice.TenantId,
        invoice.PlanId,
        invoice.Amount,
        invoice.Currency,
        invoice.Status,
        invoice.DueDate,
        invoice.PaidAt,
        invoice.Notes,
        invoice.CreatedAt);

    private static PaymentDto Map(SubscriptionPayments payment) => new(
        payment.Id,
        payment.InvoiceId,
        payment.Method,
        payment.Amount,
        payment.Status,
        payment.TransactionReference,
        payment.Notes,
        payment.RecordedByUserId,
        payment.CreatedAt);
}
