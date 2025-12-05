using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using System.Text;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

public class MetaAgent : AgentBase, IMetaAgent
{
    private readonly ISqlAgent _sqlAgent;
    private readonly IVectorAgent _vectorAgent;
    private readonly IHistoryRepository _historyRepository;
    private readonly ILlmService _llmService;

    public MetaAgent(
        ISqlAgent sqlAgent,
        IVectorAgent vectorAgent,
        IHistoryRepository historyRepository,
        ILlmService llmService)
    {
        Name = "Meta-Analyst";
        Type = AgentType.Meta;
        _sqlAgent = sqlAgent;
        _vectorAgent = vectorAgent;
        _historyRepository = historyRepository;
        _llmService = llmService;
    }

    public override async Task<AgentResponse> ProcessAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Шаг 1: Анализ запроса и распределение задач
            var analysis = await AnalyzeQueryAsync(request.UserQuery, cancellationToken);

            // Шаг 2: Параллельный запуск специализированных агентов
            var tasks = new List<Task<AgentResponse>>();

            if (analysis.RequiresSqlAnalysis)
            {
                tasks.Add(_sqlAgent.ProcessAsync(request, cancellationToken));
            }

            if (analysis.RequiresVectorAnalysis)
            {
                tasks.Add(_vectorAgent.ProcessAsync(request, cancellationToken));
            }

            await Task.WhenAll(tasks);

            // Шаг 3: Сбор и агрегация результатов
            var agentResponses = tasks.Select(t => t.Result).ToList();

            // Шаг 4: Генерация финального решения через LLM
            var finalAnalysis = await GenerateFinalAnalysisAsync(
                request,
                agentResponses,
                cancellationToken);

            // Шаг 5: Формирование рекомендации
            var recommendation = await GenerateRecommendationAsync(
                finalAnalysis,
                cancellationToken);

            // Шаг 6: Сохранение истории
            await SaveHistoryAsync(request, agentResponses, finalAnalysis, recommendation);

