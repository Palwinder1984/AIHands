using FaqBot.Api.Models;
using FaqBot.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json;
using Xunit;

namespace FaqBot.Tests;

/// <summary>Phase 4: Unit tests for EmbeddingService — no Ollama required (mocked).</summary>
public class EmbeddingServiceTests
{
    private readonly Mock<IOllamaService> _ollamaMock = new();
    private readonly EmbeddingService _sut;

    public EmbeddingServiceTests()
    {
        _sut = new EmbeddingService(_ollamaMock.Object, NullLogger<EmbeddingService>.Instance);
    }

    [Fact]
    public void CosineSimilarity_IdenticalVectors_ReturnsOne()
    {
        var v = new float[] { 1f, 0f, 0f };
        Assert.Equal(1f, _sut.CosineSimilarity(v, v), precision: 5);
    }

    [Fact]
    public void CosineSimilarity_OrthogonalVectors_ReturnsZero()
    {
        var a = new float[] { 1f, 0f, 0f };
        var b = new float[] { 0f, 1f, 0f };
        Assert.Equal(0f, _sut.CosineSimilarity(a, b), precision: 5);
    }

    [Fact]
    public void CosineSimilarity_OppositeVectors_ReturnsNegativeOne()
    {
        var a = new float[] { 1f, 0f };
        var b = new float[] { -1f, 0f };
        Assert.Equal(-1f, _sut.CosineSimilarity(a, b), precision: 5);
    }

    [Fact]
    public void CosineSimilarity_ZeroVector_ReturnsZero()
    {
        var a = new float[] { 0f, 0f };
        var b = new float[] { 1f, 1f };
        Assert.Equal(0f, _sut.CosineSimilarity(a, b), precision: 5);
    }

    [Fact]
    public void CosineSimilarity_DifferentLengths_Throws()
    {
        var a = new float[] { 1f, 0f };
        var b = new float[] { 1f, 0f, 0f };
        Assert.Throws<ArgumentException>(() => _sut.CosineSimilarity(a, b));
    }

    [Fact]
    public async Task FindTopMatches_ReturnsAboveThresholdSorted()
    {
        // Arrange: query embedding
        var queryVec = new float[] { 1f, 0f, 0f };
        _ollamaMock.Setup(o => o.GetEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(queryVec);

        // high match
        var faq1 = new FaqItem { Id = 1, Question = "Q1", Answer = "A1",
            EmbeddingJson = JsonSerializer.Serialize(new float[] { 0.98f, 0.2f, 0f }) };
        // low match (below threshold)
        var faq2 = new FaqItem { Id = 2, Question = "Q2", Answer = "A2",
            EmbeddingJson = JsonSerializer.Serialize(new float[] { 0f, 1f, 0f }) };
        // medium match
        var faq3 = new FaqItem { Id = 3, Question = "Q3", Answer = "A3",
            EmbeddingJson = JsonSerializer.Serialize(new float[] { 0.8f, 0.6f, 0f }) };

        // Act
        var results = await _sut.FindTopMatchesAsync("test", [faq1, faq2, faq3], topK: 2, threshold: 0.5f);

        // Assert: only faq1 and faq3 above threshold, sorted descending
        Assert.Equal(2, results.Count);
        Assert.Equal(1, results[0].Item.Id);
        Assert.Equal(3, results[1].Item.Id);
        Assert.True(results[0].Score > results[1].Score);
    }

    [Fact]
    public async Task FindTopMatches_SkipsFaqsWithNoEmbedding()
    {
        var queryVec = new float[] { 1f, 0f };
        _ollamaMock.Setup(o => o.GetEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(queryVec);

        var faqNoEmbed = new FaqItem { Id = 1, Question = "Q", Answer = "A", EmbeddingJson = null };
        var results = await _sut.FindTopMatchesAsync("test", [faqNoEmbed], topK: 5, threshold: 0f);

        Assert.Empty(results);
    }
}
