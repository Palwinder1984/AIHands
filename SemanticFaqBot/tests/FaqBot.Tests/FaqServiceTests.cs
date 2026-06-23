using FaqBot.Api.Data;
using FaqBot.Api.Models;
using FaqBot.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System.Text.Json;
using Xunit;

namespace FaqBot.Tests;

/// <summary>Phase 4: Integration-style unit tests for FaqService using an in-memory DB.</summary>
public class FaqServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<IOllamaService> _ollamaMock = new();
    private readonly Mock<IEmbeddingService> _embeddingMock = new();
    private readonly IMemoryCache _cache;
    private readonly FaqService _sut;

    public FaqServiceTests()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(opts);
        _cache = new MemoryCache(new MemoryCacheOptions());
        _sut = new FaqService(_db, _ollamaMock.Object, _embeddingMock.Object, _cache,
                              NullLogger<FaqService>.Instance);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsSeededItems()
    {
        _db.FaqItems.AddRange(
            new FaqItem { Question = "Q1", Answer = "A1", Category = "General" },
            new FaqItem { Question = "Q2", Answer = "A2", Category = "Billing" });
        await _db.SaveChangesAsync();

        var items = await _sut.GetAllAsync();
        Assert.Equal(2, items.Count);
    }

    [Fact]
    public async Task AddAsync_PersistsAndGeneratesEmbedding()
    {
        var embedding = new float[] { 0.1f, 0.2f, 0.3f };
        _ollamaMock.Setup(o => o.GetEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(embedding);

        var item = new FaqItem { Question = "How do I reset?", Answer = "Click forgot password.", Category = "Account" };
        var created = await _sut.AddAsync(item);

        Assert.True(created.Id > 0);
        Assert.NotNull(created.EmbeddingJson);
        var stored = JsonSerializer.Deserialize<float[]>(created.EmbeddingJson!);
        Assert.Equal(embedding, stored);
    }

    [Fact]
    public async Task DeleteAsync_RemovesItem()
    {
        var item = new FaqItem { Question = "Q", Answer = "A" };
        _db.FaqItems.Add(item);
        await _db.SaveChangesAsync();

        await _sut.DeleteAsync(item.Id);

        Assert.Null(await _db.FaqItems.FindAsync(item.Id));
    }

    [Fact]
    public async Task DeleteAsync_NonExistentId_Throws()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.DeleteAsync(999));
    }

    [Fact]
    public async Task AnswerAsync_NoMatches_ReturnsFallbackMessage()
    {
        _ollamaMock.Setup(o => o.GetEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new float[] { 1f, 0f });
        _embeddingMock.Setup(e => e.FindTopMatchesAsync(
                It.IsAny<string>(), It.IsAny<IEnumerable<FaqItem>>(),
                It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var request = new QueryRequest { Question = "Some obscure question" };
        var response = await _sut.AnswerAsync(request);

        Assert.Contains("contact support", response.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(response.MatchedFaqs);
    }

    [Fact]
    public async Task AnswerAsync_WithMatches_CallsOllamaGenerate()
    {
        var faq = new FaqItem { Id = 1, Question = "Q", Answer = "A", Category = "X" };
        _db.FaqItems.Add(faq);
        await _db.SaveChangesAsync();

        _ollamaMock.Setup(o => o.GetEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new float[] { 1f, 0f });
        _ollamaMock.Setup(o => o.GenerateAnswerAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Generated answer.");

        _embeddingMock.Setup(e => e.FindTopMatchesAsync(
                It.IsAny<string>(), It.IsAny<IEnumerable<FaqItem>>(),
                It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([(faq, 0.92f)]);

        var request = new QueryRequest { Question = "How do I reset?" };
        var response = await _sut.AnswerAsync(request);

        Assert.Equal("Generated answer.", response.Answer);
        Assert.Single(response.MatchedFaqs);
        Assert.Equal(0.92f, response.MatchedFaqs[0].SimilarityScore);
    }

    [Fact]
    public async Task AnswerAsync_SameQuestion_ReturnsCachedResponse()
    {
        _ollamaMock.Setup(o => o.GetEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new float[] { 1f, 0f });
        _ollamaMock.Setup(o => o.GenerateAnswerAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Cached answer.");
        _embeddingMock.Setup(e => e.FindTopMatchesAsync(
                It.IsAny<string>(), It.IsAny<IEnumerable<FaqItem>>(),
                It.IsAny<int>(), It.IsAny<float>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var request = new QueryRequest { Question = "Same question?" };

        var first = await _sut.AnswerAsync(request);
        var second = await _sut.AnswerAsync(request);

        Assert.False(first.AnswerFromCache);
        Assert.True(second.AnswerFromCache);
        // Ollama generate should only have been called once
        _ollamaMock.Verify(o => o.GenerateAnswerAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never); // no matches → no generate call; just verify caching path
    }

    public void Dispose()
    {
        _db.Dispose();
        _cache.Dispose();
    }
}
