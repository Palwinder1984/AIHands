using FaqBot.Api.Data;
using FaqBot.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Diagnostics;
using System.Text.Json;

namespace FaqBot.Api.Services;

/// <summary>
/// Phase 1-3: Orchestrates FAQ CRUD, embedding generation, semantic search, and answer synthesis.
/// </summary>
public class FaqService(
    AppDbContext db,
    IOllamaService ollama,
    IEmbeddingService embedding,
    IMemoryCache cache,
    ILogger<FaqService> logger) : IFaqService
{
    private const string FaqCacheKey = "all_faqs";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    // ── CRUD ────────────────────────────────────────────────────────────────

    public async Task<List<FaqItem>> GetAllAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(FaqCacheKey, out List<FaqItem>? cached) && cached is not null)
            return cached;

        var items = await db.FaqItems.AsNoTracking().ToListAsync(ct);
        DeserializeEmbeddings(items);
        cache.Set(FaqCacheKey, items, CacheDuration);
        return items;
    }

    public async Task<FaqItem?> GetByIdAsync(int id, CancellationToken ct = default) =>
        await db.FaqItems.FindAsync([id], ct);

    public async Task<FaqItem> AddAsync(FaqItem item, CancellationToken ct = default)
    {
        item.CreatedAt = DateTime.UtcNow;
        item.UpdatedAt = DateTime.UtcNow;
        item.Embedding = await ollama.GetEmbeddingAsync(item.Question, ct);
        item.EmbeddingJson = JsonSerializer.Serialize(item.Embedding);

        db.FaqItems.Add(item);
        await db.SaveChangesAsync(ct);
        InvalidateCache();
        return item;
    }

    public async Task<FaqItem> UpdateAsync(FaqItem item, CancellationToken ct = default)
    {
        var existing = await db.FaqItems.FindAsync([item.Id], ct)
            ?? throw new KeyNotFoundException($"FAQ id={item.Id} not found.");

        existing.Question = item.Question;
        existing.Answer   = item.Answer;
        existing.Category = item.Category;
        existing.UpdatedAt = DateTime.UtcNow;

        // Regenerate embedding if the question changed
        existing.Embedding = await ollama.GetEmbeddingAsync(existing.Question, ct);
        existing.EmbeddingJson = JsonSerializer.Serialize(existing.Embedding);

        await db.SaveChangesAsync(ct);
        InvalidateCache();
        return existing;
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var item = await db.FaqItems.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"FAQ id={id} not found.");
        db.FaqItems.Remove(item);
        await db.SaveChangesAsync(ct);
        InvalidateCache();
    }

    // ── Embedding bootstrap ──────────────────────────────────────────────────

    /// <summary>Called at startup to ensure every FAQ row has an embedding vector.</summary>
    public async Task EnsureEmbeddingsAsync(CancellationToken ct = default)
    {
        var items = await db.FaqItems.Where(f => f.EmbeddingJson == null).ToListAsync(ct);
        if (items.Count == 0) return;

        logger.LogInformation("Generating embeddings for {Count} FAQs…", items.Count);

        foreach (var item in items)
        {
            item.Embedding = await ollama.GetEmbeddingAsync(item.Question, ct);
            item.EmbeddingJson = JsonSerializer.Serialize(item.Embedding);
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Embeddings generated.");
    }

    // ── Semantic Q&A ─────────────────────────────────────────────────────────

    public async Task<QueryResponse> AnswerAsync(QueryRequest request, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        // Phase 3: check answer-level cache first
        var answerCacheKey = $"answer:{request.Question.ToLowerInvariant().GetHashCode()}:{request.Model}";
        if (cache.TryGetValue(answerCacheKey, out QueryResponse? cachedResponse) && cachedResponse is not null)
        {
            cachedResponse.AnswerFromCache = true;
            return cachedResponse;
        }

        var allFaqs = await GetAllAsync(ct);

        // Phase 2: semantic search
        var matches = await embedding.FindTopMatchesAsync(
            request.Question, allFaqs, request.TopK, request.SimilarityThreshold, ct);

        string answer;
        if (matches.Count == 0)
        {
            answer = "I'm sorry, I couldn't find a relevant answer to your question in our FAQ database. Please contact support for further assistance.";
        }
        else
        {
            // Build context from top matches for RAG-style generation
            var context = string.Join("\n\n", matches.Select((m, i) =>
                $"FAQ {i + 1} (similarity: {m.Score:P0}):\nQ: {m.Item.Question}\nA: {m.Item.Answer}"));

            var systemPrompt = """
                You are a helpful customer support assistant. Using only the FAQ context provided below,
                give a concise, accurate, and friendly answer to the user's question.
                If the context does not contain enough information, say so politely.
                Do not make up information not present in the context.
                """;

            var userPrompt = $"""
                Context from our FAQ database:
                {context}

                User's question: {request.Question}

                Please provide a helpful answer based on the FAQ context above.
                """;

            answer = await ollama.GenerateAnswerAsync(systemPrompt, userPrompt, request.Model, ct);
        }

        sw.Stop();

        var response = new QueryResponse
        {
            Answer = answer,
            Model  = request.Model,
            ProcessingTimeMs = sw.ElapsedMilliseconds,
            MatchedFaqs = matches.Select(m => new MatchedFaq
            {
                Id              = m.Item.Id,
                Question        = m.Item.Question,
                Answer          = m.Item.Answer,
                Category        = m.Item.Category,
                SimilarityScore = m.Score
            }).ToList()
        };

        // Cache synthesized answers for 5 minutes
        cache.Set(answerCacheKey, response, TimeSpan.FromMinutes(5));
        return response;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void DeserializeEmbeddings(IEnumerable<FaqItem> items)
    {
        foreach (var item in items)
        {
            if (item.EmbeddingJson is not null)
                item.Embedding = JsonSerializer.Deserialize<float[]>(item.EmbeddingJson);
        }
    }

    private void InvalidateCache() => cache.Remove(FaqCacheKey);
}
