namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

using FinancialNewsAnalyzer.Domain.Agents;

public interface IAgent
{
    string Id { get; }
    string Name { get; }
    AgentType Type { get; }
    DateTime CreatedAt { get; }

    Task<AgentResponse> ProcessAsync(AgentRequest request, CancellationToken cancellationToken = default);
}
