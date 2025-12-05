namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

public abstract class AgentBase
{
    public string Id { get; } = Guid.NewGuid().ToString();
    public string Name { get; protected set; } = string.Empty;
    public AgentType Type { get; protected set; }
    public DateTime CreatedAt { get; } = DateTime.UtcNow;

    public abstract Task<AgentResponse> ProcessAsync(AgentRequest request, CancellationToken cancellationToken);

    protected virtual AgentResponse CreateResponse(
        string content,
        Dictionary<string, object>? metadata = null,
        AgentResponseType responseType = AgentResponseType.Analysis)
    {
        return new AgentResponse
        {
            AgentId = Id,
            AgentName = Name,
            Content = content,
            Metadata = metadata ?? new Dictionary<string, object>(),
            ResponseType = responseType,
            Timestamp = DateTime.UtcNow
        };
    }
}

public enum AgentType
{
    Meta,
    Sql,
    Vector,
    Sentiment,
    Technical
}

public enum AgentResponseType
{
    Analysis,
    Recommendation,
    Data,
    Error
}

public class AgentRequest
{
    public string RequestId { get; set; } = Guid.NewGuid().ToString();
    public string UserQuery { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public TimeRange TimeRange { get; set; } = TimeRange.Last7Days;
    public Dictionary<string, object> Context { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class AgentResponse
{
    public string AgentId { get; set; } = string.Empty;
    public string AgentName { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Dictionary<string, object> Metadata { get; set; } = new();
    public AgentResponseType ResponseType { get; set; }
    public DateTime Timestamp { get; set; }
}
