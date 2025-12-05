namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.HealthChecks;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Diagnostics;

public class ApplicationHealthCheck : IHealthCheck
{
    private readonly ILogger<ApplicationHealthCheck> _logger;

    public ApplicationHealthCheck(ILogger<ApplicationHealthCheck> logger)
    {
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Проверяем базовое состояние приложения
            var memoryInfo = GC.GetGCMemoryInfo();
            var allocatedMemory = GC.GetTotalMemory(false) / 1024 / 1024; // MB

            var data = new Dictionary<string, object>
            {
                ["allocated_memory_mb"] = allocatedMemory,
                ["total_processor_time"] = Process.GetCurrentProcess().TotalProcessorTime,
                ["thread_count"] = Process.GetCurrentProcess().Threads.Count,
                ["timestamp"] = DateTime.UtcNow
            };

            if (allocatedMemory > 500) // Если больше 500MB
            {
                _logger.LogWarning("High memory usage detected: {Memory}MB", allocatedMemory);
                return Task.FromResult(
                    HealthCheckResult.Degraded("High memory usage", data: data));
            }

            return Task.FromResult(
                HealthCheckResult.Healthy("Application is healthy", data));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check failed");
            return Task.FromResult(
                HealthCheckResult.Unhealthy("Health check failed", ex,
                    new Dictionary<string, object> { ["error"] = ex.Message }));
        }
    }
}
