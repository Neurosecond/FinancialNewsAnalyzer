using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using StackExchange.Redis;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Redis;

public class RedisHistoryRepository : IHistoryRepository
{
    private readonly IDatabase _redisDatabase;
    private readonly ILogger<RedisHistoryRepository> _logger;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public RedisHistoryRepository(
        IConnectionMultiplexer redisConnection,
        ILogger<RedisHistoryRepository> logger)
    {
        _redisDatabase = redisConnection.GetDatabase();
        _logger = logger;
    }

    public async Task SaveAsync(string requestId, AnalysisHistory history, TimeSpan? expiry = null)
    {
        try
        {
            var key = $"analysis:history:{requestId}";
            var serializedHistory = JsonSerializer.Serialize(history, _jsonOptions);

            await _redisDatabase.StringSetAsync(
                key,
                serializedHistory,
                expiry ?? TimeSpan.FromDays(30));

            // Также сохраняем в отсортированном множестве для поиска по времени
            var sortedSetKey = $"analysis:history:bytime:{history.Symbol}";
            await _redisDatabase.SortedSetAddAsync(
                sortedSetKey,
                requestId,
                ToUnixTimeSeconds(history.Timestamp));

            // Ограничиваем количество записей (последние 1000)
            await _redisDatabase.SortedSetRemoveRangeByRankAsync(sortedSetKey, 0, -1001);

            _logger.LogInformation("История сохранена для RequestId: {RequestId}", requestId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сохранения истории в Redis");
            throw;
        }
    }

    public async Task<AnalysisHistory?> GetAsync(string requestId)
    {
        try
        {
            var key = $"analysis:history:{requestId}";
            var serializedHistory = await _redisDatabase.StringGetAsync(key);

            if (serializedHistory.IsNullOrEmpty)
                return null;

            // Явно указываем тип string для десериализации
            var historyJson = serializedHistory.ToString();
            return JsonSerializer.Deserialize<AnalysisHistory>(historyJson, _jsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка получения истории из Redis");
            return null;
        }
    }

    public async Task<List<AnalysisHistory>> GetRecentAsync(string symbol, int limit = 10)
    {
        try
        {
            var sortedSetKey = $"analysis:history:bytime:{symbol}";
            var requestIds = await _redisDatabase.SortedSetRangeByRankAsync(
                sortedSetKey,
                start: -limit,
                stop: -1,
                order: Order.Descending);

            var histories = new List<AnalysisHistory>();

            foreach (var requestId in requestIds)
            {
                var history = await GetAsync(requestId!);
                if (history != null)
                {
                    histories.Add(history);
                }
            }

            return histories;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка получения последних историй");
            return new List<AnalysisHistory>();
        }
    }

    public async Task<List<AnalysisHistory>> SearchByRecommendationAsync(
        string symbol,
        string recommendation,
        DateTime from,
        DateTime to)
    {
        try
        {
            var pattern = $"analysis:history:*";
            var keys = new List<string>();
            var server = _redisDatabase.Multiplexer.GetServers().First();

            await foreach (var key in server.KeysAsync(pattern: pattern))
            {
                // if (key.HasValue)
                {
                    keys.Add(key.ToString()!);
                }
            }

            var histories = new List<AnalysisHistory>();

            foreach (var key in keys.Take(100)) // Ограничиваем для производительности
            {
                var historyJson = await _redisDatabase.StringGetAsync(key);
                if (!historyJson.IsNullOrEmpty)
                {
                    var historyJsonString = historyJson.ToString();
                    var history = JsonSerializer.Deserialize<AnalysisHistory>(historyJsonString, _jsonOptions);
                    if (history != null &&
                        history.Symbol == symbol &&
                        history.Recommendation.Action.ToString() == recommendation &&
                        history.Timestamp >= from &&
                        history.Timestamp <= to)
                    {
                        histories.Add(history);
                    }
                }
            }

            return histories
                .OrderByDescending(h => h.Timestamp)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка поиска по рекомендациям");
            return new List<AnalysisHistory>();
        }
    }

    private static long ToUnixTimeSeconds(DateTime date)
    {
        return new DateTimeOffset(date).ToUnixTimeSeconds();
    }
}
