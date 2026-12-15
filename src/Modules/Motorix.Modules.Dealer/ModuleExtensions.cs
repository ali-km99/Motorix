using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Motorix.Modules.Dealer.Cars;
using Motorix.Modules.Dealer.Customers;
using Motorix.Modules.Dealer.Endpoints;

namespace Motorix.Modules.Dealer;

/// <summary>وحدة المعرض (المرحلة 3): سيارات/عملاء — بلا أي حقول تكلفة (OD-4).</summary>
public static class ModuleExtensions
{
    public static IServiceCollection AddDealerModule(this IServiceCollection services)
    {
        services.AddScoped<ICarService, CarService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<Motorix.BuildingBlocks.Catalog.ICarReadModel, Motorix.Modules.Dealer.Services.PublicCarCatalog>();
        return services;
    }

    public static IEndpointRouteBuilder MapDealerEndpoints(this IEndpointRouteBuilder app) => app.MapDealerRoutes();
}
