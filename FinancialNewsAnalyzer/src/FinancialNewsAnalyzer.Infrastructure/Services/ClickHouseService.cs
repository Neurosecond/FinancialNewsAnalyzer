using ClickHouse.Client.ADO;
using ClickHouse.Client.ADO.Parameters;
using ClickHouse.Client.Copy;
using ClickHouse.Client.Types;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Data.Common;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Services;

public class ClickHouseService : IClickHouseService
{
    private readonly string _connectionString;
    private readonly ILogger<ClickHouseService> _logger;

    public ClickHouseService(IConfiguration configuration, ILogger<ClickHouseService> logger)
    {
        _logger = logger;

        _connectionString = configuration.GetConnectionString("ClickHouse")
            ?? "Host=localhost;Port=9000;Username=default;Password=;Database=financial_data";

        _logger.LogInformation("ClickHouse service initialized");
    }

    public async Task EnsureDatabaseCreatedAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Создаем базу данных если не существует
            var createDbCommand = connection.CreateCommand();
            createDbCommand.CommandText = @"
                CREATE DATABASE IF NOT EXISTS financial_data;
                USE financial_data;";

            await createDbCommand.ExecuteNonQueryAsync(cancellationToken);

            // Создаем таблицы
            await CreateTablesAsync(connection, cancellationToken);

