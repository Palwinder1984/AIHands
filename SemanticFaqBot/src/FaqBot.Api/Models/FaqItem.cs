using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FaqBot.Api.Models;

/// <summary>Phase 1 + Phase 3: Core FAQ data model, used both for JSON seeding and EF Core persistence.</summary>
[Table("FaqItems")]
public class FaqItem
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(500)]
    public string Question { get; set; } = string.Empty;

    [Required]
    public string Answer { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Category { get; set; } = string.Empty;

    /// <summary>Serialized float[] embedding stored as JSON string in DB.</summary>
    public string? EmbeddingJson { get; set; }

    [NotMapped]
    public float[]? Embedding { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
