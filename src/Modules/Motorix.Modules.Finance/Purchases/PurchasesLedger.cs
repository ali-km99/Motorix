using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Financial;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Purchases;

/// <summary>
/// دفتر الالتزامات المشتق (07 §4.2): التزامات − إسندات — يُحسب دائماً ولا يُخزن.
/// الإسندات تحسب من دفعات Posted فقط (إسندات الدفعات المعكوسة خارج الحساب — لا حذف للتاريخ).
/// </summary>
public static class PurchasesLedger
{
    /// <summary>أنواع المستندات التي تمثل التزام مورد/عميل (07 §12 — أسطر Cr الموردون/العملاء).</summary>
    public static readonly int[] ObligationDocTypes =
    {
        (int)DocType.PurchaseInvoice,
        (int)DocType.CostDocument,
        (int)DocType.MaintenanceOrder,
        (int)DocType.Expense,
        (int)DocType.CogsAdjustment,
        (int)DocType.Loan,
    };

    public static decimal ObligationsFunctional(IAppDbContext db, long? supplierId, long? customerId) =>
        FinancialPrecision.RoundAmount(db.Set<FinancialDocuments>()
            .Where(d => d.Status == (int)DocumentStatus.Posted
                && ObligationDocTypes.Contains(d.DocType)
                && (supplierId.HasValue ? d.SupplierId == supplierId : d.CustomerId == customerId))
            .Select(d => (decimal?)d.FunctionalAmount)
            .Sum() ?? 0);

    /// <summary>
    /// المسدَّد = الإسندات (بالقيمة المحمَّلة) + الدفعات المقدمة (الجزء غير المسدَّد بسعر الدفعة).
    /// الدفعة المقدمة تُحتسب مدفوعاً — الرصيد السالب يعكس مقدَّماً عند المورد (SC-52).
    /// </summary>
    public static decimal PaidFunctional(IAppDbContext db, long? supplierId, long? customerId)
    {
        var payments = db.Set<FinancialDocuments>()
            .Where(p => p.Status == (int)DocumentStatus.Posted
                && p.DocType == (int)DocType.Payment
                && (supplierId.HasValue ? p.SupplierId == supplierId : p.CustomerId == customerId))
            .ToList();
        var paid = 0m;
        foreach (var payment in payments)
        {
            var applications = db.Set<PaymentApplications>().Where(a => a.PaymentDocumentId == payment.Id).ToList();
            var appliedFunctional = applications.Sum(a => a.AppliedFunctional);
            var advanceOriginal = payment.OriginalAmount - applications.Sum(a => a.AppliedOriginal);
            paid += appliedFunctional + FinancialPrecision.RoundAmount(advanceOriginal * payment.RecognitionRate);
        }

        return FinancialPrecision.RoundAmount(paid);
    }

    public static decimal OutstandingFunctional(IAppDbContext db, long targetDocumentId)
    {
        var document = db.Set<FinancialDocuments>().FirstOrDefault(d => d.Id == targetDocumentId)
            ?? throw new Motorix.BuildingBlocks.Exceptions.NotFoundException("document not found");
        var applied = db.Set<PaymentApplications>()
            .Where(a => a.TargetDocumentId == targetDocumentId
                && db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;
        return FinancialPrecision.RoundAmount(document.FunctionalAmount - applied);
    }

    public static decimal OutstandingInstallmentFunctional(IAppDbContext db, long installmentId)
    {
        var installment = db.Set<InstallmentSchedules>().FirstOrDefault(i => i.Id == installmentId)
            ?? throw new Motorix.BuildingBlocks.Exceptions.NotFoundException("installment not found");
        var applied = db.Set<PaymentApplications>()
            .Where(a => a.TargetInstallmentId == installmentId
                && db.Set<FinancialDocuments>().Any(p => p.Id == a.PaymentDocumentId && p.Status == (int)DocumentStatus.Posted))
            .Select(a => (decimal?)a.AppliedFunctional)
            .Sum() ?? 0;
        return FinancialPrecision.RoundAmount(installment.FunctionalAmount - applied);
    }
}
