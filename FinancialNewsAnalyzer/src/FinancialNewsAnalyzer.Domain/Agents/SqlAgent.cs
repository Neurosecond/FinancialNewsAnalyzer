using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

public class SqlAgent : AgentBase, ISqlAgent
{
    private readonly IClickHouseService _clickHouseService;
    private readonly ILlmService _llmService;
    private readonly ILogger<SqlAgent> _logger;

    public SqlAgent(
        IClickHouseService clickHouseService,
        ILlmService llmService,
        ILogger<SqlAgent> logger)
    {
        Name = "SQL-Quant";
        Type = AgentType.Sql;
        _clickHouseService = clickHouseService;
        _llmService = llmService;
        _logger = logger;
    }

    public override async Task<AgentResponse> ProcessAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Шаг 1: Генерация SQL запроса через LLM
            var sqlQuery = await GenerateSqlQueryAsync(request, cancellationToken);

            // Шаг 2: Выполнение SQL запроса
            var queryResult = await ExecuteSqlQueryAsync(sqlQuery, cancellationToken);

            // Шаг 3: Анализ результатов через LLM
            var analysis = await AnalyzeQueryResultsAsync(
                request.UserQuery,
                queryResult,
                cancellationToken);

            // Шаг 4: Формирование отчета
            return CreateSqlAnalysisResponse(queryResult, analysis);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SQL Agent error");
            return CreateResponse(
                $"Ошибка SQL анализа: {ex.Message}",
                responseType: AgentResponseType.Error);
        }
    }

    private async Task<string> GenerateSqlQueryAsync(AgentRequest request, CancellationToken ct)
    {
        var schema = await GetDatabaseSchemaAsync();

        var prompt = $"""
            Сгенерируй SQL запрос для ClickHouse на основе пользовательского запроса.
            
            Схема базы данных:
            {schema}
            
            Пользовательский запрос: "{request.UserQuery}"
            Тикер: {request.Symbol}
            Период: {request.TimeRange}
            
            Требования:
            1. Используй только существующие таблицы и поля
            2. Добавь агрегации где необходимо
            3. Включи временные фильтры
            4. Верни только SQL запрос без пояснений
            
            Примеры запросов:
            - Средняя цена за день: SELECT date, avg(price) FROM prices WHERE symbol = 'AAPL' GROUP BY date
            - Максимальная волатильность: SELECT date, max(high) - min(low) as volatility FROM prices GROUP BY date
            """;

        return await _llmService.GetResponseAsync(prompt, ct);
    }

    private async Task<SqlQueryResult> ExecuteSqlQueryAsync(string sqlQuery, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Executing SQL query: {SqlQuery}", sqlQuery);

            var result = await _clickHouseService.ExecuteQueryAsync(sqlQuery, cancellationToken: ct);

            var data = new List<Dictionary<string, object>>();
            var rowCount = 0;

            if (result.TryGetValue("data", out var dataObj) && dataObj is List<Dictionary<string, object>> dataList)
            {
                data = dataList;
                rowCount = data.Count;
            }

            if (result.TryGetValue("rowCount", out var rowCountObj) && rowCountObj is int count)
            {
                rowCount = count;
            }

            return new SqlQueryResult
            {
                Query = sqlQuery,
                Data = data,
                RowCount = rowCount,
                ExecutionTime = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing SQL query");
            throw;
        }
    }

    private async Task<string> AnalyzeQueryResultsAsync(
        string userQuery,
        SqlQueryResult result,
        CancellationToken ct)
    {
        // Берем только первые 10 строк для анализа
        var sampleData = result.Data.Take(10).ToList();
        var dataSummary = JsonSerializer.Serialize(sampleData, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        var prompt = $"""
            Проанализируй результаты SQL запроса и ответь на вопрос пользователя.
            
            Вопрос пользователя: "{userQuery}"
            
            Результаты запроса (первые 10 строк):
            {dataSummary}
            
            Всего строк: {result.RowCount}
            
            Сделай выводы:
            1. Основные статистические показатели
            2. Тренды и паттерны
            3. Аномалии если есть
            4. Ответ на вопрос пользователя
            
            Будь краток и точен, используй числа из данных.
            """;

        return await _llmService.GetResponseAsync(prompt, ct);
    }

    private async Task<string> GetDatabaseSchemaAsync()
    {
        // Возвращаем схему базы данных для промпта
        return """
            Таблицы в базе данных financial_data:
            
            1. news_articles - новостные статьи
               Колонки: id, title, summary, content, source, url, published_at, symbols, category, sentiment_score, created_at
            
            2. market_data - рыночные данные
               Колонки: symbol, timestamp, open, high, low, close, volume, source, created_at
            
            3. news_metrics - метрики новостей
               Колонки: symbol, date, news_count, avg_sentiment, positive_news_count, negative_news_count, neutral_news_count, created_at
            
            4. analysis_history - история анализов
               Колонки: request_id, symbol, user_query, recommendation, confidence, analysis_text, created_at
            
            Функции ClickHouse:
            - toStartOfDay(date) - получить начало дня
            - avg(column) - среднее значение
            - count(*) - количество строк
            - max(column), min(column) - максимум/минимум
            - sum(column) - сумма
            - has(array, value) - проверка наличия значения в массиве
            - splitByChar(char, string) - разделить строку по символу
            """;
    }

    private AgentResponse CreateSqlAnalysisResponse(SqlQueryResult result, string analysis)
    {
        var metadata = new Dictionary<string, object>
        {
            ["query"] = result.Query,
            ["row_count"] = result.RowCount,
            ["execution_time"] = result.ExecutionTime.ToString("O")
        };

        // Добавляем пример данных если они есть
        if (result.Data.Any())
        {
            metadata["data_sample"] = result.Data.Take(3).ToList();
        }

        var content = $"""
            📊 **SQL Анализ выполнен**
            
            **Запрос:**
            ```sql
            {result.Query}
            ```
            
            **Результат:**
            - Найдено записей: {result.RowCount}
            - Время выполнения: {result.ExecutionTime:HH:mm:ss}
            
            **Анализ:**
            {analysis}
            """;

        // Добавляем пример данных если они есть
        if (result.Data.Any())
        {
            var sample = result.Data.Take(3);
            content += $"\n\n**Пример данных:**\n```json\n{JsonSerializer.Serialize(sample, new JsonSerializerOptions { WriteIndented = true })}\n```";
        }

        return CreateResponse(content, metadata, AgentResponseType.Analysis);
    }
}
