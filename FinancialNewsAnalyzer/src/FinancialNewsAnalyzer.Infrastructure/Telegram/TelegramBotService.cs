using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Telegram;

public class TelegramBotService : BackgroundService
{
    private readonly TelegramBotClient _botClient;
    private readonly IMetaAgent _metaAgent;
    private readonly IHistoryRepository _historyRepository;
    private readonly ILogger<TelegramBotService> _logger;
    private readonly TelegramSettings _settings;

    private int _lastUpdateId = 0;

    public TelegramBotService(
        IOptions<TelegramSettings> settings,
        IMetaAgent metaAgent,
        IHistoryRepository historyRepository,
        ILogger<TelegramBotService> logger)
    {
        _settings = settings.Value;
        _metaAgent = metaAgent;
        _historyRepository = historyRepository;
        _logger = logger;

        _botClient = new TelegramBotClient(_settings.BotToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Telegram Bot Service запущен");

        // Устанавливаем webhook или используем polling
        if (!string.IsNullOrEmpty(_settings.WebhookUrl))
        {
            await SetWebhookAsync(stoppingToken);
        }
        else
        {
            await PollingAsync(stoppingToken);
        }
    }

    private async Task SetWebhookAsync(CancellationToken ct)
    {
        try
        {
            await _botClient.SetWebhookAsync(
                url: _settings.WebhookUrl,
                allowedUpdates: Array.Empty<UpdateType>(),
                cancellationToken: ct);

            _logger.LogInformation("Webhook установлен: {WebhookUrl}", _settings.WebhookUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка установки webhook");
        }
    }

    private async Task PollingAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var updates = await _botClient.GetUpdatesAsync(
                    offset: _lastUpdateId + 1,
                    limit: 100,
                    timeout: 30,
                    allowedUpdates: null,
                    cancellationToken: ct);

                foreach (var update in updates)
                {
                    _lastUpdateId = update.Id;
                    await ProcessUpdateAsync(update, ct);
                }

                // Пауза между опросами
                await Task.Delay(1000, ct);
            }
            catch (ApiRequestException ex)
            {
                _logger.LogError(ex, "Telegram API ошибка: {ErrorCode}", ex.ErrorCode);
                await Task.Delay(5000, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка в Telegram polling");
                await Task.Delay(5000, ct);
            }
        }
    }

