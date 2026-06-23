using FaqBot.Api.Data;
using FaqBot.Api.Middleware;
using FaqBot.Api.Models;
using FaqBot.Api.Services;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Text.Json;
using System.Threading.RateLimiting;

// ── Phase 4: Serilog bootstrap ───────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/faqbot-.log", rollingInterval: RollingInterval.Day)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((ctx, cfg) =>
        cfg.ReadFrom.Configuration(ctx.Configuration)
           .WriteTo.Console()
           .WriteTo.File("logs/faqbot-.log", rollingInterval: RollingInterval.Day));

    // ── Services ─────────────────────────────────────────────────────────────

    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new()
        {
            Title = "Semantic FAQ Bot API",
            Version = "v1",
            Description = "AI-powered FAQ bot using Ollama for local LLM inference and semantic search."
        });
        var xmlFile = Path.Combine(AppContext.BaseDirectory, "FaqBot.Api.xml");
        if (File.Exists(xmlFile)) c.IncludeXmlComments(xmlFile);
    });

    // Phase 3: EF Core — uses SQL Server by default; swap to Sqlite for local dev
    builder.Services.AddDbContext<AppDbContext>(opts =>
    {
        var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrEmpty(connStr))
            opts.UseInMemoryDatabase("FaqBotDev");   // fallback for zero-config dev
        else
            opts.UseSqlServer(connStr);
    });

    // Phase 3: Memory cache (L1); Redis wired in via config for L2
    builder.Services.AddMemoryCache();
    var redisConn = builder.Configuration.GetConnectionString("Redis");
    if (!string.IsNullOrEmpty(redisConn))
        builder.Services.AddStackExchangeRedisCache(o => o.Configuration = redisConn);

    // Phase 1: Ollama HTTP client
    builder.Services.AddHttpClient<IOllamaService, OllamaService>(client =>
    {
        var baseUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434";
        client.BaseAddress = new Uri(baseUrl);
        client.Timeout = TimeSpan.FromSeconds(120); // LLM calls can be slow
    });

    // Phase 2: App services
    builder.Services.AddScoped<IEmbeddingService, EmbeddingService>();
    builder.Services.AddScoped<IFaqService, FaqService>();

    // Phase 4: Rate limiting — protect the /query endpoint from abuse
    builder.Services.AddRateLimiter(opts =>
    {
        opts.AddFixedWindowLimiter("fixed", o =>
        {
            o.PermitLimit = 20;
            o.Window = TimeSpan.FromMinutes(1);
            o.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
            o.QueueLimit = 5;
        });
        opts.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    });

    // ── Build ─────────────────────────────────────────────────────────────────

    var app = builder.Build();

    // Phase 4: Global error handler
    app.UseMiddleware<ErrorHandlingMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Semantic FAQ Bot v1"));
    }

    app.UseSerilogRequestLogging();
    app.UseHttpsRedirection();
    app.UseRateLimiter();
    app.UseAuthorization();
    app.MapControllers();

    // ── Phase 3: DB seed and embedding bootstrap ──────────────────────────────
    await SeedDatabaseAsync(app);

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application failed to start.");
}
finally
{
    Log.CloseAndFlush();
}

// ── Seeder ────────────────────────────────────────────────────────────────────

static async Task SeedDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    await db.Database.EnsureCreatedAsync();

    if (!await db.FaqItems.AnyAsync())
    {
        logger.LogInformation("Seeding FAQ database from faqs.json…");
        var jsonPath = Path.Combine(AppContext.BaseDirectory, "Data", "faqs.json");
        if (!File.Exists(jsonPath))
        {
            logger.LogWarning("faqs.json not found at {Path}", jsonPath);
            return;
        }

        var json = await File.ReadAllTextAsync(jsonPath);
        var faqs = JsonSerializer.Deserialize<List<FaqItem>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? [];

        // Reset IDs so the DB assigns them
        foreach (var faq in faqs) faq.Id = 0;

        db.FaqItems.AddRange(faqs);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} FAQ items.", faqs.Count);

        // Generate embeddings for all seeded items (requires Ollama to be running)
        try
        {
            var faqService = scope.ServiceProvider.GetRequiredService<IFaqService>();
            await faqService.EnsureEmbeddingsAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not generate embeddings during seed (Ollama may not be running). " +
                "Run POST /api/faq/embeddings/generate after starting Ollama.");
        }
    }
}
