using Api.Modules.Sales.Contracts;
using Api.Modules.Sales.Infrastructure;

namespace Api.Modules.Sales;

internal static class SalesModule
{
    internal static void AddSales(this IServiceCollection services) =>
        services.AddScoped<IOrderReader, OrderReader>();
}
