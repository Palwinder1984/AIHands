using FaqBot.Api.Models;
using Microsoft.Extensions.Caching.Memory;
using System.Text;
using System.Text.Json;

namespace FaqBot.Api.Services;

/// <summary>
/// Phase 1+2: Calls Ollama's local REST API for embeddings and text generation.
/// Ollama must be running: `ollama serve` with models pulled:
///   ollama pull nomic-embed-text
///   ollama pull llama3.2
/// </summary>
public class OllamaService(
    HttpClient httpClient,
    IMemoryCache cache,
    ILogger<OllamaService> logger) : IOllamaService
{
    private static readonly JsonSerializerOptions _jsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<float[]> GetEmbeddingAsync(string text, CancellationToken ct = default)
    {
        var cacheKey = $"emb:{text.GetHashCode()}";
        if (cache.TryGetValue(cacheKey, out float[]? cached) && cached is not null)
        {
            logger.LogDebug("Embedding cache hit for hash {Hash}", text.GetHashCode());
            return cached;
        }

        var request = new OllamaEmbeddingRequest { model = "nomic-embed-text", prompt = text };
        var json = JsonSerializer.Serialize(request);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        logger.LogDebug("Requesting embedding for text length {Len}", text.Length);
        var response = await httpClient.PostAsync("/api/embeddings", content, ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<OllamaEmbeddingResponse>(body, _jsonOpts)
            ?? throw new InvalidOperationException("Ollama returned null embedding response.");

        // Cache embeddings for 1 hour — they are deterministic for the same model+text
        cache.Set(cacheKey, result.embedding, TimeSpan.FromHours(1));
        return result.embedding;
    }

    public async Task<string> GenerateAnswerAsync(
        string systemPrompt, string userPrompt, string model, CancellationToken ct = default)
    {
        var request = new OllamaChatRequest
        {
            model = model,
            stream = false,
            messages =
            [
                new OllamaMessage { role = "system", content = systemPrompt },
                new OllamaMessage { role = "user",   content = userPrompt }
            ]
        };

        var json = JsonSerializer.Serialize(request);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        logger.LogInformation("Generating answer with model {Model}", model);
        var response = await httpClient.PostAsync("/api/chat", content, ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<OllamaChatResponse>(body, _jsonOpts)
            ?? throw new InvalidOperationException("Ollama returned null chat response.");

        return result.message.content;
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await httpClient.GetAsync("/", ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
