using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Configuration;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Redis;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;


namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Конфигурация Qdrant
        services.Configure<QdrantSettings>(configuration.GetSection("Qdrant"));

        // Redis Configuration
        ConfigureRedis(services, configuration);

        // Регистрация репозиториев
        services.AddScoped<IHistoryRepository, RedisHistoryRepository>();
        services.AddScoped<IVectorRepository, QdrantRepository>();

        // Регистрация сервисов данных
        services.AddScoped<IAlphaVantageService, AlphaVantageService>();
        services.AddScoped<IClickHouseService, ClickHouseService>();

        // Регистрация DbContext (SQLite для разработки)
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite(configuration.GetConnectionString("DefaultConnection")
                ?? "Data Source=financial_news.db"));

        // Регистрация LLM сервисов
        ConfigureLlmServices(services, configuration);

        // Инициализатор базы данных
        services.AddScoped<ApplicationDbContextInitializer>();

        return services;
    }

    private static void ConfigureRedis(IServiceCollection services, IConfiguration configuration)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis");

        if (!string.IsNullOrEmpty(redisConnectionString))
        {
            // Регистрируем ConnectionMultiplexer как синглтон
            services.AddSingleton<IConnectionMultiplexer>(sp =>
            {
                var logger = sp.GetRequiredService<ILogger<ConnectionMultiplexer>>();

                try
                {
                    logger.LogInformation("Connecting to Redis at: {ConnectionString}",
                        redisConnectionString.Replace("password=", "password=***"));

                    var connection = ConnectionMultiplexer.Connect(redisConnectionString);

                    connection.ConnectionFailed += (sender, args) =>
                    {
                        logger.LogError(args.Exception, "Redis connection failed");
                    };

                    connection.ConnectionRestored += (sender, args) =>
                    {
                        logger.LogInformation("Redis connection restored");
                    };

                    connection.ErrorMessage += (sender, args) =>
                    {
                        logger.LogError("Redis error: {Message}", args.Message);
                    };

                    logger.LogInformation("Redis connected successfully");
                    return connection;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to connect to Redis");
                    throw;
                }
            });
        }
        //else
        //{
        //    // Если Redis не настроен, используем InMemory реализацию
        //    services.AddScoped<IHistoryRepository, InMemoryHistoryRepository>();
        //    services.AddSingleton<IConnectionMultiplexer>(sp =>
        //    {
        //        var logger = sp.GetRequiredService<ILogger<ConnectionMultiplexer>>();
        //        logger.LogWarning("Redis connection string not configured. Using in-memory repository.");

        //        // Возвращаем мок для IConnectionMultiplexer
        //        return new MockConnectionMultiplexer();
        //    });
        //}
    }

    private static void ConfigureLlmServices(IServiceCollection services, IConfiguration configuration)
    {
        var llmProvider = configuration["Llm:Provider"] ?? "Mock";
        var useMock = configuration.GetValue<bool>("UseMockServices") ||
                      configuration.GetValue<bool>("Llm:UseMockServices");

        if (llmProvider == "Mock" || useMock)
        {
            services.AddScoped<ILlmService, MockLlmService>();
            services.AddScoped<IEmbeddingService, MockEmbeddingService>();
        }
        else if (llmProvider == "OpenAI")
        {
            services.AddScoped<ILlmService, OpenAiService>();
            services.AddScoped<IEmbeddingService, SentenceTransformerEmbeddingService>();
        }
        else
        {
            // По умолчанию используем мок
            services.AddScoped<ILlmService, MockLlmService>();
            services.AddScoped<IEmbeddingService, MockEmbeddingService>();
        }
    }

    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Регистрируем MediatR
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
        });

        // Регистрируем агентов
        services.Scan(scan => scan
            .FromAssemblies(typeof(IMetaAgent).Assembly, typeof(MetaAgent).Assembly)
            .AddClasses(classes => classes.AssignableTo<IAgent>())
            .AsImplementedInterfaces()
            .WithScopedLifetime());

        return services;
    }
}