using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.Extensions.DependencyInjection;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Регистрируем MediatR
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
        });

        // Регистрируем агентов
        services.AddScoped<IMetaAgent, MetaAgent>();
        services.AddScoped<ISqlAgent, SqlAgent>();
        services.AddScoped<IVectorAgent, VectorAgent>();

        return services;
    }
}
