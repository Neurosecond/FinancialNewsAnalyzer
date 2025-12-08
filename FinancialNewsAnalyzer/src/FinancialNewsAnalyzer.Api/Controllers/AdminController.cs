using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Hubs;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Application.Common.Interfaces;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace FinancialNewsAnalyzer.Api.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IClickHouseService _clickHouseService;
    private readonly IVectorRepository _vectorRepository;
    private readonly IAlphaVantageService _alphaVantageService;
    private readonly IHubContext<AnalysisHub> _hubContext;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        IClickHouseService clickHouseService,
        IVectorRepository vectorRepository,
        IAlphaVantageService alphaVantageService,
        IHubContext<AnalysisHub> hubContext,
        ILogger<AdminController> logger)
    {
        _clickHouseService = clickHouseService;
        _vectorRepository = vectorRepository;
        _alphaVantageService = alphaVantageService;
        _hubContext = hubContext;
        _logger = logger;
    }

    [HttpGet("clickhouse/status")]
    public async Task<IActionResult> GetClickHouseStatus()
    {
        try
        {
            var newsCount = await _clickHouseService.GetNewsCountAsync();

            var status = new
            {
                IsConnected = true,
                NewsCount = newsCount,
                MarketDataCount = 0,
                LastUpdate = DateTime.UtcNow,
                Tables = new[] { "news_articles", "market_data", "news_metrics", "analysis_history" }
            };

            return Ok(status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting ClickHouse status");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet("vectorization/status")]
    public async Task<IActionResult> GetVectorizationStatus()
    {
        try
        {
            var vectorCount = await _vectorRepository.GetCollectionSizeAsync("financial_news_vectors");

            var status = new
            {
                QdrantConnected = true,
                VectorCount = vectorCount,
                CollectionName = "financial_news_vectors",
                LastVectorization = DateTime.UtcNow.AddHours(-1)
            };

            return Ok(status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting vectorization status");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("news/load")]
    public async Task<IActionResult> LoadNews([FromBody] LoadNewsRequest request)
    {
        try
        {
            _logger.LogInformation("Loading news for {Symbol} for last {Days} days", request.Symbol, request.Days);

            // Вычисляем даты
            var to = DateTime.UtcNow;
            var from = to.AddDays(-request.Days);

            // Получаем новости через правильный метод
            var news = await _alphaVantageService.FetchNewsAsync(request.Symbol, from, to);

            // Отправляем прогресс через SignalR
            await _hubContext.Clients.All.SendAsync("ReceiveNewsLoadProgress", new
            {
                Symbol = request.Symbol,
                Processed = 0,
                Total = news.Count,
                Source = "AlphaVantage",
                StartedAt = DateTime.UtcNow
            });

            int processed = 0;
            foreach (var article in news)
            {
                await _clickHouseService.StoreNewsArticleAsync(article);
                processed++;

                // Обновляем прогресс каждые 10 статей
                if (processed % 10 == 0)
                {
                    await _hubContext.Clients.All.SendAsync("ReceiveNewsLoadProgress", new
                    {
                        Symbol = request.Symbol,
                        Processed = processed,
                        Total = news.Count,
                        Source = "AlphaVantage",
                        StartedAt = DateTime.UtcNow
                    });
                }
            }

            // Финальный прогресс
            await _hubContext.Clients.All.SendAsync("ReceiveNewsLoadProgress", new
            {
                Symbol = request.Symbol,
                Processed = news.Count,
                Total = news.Count,
                Source = "AlphaVantage",
                StartedAt = DateTime.UtcNow
            });

            return Ok(new { message = $"Loaded {news.Count} news articles", count = news.Count });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading news");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("vectorization/trigger")]
    public async Task<IActionResult> TriggerVectorization()
    {
        try
        {
            // Получаем новости из ClickHouse для векторизации
            var news = await _clickHouseService.GetNewsArticlesAsync(null, null, null, 1000);

            // Отправляем начальный прогресс
            await _hubContext.Clients.All.SendAsync("ReceiveVectorizationProgress", new
            {
                Processed = 0,
                Total = news.Count,
                CurrentArticle = "",
                StartedAt = DateTime.UtcNow
            });

            int processed = 0;
            var embeddingService = HttpContext.RequestServices.GetRequiredService<IEmbeddingService>();
            var vectorRepository = HttpContext.RequestServices.GetRequiredService<IVectorRepository>();

            foreach (var article in news)
            {
                try
                {
                    // Генерируем эмбеддинг
                    var embedding = await embeddingService.GenerateEmbeddingAsync(
                        $"{article.Title} {article.Summary}");

                    // Сохраняем в векторную базу
                    await vectorRepository.IndexNewsAsync(article, embedding);

                    processed++;

                    // Обновляем прогресс каждые 20 статей
                    if (processed % 20 == 0)
                    {
                        await _hubContext.Clients.All.SendAsync("ReceiveVectorizationProgress", new
                        {
                            Processed = processed,
                            Total = news.Count,
                            CurrentArticle = article.Title,
                            StartedAt = DateTime.UtcNow
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error vectorizing article: {Title}", article.Title);
                }
            }

            // Финальный прогресс
            await _hubContext.Clients.All.SendAsync("ReceiveVectorizationProgress", new
            {
                Processed = news.Count,
                Total = news.Count,
                CurrentArticle = "Complete",
                StartedAt = DateTime.UtcNow
            });

            return Ok(new { message = $"Vectorized {processed} articles", count = processed });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering vectorization");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public class LoadNewsRequest
{
    public string Symbol { get; set; } = string.Empty;
    public int Days { get; set; } = 7;
}