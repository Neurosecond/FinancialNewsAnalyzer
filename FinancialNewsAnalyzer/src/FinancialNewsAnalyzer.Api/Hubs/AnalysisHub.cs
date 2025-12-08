using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Hubs;

public class AnalysisHub : Hub
{
    private static readonly ConcurrentDictionary<string, string> UserConnections = new();
    private readonly ILogger<AnalysisHub> _logger;

    public AnalysisHub(ILogger<AnalysisHub> logger)
    {
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier ?? Context.ConnectionId;
        UserConnections[Context.ConnectionId] = userId;

        _logger.LogInformation("Client connected: {ConnectionId}, User: {UserId}",
            Context.ConnectionId, userId);

        await Groups.AddToGroupAsync(Context.ConnectionId, "all");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        UserConnections.TryRemove(Context.ConnectionId, out _);

        _logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);

        await base.OnDisconnectedAsync(exception);
    }

    public async Task SendAgentLog(string agentName, string level, string message, object? metadata = null)
    {
        var logMessage = new
        {
            AgentName = agentName,
            Level = level,
            Message = message,
            Timestamp = DateTime.UtcNow,
            Metadata = metadata
        };

        await Clients.Group("all").SendAsync("ReceiveAgentLog", logMessage);
    }

    public async Task SendAnalysisProgress(string requestId, string symbol, string stage, int percentage, string? currentAgent = null)
    {
        var progress = new
        {
            RequestId = requestId,
            Symbol = symbol,
            Stage = stage,
            Percentage = percentage,
            CurrentAgent = currentAgent,
            StartedAt = DateTime.UtcNow
        };

        await Clients.Group("all").SendAsync("ReceiveAnalysisProgress", progress);
    }

    public async Task SendVectorizationProgress(int processed, int total, string currentArticle)
    {
        var progress = new
        {
            Processed = processed,
            Total = total,
            CurrentArticle = currentArticle,
            StartedAt = DateTime.UtcNow
        };

        await Clients.Group("all").SendAsync("ReceiveVectorizationProgress", progress);
    }

    public async Task SendNewsLoadProgress(string symbol, int processed, int total, string source)
    {
        var progress = new
        {
            Symbol = symbol,
            Processed = processed,
            Total = total,
            Source = source,
            StartedAt = DateTime.UtcNow
        };

        await Clients.Group("all").SendAsync("ReceiveNewsLoadProgress", progress);
    }
}
