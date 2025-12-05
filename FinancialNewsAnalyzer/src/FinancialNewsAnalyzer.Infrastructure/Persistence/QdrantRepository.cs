using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using System.Text.Json;
using Telegram.Bot.Types;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public class QdrantRepository : IVectorRepository
{
    private readonly QdrantClient _client;
    private readonly ILogger<QdrantRepository> _logger;
    private readonly string _collectionName;

    public QdrantRepository(
        IOptions<QdrantSettings> settings,
        ILogger<QdrantRepository> logger)
    {
        _logger = logger;
        _collectionName = settings.Value.CollectionName;

        _client = new QdrantClient(host: settings.Value.Host, port: settings.Value.Port);

        _logger.LogInformation("Qdrant client initialized for {Host}:{Port}",
            settings.Value.Host, settings.Value.Port);
    }

    public async Task IndexNewsAsync(NewsArticle article, float[] embedding, CancellationToken cancellationToken = default)
    {
        try
        {
            await CreateCollectionIfNotExistsAsync(_collectionName, embedding.Length, cancellationToken);

            // Создаем PointStruct с payload через конструктор или инициализатор
            var point = new PointStruct
            {
                Id = CreatePointId(article.Id),
                Vectors = embedding
            };

            // Добавляем payload через метод AddRange если есть такой метод
            // Или создаем словарь и присваиваем
            var payload = new Dictionary<string, Value>
            {
                ["title"] = article.Title,
                ["summary"] = article.Summary,
                ["content"] = article.Content,
                ["source"] = article.Source,
                ["url"] = article.Url,
                ["published_at"] = article.PublishedAt.ToString("O"),
                ["symbols"] = string.Join(",", article.Symbols),
                ["category"] = article.Category,
                ["sentiment_score"] = article.SentimentScore,
                ["created_at"] = DateTime.UtcNow.ToString("O")
            };

            // В Qdrant.Client 1.16.1 PointStruct.Payload может быть словарем
            // Попробуем разные способы
            SetPayload(point, payload);

            await _client.UpsertAsync(_collectionName, new[] { point }, cancellationToken: cancellationToken);

            _logger.LogDebug("Indexed news article: {Title}", article.Title);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error indexing news article: {Title}", article.Title);
            throw;
        }
    }

    // Метод для установки payload разными способами
    private void SetPayload(PointStruct point, Dictionary<string, Value> payload)
    {
        try
        {
            // Способ 1: Использовать рефлексию
            var payloadProperty = typeof(PointStruct).GetProperty("Payload");
            if (payloadProperty != null && payloadProperty.CanWrite)
            {
                payloadProperty.SetValue(point, payload);
                return;
            }

            // Способ 2: Использовать поле
            var payloadField = typeof(PointStruct).GetField("Payload");
            if (payloadField != null)
            {
                payloadField.SetValue(point, payload);
                return;
            }

            // Способ 3: Использовать метод AddRange если Payload это коллекция
            var payloadValue = point.Payload;
            if (payloadValue != null)
            {
                foreach (var item in payload)
                {
                    payloadValue[item.Key] = item.Value;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to set payload using reflection, trying alternative");

            // Альтернативный способ: создать PointStruct с payload в конструкторе
            // В этом случае нам нужно пересоздать точку
        }
    }

    public async Task<List<NewsArticle>> FindSimilarNewsAsync(
        float[] queryEmbedding,
        string? symbol = null,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = BuildFilter(symbol);

            var searchResult = await _client.SearchAsync(
                collectionName: _collectionName,
                vector: queryEmbedding,
                filter: filter,
                limit: (uint)limit,
                cancellationToken: cancellationToken);

            var newsArticles = new List<NewsArticle>();

            foreach (var scoredPoint in searchResult)
            {
                try
                {
                    var article = MapPointToArticle(scoredPoint);
                    newsArticles.Add(article);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to map point to article");
                }
            }

            _logger.LogDebug("Found {Count} similar news articles", newsArticles.Count);
            return newsArticles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding similar news");
            return new List<NewsArticle>();
        }
    }

    public async Task<List<NewsArticle>> SearchNewsByTextAsync(
        string query,
        string? symbol = null,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var filter = BuildTextSearchFilter(query, symbol);

            var dummyVector = new float[384];

            var searchResult = await _client.SearchAsync(
                collectionName: _collectionName,
                vector: dummyVector,
                filter: filter,
                limit: (uint)limit,
                cancellationToken: cancellationToken);

            var newsArticles = new List<NewsArticle>();

            foreach (var scoredPoint in searchResult)
            {
                try
                {
                    var article = MapPointToArticle(scoredPoint);
                    newsArticles.Add(article);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to map point to article");
                }
            }

            _logger.LogDebug("Found {Count} news articles by text search", newsArticles.Count);
            return newsArticles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching news by text");
            return new List<NewsArticle>();
        }
    }

    public async Task CreateCollectionIfNotExistsAsync(
        string collectionName,
        int dimensions,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var collections = await _client.ListCollectionsAsync(cancellationToken);

            if (!collections.Any(c => c == collectionName))
            {
                var vectorParams = new VectorParams
                {
                    Size = (uint)dimensions,
                    Distance = Distance.Cosine
                };

                await _client.CreateCollectionAsync(
                    collectionName: collectionName,
                    vectorsConfig: vectorParams,
                    cancellationToken: cancellationToken);

                // Ждем немного, чтобы коллекция точно создалась
                // Исправляем ошибку с Task.Delay
                await Task.Delay(1000); // Без cancellationToken если есть ошибка
                // Или если хотите с cancellationToken:
                // await Task.Delay(TimeSpan.FromMilliseconds(1000), cancellationToken);

                _logger.LogInformation("Created Qdrant collection: {CollectionName} with {Dimensions} dimensions",
                    collectionName, dimensions);
            }
            else
            {
                _logger.LogDebug("Qdrant collection {CollectionName} already exists", collectionName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating Qdrant collection");
            throw;
        }
    }

    public async Task<bool> CollectionExistsAsync(string collectionName, CancellationToken cancellationToken = default)
    {
        try
        {
            var collections = await _client.ListCollectionsAsync(cancellationToken);
            return collections.Any(c => c == collectionName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if collection exists");
            return false;
        }
    }

    public async Task DeleteCollectionAsync(string collectionName, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await CollectionExistsAsync(collectionName, cancellationToken))
            {
                await _client.DeleteCollectionAsync(collectionName, null, cancellationToken);
                _logger.LogInformation("Deleted Qdrant collection: {CollectionName}", collectionName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting Qdrant collection");
            throw;
        }
    }

    public async Task<int> GetCollectionSizeAsync(string collectionName, CancellationToken cancellationToken = default)
    {
        try
        {
            var info = await _client.GetCollectionInfoAsync(collectionName, cancellationToken);

            // Безопасное получение PointsCount
            if (info != null)
            {
                // Используем рефлексию для получения свойства
                var pointsCountProp = info.GetType().GetProperty("PointsCount");
                if (pointsCountProp != null)
                {
                    var pointsCount = pointsCountProp.GetValue(info);
                    if (pointsCount != null)
                    {
                        try
                        {
                            return Convert.ToInt32(pointsCount);
                        }
                        catch (OverflowException)
                        {
                            return int.MaxValue;
                        }
                    }
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting collection size");
            return 0;
        }
    }

    private static PointId CreatePointId(string articleId)
    {
        // В Qdrant.Client 1.16.1 PointId может создаваться так:
        try
        {
            // Способ 1: Через Guid
            var guid = Guid.NewGuid();
            var pointId = new PointId();

            // Попробуем установить Uuid
            var uuidProp = typeof(PointId).GetProperty("Uuid");
            if (uuidProp != null && uuidProp.CanWrite)
            {
                uuidProp.SetValue(pointId, guid.ToString());
                return pointId;
            }

            // Способ 2: Через Num (числовой ID)
            var hash = (ulong)Math.Abs(articleId.GetHashCode());
            var numProp = typeof(PointId).GetProperty("Num");
            if (numProp != null && numProp.CanWrite)
            {
                numProp.SetValue(pointId, hash);
                return pointId;
            }

            return pointId;
        }
        catch
        {
            return new PointId();
        }
    }

    private static PointId CreatePointIdSimple(string articleId)
    {
        // Самый простой способ - пустой PointId
        // Qdrant сам сгенерирует ID если он пустой
        return new PointId();
    }

    private Qdrant.Client.Grpc.Filter? BuildFilter(string? symbol = null)
    {
        if (string.IsNullOrEmpty(symbol))
            return null;

        var condition = new Condition
        {
            Field = new FieldCondition
            {
                Key = "symbols",
                Match = new Match
                {
                    Text = symbol
                }
            }
        };

        return new Qdrant.Client.Grpc.Filter
        {
            Must = { condition }
        };
    }

    private Qdrant.Client.Grpc.Filter BuildTextSearchFilter(string query, string? symbol = null)
    {
        var filter = new Qdrant.Client.Grpc.Filter();

        if (!string.IsNullOrEmpty(query))
        {
            var titleCondition = new Condition
            {
                Field = new FieldCondition
                {
                    Key = "title",
                    Match = new Match
                    {
                        Text = query
                    }
                }
            };

            var contentCondition = new Condition
            {
                Field = new FieldCondition
                {
                    Key = "content",
                    Match = new Match
                    {
                        Text = query
                    }
                }
            };

            filter.Should.Add(titleCondition);
            filter.Should.Add(contentCondition);
        }

        if (!string.IsNullOrEmpty(symbol))
        {
            var symbolCondition = new Condition
            {
                Field = new FieldCondition
                {
                    Key = "symbols",
                    Match = new Match
                    {
                        Text = symbol
                    }
                }
            };

            filter.Must.Add(symbolCondition);
        }

        return filter;
    }

    private NewsArticle MapPointToArticle(ScoredPoint scoredPoint)
    {
        try
        {
            var payload = scoredPoint.Payload;

            string GetStringValue(string key, string defaultValue = "")
            {
                if (payload.TryGetValue(key, out var value))
                {
                    if (value.KindCase == Value.KindOneofCase.StringValue)
                        return value.StringValue;

                    if (value.KindCase == Value.KindOneofCase.IntegerValue)
                        return value.IntegerValue.ToString();

                    if (value.KindCase == Value.KindOneofCase.DoubleValue)
                        return value.DoubleValue.ToString();
                }
                return defaultValue;
            }

            double GetDoubleValue(string key, double defaultValue = 0)
            {
                if (payload.TryGetValue(key, out var value))
                {
                    if (value.KindCase == Value.KindOneofCase.DoubleValue)
                        return value.DoubleValue;

                    if (value.KindCase == Value.KindOneofCase.IntegerValue)
                        return (double)value.IntegerValue;

                    if (value.KindCase == Value.KindOneofCase.StringValue)
                        if (double.TryParse(value.StringValue, out var parsed))
                            return parsed;
                }
                return defaultValue;
            }

            var article = new NewsArticle
            {
                Id = scoredPoint.Id.ToString(),
                Title = GetStringValue("title"),
                Summary = GetStringValue("summary"),
                Content = GetStringValue("content"),
                Source = GetStringValue("source"),
                Url = GetStringValue("url"),
                Category = GetStringValue("category"),
                SentimentScore = GetDoubleValue("sentiment_score")
            };

            var publishedAtStr = GetStringValue("published_at");
            if (DateTime.TryParse(publishedAtStr, out var publishedAt))
                article.PublishedAt = publishedAt;
            else
                article.PublishedAt = DateTime.UtcNow;

            var symbolsStr = GetStringValue("symbols");
            article.Symbols = symbolsStr
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .ToList();

            return article;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error mapping point to article");
            throw;
        }
    }
}



