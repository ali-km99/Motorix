using Motorix.BuildingBlocks.Abstractions;
using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;

namespace Motorix.Modules.Finance.Documents;

/// <summary>
/// قوائم المستندات المالية (إعادة صياغة العقد — OD-6، المرحلة 14):
/// استعلام واحد لكل الأنواع مع فلاتر + ترقيم مقيد (B13) + خريطة صلاحية لكل نوع (المصفوفة 31 بلا توسيع).
/// </summary>
public static class FinanceDocumentQuery
{
    /// <summary>
    /// الصلاحية المطلوبة لكل نوع مستند — **مطابقة لصياغة GET-by-id الحالية** (قراءات المالية = AccountingView،
    /// المصاريف = ExpensesView، المبيعات/التحصيل = SalesView، حركات الخزينة = TreasuryView) — المصفوفة 31 بلا توسيع.
    /// </summary>
    public static string RequiredPermission(int? docType) => docType switch
    {
        (int)DocType.Expense => PermissionCatalog.ExpensesView,
        (int)DocType.Sale => PermissionCatalog.SalesView,
        (int)DocType.Transfer or (int)DocType.OpeningBalance => PermissionCatalog.TreasuryView,
        _ => PermissionCatalog.AccountingView,
    };

    public static PagedResult<DocumentDto> List(
        IAppDbContext db,
        int? docType,
        int? status,
        DateTime? from,
        DateTime? to,
        string? search,
        string? party,
        int page,
        int pageSize)
    {
        ValidatePaging(page, pageSize);

        var query = db.Set<FinancialDocuments>();

        if (docType.HasValue)
        {
            var type = docType.Value;
            query = query.Where(d => d.DocType == type);
        }

        if (status.HasValue)
        {
            var state = status.Value;
            query = query.Where(d => d.Status == state);
        }

        if (from.HasValue)
        {
            var start = from.Value.Date;
            query = query.Where(d => d.DocDate >= start);
        }

        if (to.HasValue)
        {
            var end = to.Value.Date;
            query = query.Where(d => d.DocDate < end);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d => d.DocNumber.Contains(term) || (d.Notes != null && d.Notes.Contains(term)));
        }

        // تمييز نوع الطرف: supplier (دفعات الموردين) / customer (تحصيلات العملاء) — كلاهما DocType.Payment.
        if (string.Equals(party, "supplier", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(d => d.SupplierId != null);
        }
        else if (string.Equals(party, "customer", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(d => d.CustomerId != null);
        }

        var totalCount = query.Count();
        var items = query
            .OrderByDescending(d => d.DocDate)
            .ThenByDescending(d => d.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList()
            .Select(DocumentDto.From)
            .ToList();

        return new PagedResult<DocumentDto>(items, page, pageSize, totalCount);
    }

    private static void ValidatePaging(int page, int pageSize)
    {
        if (page < 1)
        {
            throw new AppValidationException("page must be >= 1");
        }

        if (pageSize < 1 || pageSize > 50)
        {
            throw new AppValidationException("pageSize must be between 1 and 50 (B13)");
        }
    }
}
