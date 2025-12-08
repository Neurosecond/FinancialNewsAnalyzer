using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using MudBlazor;
using Radzen;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services;

public class SignalRService : IAsyncDisposable
{
    private HubConnection? _hubConnection;
    private readonly NavigationManager _navigationManager;
    private readonly ILogger<SignalRService> _logger;
    private readonly NotificationService _notificationService;

    public event Action<AgentLogMessage>? OnAgentLogMessage;
    public event Action<AnalysisProgress>? OnAnalysisProgress;
    public event Action<VectorizationProgress>? OnVectorizationProgress;
    public event Action<NewsLoadProgress>? OnNewsLoadProgress;

    public SignalRService(
        NavigationManager navigationManager,
        ILogger<SignalRService> logger,
        NotificationService notificationService)
    {
        _navigationManager = navigationManager;
        _logger = logger;
        _notificationService = notificationService;
    }

    public async Task InitializeAsync()
    {
        try
        {
            _hubConnection = new HubConnectionBuilder()
                .WithUrl(_navigationManager.ToAbsoluteUri("/analysisHub"))
                .WithAutomaticReconnect()
                .ConfigureLogging(logging =>
                {
                    logging.AddConsole();
                    logging.SetMinimumLevel(LogLevel.Information);
                })
                .Build();

            // Register handlers
            _hubConnection.On<AgentLogMessage>("ReceiveAgentLog", message =>
            {
                _logger.LogInformation("Agent log: {Message}", message.Message);
                OnAgentLogMessage?.Invoke(message);

                // Show notification based on log level
                var severity = message.Level.ToUpper() switch
                {
                    "ERROR" => Severity.Error,
                    "WARNING" => Severity.Warning,
                    _ => Severity.Info
                };

                _notificationService.ShowAgentNotification(message.AgentName, message.Message, severity);
            });

            _hubConnection.On<AnalysisProgress>("ReceiveAnalysisProgress", progress =>
            {
                _logger.LogInformation("Analysis progress: {Progress}%", progress.Percentage);
                OnAnalysisProgress?.Invoke(progress);

                // Show progress notification for major stages
                if (progress.Percentage == 100)
                {
                    _notificationService.ShowSuccess($"Analysis complete for {progress.Symbol}");
                }
                else if (progress.Percentage % 25 == 0) // Every 25%
                {
                    _notificationService.ShowProgressNotification(
                        $"Analyzing {progress.Symbol}",
                        progress.Percentage);
                }
            });

            _hubConnection.On<VectorizationProgress>("ReceiveVectorizationProgress", progress =>
            {
                _logger.LogInformation("Vectorization progress: {Progress}%", progress.Percentage);
                OnVectorizationProgress?.Invoke(progress);

                if (progress.Percentage == 100)
                {
                    _notificationService.ShowSuccess($"Vectorization complete: {progress.Total} items");
                }
            });

            _hubConnection.On<NewsLoadProgress>("ReceiveNewsLoadProgress", progress =>
            {
                _logger.LogInformation("News load progress: {Progress}%", progress.Percentage);
                OnNewsLoadProgress?.Invoke(progress);

                if (progress.Percentage == 100)
                {
                    _notificationService.ShowSuccess($"Loaded {progress.Total} news articles for {progress.Symbol}");
                }
            });

            _hubConnection.On<string>("ReceiveNotification", notification =>
            {
                _notificationService.ShowInfo(notification);
            });

            _hubConnection.Reconnecting += error =>
            {
                _logger.LogWarning(error, "SignalR reconnecting...");
                _notificationService.ShowWarning("Reconnecting to server...");
                return Task.CompletedTask;
            };

            _hubConnection.Reconnected += connectionId =>
            {
                _logger.LogInformation("SignalR reconnected. Connection ID: {ConnectionId}", connectionId);
                _notificationService.ShowSuccess("Reconnected to server");
                return Task.CompletedTask;
            };

            _hubConnection.Closed += error =>
            {
                _logger.LogError(error, "SignalR connection closed");
                _notificationService.ShowError("Connection lost. Attempting to reconnect...");
                return Task.CompletedTask;
            };

            await _hubConnection.StartAsync();
            _logger.LogInformation("SignalR connection established");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing SignalR connection");
            _notificationService.ShowError("Failed to connect to real-time updates");
        }
    }

    public async Task SendAgentCommandAsync(string command, object? data = null)
    {
        try
        {
            if (_hubConnection?.State == HubConnectionState.Connected)
            {
                await _hubConnection.SendAsync("SendAgentCommand", command, data);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending agent command");
            _notificationService.ShowError($"Error sending command: {ex.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_hubConnection != null)
        {
            await _hubConnection.DisposeAsync();
        }
    }

    public bool IsConnected => _hubConnection?.State == HubConnectionState.Connected;
}

// SignalR message classes
public class AgentLogMessage
{
    public string AgentName { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty; // Info, Warning, Error
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object>? Metadata { get; set; }
}

public class AnalysisProgress
{
    public string RequestId { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Stage { get; set; } = string.Empty; // "Starting", "SQL Analysis", "Vector Analysis", "Meta Analysis", "Complete"
    public int Percentage { get; set; }
    public string? CurrentAgent { get; set; }
    public DateTime StartedAt { get; set; }
}

public class VectorizationProgress
{
    public int Processed { get; set; }
    public int Total { get; set; }
    public int Percentage => Total > 0 ? (int)((double)Processed / Total * 100) : 0;
    public string CurrentArticle { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
}

public class NewsLoadProgress
{
    public string Symbol { get; set; } = string.Empty;
    public int Processed { get; set; }
    public int Total { get; set; }
    public int Percentage => Total > 0 ? (int)((double)Processed / Total * 100) : 0;
    public string? CurrentArticle { get; set; }
    public string Source { get; set; } = string.Empty; // "AlphaVantage", "Manual"
    public DateTime StartedAt { get; set; }
}
