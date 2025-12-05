using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;

public class MockLlmService : ILlmService
{
    private readonly ILogger<MockLlmService> _logger;

    public MockLlmService(ILogger<MockLlmService> logger)
    {
        _logger = logger;
    }

    public Task<string> GetResponseAsync(string prompt, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Mock LLM: Processing prompt (length: {Length})", prompt.Length);

        // Возвращаем фиктивный ответ
        var response = $"""
            Это мок-ответ от LLM на основе промпта.
            
            Длина промпта: {prompt.Length} символов.
            Тематика: финансовый анализ.
            
            Примерный анализ:
            1. Рыночные показатели стабильны
            2. Новостной фон преимущественно положительный
            3. Рекомендуется наблюдать за динамикой
            
            Примечание: Используется мок-сервис. В продакшене будет реальный LLM.
            """;

        return Task.FromResult(response);
    }

    public Task<T> GetJsonResponseAsync<T>(string prompt, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Mock LLM: Processing JSON prompt (length: {Length})", prompt.Length);

        // Возвращаем фиктивный JSON
        var mockResponse = new
        {
            analysis = "Моковый анализ",
            confidence = 0.75,
            factors = new[] { "Фактор 1", "Фактор 2", "Фактор 3" },
            recommendation = "HOLD",
            timestamp = DateTime.UtcNow
        };

        var json = JsonSerializer.Serialize(mockResponse);
        var result = JsonSerializer.Deserialize<T>(json);

        return Task.FromResult(result!);
    }

    public Task<string> GetJsonResponseAsync(string prompt, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Mock LLM: Processing raw JSON prompt (length: {Length})", prompt.Length);

        var mockResponse = new
        {
            success = true,
            data = new
            {
                analysis = "Моковый анализ данных",
                confidence = 0.8,
                items = new[] { "Item1", "Item2" }
            },
            timestamp = DateTime.UtcNow
        };

        return Task.FromResult(JsonSerializer.Serialize(mockResponse));
    }

    public Task<ChatCompletionResponse> GetChatCompletionAsync(
        ChatCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Mock LLM: Chat completion for {MessageCount} messages", request.Messages.Count);

        var mockResponse = new ChatCompletionResponse
        {
            Id = Guid.NewGuid().ToString(),
            Model = request.Model,
            Choices = new List<ChatChoice>
            {
                new ChatChoice
                {
                    Index = 0,
                    Message = new ChatMessage
                    {
                        Role = "assistant",
                        Content = "Это мок-ответ на чат запрос. В реальной системе здесь будет ответ от OpenAI/GPT."
                    },
                    FinishReason = "stop"
                }
            },
            Usage = new UsageInfo
            {
                PromptTokens = 100,
                CompletionTokens = 50,
                TotalTokens = 150
            }
        };

        return Task.FromResult(mockResponse);
    }
}