    private async Task ProcessUpdateAsync(Update update, CancellationToken ct)
    {
        try
        {
            if (update.Message is { } message)
            {
                await ProcessMessageAsync(message, ct);
            }
            else if (update.CallbackQuery is { } callbackQuery)
            {
                await ProcessCallbackQueryAsync(callbackQuery, ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки update");
        }
    }

    private async Task ProcessMessageAsync(Message message, CancellationToken ct)
    {
        _logger.LogInformation(
            "Получено сообщение от {UserId}: {Text}",
            message.From?.Id,
            message.Text);

        if (string.IsNullOrEmpty(message.Text))
            return;

        // Проверка команды
        if (message.Text.StartsWith("/"))
        {
            await ProcessCommandAsync(message, ct);
            return;
        }

        // Анализ произвольного запроса
        await ProcessAnalysisRequestAsync(message, ct);
    }

    private async Task ProcessCommandAsync(Message message, CancellationToken ct)
    {
        var command = message.Text!.ToLowerInvariant();

        switch (command)
        {
            case "/start":
                await SendWelcomeMessageAsync(message.Chat.Id, ct);
                break;

            case "/help":
                await SendHelpMessageAsync(message.Chat.Id, ct); // ← Создадим этот метод
                break;

            case "/analyze":
                await SendMessageAsync(message.Chat.Id,
                    "📊 Введите тикер и ваш вопрос. Например:\n" +
                    "`AAPL Как новости влияют на цену?`\n" +
                    "`TSLA Какая динамика за месяц?`",
                    ct,
                    parseMode: ParseMode.Markdown);
                break;

            case "/history":
                await SendHistoryCommandAsync(message, ct); // ← Создадим этот метод
                break;

            default:
                await SendMessageAsync(message.Chat.Id,
                    "Неизвестная команда. Используйте /help для списка команд.",
                    ct);
                break;
        }
    }

    private async Task ProcessAnalysisRequestAsync(Message message, CancellationToken ct)
    {
        var text = message.Text?.Trim();
        if (string.IsNullOrEmpty(text))
            return;

        // Парсинг тикера и запроса
        var parts = text.Split(' ', 2);
        if (parts.Length < 2)
        {
            await SendMessageAsync(message.Chat.Id,
                "❌ Формат: `ТИКЕР ваш вопрос`\nНапример: `AAPL Какие новости сегодня?`",
                ct, parseMode: ParseMode.Markdown);
            return;
        }

        var symbol = parts[0].ToUpperInvariant();
        var query = parts[1];

        // Отправка сообщения о начале анализа
        var processingMsg = await SendMessageAsync(message.Chat.Id,
            $"🔍 Анализирую {symbol}...\nЗапрос: _{query}_",
            ct, parseMode: ParseMode.Markdown);

        // Создание запроса к мета-агенту
        var agentRequest = new AgentRequest
        {
            UserQuery = query,
            Symbol = symbol,
            TimeRange = TimeRange.Last7Days,
            Context = new Dictionary<string, object>
            {
                ["source"] = "telegram",
                ["user_id"] = message.From?.Id.ToString() ?? "unknown",
                ["username"] = message.From?.Username ?? "unknown"
            }
        };

        // Обработка агентом
        var response = await _metaAgent.ProcessAsync(agentRequest, ct);

        // Отправка результата
        await SendAnalysisResultAsync(message.Chat.Id, response, ct);

        // Удаление сообщения о процессе
        if (processingMsg != null)
        {
            await _botClient.DeleteMessageAsync(message.Chat.Id, processingMsg.MessageId, ct);
        }
    }

    // ДОБАВЛЯЕМ недостающие методы:
    private async Task SendHelpMessageAsync(long chatId, CancellationToken ct)
    {
        var helpText = """
            🤖 *Помощь по командам*
            
            *Основные команды:*
            /start - Начало работы
            /help - Эта справка
            /analyze - Анализ актива
            /history - История анализов
            
            *Формат запроса для анализа:*
            `ТИКЕР ваш вопрос`
            
            *Примеры:*
            `AAPL Какие новости за неделю?`
            `TSLA Как новости влияют на цену?`
            `NVDA Какие риски для акций?`
            
            *Поддерживаемые тикеры:* 
            AAPL, MSFT, GOOGL, AMZN, TSLA, META, NVDA и другие
            
            *Примечание:* 
            Анализ может занять несколько секунд.
            """;

        await SendMessageAsync(chatId, helpText, ct, parseMode: ParseMode.Markdown);
    }

    private async Task SendHistoryCommandAsync(Message message, CancellationToken ct)
    {
        await SendMessageAsync(message.Chat.Id,
            "📜 Для просмотра истории укажите тикер.\n" +
            "Например: `/history AAPL`\n" +
            "Или укажите период: `/history AAPL 7` (за 7 дней)",
            ct, parseMode: ParseMode.Markdown);
    }

    private async Task SendWelcomeMessageAsync(long chatId, CancellationToken ct)
    {
        var welcomeText = """
            🤖 *Добро пожаловать в Financial News Analyzer!*
            
            Я — AI-аналитик, который помогает анализировать новости и данные рынка.
            
            *Доступные команды:*
            /analyze - Проанализировать актив
            /history - Посмотреть историю рекомендаций
            /help - Справка по использованию
            
            *Примеры запросов:*
            `AAPL Как новости влияют на цену?`
            `TSLA Какая динамика за месяц?`
            `NVDA Какие риски для акций?`
            
            Просто напишите *ТИКЕР* и ваш вопрос!
            """;

        await SendMessageAsync(chatId, welcomeText, ct, parseMode: ParseMode.Markdown);
    }

    private async Task<Message?> SendMessageAsync(
        long chatId,
        string text,
        CancellationToken ct,
        ParseMode? parseMode = null,
        bool disableWebPagePreview = true)
    {
        try
        {
            return await _botClient.SendTextMessageAsync(
                chatId: chatId,
                text: text,
                parseMode: parseMode,
                disableWebPagePreview: disableWebPagePreview,
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка отправки сообщения в Telegram");
            return null;
        }
    }

    private async Task ProcessCallbackQueryAsync(CallbackQuery callbackQuery, CancellationToken ct)
    {
        // Обработка callback-запросов (кнопки)
        await _botClient.AnswerCallbackQueryAsync(
            callbackQueryId: callbackQuery.Id,
            text: "Обработка...",
            cancellationToken: ct);
    }

    private async Task SendAnalysisResultAsync(
        long chatId,
        AgentResponse response,
        CancellationToken ct)
    {
        var formattedResponse = FormatForTelegram(response);
        await SendMessageAsync(chatId, formattedResponse, ct, parseMode: ParseMode.Markdown);
    }

    private string FormatForTelegram(AgentResponse response)
    {
        var content = response.Content
            .Replace("**", "*") // Markdown bold to italic
            .Replace("```", "`"); // Code blocks to inline code

        // Ограничиваем длину
        if (content.Length > 4000)
        {
            content = content[..4000] + "\n\n... (сообщение сокращено)";
        }

        return content;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Telegram Bot Service останавливается");

        if (!string.IsNullOrEmpty(_settings.WebhookUrl))
        {
            await _botClient.DeleteWebhookAsync(cancellationToken: cancellationToken);
        }

        await base.StopAsync(cancellationToken);
    }
}

public class TelegramSettings
{
    public string BotToken { get; set; } = string.Empty;
    public string WebhookUrl { get; set; } = string.Empty;
}