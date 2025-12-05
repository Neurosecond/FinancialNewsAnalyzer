namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

using FinancialNewsAnalyzer.Domain.Agents;

public interface ISqlAgent : IAgent
{
    Task<AgentResponse> ProcessAsync(AgentRequest request, CancellationToken cancellationToken = default);

    // Task<string> GenerateSqlQueryAsync(AgentRequest request, CancellationToken cancellationToken = default);

    // Task<SqlQueryResult> ExecuteSqlQueryAsync(string sqlQuery, CancellationToken cancellationToken = default);

    // Task<string> AnalyzeQueryResultsAsync(string userQuery, SqlQueryResult result, CancellationToken cancellationToken = default);
}
