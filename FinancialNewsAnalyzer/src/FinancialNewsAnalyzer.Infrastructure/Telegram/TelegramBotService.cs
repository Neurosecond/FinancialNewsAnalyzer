using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Telegram;

public class TelegramBotService : BackgroundService
{
    private readonly TelegramBotClient _botClient;
    private readonly IMetaAgent _metaAgent;
    private readonly IHistoryRepository _historyRepository;
    private readonly ILogger<TelegramBotService> _logger;

    public TelegramBotService(
        IConfiguration configuration,
        IMetaAgent metaAgent,
        IHistoryRepository historyRepository,
        ILogger<TelegramBotService> logger)
    {
        var botToken = configuration["Telegram:BotToken"]
            ?? throw new ArgumentException("Telegram bot token not configured");

        _botClient = new TelegramBotClient(botToken);
        _metaAgent = metaAgent;
        _historyRepository = historyRepository;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Telegram Bot Service запущен");

        var offset = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var updates = await _botClient.GetUpdatesAsync(
                    offset,
                    timeout: 30,
                    cancellationToken: stoppingToken);

                foreach (var update in updates)
                {
                    offset = update.Id + 1;

                    if (update.Message is { } message)
                    {
                        _ = Task.Run(() => ProcessMessageAsync(message, stoppingToken), stoppingToken);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка в Telegram Bot Service");
                await Task.Delay(5000, stoppingToken);
            }
        }
    }

    private async Task ProcessMessageAsync(Message message, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation(
                "Получено сообщение от {UserId}: {Text}",
                message.From?.Id,
                message.Text);

            // Проверка команды
            if (message.Text?.StartsWith("/") == true)
            {
                await ProcessCommandAsync(message, ct);
                return;
            }

            // Анализ произвольного запроса
            await ProcessAnalysisRequestAsync(message, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обработки сообщения");
            await SendMessageAsync(message.Chat.Id, "❌ Произошла ошибка при обработке запроса.", ct);
        }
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
                await SendHelpMessageAsync(message.Chat.Id, ct);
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
                await SendHistoryCommandAsync(message, ct);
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

    private async Task SendAnalysisResultAsync(
        long chatId,
        AgentResponse response,
        CancellationToken ct)
    {
        // Форматирование ответа для Telegram
        var formattedResponse = FormatForTelegram(response);

        // Отправка основного сообщения
        await SendMessageAsync(chatId, formattedResponse, ct, parseMode: ParseMode.Markdown);

        // Если есть дополнительные данные, отправляем их отдельными сообщениями
        if (response.Metadata.TryGetValue("agent_responses_count", out var agentCount))
        {
            await SendMessageAsync(chatId,
                $"📋 _Использовано агентов: {agentCount}_",
                ct, parseMode: ParseMode.Markdown);
        }
    }

    private string FormatForTelegram(AgentResponse response)
    {
        // Упрощаем форматирование для Telegram
        var content = response.Content
            .Replace("**", "*") // Markdown bold to italic for better readability
            .Replace("🎯", "🎯 *")
            .Replace("📊", "\n📊 *")
            .Replace("💡", "\n💡 *")
            .Replace("📈", "\n📈 *")
            .Replace("⏱️", "\n⏱️ *")
            .Replace("🔍", "\n🔍 *")
            .Replace("⚠️", "\n⚠️ *")
            .Replace("✅", "\n✅ *");

        // Ограничиваем длину для Telegram (ограничение 4096 символов)
        if (content.Length > 4000)
        {
            content = content[..4000] + "\n\n... (сообщение сокращено)";
        }

        return content;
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
        ParseMode? parseMode = null)
    {
        try
        {
            return await _botClient.SendTextMessageAsync(
                chatId,
                text,
                parseMode: parseMode,
                cancellationToken: ct,
                disableWebPagePreview: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка отправки сообщения в Telegram");
            return null;
        }
    }
}
