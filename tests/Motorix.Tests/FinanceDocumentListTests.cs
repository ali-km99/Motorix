using Motorix.BuildingBlocks.Api;
using Motorix.BuildingBlocks.Auth;
using Motorix.BuildingBlocks.Constants;
using Motorix.BuildingBlocks.Exceptions;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Dtos;
using Motorix.Modules.Finance.Entities;
using Xunit;

namespace Motorix.Tests;

/// <summary>
/// المرحلة 14 — قوائم المستندات المالية (إعادة صياغة العقد OD-6):
/// فلاتر نوع/حالة/تاريخ/بحث + ترقيم مقيد 1–50 (B13) + خريطة الصلاحيات (المصفوفة 31 بلا توسيع).
/// </summary>
public sealed class FinanceDocumentListTests
{
    [Fact]
    public void List_Filters_By_Type_Status_Date_And_Search()
    {
        using var db = TestDb.Create(new FakeTenantContext(1));
        AddDoc(db, 1, DocType.PurchaseInvoice, "PI-000001", DocumentStatus.Posted, new DateTime(2026, 11, 1), "شراء سيارة كيا", 100m);
        AddDoc(db, 1, DocType.PurchaseInvoice, "PI-000002", DocumentStatus.Draft, new DateTime(2026, 12, 1), "شراء قطع غيار", 50m);
        AddDoc(db, 1, DocType.Sale, "SL-000001", DocumentStatus.Posted, new DateTime(2026, 12, 5), "بيع هونداي", 200m);

        var sales = FinanceDocumentQuery.List(db, (int)DocType.Sale, null, null, null, null, null, 1, 20);
        Assert.Equal(1, sales.TotalCount);
        Assert.Equal("SL-000001", sales.Items[0].DocNumber);

        var posted = FinanceDocumentQuery.List(db, null, (int)DocumentStatus.Posted, null, null, null, null, 1, 20);
        Assert.Equal(2, posted.TotalCount);

        var december = FinanceDocumentQuery.List(db, null, null, new DateTime(2026, 12, 1), new DateTime(2026, 12, 31), null, null, 1, 20);
        Assert.Equal(2, december.TotalCount);

        var search = FinanceDocumentQuery.List(db, null, null, null, null, "قطع", null, 1, 20);
        Assert.Equal(1, search.TotalCount);
        Assert.Equal("PI-000002", search.Items[0].DocNumber);

        // البحث برقم المستند أيضاً
        var byNumber = FinanceDocumentQuery.List(db, null, null, null, null, "SL-0000", null, 1, 20);
        Assert.Equal(1, byNumber.TotalCount);
    }

    [Fact]
    public void List_Filters_By_Party_Supplier_Vs_Customer_Payments()
    {
        using var db = TestDb.Create(new FakeTenantContext(1));
        var supplierPayment = AddDoc(db, 1, DocType.Payment, "PY-000001", DocumentStatus.Posted, new DateTime(2026, 12, 1), "دفعة مورد", 100m);
        supplierPayment.SupplierId = 11;
        var collection = AddDoc(db, 1, DocType.Payment, "PY-000002", DocumentStatus.Posted, new DateTime(2026, 12, 2), "تحصيل عميل", 200m);
        collection.CustomerId = 22;
        db.SaveChanges();

        var supplierOnly = FinanceDocumentQuery.List(db, (int)DocType.Payment, null, null, null, null, "supplier", 1, 20);
        Assert.Equal(1, supplierOnly.TotalCount);
        Assert.Equal("PY-000001", supplierOnly.Items[0].DocNumber);

        var customerOnly = FinanceDocumentQuery.List(db, (int)DocType.Payment, null, null, null, null, "customer", 1, 20);
        Assert.Equal(1, customerOnly.TotalCount);
        Assert.Equal("PY-000002", customerOnly.Items[0].DocNumber);

        var both = FinanceDocumentQuery.List(db, (int)DocType.Payment, null, null, null, null, null, 1, 20);
        Assert.Equal(2, both.TotalCount);
    }

    [Fact]
    public void List_Orders_By_Date_Desc_And_Paginates()
    {
        using var db = TestDb.Create(new FakeTenantContext(1));
        for (var i = 1; i <= 5; i++)
        {
            AddDoc(db, 1, DocType.Expense, $"EX-{i:D6}", DocumentStatus.Posted, new DateTime(2026, 1, i), "مصروف", i);
        }

        var page1 = FinanceDocumentQuery.List(db, (int)DocType.Expense, null, null, null, null, null, 1, 2);
        var page2 = FinanceDocumentQuery.List(db, (int)DocType.Expense, null, null, null, null, null, 2, 2);

        Assert.Equal(5, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("EX-000005", page1.Items[0].DocNumber);
        Assert.Equal("EX-000004", page1.Items[1].DocNumber);
        Assert.Equal("EX-000003", page2.Items[0].DocNumber);
        Assert.Equal(2, page2.Page);
    }

    [Fact]
    public void List_Rejects_Invalid_Paging()
    {
        using var db = TestDb.Create(new FakeTenantContext(1));
        Assert.Throws<AppValidationException>(() => FinanceDocumentQuery.List(db, null, null, null, null, null, null, 0, 20));
        Assert.Throws<AppValidationException>(() => FinanceDocumentQuery.List(db, null, null, null, null, null, null, 1, 51));
    }

    [Theory]
    [InlineData(null, PermissionCatalog.AccountingView)]
    [InlineData((int)DocType.PurchaseInvoice, PermissionCatalog.AccountingView)]
    [InlineData((int)DocType.CostDocument, PermissionCatalog.AccountingView)]
    [InlineData((int)DocType.MaintenanceOrder, PermissionCatalog.AccountingView)]
    [InlineData((int)DocType.Expense, PermissionCatalog.ExpensesView)]
    [InlineData((int)DocType.Sale, PermissionCatalog.SalesView)]
    [InlineData((int)DocType.ExchangeDeal, PermissionCatalog.AccountingView)]
    [InlineData((int)DocType.Payment, PermissionCatalog.AccountingView)]
    [InlineData((int)DocType.Transfer, PermissionCatalog.TreasuryView)]
    [InlineData((int)DocType.OpeningBalance, PermissionCatalog.TreasuryView)]
    [InlineData((int)DocType.CogsAdjustment, PermissionCatalog.AccountingView)]
    public void RequiredPermission_Mirrors_Read_Conventions(int? docType, string expected)
    {
        Assert.Equal(expected, FinanceDocumentQuery.RequiredPermission(docType));
    }

    private static FinancialDocuments AddDoc(
        Motorix.Infrastructure.Persistence.MotorixDbContext db,
        long tenantId,
        DocType type,
        string number,
        DocumentStatus status,
        DateTime docDate,
        string? notes,
        decimal amount)
    {
        var document = new FinancialDocuments
        {
            TenantId = tenantId,
            DocType = (int)type,
            DocNumber = number,
            DocDate = docDate,
            Status = (int)status,
            CurrencyCode = "LYD",
            OriginalAmount = amount,
            RecognitionRate = 1m,
            FunctionalAmount = amount,
            Notes = notes,
            CreatedByUserId = 1,
        };
        db.Add(document);
        db.SaveChanges();
        return document;
    }
}
