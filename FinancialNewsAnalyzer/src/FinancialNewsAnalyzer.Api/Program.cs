using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Extensions;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.HealthChecks;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Middleware;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Redis;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Настройка конфигурации
builder.Configuration
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddUserSecrets<Program>(); // Для локальной разработки

// Настройка Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration) // Важно: читаем из конфигурации
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "FinancialNewsAnalyzer.Api")
    .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
    .CreateLogger();

builder.Host.UseSerilog();

try
{
    Log.Information("Starting Financial News Analyzer API");

    // Добавление сервисов
    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.WriteIndented = true;
        });

    builder.Services.AddEndpointsApiExplorer();

    // Swagger
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new()
        {
            Title = "Financial News Analyzer API",
            Version = "v1",
            Description = "Мультиагентная система анализа финансовых новостей",
            Contact = new()
            {
                Name = "Development Team",
                Email = "dev@financial-analyzer.com"
            }
        });

        c.EnableAnnotations();
        c.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "FinancialNewsAnalyzer.Api.xml"));
    });

    // Health Checks
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis");

    var healthCheckBuilder = builder.Services.AddHealthChecks();

    if (!string.IsNullOrEmpty(redisConnectionString))
    {
        healthCheckBuilder.AddRedis(redisConnectionString, "Redis",
            HealthStatus.Degraded,
            timeout: TimeSpan.FromSeconds(5));
    }
    else
    {
        Log.Warning("Redis connection string not found, skipping Redis health check");
    }

    // Добавляем проверку состояния приложения
    healthCheckBuilder.AddCheck<ApplicationHealthCheck>("application_health");

    // Для разработки добавляем базовые проверки
    if (builder.Environment.IsDevelopment())
    {
        healthCheckBuilder.AddCheck("development_health", () =>
            HealthCheckResult.Healthy("Development environment"));
    }

    // CORS
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowLocalhost", policy =>
        {
            policy.WithOrigins("http://localhost:3000", "http://localhost:5000")
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        });
    });

    // Регистрация слоев приложения
    builder.Services.AddApplication(); // Application layer
    builder.Services.AddInfrastructure(builder.Configuration); // Infrastructure layer

    // Глобальная обработка ошибок
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddProblemDetails();

    var app = builder.Build();

    // Конвейер middleware
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "Financial News Analyzer v1");
            c.RoutePrefix = "swagger";
            c.DisplayRequestDuration();
        });

        app.UseDeveloperExceptionPage();
    }

    app.UseHttpsRedirection();
    app.UseCors("AllowLocalhost");

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    // Health check endpoint
    app.MapHealthChecks("/health", new HealthCheckOptions
    {
        ResponseWriter = async (context, report) =>
        {
            context.Response.ContentType = "application/json";
            var response = new
            {
                status = report.Status.ToString(),
                checks = report.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString(),
                    description = e.Value.Description,
                    duration = e.Value.Duration.ToString(),
                    exception = e.Value.Exception?.Message
                }),
                totalDuration = report.TotalDuration.ToString()
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response,
                new JsonSerializerOptions { WriteIndented = true }));
        }
    });

    app.MapGet("/", () => Results.Redirect("/swagger"));

    // Exception handling
    app.UseExceptionHandler();

    // Инициализация базы данных при старте (только в разработке)
    if (app.Environment.IsDevelopment())
    {
        using var scope = app.Services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitializer>();
        await initializer.InitializeAsync();
        await initializer.SeedAsync();

        Log.Information("Database initialized and seeded");
    }

    Log.Information("Financial News Analyzer API started successfully");
    Log.Information("Environment: {Environment}", app.Environment.EnvironmentName);
    Log.Information("URLs: http://localhost:5000, https://localhost:5001");
    Log.Information("Swagger: http://localhost:5000/swagger");

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

// Для интеграционных тестов
public partial class Program { }