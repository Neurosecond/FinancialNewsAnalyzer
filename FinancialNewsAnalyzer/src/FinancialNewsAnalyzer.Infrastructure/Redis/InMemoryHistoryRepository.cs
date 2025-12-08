using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Redis;

public class InMemoryHistoryRepository : IHistoryRepository
{
    private readonly ConcurrentDictionary<string, AnalysisHistory> _historyStore = new();
    private readonly ConcurrentDictionary<string, SortedSet<HistoryEntry>> _historyBySymbol = new();
    private readonly ILogger<InMemoryHistoryRepository> _logger;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public InMemoryHistoryRepository(ILogger<InMemoryHistoryRepository> logger)
    {
        _logger = logger;
        _logger.LogInformation("Using InMemoryHistoryRepository (Redis not configured)");
    }

    public Task SaveAsync(string requestId, AnalysisHistory history, TimeSpan? expiry = null)
    {
        try
        {
            _historyStore[requestId] = history;

            // Добавляем в отсортированную коллекцию по символу
            if (!_historyBySymbol.TryGetValue(history.Symbol, out var sortedSet))
            {
                sortedSet = new SortedSet<HistoryEntry>(new HistoryEntryComparer());
                _historyBySymbol[history.Symbol] = sortedSet;
            }

            sortedSet.Add(new HistoryEntry
            {
                RequestId = requestId,
                Timestamp = history.Timestamp
            });

            // Ограничиваем количество записей (последние 1000)
            while (sortedSet.Count > 1000)
            {
                var oldest = sortedSet.Min;
                if (oldest != null)
                {
                    sortedSet.Remove(oldest);
                    _historyStore.TryRemove(oldest.RequestId, out _);
                }
            }

            _logger.LogDebug("History saved in memory for RequestId: {RequestId}", requestId);

            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving history in memory");
            throw;
        }
    }

    public Task<AnalysisHistory?> GetAsync(string requestId)
    {
        try
        {
            if (_historyStore.TryGetValue(requestId, out var history))
            {
                return Task.FromResult<AnalysisHistory?>(history);
            }

            return Task.FromResult<AnalysisHistory?>(null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting history from memory");
            return Task.FromResult<AnalysisHistory?>(null);
        }
    }

    public Task<List<AnalysisHistory>> GetRecentAsync(string symbol, int limit = 10)
    {
        try
        {
            if (!_historyBySymbol.TryGetValue(symbol, out var sortedSet))
            {
                return Task.FromResult(new List<AnalysisHistory>());
            }

            var recentEntries = sortedSet
                .TakeLast(limit)
                .Reverse()
                .ToList();

            var histories = new List<AnalysisHistory>();

            foreach (var entry in recentEntries)
            {
                if (_historyStore.TryGetValue(entry.RequestId, out var history))
                {
                    histories.Add(history);
                }
            }

            return Task.FromResult(histories);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent history from memory");
            return Task.FromResult(new List<AnalysisHistory>());
        }
    }

    public Task<List<AnalysisHistory>> SearchByRecommendationAsync(
        string symbol,
        string recommendation,
        DateTime from,
        DateTime to)
    {
        try
        {
            var histories = new List<AnalysisHistory>();

            foreach (var history in _historyStore.Values)
            {
                if (history.Symbol == symbol &&
                    history.Recommendation.Action.ToString() == recommendation &&
                    history.Timestamp >= from &&
                    history.Timestamp <= to)
                {
                    histories.Add(history);
                }
            }

            return Task.FromResult(histories
                .OrderByDescending(h => h.Timestamp)
                .ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching history by recommendation");
            return Task.FromResult(new List<AnalysisHistory>());
        }
    }

    private class HistoryEntry
    {
        public string RequestId { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }

    private class HistoryEntryComparer : IComparer<HistoryEntry>
    {
        public int Compare(HistoryEntry? x, HistoryEntry? y)
        {
            if (x == null && y == null) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            var timestampComparison = x.Timestamp.CompareTo(y.Timestamp);
            if (timestampComparison != 0) return timestampComparison;

            return string.Compare(x.RequestId, y.RequestId, StringComparison.Ordinal);
        }
    }
}
