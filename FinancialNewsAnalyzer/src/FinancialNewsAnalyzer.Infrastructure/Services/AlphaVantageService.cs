using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;

public class AlphaVantageService : IAlphaVantageService
{
    private readonly HttpClient _httpClient;
    private readonly AlphaVantageSettings _settings;
    private readonly ILogger<AlphaVantageService> _logger;

    public AlphaVantageService(
        HttpClient httpClient,
        IOptions<AlphaVantageSettings> settings,
        ILogger<AlphaVantageService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<List<NewsArticle>> FetchNewsAsync(string symbol, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = $"{_settings.BaseUrl}?function=NEWS_SENTIMENT&tickers={symbol}&apikey={_settings.ApiKey}&sort=LATEST";

            _logger.LogInformation("Fetching news for {Symbol} from Alpha Vantage", symbol);

            var response = await _httpClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<AlphaVantageNewsResponse>(json);

            if (result?.Feed == null)
                return new List<NewsArticle>();

            var newsArticles = result.Feed.Select(item => new NewsArticle
            {
                Id = Guid.NewGuid().ToString(),
                Title = item.Title,
                Summary = item.Summary,
                Content = item.Summary,
                Source = "Alpha Vantage",
                Url = item.Url,
                PublishedAt = DateTime.Parse(item.TimePublished),
                Symbols = item.TickerSentiments?.Select(t => t.Ticker).ToList() ?? new List<string>(),
                SentimentScore = CalculateAverageSentiment(item.TickerSentiments)
            }).ToList();

            _logger.LogInformation("Fetched {Count} news articles for {Symbol}", newsArticles.Count, symbol);

            return newsArticles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching news from Alpha Vantage for {Symbol}", symbol);
            throw;
        }
    }

    private double CalculateAverageSentiment(List<TickerSentiment>? tickerSentiments)
    {
        if (tickerSentiments == null || !tickerSentiments.Any())
            return 0;

        return tickerSentiments.Average(t =>
        {
            return t.TickerSentimentScore switch
            {
                "Bearish" => -0.5,
                "Somewhat-Bearish" => -0.25,
                "Neutral" => 0,
                "Somewhat-Bullish" => 0.25,
                "Bullish" => 0.5,
                _ => 0
            };
        });
    }

    public async Task<List<NewsArticle>> FetchNewsAsync(
    List<string> symbols,
    DateTime from,
    DateTime to,
    CancellationToken cancellationToken = default)
    {
        var allNews = new List<NewsArticle>();

        foreach (var symbol in symbols)
        {
            var news = await FetchNewsAsync(symbol, from, to, cancellationToken);
            allNews.AddRange(news);
        }

        return allNews.DistinctBy(n => n.Url).ToList();
    }

    public async Task<MarketData> GetMarketDataAsync(
        string symbol,
        DateTime from,
        DateTime to,
        string interval = "daily",
        CancellationToken cancellationToken = default)
    {
        try
        {
            var url = $"{_settings.BaseUrl}?function=TIME_SERIES_{interval.ToUpper()}&symbol={symbol}&apikey={_settings.ApiKey}&outputsize=full";

            var response = await _httpClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var data = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);

            var marketData = new MarketData { Symbol = symbol };

            if (data != null && data.ContainsKey($"Time Series ({interval})"))
            {
                var timeSeries = data[$"Time Series ({interval})"];

                foreach (var item in timeSeries.EnumerateObject())
                {
                    var timestamp = DateTime.Parse(item.Name);

                    if (timestamp >= from && timestamp <= to)
                    {
                        var point = new MarketDataPoint
                        {
                            Timestamp = timestamp,
                            Open = double.Parse(item.Value.GetProperty("1. open").GetString()!),
                            High = double.Parse(item.Value.GetProperty("2. high").GetString()!),
                            Low = double.Parse(item.Value.GetProperty("3. low").GetString()!),
                            Close = double.Parse(item.Value.GetProperty("4. close").GetString()!),
                            Volume = double.Parse(item.Value.GetProperty("5. volume").GetString()!)
                        };

                        marketData.DataPoints.Add(point);
                    }
                }
            }

            marketData.DataPoints = marketData.DataPoints
                .OrderBy(d => d.Timestamp)
                .ToList();

            return marketData;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching market data for {Symbol}", symbol);
            throw;
        }
    }
}

public class AlphaVantageSettings
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://www.alphavantage.co/query";
}

public class AlphaVantageNewsResponse
{
    public List<AlphaVantageNewsItem> Feed { get; set; } = new();
}

public class AlphaVantageNewsItem
{
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string TimePublished { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public List<TickerSentiment> TickerSentiments { get; set; } = new();
}

public class TickerSentiment
{
    public string Ticker { get; set; } = string.Empty;
    public string TickerSentimentScore { get; set; } = string.Empty;
}
