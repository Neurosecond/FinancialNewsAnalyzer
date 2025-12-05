using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public interface ITimeSeriesRepository
{
    Task<List<Dictionary<string, object>>> ExecuteQueryAsync(string sqlQuery, CancellationToken cancellationToken = default);

    Task StoreNewsMetricsAsync(NewsMetrics metrics, CancellationToken cancellationToken = default);

    Task<List<NewsMetrics>> GetNewsMetricsAsync(string symbol, DateTime from, DateTime to, CancellationToken cancellationToken = default);

    Task<string> GetDatabaseSchemaAsync(CancellationToken cancellationToken = default);
}

public class NewsMetrics
{
    public string Symbol { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public int NewsCount { get; set; }
    public double AverageSentiment { get; set; }
    public double PriceCorrelation { get; set; }
    public double NewsIntensity { get; set; }
}
