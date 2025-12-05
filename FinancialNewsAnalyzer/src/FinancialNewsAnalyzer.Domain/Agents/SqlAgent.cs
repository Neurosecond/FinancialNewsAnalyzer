using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

public class SqlAgent : AgentBase, ISqlAgent
{
    private readonly ITimeSeriesRepository _timeSeriesRepository;
    private readonly ILlmService _llmService;

    public SqlAgent(ITimeSeriesRepository timeSeriesRepository, ILlmService llmService)
    {
        Name = "SQL-Quant";
        Type = AgentType.Sql;
        _timeSeriesRepository = timeSeriesRepository;
        _llmService = llmService;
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
        // Реализация выполнения запроса в ClickHouse
        var data = await _timeSeriesRepository.ExecuteQueryAsync(sqlQuery, ct);

        return new SqlQueryResult
        {
            Query = sqlQuery,
            Data = data,
            RowCount = data.Count,
            ExecutionTime = DateTime.UtcNow
        };
    }

    private async Task<string> AnalyzeQueryResultsAsync(
        string userQuery,
        SqlQueryResult result,
        CancellationToken ct)
    {
        var dataSummary = JsonSerializer.Serialize(result.Data.Take(10)); // Первые 10 строк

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

    private AgentResponse CreateSqlAnalysisResponse(SqlQueryResult result, string analysis)
    {
        var metadata = new Dictionary<string, object>
        {
            ["query"] = result.Query,
            ["row_count"] = result.RowCount,
            ["execution_time"] = result.ExecutionTime,
            ["data_sample"] = result.Data.Take(5).ToList()
        };

        var content = $"""
            📊 **SQL Анализ выполнен**
            
            **Запрос:**
            ```sql
            {result.Query}
            ```
            
            **Результат:**
            - Найдено записей: {result.RowCount}
            
            **Анализ:**
            {analysis}
            
            **Пример данных:**
            ```json
            {JsonSerializer.Serialize(result.Data.Take(3), new JsonSerializerOptions { WriteIndented = true })}
            ```
            """;

        return CreateResponse(content, metadata, AgentResponseType.Analysis);
    }
}
