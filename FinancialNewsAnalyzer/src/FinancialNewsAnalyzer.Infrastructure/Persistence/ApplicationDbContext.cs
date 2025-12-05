using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Agents;
using FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Domain.Agents.NewsArticle> NewsArticles { get; set; }
    public DbSet<AnalysisHistory> AnalysisHistories { get; set; }
    public DbSet<Symbol> Symbols { get; set; }

    // Добавьте другие DbSet по мере необходимости

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Domain.Agents.NewsArticle>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PublishedAt);
            entity.HasIndex(e => e.Symbols);
            entity.Property(e => e.Symbols)
                .HasConversion(
                    v => string.Join(',', v),
                    v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList());
        });

        modelBuilder.Entity<AnalysisHistory>(entity =>
        {
            entity.HasKey(e => e.RequestId);
            entity.HasIndex(e => e.Symbol);
            entity.HasIndex(e => e.Timestamp);

            entity.OwnsOne(e => e.Recommendation, rec =>
            {
                rec.OwnsOne(r => r.PriceTargets);
            });

            entity.OwnsOne(e => e.FinalAnalysis);
        });
    }
}
