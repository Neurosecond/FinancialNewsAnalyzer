using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

public interface IClickHouseService
{
    Task EnsureDatabaseCreatedAsync(CancellationToken cancellationToken = default);
    Task StoreNewsArticleAsync(NewsArticle article, CancellationToken cancellationToken = default);
    Task StoreNewsArticlesBatchAsync(IEnumerable<NewsArticle> articles, CancellationToken cancellationToken = default);
    Task<List<NewsArticle>> GetNewsArticlesAsync(
        string? symbol = null,
        DateTime? from = null,
        DateTime? to = null,
        int limit = 100,
        CancellationToken cancellationToken = default);
    Task<Dictionary<DateTime, double>> GetNewsSentimentTimeSeriesAsync(
        string symbol,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>> ExecuteQueryAsync(
        string sql,
        Dictionary<string, object>? parameters = null,
        CancellationToken cancellationToken = default);
    Task<int> GetNewsCountAsync(
        string? symbol = null,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default);
}
