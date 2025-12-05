namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Configuration;
public class QdrantSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 6333;
    public string CollectionName { get; set; } = "financial_news_vectors";
    public int VectorDimensions { get; set; } = 384;
}
