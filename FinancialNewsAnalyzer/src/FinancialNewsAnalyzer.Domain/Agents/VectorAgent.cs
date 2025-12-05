using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

public class VectorAgent : AgentBase, IVectorAgent
{
    private readonly IVectorRepository _vectorRepository;
    private readonly ILlmService _llmService;
    private readonly IEmbeddingService _embeddingService;

    public VectorAgent(
        IVectorRepository vectorRepository,
        ILlmService llmService,
        IEmbeddingService embeddingService)
    {
        Name = "Vector-Analyst";
        Type = AgentType.Vector;
        _vectorRepository = vectorRepository;
        _llmService = llmService;
        _embeddingService = embeddingService;
    }

    public override async Task<AgentResponse> ProcessAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Шаг 1: Генерация эмбеддинга для запроса
            var queryEmbedding = await _embeddingService.GenerateEmbeddingAsync(
                request.UserQuery,
                cancellationToken);

            // Шаг 2: Поиск релевантных новостей
            var similarNews = await _vectorRepository.FindSimilarNewsAsync(
                queryEmbedding,
                request.Symbol,
                limit: 20,
                cancellationToken);

            // Шаг 3: Кластеризация и анализ новостей
            var newsAnalysis = await AnalyzeNewsClustersAsync(
                similarNews,
                request.UserQuery,
                cancellationToken);

            // Шаг 4: Поиск корреляций и паттернов
            var correlations = await FindCorrelationsAsync(
                similarNews,
                request.Symbol,
                cancellationToken);

            // Шаг 5: Генерация гипотез
            var hypotheses = await GenerateHypothesesAsync(
                newsAnalysis,
                correlations,
                request.UserQuery,
                cancellationToken);

