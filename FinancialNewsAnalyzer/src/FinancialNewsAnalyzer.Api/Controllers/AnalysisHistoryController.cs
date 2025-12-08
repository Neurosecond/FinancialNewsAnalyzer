using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Api.Controllers;

[ApiController]
[Route("api/analysis")]
public class AnalysisHistoryController : ControllerBase
{
    private readonly ILogger<AnalysisHistoryController> _logger;

    // In production, use database
    private static readonly List<AnalysisResultDto> _analysisHistory = new();

    public AnalysisHistoryController(ILogger<AnalysisHistoryController> logger)
    {
        _logger = logger;
    }

    [HttpGet("recent")]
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

    [HttpPost("add")]
    public IActionResult AddAnalysis([FromBody] AnalysisResultDto analysis)
    {
        try
        {
            _analysisHistory.Add(analysis);

            // Keep only last 1000 analyses to prevent memory issues
            if (_analysisHistory.Count > 1000)
            {
                _analysisHistory.RemoveRange(0, _analysisHistory.Count - 1000);
            }

            _logger.LogInformation("Added analysis for {Symbol}", analysis.Symbol);
            return Ok(new { message = "Analysis added", id = analysis.RequestId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding analysis");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}
