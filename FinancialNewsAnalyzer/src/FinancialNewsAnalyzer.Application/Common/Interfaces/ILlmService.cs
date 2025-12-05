using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;

public interface ILlmService
{
    Task<string> GetResponseAsync(string prompt, CancellationToken cancellationToken = default);

    Task<T> GetJsonResponseAsync<T>(string prompt, CancellationToken cancellationToken = default);

    Task<string> GetJsonResponseAsync(string prompt, CancellationToken cancellationToken = default);

    Task<ChatCompletionResponse> GetChatCompletionAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default);
}

public class ChatCompletionRequest
{
    public List<ChatMessage> Messages { get; set; } = new();
    public string Model { get; set; } = "gpt-4-turbo-preview";
    public double Temperature { get; set; } = 0.7;
    public int MaxTokens { get; set; } = 2000;
    public List<FunctionDefinition>? Functions { get; set; }
}

public class ChatCompletionResponse
{
    public string Id { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public List<ChatChoice> Choices { get; set; } = new();
    public UsageInfo Usage { get; set; } = new();
}

public class ChatMessage
{
    public string Role { get; set; } = "user"; // system, user, assistant, function
    public string Content { get; set; } = string.Empty;
    public string? Name { get; set; }
    public FunctionCall? FunctionCall { get; set; }
}

public class ChatChoice
{
    public int Index { get; set; }
    public ChatMessage Message { get; set; } = new();
    public string FinishReason { get; set; } = string.Empty;
}

public class UsageInfo
{
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int TotalTokens { get; set; }
}

public class FunctionDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public JsonElement Parameters { get; set; }
}

public class FunctionCall
{
    public string Name { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
}
