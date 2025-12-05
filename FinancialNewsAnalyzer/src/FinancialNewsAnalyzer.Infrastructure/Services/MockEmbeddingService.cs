using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;

public class MockEmbeddingService : IEmbeddingService
{
    private readonly ILogger<MockEmbeddingService> _logger;
    private readonly Random _random;

    public int Dimension => 384; // ← ДОБАВЛЕНО свойство

    public MockEmbeddingService(ILogger<MockEmbeddingService> logger)
    {
        _logger = logger;
        _random = new Random();
    }

    public Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Generating mock embedding for text (length: {Length})", text.Length);

        var embedding = new float[Dimension];
        for (int i = 0; i < embedding.Length; i++)
        {
            embedding[i] = (float)(_random.NextDouble() * 2 - 1);
        }

        // Нормализация
        var norm = Math.Sqrt(embedding.Sum(x => x * x));
        if (norm > 0)
        {
            for (int i = 0; i < embedding.Length; i++)
            {
                embedding[i] = (float)(embedding[i] / norm);
            }
        }

        return Task.FromResult(embedding);
    }

    public Task<List<float[]>> GenerateEmbeddingsAsync(IEnumerable<string> texts, CancellationToken cancellationToken = default)
    {
        var textsList = texts.ToList();
        _logger.LogInformation("Generating {Count} mock embeddings", textsList.Count);

        var embeddings = textsList.Select(text =>
            GenerateEmbeddingAsync(text, cancellationToken).Result).ToList();

        return Task.FromResult(embeddings);
    }

    public Task<float[][]> GenerateEmbeddingsBatchAsync(IEnumerable<string> texts, CancellationToken cancellationToken = default) // ← ДОБАВЛЕНО
    {
        var textsList = texts.ToList();
        _logger.LogInformation("Generating batch of {Count} mock embeddings", textsList.Count);

        var embeddingsArray = textsList.Select(text =>
            GenerateEmbeddingAsync(text, cancellationToken).Result).ToArray();

        return Task.FromResult(embeddingsArray);
    }
}
