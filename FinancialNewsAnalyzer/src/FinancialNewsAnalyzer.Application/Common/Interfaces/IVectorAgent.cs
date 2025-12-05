namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

using FinancialNewsAnalyzer.Domain.Agents;

public interface IVectorAgent : IAgent
{
    Task<AgentResponse> ProcessAsync(AgentRequest request, CancellationToken cancellationToken = default);

    Task<List<NewsArticle>> FindSimilarNewsAsync(float[] queryEmbedding, string symbol, int limit, CancellationToken cancellationToken = default);

    // Task<NewsAnalysis> AnalyzeNewsClustersAsync(List<NewsArticle> news, string userQuery, CancellationToken cancellationToken = default);

    // Task<CorrelationAnalysis> FindCorrelationsAsync(List<NewsArticle> news, string symbol, CancellationToken cancellationToken = default);

    // Task<List<MarketHypothesis>> GenerateHypothesesAsync(NewsAnalysis newsAnalysis, CorrelationAnalysis correlations, string userQuery, CancellationToken cancellationToken = default);
}
