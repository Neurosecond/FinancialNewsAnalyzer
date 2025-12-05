using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

public interface IHistoryRepository
{
    Task SaveAsync(string requestId, AnalysisHistory history, TimeSpan? expiry = null);
    Task<AnalysisHistory?> GetAsync(string requestId);
    Task<List<AnalysisHistory>> GetRecentAsync(string symbol, int limit = 10);
    Task<List<AnalysisHistory>> SearchByRecommendationAsync(
        string symbol,
        string recommendation,
        DateTime from,
        DateTime to);
}
