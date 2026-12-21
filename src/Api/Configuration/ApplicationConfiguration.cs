using System.Reflection;
using Api.Configuration.Cqrs;
using Api.Configuration.OpenApi;
using Api.Infrastructure.Persistence.Configs;
using Api.Modules.Sales;
using Engine.Logging;
using Engine.ProblemDetails;
using Engine.Wolverine;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using QuickApi.Abstractions.Cqrs;
using QuickApi.Engine.Web;

namespace Api.Configuration;

internal static class ApplicationConfiguration
{
    public static WebApplicationBuilder AddEngineModules(this WebApplicationBuilder builder, Assembly assembly)
    {
        builder.Host.UseCustomWolverine(builder.Configuration, assembly);
        builder.Host.AddCustomLogging();

        builder.Services.AddCustomProblemDetails();
        builder.Services.AddMinimalEndpoints(options =>
        {
            options.AddAssembly(assembly);
            options.SetBaseApiPath("api/v1");
        });
        builder.Services.AddScoped<IMessage, MessageService>();
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => options.MapInboundClaims = false);
        builder.Services.AddAuthorization();
        builder.Services.AddSales();
        builder.Services.AddData();
        builder.Services.AddScalar();
        return builder;
    }

    public static WebApplication UseApplication(this WebApplication app)
    {
        app.UseMinimalEndpoints();
        app.UseScalar();
        app.UseMigration();
        return app;
    }
}
