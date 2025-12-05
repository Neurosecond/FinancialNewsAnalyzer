using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

public interface IAlphaVantageService
{
    Task<List<NewsArticle>> FetchNewsAsync(string symbol, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<List<NewsArticle>> FetchNewsAsync(List<string> symbols, DateTime from, DateTime to, CancellationToken cancellationToken = default);
    Task<MarketData> GetMarketDataAsync(string symbol, DateTime from, DateTime to, string interval = "daily", CancellationToken cancellationToken = default);
}

public class MarketData
{
    public string Symbol { get; set; } = string.Empty;
    public List<MarketDataPoint> DataPoints { get; set; } = new();
}

public class MarketDataPoint
{
    public DateTime Timestamp { get; set; }
    public double Open { get; set; }
    public double High { get; set; }
    public double Low { get; set; }
    public double Close { get; set; }
    public double Volume { get; set; }
}
