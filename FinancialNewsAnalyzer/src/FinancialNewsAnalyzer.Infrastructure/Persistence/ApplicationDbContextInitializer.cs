using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public class ApplicationDbContextInitializer
{
    private readonly ILogger<ApplicationDbContextInitializer> _logger;
    private readonly ApplicationDbContext _context;

    public ApplicationDbContextInitializer(
        ILogger<ApplicationDbContextInitializer> logger,
        ApplicationDbContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task InitializeAsync()
    {
        try
        {
            if (_context.Database.IsSqlite())
            {
                await _context.Database.EnsureCreatedAsync();
            }
            else if (_context.Database.IsRelational())
            {
                await _context.Database.MigrateAsync();
            }

            _logger.LogInformation("Database initialized successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while initializing the database");
            throw;
        }
    }

    public async Task SeedAsync()
    {
        try
        {
            await TrySeedAsync();
            _logger.LogInformation("Database seeded successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while seeding the database");
            throw;
        }
    }

    private async Task TrySeedAsync()
    {
        // Проверяем, есть ли уже данные в базе
        if (!_context.NewsArticles.Any())
        {
            _logger.LogInformation("Seeding initial data...");

            // Здесь можно добавить начальные данные
            // Например, тестовые новости или настройки

            // Пример тестовой новости
            var testArticle = new NewsArticle
            {
                Id = Guid.NewGuid().ToString(),
                Title = "Test News Article",
                Summary = "This is a test news article for initial setup.",
                Content = "Full content of the test news article.",
                Source = "Test Source",
                Url = "https://example.com/test-article",
                PublishedAt = DateTime.UtcNow.AddHours(-1),
                Symbols = new List<string> { "AAPL", "TEST" },
                Category = "Technology",
                SentimentScore = 0.5
            };

            await _context.NewsArticles.AddAsync(testArticle);
        }

        await _context.SaveChangesAsync();

        _logger.LogInformation("Database seeding completed");
    }
}