            _logger.LogInformation("ClickHouse database and tables ensured");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error ensuring ClickHouse database");
            throw;
        }
    }

    public async Task StoreNewsArticleAsync(NewsArticle article, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Переключаемся на нужную базу данных
            var useDbCommand = connection.CreateCommand();
            useDbCommand.CommandText = "USE financial_data";
            await useDbCommand.ExecuteNonQueryAsync(cancellationToken);

            var command = connection.CreateCommand();
            command.CommandText = @"
                INSERT INTO news_articles 
                (id, title, summary, content, source, url, published_at, symbols, category, sentiment_score, created_at) 
                VALUES 
                (@id, @title, @summary, @content, @source, @url, @published_at, @symbols, @category, @sentiment_score, NOW())";

            // Добавляем параметры с правильным синтаксисом для ClickHouse.Client 6.0
            command.Parameters.Add(CreateParameter("id", article.Id, DbType.String));
            command.Parameters.Add(CreateParameter("title", article.Title, DbType.String));
            command.Parameters.Add(CreateParameter("summary", article.Summary, DbType.String));
            command.Parameters.Add(CreateParameter("content", article.Content, DbType.String));
            command.Parameters.Add(CreateParameter("source", article.Source, DbType.String));
            command.Parameters.Add(CreateParameter("url", article.Url, DbType.String));
            command.Parameters.Add(CreateParameter("published_at", article.PublishedAt, DbType.DateTime));
            command.Parameters.Add(CreateParameter("symbols", string.Join(",", article.Symbols), DbType.String));
            command.Parameters.Add(CreateParameter("category", article.Category, DbType.String));
            command.Parameters.Add(CreateParameter("sentiment_score", article.SentimentScore, DbType.Double));

            await command.ExecuteNonQueryAsync(cancellationToken);

            _logger.LogDebug("Stored news article in ClickHouse: {Title}", article.Title);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing news article in ClickHouse");
            throw;
        }
    }

    public async Task StoreNewsArticlesBatchAsync(IEnumerable<NewsArticle> articles, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Переключаемся на нужную базу данных
            var useDbCommand = connection.CreateCommand();
            useDbCommand.CommandText = "USE financial_data";
            await useDbCommand.ExecuteNonQueryAsync(cancellationToken);

            var dataTable = new DataTable();
            dataTable.Columns.Add("id", typeof(string));
            dataTable.Columns.Add("title", typeof(string));
            dataTable.Columns.Add("summary", typeof(string));
            dataTable.Columns.Add("content", typeof(string));
            dataTable.Columns.Add("source", typeof(string));
            dataTable.Columns.Add("url", typeof(string));
            dataTable.Columns.Add("published_at", typeof(DateTime));
            dataTable.Columns.Add("symbols", typeof(string));
            dataTable.Columns.Add("category", typeof(string));
            dataTable.Columns.Add("sentiment_score", typeof(double));
            dataTable.Columns.Add("created_at", typeof(DateTime));

            foreach (var article in articles)
            {
                dataTable.Rows.Add(
                    article.Id,
                    article.Title,
                    article.Summary,
                    article.Content,
                    article.Source,
                    article.Url,
                    article.PublishedAt,
                    string.Join(",", article.Symbols),
                    article.Category,
                    article.SentimentScore,
                    DateTime.UtcNow
                );
            }

            using var bulkCopy = new ClickHouseBulkCopy(connection)
            {
                DestinationTableName = "news_articles",
                BatchSize = 1000
            };

            await bulkCopy.WriteToServerAsync(dataTable, cancellationToken);

            _logger.LogDebug("Stored {Count} news articles in ClickHouse in batch", articles.Count());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing news articles batch in ClickHouse");
            throw;
        }
    }

    public async Task<List<NewsArticle>> GetNewsArticlesAsync(
        string? symbol = null,
        DateTime? from = null,
        DateTime? to = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        var articles = new List<NewsArticle>();

        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Переключаемся на нужную базу данных
            var useDbCommand = connection.CreateCommand();
            useDbCommand.CommandText = "USE financial_data";
            await useDbCommand.ExecuteNonQueryAsync(cancellationToken);

            var query = @"
                SELECT id, title, summary, content, source, url, published_at, symbols, category, sentiment_score
                FROM news_articles
                WHERE 1=1";

            var parameters = new List<DbParameter>();

            if (!string.IsNullOrEmpty(symbol))
            {
                query += " AND has(splitByChar(',', symbols), @symbol)";
                parameters.Add(CreateParameter("symbol", symbol, DbType.String));
            }

            if (from.HasValue)
            {
                query += " AND published_at >= @from";
                parameters.Add(CreateParameter("from", from.Value, DbType.DateTime));
            }

            if (to.HasValue)
            {
                query += " AND published_at <= @to";
                parameters.Add(CreateParameter("to", to.Value, DbType.DateTime));
            }

            query += " ORDER BY published_at DESC LIMIT @limit";
            parameters.Add(CreateParameter("limit", limit, DbType.Int32));

            var command = connection.CreateCommand();
            command.CommandText = query;

            foreach (var parameter in parameters)
            {
                command.Parameters.Add(parameter);
            }

            using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var article = new NewsArticle
                {
                    Id = reader.GetString(0),
                    Title = reader.GetString(1),
                    Summary = reader.GetString(2),
                    Content = reader.GetString(3),
                    Source = reader.GetString(4),
                    Url = reader.GetString(5),
                    PublishedAt = reader.GetDateTime(6),
                    Symbols = reader.GetString(7).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
                    Category = reader.GetString(8),
                    SentimentScore = reader.GetDouble(9)
                };

                articles.Add(article);
            }

            _logger.LogDebug("Retrieved {Count} news articles from ClickHouse", articles.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving news articles from ClickHouse");
        }

        return articles;
    }

    public async Task<Dictionary<DateTime, double>> GetNewsSentimentTimeSeriesAsync(
        string symbol,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        var timeSeries = new Dictionary<DateTime, double>();

        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Переключаемся на нужную базу данных
            var useDbCommand = connection.CreateCommand();
            useDbCommand.CommandText = "USE financial_data";
            await useDbCommand.ExecuteNonQueryAsync(cancellationToken);

            var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT 
                    toStartOfDay(published_at) as date,
                    avg(sentiment_score) as avg_sentiment,
                    count(*) as news_count
                FROM news_articles
                WHERE has(splitByChar(',', symbols), @symbol)
                    AND published_at >= @from
                    AND published_at <= @to
                GROUP BY toStartOfDay(published_at)
                ORDER BY date";

            command.Parameters.Add(CreateParameter("symbol", symbol, DbType.String));
            command.Parameters.Add(CreateParameter("from", from, DbType.DateTime));
            command.Parameters.Add(CreateParameter("to", to, DbType.DateTime));

            using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                var date = reader.GetDateTime(0);
                var sentiment = reader.GetDouble(1);
                var newsCount = reader.GetInt32(2);

                if (newsCount > 0) // Игнорируем дни без новостей
                {
                    timeSeries[date] = sentiment;
                }
            }

            _logger.LogDebug("Retrieved sentiment time series for {Symbol}: {Count} days",
                symbol, timeSeries.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving sentiment time series");
        }

        return timeSeries;
    }

    public async Task<Dictionary<string, object>> ExecuteQueryAsync(string sql, Dictionary<string, object>? parameters = null, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Переключаемся на нужную базу данных
            var useDbCommand = connection.CreateCommand();
            useDbCommand.CommandText = "USE financial_data";
            await useDbCommand.ExecuteNonQueryAsync(cancellationToken);

            var command = connection.CreateCommand();
            command.CommandText = sql;

            if (parameters != null)
            {
                foreach (var param in parameters)
                {
                    command.Parameters.Add(CreateParameter(param.Key, param.Value, GetDbType(param.Value)));
                }
            }

            using var reader = await command.ExecuteReaderAsync(cancellationToken);

            var result = new Dictionary<string, object>();
            var data = new List<Dictionary<string, object>>();

            while (await reader.ReadAsync(cancellationToken))
            {
                var row = new Dictionary<string, object>();

                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var columnName = reader.GetName(i);
                    var value = reader.GetValue(i);

                    if (value == DBNull.Value)
                    {
                        row[columnName] = null!;
                    }
                    else
                    {
                        row[columnName] = value;
                    }
                }

                data.Add(row);
            }

            result["data"] = data;
            result["rowCount"] = data.Count;

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing query in ClickHouse");
            throw;
        }
    }

    public async Task<int> GetNewsCountAsync(string? symbol = null, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();

        try
        {
            await connection.OpenAsync(cancellationToken);

            // Переключаемся на нужную базу данных
            var useDbCommand = connection.CreateCommand();
            useDbCommand.CommandText = "USE financial_data";
            await useDbCommand.ExecuteNonQueryAsync(cancellationToken);

            var query = "SELECT count(*) FROM news_articles WHERE 1=1";
            var parameters = new List<DbParameter>();

            if (!string.IsNullOrEmpty(symbol))
            {
                query += " AND has(splitByChar(',', symbols), @symbol)";
                parameters.Add(CreateParameter("symbol", symbol, DbType.String));
            }

            if (from.HasValue)
            {
                query += " AND published_at >= @from";
                parameters.Add(CreateParameter("from", from.Value, DbType.DateTime));
            }

            if (to.HasValue)
            {
                query += " AND published_at <= @to";
                parameters.Add(CreateParameter("to", to.Value, DbType.DateTime));
            }

            var command = connection.CreateCommand();
            command.CommandText = query;

            foreach (var parameter in parameters)
            {
                command.Parameters.Add(parameter);
            }

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting news count from ClickHouse");
            return 0;
        }
    }

    private async Task CreateTablesAsync(ClickHouseConnection connection, CancellationToken cancellationToken)
    {
        var commands = new[]
        {
            @"
            CREATE TABLE IF NOT EXISTS news_articles
            (
                id String,
                title String,
                summary String,
                content String,
                source String,
                url String,
                published_at DateTime64(3),
                symbols String,
                category String,
                sentiment_score Float64,
                created_at DateTime DEFAULT now()
            )
            ENGINE = MergeTree()
            ORDER BY (published_at, symbols)
            PARTITION BY toYYYYMM(published_at)",

            @"
            CREATE TABLE IF NOT EXISTS market_data
            (
                symbol String,
                timestamp DateTime64(3),
                open Float64,
                high Float64,
                low Float64,
                close Float64,
                volume Float64,
                source String,
                created_at DateTime DEFAULT now()
            )
            ENGINE = MergeTree()
            ORDER BY (symbol, timestamp)
            PARTITION BY toYYYYMM(timestamp)",

            @"
            CREATE TABLE IF NOT EXISTS news_metrics
            (
                symbol String,
                date Date,
                news_count Int32,
                avg_sentiment Float64,
                positive_news_count Int32,
                negative_news_count Int32,
                neutral_news_count Int32,
                created_at DateTime DEFAULT now()
            )
            ENGINE = MergeTree()
            ORDER BY (symbol, date)
            PARTITION BY toYYYYMM(date)",

            @"
            CREATE TABLE IF NOT EXISTS analysis_history
            (
                request_id String,
                symbol String,
                user_query String,
                recommendation String,
                confidence Float64,
                analysis_text String,
                created_at DateTime DEFAULT now()
            )
            ENGINE = MergeTree()
            ORDER BY (symbol, created_at)
            PARTITION BY toYYYYMM(created_at)"
        };

        foreach (var sql in commands)
        {
            try
            {
                var command = connection.CreateCommand();
                command.CommandText = sql;
                await command.ExecuteNonQueryAsync(cancellationToken);
                _logger.LogDebug("Created table with SQL: {Sql}", sql);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error creating table. SQL: {Sql}", sql);
            }
        }
    }

    private ClickHouseConnection CreateConnection()
    {
        return new ClickHouseConnection(_connectionString);
    }

    private DbParameter CreateParameter(string name, object value, DbType dbType)
    {
        var parameter = new ClickHouseParameter
        {
            ParameterName = name,
            Value = value,
            DbType = dbType
        };

        return parameter;
    }

    private DbType GetDbType(object value)
    {
        return value switch
        {
            int => DbType.Int32,
            long => DbType.Int64,
            float => DbType.Single,
            double => DbType.Double,
            decimal => DbType.Decimal,
            DateTime => DbType.DateTime,
            bool => DbType.Boolean,
            _ => DbType.String
        };
    }
}
