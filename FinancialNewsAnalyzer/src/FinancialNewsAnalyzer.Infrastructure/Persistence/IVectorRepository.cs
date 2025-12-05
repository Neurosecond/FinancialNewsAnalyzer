using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public interface IVectorRepository
{
    Task IndexNewsAsync(NewsArticle article, float[] embedding, CancellationToken cancellationToken = default);

    Task<List<NewsArticle>> FindSimilarNewsAsync(float[] queryEmbedding, string? symbol = null, int limit = 10, CancellationToken cancellationToken = default);

    Task<List<NewsArticle>> SearchNewsByTextAsync(string query, string? symbol = null, int limit = 10, CancellationToken cancellationToken = default);

    Task CreateCollectionIfNotExistsAsync(string collectionName, int dimensions, CancellationToken cancellationToken = default);

    Task<bool> CollectionExistsAsync(string collectionName, CancellationToken cancellationToken = default);

    Task DeleteCollectionAsync(string collectionName, CancellationToken cancellationToken = default);

    Task<int> GetCollectionSizeAsync(string collectionName, CancellationToken cancellationToken = default);
}
