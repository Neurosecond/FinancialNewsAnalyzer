using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;

public class OpenAiService : ILlmService
{
    private readonly HttpClient _httpClient;
    private readonly OpenAiSettings _settings;
    private readonly ILogger<OpenAiService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public OpenAiService(
        HttpClient httpClient,
        IOptions<OpenAiSettings> settings,
        ILogger<OpenAiService> logger)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri("https://api.proxyapi.ru/openai/v1");
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        _httpClient.DefaultRequestHeaders.Add("OpenAI-Organization", _settings.OrganizationId);

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };
    }

    public async Task<string> GetResponseAsync(string prompt, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("OpenAI: Getting response for prompt (length: {Length})", prompt.Length);

            var request = new
            {
                model = _settings.Model,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                },
                temperature = 0.7,
                max_tokens = 2000
            };

            var jsonContent = JsonSerializer.Serialize(request, _jsonOptions);
            var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("chat/completions", content, cancellationToken);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
            var responseObject = JsonSerializer.Deserialize<OpenAiResponse>(responseJson, _jsonOptions);

            var result = responseObject?.Choices?.FirstOrDefault()?.Message?.Content ?? "No response";

            _logger.LogDebug("OpenAI: Response received (length: {Length})", result.Length);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting response from OpenAI");
            throw;
        }
    }

    public async Task<T> GetJsonResponseAsync<T>(string prompt, CancellationToken cancellationToken = default)
    {
        try
        {
            var jsonPrompt = $"""
                Ты должен ответить строго в формате JSON без каких-либо дополнительных пояснений.
                
                {prompt}
                
                Ответ должен быть валидным JSON.
                """;

            var response = await GetResponseAsync(jsonPrompt, cancellationToken);

            // Очищаем ответ от возможного markdown кода
            response = CleanJsonResponse(response);

            return JsonSerializer.Deserialize<T>(response, _jsonOptions)!;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting JSON response from OpenAI");
            throw;
        }
    }

    public async Task<string> GetJsonResponseAsync(string prompt, CancellationToken cancellationToken = default)
    {
        try
        {
            var jsonPrompt = $"""
                Ты должен ответить строго в формате JSON без каких-либо дополнительных пояснений.
                
                {prompt}
                
                Ответ должен быть валидным JSON.
                """;

            var response = await GetResponseAsync(jsonPrompt, cancellationToken);
            return CleanJsonResponse(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting raw JSON response from OpenAI");
            throw;
        }
    }

    public async Task<ChatCompletionResponse> GetChatCompletionAsync(
        ChatCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("OpenAI: Chat completion for {MessageCount} messages", request.Messages.Count);

            var openAiRequest = new
            {
                model = request.Model,
                messages = request.Messages.Select(m => new
                {
                    role = m.Role,
                    content = m.Content,
                    name = m.Name,
                    function_call = m.FunctionCall
                }),
                temperature = request.Temperature,
                max_tokens = request.MaxTokens,
                functions = request.Functions
            };

            var jsonContent = JsonSerializer.Serialize(openAiRequest, _jsonOptions);
            var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("chat/completions", content, cancellationToken);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
            var openAiResponse = JsonSerializer.Deserialize<OpenAiResponse>(responseJson, _jsonOptions);

            return MapToChatCompletionResponse(openAiResponse!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting chat completion from OpenAI");
            throw;
        }
    }

    private string CleanJsonResponse(string response)
    {
        // Удаляем markdown блоки кода если есть
        if (response.Contains("```json"))
        {
            response = response.Replace("```json", "").Replace("```", "").Trim();
        }
        else if (response.Contains("```"))
        {
            response = response.Replace("```", "").Trim();
        }

        return response.Trim();
    }

    private ChatCompletionResponse MapToChatCompletionResponse(OpenAiResponse openAiResponse)
    {
        return new ChatCompletionResponse
        {
            Id = openAiResponse.Id,
            Model = openAiResponse.Model,
            Choices = openAiResponse.Choices.Select(c => new ChatChoice
            {
                Index = c.Index,
                Message = new ChatMessage
                {
                    Role = c.Message.Role,
                    Content = c.Message.Content,
                    FunctionCall = c.Message.FunctionCall != null ? new FunctionCall
                    {
                        Name = c.Message.FunctionCall.Name,
                        Arguments = c.Message.FunctionCall.Arguments
                    } : null
                },
                FinishReason = c.FinishReason
            }).ToList(),
            Usage = new UsageInfo
            {
                PromptTokens = openAiResponse.Usage.PromptTokens,
                CompletionTokens = openAiResponse.Usage.CompletionTokens,
                TotalTokens = openAiResponse.Usage.TotalTokens
            }
        };
    }
}

internal class OpenAiResponse
{
    public string Id { get; set; } = string.Empty;
    public string Object { get; set; } = string.Empty;
    public long Created { get; set; }
    public string Model { get; set; } = string.Empty;
    public List<OpenAiChoice> Choices { get; set; } = new();
    public OpenAiUsage Usage { get; set; } = new();
}

internal class OpenAiChoice
{
    public int Index { get; set; }
    public OpenAiMessage Message { get; set; } = new();
    public string FinishReason { get; set; } = string.Empty;
}

internal class OpenAiMessage
{
    public string Role { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public OpenAiFunctionCall? FunctionCall { get; set; }
}

internal class OpenAiFunctionCall
{
    public string Name { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
}

internal class OpenAiUsage
{
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
}

public class OpenAiSettings
{
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4-turbo-preview";
    public string OrganizationId { get; set; } = string.Empty;
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
    public int MaxRetries { get; set; } = 3;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
}
