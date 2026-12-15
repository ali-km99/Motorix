using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Motorix.Modules.Finance.Cashboxes;
using Motorix.Modules.Finance.Costs;
using Motorix.Modules.Finance.Maintenance;
using Motorix.Modules.Finance.Reports;
using Motorix.Modules.Finance.Sales;
using Motorix.Modules.Finance.Documents;
using Motorix.Modules.Finance.Endpoints;
using Motorix.Modules.Finance.Exchanges;
using Motorix.Modules.Finance.Journals;
using Motorix.Modules.Finance.Payments;
using Motorix.Modules.Finance.Periods;
using Motorix.Modules.Finance.Purchases;

namespace Motorix.Modules.Finance;

/// <summary>وحدة المالية ⭐ (docs/04 §2): مستندات/قيود/فترات/خزائن/صرافة/تكاليف.</summary>
public static class ModuleExtensions
{
    public static IServiceCollection AddFinanceModule(this IServiceCollection services)
    {
        services.AddScoped<IPeriodService, PeriodService>();
        services.AddScoped<IJournalBuilder, JournalBuilder>();
        services.AddScoped<IDocumentEngine, DocumentEngine>();
        services.AddScoped<IIdempotencyService, IdempotencyService>();
        services.AddScoped<ICashboxService, CashboxService>();
        services.AddScoped<IExchangeDealService, ExchangeDealService>();
        services.AddScoped<ISupplierService, SupplierService>();
        services.AddScoped<IPurchaseInvoiceService, PurchaseInvoiceService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IInstallmentService, InstallmentService>();
        services.AddScoped<ICostDocumentService, CostDocumentService>();
        services.AddScoped<ICostAdjustmentService, CostAdjustmentService>();
        services.AddScoped<ICarCostService, CarCostService>();
        services.AddScoped<IMaintenanceCenterService, MaintenanceCenterService>();
        services.AddScoped<IMaintenanceOrderService, MaintenanceOrderService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<ISaleService, SaleService>();
        services.AddScoped<ICustomerPaymentService, CustomerPaymentService>();
        services.AddScoped<ICogsAdjustmentService, CogsAdjustmentService>();
        services.AddScoped<IFinanceReportsService, FinanceReportsService>();
        return services;
    }

    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder app) =>
        app.MapTreasuryEndpoints().MapFinanceDocumentEndpoints().MapPeriodEndpoints().MapExchangeEndpoints().MapPurchasesEndpoints().MapCostsEndpoints().MapMaintenanceEndpoints().MapExpenseEndpoints().MapSalesEndpoints().MapFinanceReferenceEndpoints();
}
