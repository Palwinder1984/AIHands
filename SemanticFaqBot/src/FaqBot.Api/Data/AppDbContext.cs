using FaqBot.Api.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FaqBot.Api.Data;

/// <summary>Phase 3: EF Core DbContext with automatic embedding serialization.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<FaqItem> FaqItems => Set<FaqItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<FaqItem>(entity =>
        {
            entity.HasIndex(e => e.Category);
            entity.Property(e => e.EmbeddingJson).HasColumnType("nvarchar(max)");
        });
    }
}
