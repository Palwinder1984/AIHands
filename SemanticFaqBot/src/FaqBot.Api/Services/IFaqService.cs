using FaqBot.Api.Models;

namespace FaqBot.Api.Services;

public interface IFaqService
{
    Task<List<FaqItem>> GetAllAsync(CancellationToken ct = default);
    Task<FaqItem?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<FaqItem> AddAsync(FaqItem item, CancellationToken ct = default);
    Task<FaqItem> UpdateAsync(FaqItem item, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task EnsureEmbeddingsAsync(CancellationToken ct = default);
    Task<QueryResponse> AnswerAsync(QueryRequest request, CancellationToken ct = default);
}
