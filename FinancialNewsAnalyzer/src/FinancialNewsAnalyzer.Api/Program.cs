using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Extensions;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.HealthChecks;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Middleware;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;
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
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true)
    .AddEnvironmentVariables();

// Настройка Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "FinancialNewsAnalyzer.Api")
    .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
    .WriteTo.Console()
    .WriteTo.File("logs/financial-news-analyzer-.log", rollingInterval: RollingInterval.Day)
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
        
        // Убрали EnableAnnotations, так как нет пакета
        // c.EnableAnnotations();
        
        // Включаем XML комментарии если есть
        var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath))
        {
            c.IncludeXmlComments(xmlPath);
        }
    });

    // Health Checks (упрощенная версия)
    builder.Services.AddHealthChecks()
        .AddCheck<ApplicationHealthCheck>("application_health");
    
    // Проверяем Redis только если строка подключения есть
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis");
    if (!string.IsNullOrEmpty(redisConnectionString) && redisConnectionString != "localhost:6379")
    {
        builder.Services.AddHealthChecks()
            .AddRedis(redisConnectionString, name: "redis");
    }
    else
    {
        Log.Warning("Redis connection string not configured or using default. Skipping Redis health check.");
    }

    // CORS
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowAll", policy =>
        {
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        });
    });

    // Регистрация слоев приложения
    builder.Services.AddApplication(); // Application layer
    builder.Services.AddInfrastructure(builder.Configuration); // Infrastructure layer

    var app = builder.Build();

    // Конвейер middleware
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "Financial News Analyzer v1");
            c.RoutePrefix = "swagger";
        });
        
        app.UseDeveloperExceptionPage();
    }

    app.UseHttpsRedirection();
    app.UseCors("AllowAll");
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
                    duration = e.Value.Duration.ToString()
                }),
                totalDuration = report.TotalDuration.ToString(),
                timestamp = DateTime.UtcNow
            };
            
            await context.Response.WriteAsync(JsonSerializer.Serialize(response, 
                new JsonSerializerOptions { WriteIndented = true }));
        }
    });
    
    app.MapGet("/", () => Results.Redirect("/swagger"));
    
    // Инициализация базы данных при старте (только в разработке)
    if (app.Environment.IsDevelopment())
    {
        using var scope = app.Services.CreateScope();
        try
        {
            var initializer = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitializer>();
            await initializer.InitializeAsync();
            await initializer.SeedAsync();
            
            Log.Information("Database initialized and seeded");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "An error occurred during database initialization");
        }
    }

    // Инициализация ClickHouse при старте
    if (app.Environment.IsDevelopment())
    {
        using var scope = app.Services.CreateScope();

        // Инициализируем ClickHouse
        try
        {
            var clickHouseService = scope.ServiceProvider.GetRequiredService<IClickHouseService>();
            await clickHouseService.EnsureDatabaseCreatedAsync();
            Log.Information("ClickHouse database initialized");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not initialize ClickHouse database. Continuing without it.");
        }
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