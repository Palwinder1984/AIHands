namespace FaqBot.Api.Services;

/// <summary>Phase 2: Contract for all Ollama API interactions.</summary>
public interface IOllamaService
{
    Task<float[]> GetEmbeddingAsync(string text, CancellationToken ct = default);
    Task<string> GenerateAnswerAsync(string systemPrompt, string userPrompt, string model, CancellationToken ct = default);
    Task<bool> IsHealthyAsync(CancellationToken ct = default);
}
