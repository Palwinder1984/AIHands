using FaqBot.Api.Models;
using FaqBot.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FaqBot.Api.Controllers;

/// <summary>Phase 1–4: Main API surface for the Semantic FAQ Bot.</summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class FaqController(IFaqService faqService, IOllamaService ollamaService) : ControllerBase
{
    // ── Health ────────────────────────────────────────────────────────────────

    /// <summary>Health check — verifies API and Ollama connectivity.</summary>
    [HttpGet("health")]
    [ProducesResponseType(200)]
    [ProducesResponseType(503)]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        var ollamaOk = await ollamaService.IsHealthyAsync(ct);
        return ollamaOk
            ? Ok(new { status = "healthy", ollama = "connected", timestamp = DateTime.UtcNow })
            : StatusCode(503, new { status = "degraded", ollama = "unreachable" });
    }

    // ── Query (main semantic search + generation) ─────────────────────────────

    /// <summary>Submit a question; returns a semantically matched and AI-synthesized answer.</summary>
    [HttpPost("query")]
    [EnableRateLimiting("fixed")]
    [ProducesResponseType(typeof(QueryResponse), 200)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<QueryResponse>> Query(
        [FromBody] QueryRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var result = await faqService.AnswerAsync(request, ct);
        return Ok(result);
    }

    // ── CRUD ──────────────────────────────────────────────────────────────────

    /// <summary>List all FAQ items.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<FaqItem>), 200)]
    public async Task<ActionResult<List<FaqItem>>> GetAll(CancellationToken ct) =>
        Ok(await faqService.GetAllAsync(ct));

    /// <summary>Get a single FAQ item by ID.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(FaqItem), 200)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<FaqItem>> GetById(int id, CancellationToken ct)
    {
        var item = await faqService.GetByIdAsync(id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    /// <summary>Add a new FAQ item (embedding is auto-generated).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(FaqItem), 201)]
    [ProducesResponseType(400)]
    public async Task<ActionResult<FaqItem>> Create([FromBody] FaqItem item, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var created = await faqService.AddAsync(item, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Update an existing FAQ item (embedding is regenerated).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(FaqItem), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    public async Task<ActionResult<FaqItem>> Update(int id, [FromBody] FaqItem item, CancellationToken ct)
    {
        if (id != item.Id) return BadRequest("Route id does not match body id.");
        try
        {
            var updated = await faqService.UpdateAsync(item, ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>Delete a FAQ item.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        try
        {
            await faqService.DeleteAsync(id, ct);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>Trigger embedding regeneration for all FAQ items that are missing one.</summary>
    [HttpPost("embeddings/generate")]
    [ProducesResponseType(200)]
    public async Task<IActionResult> GenerateEmbeddings(CancellationToken ct)
    {
        await faqService.EnsureEmbeddingsAsync(ct);
        return Ok(new { message = "Embeddings generated successfully." });
    }
}