            // Шаг 7: Формирование финального ответа
            return CreateFinalResponse(request, agentResponses, finalAnalysis, recommendation);
        }
        catch (Exception ex)
        {
            return CreateResponse(
                $"Ошибка анализа: {ex.Message}",
                responseType: AgentResponseType.Error);
        }
    }

    private async Task<QueryAnalysis> AnalyzeQueryAsync(string query, CancellationToken ct)
    {
        var prompt = $$"""
            Анализируй запрос пользователя и определи, какие типы анализа требуются:
            
            Запрос: "{query}"
            
            Ответь в формате JSON:
            {
                "requires_sql_analysis": boolean, // true для запросов про данные, статистику, котировки
                "requires_vector_analysis": boolean, // true для запросов про новости, семантику, контекст
                "primary_intent": string, // "price_analysis", "news_analysis", "correlation", "prediction"
                "confidence_score": number
            }
            
            Примеры:
            - "Какая динамика AAPL за последний месяц?" → SQL анализ
            - "Что говорят новости про Tesla?" → Vector анализ
            - "Как новости влияют на цену NVDA?" → Оба анализа
            """;

        var analysisJson = await _llmService.GetJsonResponseAsync(prompt, ct);
        return JsonSerializer.Deserialize<QueryAnalysis>(analysisJson)!;
    }

    private async Task<FinalAnalysis> GenerateFinalAnalysisAsync(
        AgentRequest request,
        List<AgentResponse> agentResponses,
        CancellationToken ct)
    {
        var contextBuilder = new StringBuilder();
        contextBuilder.AppendLine($"Анализ актива: {request.Symbol}");
        contextBuilder.AppendLine($"Период: {request.TimeRange}");
        contextBuilder.AppendLine($"Запрос пользователя: {request.UserQuery}");
        contextBuilder.AppendLine();

        foreach (var response in agentResponses)
        {
            contextBuilder.AppendLine($"=== Отчет агента {response.AgentName} ===");
            contextBuilder.AppendLine(response.Content);
            contextBuilder.AppendLine();
        }

        var prompt = $$"""
            Ты — старший финансовый аналитик. На основе отчетов специалистов сделай сводный анализ:
            
            {contextBuilder}
            
            Сформулируй ключевые выводы в формате:
            1. Основные факторы влияния
            2. Риски и возможности
            3. Краткосрочная перспектива (1-7 дней)
            4. Среднесрочная перспектива (1-4 недели)
            
            Ответ в формате JSON:
            {
                "key_factors": string[],
                "risks": string[],
                "opportunities": string[],
                "short_term_outlook": string,
                "medium_term_outlook": string,
                "analysis_confidence": number
            }
            """;

        var resultJson = await _llmService.GetJsonResponseAsync(prompt, ct);
        return JsonSerializer.Deserialize<FinalAnalysis>(resultJson)!;
    }

    private async Task<TradingRecommendation> GenerateRecommendationAsync(
        FinalAnalysis analysis,
        CancellationToken ct)
    {
        var prompt = $$"""
            На основе анализа дай торговую рекомендацию:
            
            Анализ:
            - Ключевые факторы: {string.Join(", ", analysis.KeyFactors)}
            - Риски: {string.Join(", ", analysis.Risks)}
            - Возможности: {string.Join(", ", analysis.Opportunities)}
            - Краткосрочная перспектива: {analysis.ShortTermOutlook}
            - Среднесрочная перспектива: {analysis.MediumTermOutlook}
            
            Дай рекомендацию в формате JSON:
            {
                "action": "BUY" | "SELL" | "HOLD",
                "confidence": number, // 0-100
                "reasoning": string,
                "price_targets": {
                    "short_term": number,
                    "medium_term": number
                },
                "stop_loss": number,
                "take_profit": number,
                "time_horizon": "short" | "medium" | "long"
            }
            """;

        var recommendationJson = await _llmService.GetJsonResponseAsync(prompt, ct);
        return JsonSerializer.Deserialize<TradingRecommendation>(recommendationJson)!;
    }

    private async Task SaveHistoryAsync(
        AgentRequest request,
        List<AgentResponse> agentResponses,
        FinalAnalysis analysis,
        TradingRecommendation recommendation)
    {
        var history = new AnalysisHistory
        {
            RequestId = request.RequestId,
            UserQuery = request.UserQuery,
            Symbol = request.Symbol,
            AgentResponses = agentResponses,
            FinalAnalysis = analysis,
            Recommendation = recommendation,
            Timestamp = DateTime.UtcNow
        };

        await _historyRepository.SaveAsync(request.RequestId, history, TimeSpan.FromDays(30));
    }

    private AgentResponse CreateFinalResponse(
        AgentRequest request,
        List<AgentResponse> agentResponses,
        FinalAnalysis analysis,
        TradingRecommendation recommendation)
    {
        var metadata = new Dictionary<string, object>
        {
            ["symbol"] = request.Symbol,
            ["recommendation"] = recommendation.Action.ToString(),
            ["confidence"] = recommendation.Confidence,
            ["analysis_confidence"] = analysis.AnalysisConfidence,
            ["agent_responses_count"] = agentResponses.Count,
            ["price_targets"] = recommendation.PriceTargets
        };

        var responseContent = $"""
            🎯 **Рекомендация по {request.Symbol}: {recommendation.Action}**
            
            📊 **Уверенность:** {recommendation.Confidence}%
            
            💡 **Обоснование:**
            {recommendation.Reasoning}
            
            📈 **Целевые уровни:**
            - Краткосрочная цель: ${recommendation.PriceTargets.ShortTerm:F2}
            - Среднесрочная цель: ${recommendation.PriceTargets.MediumTerm:F2}
            - Стоп-лосс: ${recommendation.StopLoss:F2}
            - Тейк-профит: ${recommendation.TakeProfit:F2}
            
            ⏱️ **Временной горизонт:** {recommendation.TimeHorizon}
            
            🔍 **Ключевые выводы анализа:**
            {string.Join("\n", analysis.KeyFactors.Select((f, i) => $"{i + 1}. {f}"))}
            
            ⚠️ **Риски:**
            {string.Join("\n", analysis.Risks.Select((r, i) => $"{i + 1}. {r}"))}
            
            ✅ **Возможности:**
            {string.Join("\n", analysis.Opportunities.Select((o, i) => $"{i + 1}. {o}"))}
            """;

        return CreateResponse(responseContent, metadata, AgentResponseType.Recommendation);
    }
}
