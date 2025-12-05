using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;

public class SentenceTransformerEmbeddingService : IEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly EmbeddingServiceSettings _settings;
    private readonly ILogger<SentenceTransformerEmbeddingService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public int Dimension => 384; // all-MiniLM-L6-v2 имеет 384 измерения

    public SentenceTransformerEmbeddingService(
        HttpClient httpClient,
        IOptions<EmbeddingServiceSettings> settings,
        ILogger<SentenceTransformerEmbeddingService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri(_settings.BaseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(_settings.TimeoutSeconds);

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Generating embedding for text (length: {Length})", text.Length);

            var request = new
            {
                texts = new[] { text },
                model = _settings.Model,
                normalize = true,
                batch_size = 1
            };

            var response = await _httpClient.PostAsJsonAsync("/embed", request, _jsonOptions, cancellationToken);
            response.EnsureSuccessStatusCode();

            var embeddingResponse = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(_jsonOptions, cancellationToken);

            if (embeddingResponse?.Embeddings?.FirstOrDefault() == null)
                throw new InvalidOperationException("No embedding received from service");

            _logger.LogDebug("Embedding generated successfully");

            return embeddingResponse.Embeddings[0].Select(x => (float)x).ToArray();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating embedding");
            throw;
        }
    }

    public async Task<List<float[]>> GenerateEmbeddingsAsync(IEnumerable<string> texts, CancellationToken cancellationToken = default)
    {
        try
        {
            var textsList = texts.ToList();
            _logger.LogDebug("Generating embeddings for {Count} texts", textsList.Count);

            var request = new
            {
                texts = textsList,
                model = _settings.Model,
                normalize = true,
                batch_size = Math.Min(32, textsList.Count)
            };

            var response = await _httpClient.PostAsJsonAsync("/embed", request, _jsonOptions, cancellationToken);
            response.EnsureSuccessStatusCode();

            var embeddingResponse = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(_jsonOptions, cancellationToken);

            if (embeddingResponse?.Embeddings == null)
                throw new InvalidOperationException("No embeddings received from service");

            var result = embeddingResponse.Embeddings
                .Select(e => e.Select(x => (float)x).ToArray())
                .ToList();

            _logger.LogDebug("Generated {Count} embeddings", result.Count);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating embeddings");
            throw;
        }
    }

    public async Task<float[][]> GenerateEmbeddingsBatchAsync(IEnumerable<string> texts, CancellationToken cancellationToken = default)
    {
        var embeddings = await GenerateEmbeddingsAsync(texts, cancellationToken);
        return embeddings.ToArray();
    }

    public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/health", cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var health = await response.Content.ReadFromJsonAsync<HealthResponse>(_jsonOptions, cancellationToken);
                return health?.Status == "healthy";
            }
            return false;
        }
        catch
        {
            return false;
        }
    }
}

public class EmbeddingServiceSettings
{
    public string BaseUrl { get; set; } = "http://localhost:8000";
    public string Model { get; set; } = "all-MiniLM-L6-v2";
    public int TimeoutSeconds { get; set; } = 30;
    public int MaxBatchSize { get; set; } = 100;
}

internal class EmbeddingResponse
{
    public List<List<double>> Embeddings { get; set; } = new();
    public string Model { get; set; } = string.Empty;
    public int Dimensions { get; set; }
    public int Count { get; set; }
    public double ProcessingTimeMs { get; set; }
}

internal class HealthResponse
{
    public string Status { get; set; } = string.Empty;
    public bool ModelLoaded { get; set; }
    public string ModelName { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public int EmbeddingDimensions { get; set; }
}
