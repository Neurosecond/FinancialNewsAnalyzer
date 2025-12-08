using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.HealthChecks;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Hubs;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.ResponseCompression;
using MudBlazor;
using MudBlazor.Services;
using Radzen;
using Serilog;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Настройка Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "FinancialNewsAnalyzer")
    .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
    .WriteTo.Console()
    .WriteTo.File("logs/financial-news-analyzer-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

try
{
    Log.Information("Starting Financial News Analyzer (API + Web)");

    // Add services to the container.

    // API Controllers
    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.JsonSerializerOptions.WriteIndented = true;
        });

    // Blazor Server
    builder.Services.AddRazorPages();
    builder.Services.AddServerSideBlazor();
    builder.Services.AddResponseCompression(opts =>
    {
        opts.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
            new[] { "application/octet-stream" });
    });

    // Swagger для API
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new()
        {
            Title = "Financial News Analyzer API",
            Version = "v1",
            Description = "Мультиагентная система анализа финансовых новостей"
        });
    });

    // UI Frameworks
    builder.Services.AddMudServices(config =>
    {
        config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
        config.SnackbarConfiguration.PreventDuplicates = false;
        config.SnackbarConfiguration.ShowCloseIcon = true;
        config.SnackbarConfiguration.VisibleStateDuration = 5000;
        config.SnackbarConfiguration.HideTransitionDuration = 500;
        config.SnackbarConfiguration.ShowTransitionDuration = 500;
        config.SnackbarConfiguration.SnackbarVariant = MudBlazor.Variant.Filled;
    });

    builder.Services.AddRadzenComponents();

    // SignalR
    builder.Services.AddSignalR();

    // Health Checks
    builder.Services.AddHealthChecks()
        .AddCheck<ApplicationHealthCheck>("application_health");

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

    // Application layers
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    // Web Services
    builder.Services.AddScoped<SignalRService>();
    builder.Services.AddScoped<FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services.NotificationService>();
    builder.Services.AddHttpClient<ApiClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5000");
        client.Timeout = TimeSpan.FromSeconds(30);
    });

    var app = builder.Build();

    // Конвейер middleware
    app.UseResponseCompression();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "Financial News Analyzer v1");
            c.RoutePrefix = "api/docs";
        });

        app.UseDeveloperExceptionPage();
    }
    else
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();
    app.UseRouting();
    app.UseCors("AllowAll");

    app.MapControllers();
    app.MapBlazorHub();
    app.MapHub<AnalysisHub>("/analysisHub");
    app.MapFallbackToPage("/_Host");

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

    // Инициализация при старте
    if (app.Environment.IsDevelopment())
    {
        using var scope = app.Services.CreateScope();
        try
        {
            var clickHouseService = scope.ServiceProvider.GetRequiredService<IClickHouseService>();
            await clickHouseService.EnsureDatabaseCreatedAsync();
            Log.Information("ClickHouse database initialized");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not initialize ClickHouse database");
        }
    }

    Log.Information("Financial News Analyzer started successfully");
    Log.Information("Environment: {Environment}", app.Environment.EnvironmentName);
    Log.Information("Web UI: http://localhost:5000");
    Log.Information("API: http://localhost:5000/api");
    Log.Information("Swagger: http://localhost:5000/api/docs");
    Log.Information("Health: http://localhost:5000/health");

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