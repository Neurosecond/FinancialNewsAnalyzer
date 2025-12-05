namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Extensions;

using global::FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationHealthCheck(this IServiceCollection services)
    {
        services.AddSingleton<IHealthCheck, ApplicationHealthCheck>();
        return services;
    }
}
