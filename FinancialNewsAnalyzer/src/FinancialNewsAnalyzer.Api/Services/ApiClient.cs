using System.Net.Http.Json;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services;

public class ApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ApiClient> _logger;

    public ApiClient(HttpClient httpClient, ILogger<ApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<List<NewsArticleDto>> GetNewsArticlesAsync(
        string? symbol = null,
        DateTime? from = null,
        DateTime? to = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var queryParams = new List<string>();

            if (!string.IsNullOrEmpty(symbol))
                queryParams.Add($"symbol={symbol}");

            if (from.HasValue)
                queryParams.Add($"from={from.Value:yyyy-MM-dd}");

            if (to.HasValue)
                queryParams.Add($"to={to.Value:yyyy-MM-dd}");

            queryParams.Add($"limit={limit}");

            var queryString = queryParams.Any() ? $"?{string.Join("&", queryParams)}" : "";
            var response = await _httpClient.GetAsync($"/api/news{queryString}", cancellationToken);

            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<List<NewsArticleDto>>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken) ?? new List<NewsArticleDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching news articles");
            throw;
        }
    }

    public async Task<AnalysisResultDto> AnalyzeSymbolAsync(
        string symbol,
        string query,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new AnalysisRequestDto
            {
                Symbol = symbol,
                Query = query
            };

            var response = await _httpClient.PostAsJsonAsync("/api/analysis/analyze", request, cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<AnalysisResultDto>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken) ?? new AnalysisResultDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing symbol: {Symbol}", symbol);
            throw;
        }
    }

    public async Task<ClickHouseStatusDto> GetClickHouseStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/admin/clickhouse/status", cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<ClickHouseStatusDto>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken) ?? new ClickHouseStatusDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting ClickHouse status");
            return new ClickHouseStatusDto { IsConnected = false };
        }
    }

    public async Task<VectorizationStatusDto> GetVectorizationStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/admin/vectorization/status", cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<VectorizationStatusDto>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken) ?? new VectorizationStatusDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting vectorization status");
            return new VectorizationStatusDto();
        }
    }

    public async Task<AgentStatusDto> GetAgentStatusAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/admin/agents/status", cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<AgentStatusDto>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken) ?? new AgentStatusDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting agent status");
            return new AgentStatusDto();
        }
    }

    public async Task<bool> LoadNewsFromAlphaVantageAsync(
        string symbol,
        int days = 7,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new LoadNewsRequestDto
            {
                Symbol = symbol,
                Days = days
            };

            var response = await _httpClient.PostAsJsonAsync("/api/admin/news/load", request, cancellationToken);
            response.EnsureSuccessStatusCode();

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading news from Alpha Vantage");
            return false;
        }
    }

    public async Task<bool> TriggerVectorizationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync("/api/admin/vectorization/trigger", null, cancellationToken);
            response.EnsureSuccessStatusCode();

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering vectorization");
            return false;
        }
    }

    public async Task<List<AnalysisResultDto>> GetRecentAnalysesAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            // This endpoint doesn't exist yet, you need to create it
            // For now, return empty list
            // return new List<AnalysisResultDto>();

            // Uncomment when you create the endpoint:
            var response = await _httpClient.GetAsync($"/api/analysis/recent?limit={limit}", cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<List<AnalysisResultDto>>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken) ?? new List<AnalysisResultDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent analyses");
            return new List<AnalysisResultDto>();
        }
    }
}

// DTO classes
public class NewsArticleDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public DateTime PublishedAt { get; set; }
    public List<string> Symbols { get; set; } = new();
    public double SentimentScore { get; set; }
}

public class AnalysisRequestDto
{
    public string Symbol { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
}

public class AnalysisResultDto
{
    public string RequestId { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Analysis { get; set; } = string.Empty;
    public Dictionary<string, object> Metadata { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class ClickHouseStatusDto
{
    public bool IsConnected { get; set; }
    public int NewsCount { get; set; }
    public int MarketDataCount { get; set; }
    public DateTime LastUpdate { get; set; }
    public List<string> Tables { get; set; } = new();
}

public class VectorizationStatusDto
{
    public bool QdrantConnected { get; set; }
    public int VectorCount { get; set; }
    public string CollectionName { get; set; } = string.Empty;
    public DateTime LastVectorization { get; set; }
}

public class AgentStatusDto
{
    public List<AgentInfoDto> Agents { get; set; } = new();
    public int TotalAnalyses { get; set; }
    public Dictionary<string, int> Recommendations { get; set; } = new();
}

public class AgentInfoDto
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int ProcessedRequests { get; set; }
    public DateTime LastActivity { get; set; }
}

public class LoadNewsRequestDto
{
    public string Symbol { get; set; } = string.Empty;
    public int Days { get; set; } = 7;
}
