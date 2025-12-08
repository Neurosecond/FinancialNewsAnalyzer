using MudBlazor;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services;

public class NotificationService
{
    private readonly ISnackbar _snackbar;

    public NotificationService(ISnackbar snackbar)
    {
        _snackbar = snackbar;
    }

    public void ShowNotification(string message, Severity severity = Severity.Info)
    {
        _snackbar.Add(message, severity);
    }

    public void ShowSuccess(string message)
    {
        ShowNotification(message, Severity.Success);
    }

    public void ShowError(string message)
    {
        ShowNotification(message, Severity.Error);
    }

    public void ShowWarning(string message)
    {
        ShowNotification(message, Severity.Warning);
    }

    public void ShowInfo(string message)
    {
        ShowNotification(message, Severity.Info);
    }

    public void ShowAgentNotification(string agentName, string message, Severity severity = Severity.Info)
    {
        ShowNotification($"[{agentName}] {message}", severity);
    }

    public void ShowProgressNotification(string title, int percentage, bool showPercentage = true)
    {
        var message = showPercentage
            ? $"{title}: {percentage}%"
            : title;

        _snackbar.Add(message, Severity.Info, config =>
        {
            config.Icon = Icons.Material.Filled.Refresh;
            config.IconColor = Color.Primary;
            config.ShowTransitionDuration = 300;
            config.HideTransitionDuration = 300;
            config.VisibleStateDuration = percentage == 100 ? 3000 : 1000;
        });
    }
}
