using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace FinancialNewsAnalyzer.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalysisController : ControllerBase
{
    private readonly IMetaAgent _metaAgent;
    private readonly IHistoryRepository _historyRepository;
    private readonly ILogger<AnalysisController> _logger;
    private readonly ApiClient _apiClient; // Для сохранения истории

    public AnalysisController(
        IMetaAgent metaAgent,
        IHistoryRepository historyRepository,
        ILogger<AnalysisController> logger,
        ApiClient apiClient)
    {
        _metaAgent = metaAgent ?? throw new ArgumentNullException(nameof(metaAgent));
        _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _apiClient = apiClient;
    }

    /// <summary>
    /// Анализирует тикер на основе запроса пользователя
    /// </summary>
    /// <param name="request">Запрос на анализ</param>
    /// <returns>Результат анализа с рекомендацией</returns>
    [HttpPost("analyze")]
    [ProducesResponseType(typeof(AnalysisResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Analyze([FromBody] AnalysisRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            _logger.LogInformation(
                "Analysis request received. Symbol: {Symbol}, Query: {Query}",
                request.Symbol,
                request.Query);

            var agentRequest = new AgentRequest
            {
                UserQuery = request.Query,
                Symbol = request.Symbol.ToUpperInvariant(),
                TimeRange = request.TimeRange ?? TimeRange.Last7Days,
                Context = new Dictionary<string, object>
                {
                    ["source"] = "web_api",
                    ["user_id"] = User.Identity?.Name ?? "anonymous",
                    ["ip_address"] = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    ["user_agent"] = Request.Headers.UserAgent.ToString()
                }
            };

            var response = await _metaAgent.ProcessAsync(agentRequest);

            var analysisResponse = new AnalysisResponse
            {
                RequestId = agentRequest.RequestId,
                Symbol = request.Symbol.ToUpperInvariant(),
                Recommendation = response.Metadata.TryGetValue("recommendation", out var rec)
                    ? rec.ToString()!
                    : "UNKNOWN",
                Confidence = response.Metadata.TryGetValue("confidence", out var conf)
                    ? Convert.ToDouble(conf)
                    : 0,
                Analysis = response.Content,
                Metadata = response.Metadata,
                Timestamp = DateTime.UtcNow
            };

            _logger.LogInformation(
                "Analysis completed. RequestId: {RequestId}, Recommendation: {Recommendation}",
                agentRequest.RequestId,
                analysisResponse.Recommendation);

            // Сохраняем в историю через статический список (или базу данных)
            await SaveAnalysisToHistoryAsync(analysisResponse);

            return Ok(analysisResponse);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing analysis request for symbol: {Symbol}", request.Symbol);
            return StatusCode(500, new
            {
                error = "Internal server error",
                details = ex.Message,
                requestId = Guid.NewGuid().ToString()
            });
        }
    }

    /// <summary>
    /// Получает историю анализа для указанного символа
    /// </summary>
    /// <param name="symbol">Финансовый символ (тикер)</param>
    /// <param name="limit">Количество записей (по умолчанию 10)</param>
    /// <param name="recommendation">Фильтр по рекомендации (BUY/SELL/HOLD)</param>
    /// <param name="from">Начальная дата</param>
    /// <param name="to">Конечная дата</param>
    /// <returns>Список исторических анализов</returns>
    [HttpGet("history/{symbol}")]
    [ProducesResponseType(typeof(IEnumerable<HistoryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHistory(
        [Required] string symbol,
        [FromQuery] int limit = 10,
        [FromQuery] string? recommendation = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null)
    {
        try
        {
            symbol = symbol.ToUpperInvariant();

            List<AnalysisHistory> histories;

            if (!string.IsNullOrEmpty(recommendation) && from.HasValue && to.HasValue)
            {
                histories = await _historyRepository.SearchByRecommendationAsync(
                    symbol, recommendation, from.Value, to.Value);
            }
            else
            {
                histories = await _historyRepository.GetRecentAsync(symbol, limit);
            }

            if (!histories.Any())
            {
                return NotFound(new
                {
                    message = $"No history found for symbol '{symbol}'",
                    symbol
                });
            }

            var response = histories.Select(h => new HistoryResponse
            {
                RequestId = h.RequestId,
                UserQuery = h.UserQuery,
                Symbol = h.Symbol,
                Recommendation = h.Recommendation.Action.ToString(),
                Confidence = h.Recommendation.Confidence,
                Timestamp = h.Timestamp,
                PriceTargets = h.Recommendation.PriceTargets,
                Agents = h.AgentResponses.Select(ar => new AgentInfo
                {
                    AgentName = ar.AgentName,
                    ResponseType = ar.ResponseType.ToString(),
                    Timestamp = ar.Timestamp
                }).ToList()
            });

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving history for symbol: {Symbol}", symbol);
            return StatusCode(500, new
            {
                error = "Internal server error",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// Получает детали анализа по ID запроса
    /// </summary>
    /// <param name="requestId">ID запроса анализа</param>
    /// <returns>Детальная информация об анализе</returns>
    [HttpGet("history/request/{requestId}")]
    [ProducesResponseType(typeof(AnalysisHistory), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHistoryByRequestId([Required] string requestId)
    {
        try
        {
            var history = await _historyRepository.GetAsync(requestId);

            if (history == null)
            {
                return NotFound(new
                {
                    error = "History not found",
                    requestId
                });
            }

            return Ok(history);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving history by RequestId: {RequestId}", requestId);
            return StatusCode(500, new
            {
                error = "Internal server error",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// Получает последние анализы
    /// </summary>
    [HttpGet("recent")]
    [ProducesResponseType(typeof(List<AnalysisResponse>), StatusCodes.Status200OK)]
    public IActionResult GetRecentAnalyses([FromQuery] int limit = 10)
    {
        try
        {
            var recentAnalyses = _analysisHistory
                .OrderByDescending(a => a.Timestamp)
                .Take(limit)
                .ToList();

            return Ok(recentAnalyses);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent analyses");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    private static readonly List<AnalysisResponse> _analysisHistory = new();

    private async Task SaveAnalysisToHistoryAsync(AnalysisResponse analysis)
    {
        try
        {
            _analysisHistory.Add(analysis);

            // Keep only last 1000 analyses to prevent memory issues
            if (_analysisHistory.Count > 1000)
            {
                _analysisHistory.RemoveRange(0, _analysisHistory.Count - 1000);
            }

            _logger.LogInformation("Added analysis to history for {Symbol}", analysis.Symbol);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving analysis to history");
        }
    }
}

// DTO классы (должны быть в этом же файле или в отдельном)
public class AnalysisRequest
{
    [Required]
    [StringLength(10, MinimumLength = 1)]
    public string Symbol { get; set; } = string.Empty;

    [Required]
    [StringLength(500, MinimumLength = 5)]
    public string Query { get; set; } = string.Empty;

    public TimeRange? TimeRange { get; set; }
}

public class AnalysisResponse
{
    public string RequestId { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public string Analysis { get; set; } = string.Empty;
    public Dictionary<string, object> Metadata { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class HistoryResponse
{
    public string RequestId { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string UserQuery { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public DateTime Timestamp { get; set; }
    public PriceTargets PriceTargets { get; set; } = new();
    public List<AgentInfo> Agents { get; set; } = new();
}

public class AgentInfo
{
    public string AgentName { get; set; } = string.Empty;
    public string ResponseType { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}