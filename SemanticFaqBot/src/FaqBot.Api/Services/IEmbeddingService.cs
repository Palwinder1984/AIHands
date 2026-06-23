using FaqBot.Api.Models;

namespace FaqBot.Api.Services;

/// <summary>Phase 2: Semantic similarity search over embedded FAQ items.</summary>
public interface IEmbeddingService
{
    float CosineSimilarity(float[] a, float[] b);
    Task<List<(FaqItem Item, float Score)>> FindTopMatchesAsync(
        string query, IEnumerable<FaqItem> faqs, int topK, float threshold, CancellationToken ct = default);
}
