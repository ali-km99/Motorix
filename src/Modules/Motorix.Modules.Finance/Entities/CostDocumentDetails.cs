namespace Motorix.Modules.Finance.Entities;

/// <summary>
/// تفاصيل مستند التكلفة (07 §5.1) — 1:1 مع مستند CostDocument:
/// النوع (شحن/جمارك/تخليص/نقل/موانئ/فحص/تأمين/عمولة شراء/أخرى) + المعالجة (رأأسمالي/تشغيلي).
/// </summary>
public class CostDocumentDetails
{
    public long CostDocumentId { get; set; }

    public long TenantId { get; set; }

    /// <summary>0 Shipping, 1 Customs, 2 Clearance, 3 InternalTransport, 4 PortFees, 5 Inspection, 6 Insurance, 7 PurchaseCommission, 8 Other.</summary>
    public int CostType { get; set; }

    /// <summary>0 Expense, 1 Capitalize (الأنواع المؤهلة — OD؛ بعد البيع مصروف إلزامياً في الصيانة فقط).</summary>
    public int Treatment { get; set; }

    /// <summary>الخزينة عند الدفع الفوري (NULL = آجل على مورد).</summary>
    public long? CashboxId { get; set; }
}