            // Шаг 6: Формирование отчета
            return CreateVectorAnalysisResponse(
                similarNews,
                newsAnalysis,
                correlations,
                hypotheses);
        }
        catch (Exception ex)
        {
            return CreateResponse(
                $"Ошибка векторного анализа: {ex.Message}",
                responseType: AgentResponseType.Error);
        }
    }

    private async Task<NewsAnalysis> AnalyzeNewsClustersAsync(
        List<NewsArticle> news,
        string userQuery,
        CancellationToken ct)
    {
        var newsText = string.Join("\n", news.Select(n =>
            $"- {n.PublishedAt:yyyy-MM-dd}: {n.Title}. {n.Summary}"));

        var prompt = $"""
            Проанализируй следующие новости и сгруппируй их по темам:
            
            Новости:
            {newsText}
            
            Запрос пользователя: "{userQuery}"
            
            Сформируй анализ в формате JSON:
            {{
                "main_themes": [
                    {{
                        "theme": string,
                        "sentiment": "positive" | "negative" | "neutral",
                        "news_count": number,
                        "key_points": string[]
                    }}
                ],
                "overall_sentiment": "positive" | "negative" | "neutral",
                "sentiment_score": number,
                "key_entities": string[],
                "timeline_pattern": string
            }}
            """;

        var analysisJson = await _llmService.GetJsonResponseAsync(prompt, ct);
        return JsonSerializer.Deserialize<NewsAnalysis>(analysisJson)!;
    }

    private async Task<CorrelationAnalysis> FindCorrelationsAsync(
        List<NewsArticle> news,
        string symbol,
        CancellationToken ct)
    {
        // Группировка новостей по времени и анализ корреляций
        var newsByDay = news
            .GroupBy(n => n.PublishedAt.Date)
            .Select(g => new
            {
                Date = g.Key,
                NewsCount = g.Count(),
                AvgSentiment = g.Average(n => n.SentimentScore),
                KeyThemes = g.Select(n => n.Category).Distinct().ToList()
            })
            .ToList();

        var prompt = $"""
            Найди корреляции и паттерны в новостях для {symbol}:
            
            Статистика по дням:
            {JsonSerializer.Serialize(newsByDay.Take(5))}
            
            Всего дней: {newsByDay.Count}
            Всего новостей: {news.Count}
            
            Проанализируй:
            1. Цикличность новостного потока
            2. Связь между количеством новостей и тональностью
            3. Паттерны по дням недели/месяца
            4. Влияние определенных тем на общий настрой
            
            Ответ в формате JSON:
            {{
                "patterns": [
                    {{
                        "pattern_type": string,
                        "description": string,
                        "confidence": number,
                        "examples": string[]
                    }}
                ],
                "correlations": [
                    {{
                        "factor_a": string,
                        "factor_b": string,
                        "correlation_strength": number,
                        "interpretation": string
                    }}
                ],
                "insights": string[],
                "anomalies": string[]
            }}
            """;

        var correlationsJson = await _llmService.GetJsonResponseAsync(prompt, ct);
        return JsonSerializer.Deserialize<CorrelationAnalysis>(correlationsJson)!;
    }

    private async Task<List<MarketHypothesis>> GenerateHypothesesAsync(
        NewsAnalysis newsAnalysis,
        CorrelationAnalysis correlations,
        string userQuery,
        CancellationToken ct)
    {
        var prompt = $"""
            На основе анализа новостей и корреляций сформулируй рыночные гипотезы:
            
            Анализ новостей:
            {JsonSerializer.Serialize(newsAnalysis.MainThemes.Take(3))}
            
            Корреляции:
            {JsonSerializer.Serialize(correlations.Patterns.Take(3))}
            
            Запрос пользователя: "{userQuery}"
            
            Сгенерируй 3-5 конкретных проверяемых гипотез в формате JSON:
            [
                {{
                    "hypothesis": string,
                    "confidence": number,
                    "evidence": string[],
                    "testable_prediction": string,
                    "timeframe": string
                }}
            ]
            """;

        var hypothesesJson = await _llmService.GetJsonResponseAsync(prompt, ct);
        return JsonSerializer.Deserialize<List<MarketHypothesis>>(hypothesesJson)!;
    }

    private AgentResponse CreateVectorAnalysisResponse(
        List<NewsArticle> news,
        NewsAnalysis newsAnalysis,
        CorrelationAnalysis correlations,
        List<MarketHypothesis> hypotheses)
    {
        var metadata = new Dictionary<string, object>
        {
            ["news_count"] = news.Count,
            ["main_themes"] = newsAnalysis.MainThemes,
            ["overall_sentiment"] = newsAnalysis.OverallSentiment,
            ["sentiment_score"] = newsAnalysis.SentimentScore,
            ["patterns_found"] = correlations.Patterns.Count,
            ["hypotheses_generated"] = hypotheses.Count,
            ["key_entities"] = newsAnalysis.KeyEntities
        };

        var content = $"""
            🔍 **Векторный анализ новостей**
            
            📰 **Обработано новостей:** {news.Count}
            
            🎭 **Основные темы:**
            {string.Join("\n", newsAnalysis.MainThemes.Select((t, i) =>
                $"{i + 1}. **{t.Theme}** ({t.Sentiment}, {t.NewsCount} новостей)\n" +
                $"   Ключевые пункты: {string.Join(", ", t.KeyPoints.Take(3))}"))}
            
            📊 **Общая тональность:** {newsAnalysis.OverallSentiment} (оценка: {newsAnalysis.SentimentScore:F2})
            
            🔗 **Обнаруженные паттерны:**
            {string.Join("\n", correlations.Patterns.Select((p, i) =>
                $"{i + 1}. **{p.PatternType}**: {p.Description} (уверенность: {p.Confidence}%)"))}
            
            💡 **Рыночные гипотезы:**
            {string.Join("\n", hypotheses.Select((h, i) =>
                $"{i + 1}. **{h.Hypothesis}**\n" +
                $"   Уверенность: {h.Confidence}%\n" +
                $"   Предсказание: {h.TestablePrediction}\n" +
                $"   Срок: {h.Timeframe}"))}
            
            🎯 **Ключевые сущности:** {string.Join(", ", newsAnalysis.KeyEntities)}
            """;

        return CreateResponse(content, metadata, AgentResponseType.Analysis);
    }
}
