using System.Text.Json.Serialization;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;

public class AnalysisHistory
{
    public string RequestId { get; set; } = string.Empty;
    public string UserQuery { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public List<AgentResponse> AgentResponses { get; set; } = new();
    public FinalAnalysis FinalAnalysis { get; set; } = new();
    public TradingRecommendation Recommendation { get; set; } = new();
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class FinalAnalysis
{
    public List<string> KeyFactors { get; set; } = new();
    public List<string> Risks { get; set; } = new();
    public List<string> Opportunities { get; set; } = new();
    public string ShortTermOutlook { get; set; } = string.Empty;
    public string MediumTermOutlook { get; set; } = string.Empty;
    public double AnalysisConfidence { get; set; }
}

public class TradingRecommendation
{
    public RecommendationAction Action { get; set; }
    public double Confidence { get; set; }
    public string Reasoning { get; set; } = string.Empty;
    public PriceTargets PriceTargets { get; set; } = new();
    public double StopLoss { get; set; }
    public double TakeProfit { get; set; }
    public string TimeHorizon { get; set; } = string.Empty;
}

public enum RecommendationAction
{
    BUY,
    SELL,
    HOLD
}

public class PriceTargets
{
    public double ShortTerm { get; set; }
    public double MediumTerm { get; set; }
}

public class QueryAnalysis
{
    public bool RequiresSqlAnalysis { get; set; }
    public bool RequiresVectorAnalysis { get; set; }
    public string PrimaryIntent { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; }
}

public enum TimeRange
{
    Last24Hours,
    Last7Days,
    Last30Days,
    Last90Days,
    YearToDate,
    LastYear
}

public class SqlQueryResult
{
    public string Query { get; set; } = string.Empty;
    public List<Dictionary<string, object>> Data { get; set; } = new();
    public int RowCount { get; set; }
    public DateTime ExecutionTime { get; set; }
}

public class NewsAnalysis
{
    public List<NewsTheme> MainThemes { get; set; } = new();
    public string OverallSentiment { get; set; } = string.Empty;
    public double SentimentScore { get; set; }
    public List<string> KeyEntities { get; set; } = new();
    public string TimelinePattern { get; set; } = string.Empty;
}

public class NewsTheme
{
    public string Theme { get; set; } = string.Empty;
    public string Sentiment { get; set; } = string.Empty;
    public int NewsCount { get; set; }
    public List<string> KeyPoints { get; set; } = new();
}

public class CorrelationAnalysis
{
    public List<Pattern> Patterns { get; set; } = new();
    public List<Correlation> Correlations { get; set; } = new();
    public List<string> Insights { get; set; } = new();
    public List<string> Anomalies { get; set; } = new();
}

public class Pattern
{
    public string PatternType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public List<string> Examples { get; set; } = new();
}

public class Correlation
{
    public string FactorA { get; set; } = string.Empty;
    public string FactorB { get; set; } = string.Empty;
    public double CorrelationStrength { get; set; }
    public string Interpretation { get; set; } = string.Empty;
}

public class MarketHypothesis
{
    public string Hypothesis { get; set; } = string.Empty;
    public double Confidence { get; set; }
    public List<string> Evidence { get; set; } = new();
    public string TestablePrediction { get; set; } = string.Empty;
    public string Timeframe { get; set; } = string.Empty;
}

public class NewsArticle
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public DateTime PublishedAt { get; set; }
    public List<string> Symbols { get; set; } = new();
    public string Category { get; set; } = string.Empty;
    public double SentimentScore { get; set; }
    public float[]? Embedding { get; set; }
}
