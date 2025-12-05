using ClickHouse.Client.ADO;
using ClickHouse.Client.Utility;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public class ClickHouseRepository : ITimeSeriesRepository
{
    private readonly ClickHouseConnection _connection;
    private readonly ILogger<ClickHouseRepository> _logger;

    public ClickHouseRepository(
        IOptions<ClickHouseSettings> settings,
        ILogger<ClickHouseRepository> logger)
    {
        _logger = logger;

        var connectionString = $"Host={settings.Value.Host};Port={settings.Value.Port};" +
                              $"Username={settings.Value.Username};Password={settings.Value.Password};" +
                              $"Database={settings.Value.Database}";

        _connection = new ClickHouseConnection(connectionString);
    }

    public async Task<List<Dictionary<string, object>>> ExecuteQueryAsync(string sqlQuery, CancellationToken cancellationToken = default)
    {
        try
        {
            await _connection.OpenAsync(cancellationToken);

            using var command = _connection.CreateCommand();
            command.CommandText = sqlQuery;

            using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var results = new List<Dictionary<string, object>>();

            while (await reader.ReadAsync(cancellationToken))
            {
                var row = new Dictionary<string, object>();

                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var columnName = reader.GetName(i);
                    var value = reader.GetValue(i);

                    row[columnName] = value;
                }

                results.Add(row);
            }

            _logger.LogDebug("Executed ClickHouse query: {Query}, returned {Count} rows", sqlQuery, results.Count);

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing ClickHouse query: {Query}", sqlQuery);
            throw;
        }
        finally
        {
            await _connection.CloseAsync();
        }
    }

    public async Task StoreNewsMetricsAsync(NewsMetrics metrics, CancellationToken cancellationToken = default)
    {
        try
        {
            var sql = @"
                INSERT INTO news_metrics (symbol, date, news_count, avg_sentiment, 
                         positive_news_count, negative_news_count, neutral_news_count)
                VALUES (@symbol, @date, @newsCount, @avgSentiment, 
                        @positiveCount, @negativeCount, @neutralCount)";

            await _connection.OpenAsync(cancellationToken);

            using var command = _connection.CreateCommand();
            command.CommandText = sql;

            command.AddParameter("symbol", metrics.Symbol);
            command.AddParameter("date", metrics.Date);
            command.AddParameter("newsCount", metrics.NewsCount);
            command.AddParameter("avgSentiment", metrics.AverageSentiment);
            command.AddParameter("positiveCount", (int)(metrics.NewsCount * (1 + metrics.AverageSentiment) / 2));
            command.AddParameter("negativeCount", (int)(metrics.NewsCount * (1 - metrics.AverageSentiment) / 2));
            command.AddParameter("neutralCount", metrics.NewsCount / 3); // Примерная логика

            await command.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogDebug("Stored news metrics for {Symbol} on {Date}", metrics.Symbol, metrics.Date);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing news metrics for {Symbol}", metrics.Symbol);
            throw;
        }
        finally
        {
            await _connection.CloseAsync();
        }
    }

    public async Task<List<NewsMetrics>> GetNewsMetricsAsync(string symbol, DateTime from, DateTime to, CancellationToken cancellationToken = default)
    {
        try
        {
            var sql = @"
                SELECT 
                    symbol,
                    date,
                    news_count,
                    avg_sentiment,
                    positive_news_count,
                    negative_news_count,
                    neutral_news_count
                FROM news_metrics 
                WHERE symbol = @symbol 
                    AND date >= @from 
                    AND date <= @to
                ORDER BY date";

            var results = await ExecuteQueryAsync(sql, cancellationToken);

            var metrics = results.Select(row => new NewsMetrics
            {
                Symbol = row["symbol"].ToString()!,
                Date = DateTime.Parse(row["date"].ToString()!),
                NewsCount = Convert.ToInt32(row["news_count"]),
                AverageSentiment = Convert.ToDouble(row["avg_sentiment"]),
                // Можно добавить расчет корреляции и интенсивности
                PriceCorrelation = 0, // Нужны данные о ценах
                NewsIntensity = Convert.ToDouble(row["news_count"])
            }).ToList();

            return metrics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting news metrics for {Symbol}", symbol);
            throw;
        }
    }

    public async Task<string> GetDatabaseSchemaAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var sql = @"
                SELECT 
                    table_name,
                    column_name,
                    data_type,
                    is_nullable
                FROM information_schema.columns 
                WHERE table_schema = 'financial_data'
                ORDER BY table_name, ordinal_position";

            var results = await ExecuteQueryAsync(sql, cancellationToken);

            var schemaBuilder = new System.Text.StringBuilder();
            var currentTable = "";

            foreach (var row in results)
            {
                var tableName = row["table_name"].ToString()!;
                var columnName = row["column_name"].ToString()!;
                var dataType = row["data_type"].ToString()!;
                var isNullable = row["is_nullable"].ToString()!;

                if (tableName != currentTable)
                {
                    if (!string.IsNullOrEmpty(currentTable))
                        schemaBuilder.AppendLine();

                    schemaBuilder.AppendLine($"Таблица: {tableName}");
                    schemaBuilder.AppendLine("Колонки:");
                    currentTable = tableName;
                }

                schemaBuilder.AppendLine($"  - {columnName}: {dataType} {(isNullable == "YES" ? "NULL" : "NOT NULL")}");
            }

            return schemaBuilder.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting database schema");
            // Возвращаем примерную схему для разработки
            return @"
Таблица: news_articles
Колонки:
  - id: String NOT NULL
  - title: String NOT NULL
  - summary: String NULL
  - content: String NULL
  - source: String NOT NULL
  - url: String NOT NULL
  - published_at: DateTime64(3) NOT NULL
  - symbols: Array(String) NULL
  - category: String NULL
  - sentiment_score: Float64 NULL

Таблица: market_data
Колонки:
  - symbol: String NOT NULL
  - timestamp: DateTime64(3) NOT NULL
  - open: Float64 NULL
  - high: Float64 NULL
  - low: Float64 NULL
  - close: Float64 NULL
  - volume: Float64 NULL

Таблица: news_metrics
Колонки:
  - symbol: String NOT NULL
  - date: Date NOT NULL
  - news_count: Int32 NOT NULL
  - avg_sentiment: Float64 NULL";
        }
    }
}

public class ClickHouseSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 9000;
    public string Username { get; set; } = "default";
    public string Password { get; set; } = string.Empty;
    public string Database { get; set; } = "financial_data";
}
