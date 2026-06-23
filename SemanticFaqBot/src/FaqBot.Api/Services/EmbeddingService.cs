using FaqBot.Api.Models;
using System.Text.Json;

namespace FaqBot.Api.Services;

/// <summary>
/// Phase 2: Handles cosine-similarity semantic search.
/// Embeddings are lazily loaded from EmbeddingJson on each FaqItem.
/// </summary>
public class EmbeddingService(IOllamaService ollama, ILogger<EmbeddingService> logger) : IEmbeddingService
{
    public float CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
            throw new ArgumentException("Vectors must be the same length.");

        float dot = 0f, normA = 0f, normB = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            dot   += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        if (normA == 0f || normB == 0f) return 0f;
        return dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
    }

    public async Task<List<(FaqItem Item, float Score)>> FindTopMatchesAsync(
        string query,
        IEnumerable<FaqItem> faqs,
        int topK,
        float threshold,
        CancellationToken ct = default)
    {
        var queryEmbedding = await ollama.GetEmbeddingAsync(query, ct);

        var results = new List<(FaqItem, float)>();

        foreach (var faq in faqs)
        {
            // Deserialize stored embedding if the in-memory field is not yet populated
            if (faq.Embedding is null && faq.EmbeddingJson is not null)
            {
                faq.Embedding = JsonSerializer.Deserialize<float[]>(faq.EmbeddingJson);
            }

            if (faq.Embedding is null)
            {
                logger.LogWarning("FAQ id={Id} has no embedding, skipping.", faq.Id);
                continue;
            }

            var score = CosineSimilarity(queryEmbedding, faq.Embedding);
            if (score >= threshold)
                results.Add((faq, score));
        }

        return [.. results.OrderByDescending(r => r.Item2).Take(topK)];
    }
}
