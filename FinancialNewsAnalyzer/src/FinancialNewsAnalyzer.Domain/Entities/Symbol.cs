namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Entities;

public class Symbol
{
    public int Id { get; set; }
    public string Ticker { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
    public string? Sector { get; set; }
    public string? Industry { get; set; }
    public string? Currency { get; set; }
    public string? Exchange { get; set; }
    public string? Country { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Навигационные свойства
    public virtual ICollection<NewsArticle> NewsArticles { get; set; } = new List<NewsArticle>();
}

// Обновляем NewsArticle для поддержки связи
public class NewsArticle
{
    // ... существующие свойства ...

    public virtual ICollection<Symbol> RelatedSymbols { get; set; } = new List<Symbol>();
}
