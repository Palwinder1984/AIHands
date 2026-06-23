using System.ComponentModel.DataAnnotations;

namespace FaqBot.Api.Models;

public class QueryRequest
{
    [Required, MinLength(3), MaxLength(1000)]
    public string Question { get; set; } = string.Empty;

    /// <summary>Number of top FAQ matches to return before generating the final answer.</summary>
    public int TopK { get; set; } = 3;

    /// <summary>Minimum cosine similarity score (0–1) to consider a match relevant.</summary>
    public float SimilarityThreshold { get; set; } = 0.5f;

    /// <summary>Ollama model to use for answer generation.</summary>
    public string Model { get; set; } = "llama3.2";
}
