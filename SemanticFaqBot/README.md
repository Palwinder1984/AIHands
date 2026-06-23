# AI-Powered Semantic FAQ Bot

A production-ready FAQ chatbot built with **ASP.NET Core 8 Web API** (C#) and **VB.NET**, using **Ollama** for fully local LLM inference — no cloud API keys required.

---

## Architecture

```
User Question
     │
     ▼
┌─────────────────────────────────────────────────────────┐
│  POST /api/faq/query                                    │
│                                                         │
│  1. Embed question   →  Ollama (nomic-embed-text)       │
│  2. Cosine search    →  In-memory FAQ vectors           │
│  3. Build context    →  Top-K matching FAQs             │
│  4. Generate answer  →  Ollama (llama3.2)               │
│  5. Cache response   →  MemoryCache / Redis             │
└─────────────────────────────────────────────────────────┘
     │
     ▼
AI-synthesized answer + matched FAQs + similarity scores
```

---

## Project Structure

```
SemanticFaqBot/
├── src/
│   ├── FaqBot.Api/              ← C# ASP.NET Core 8 Web API
│   │   ├── Controllers/
│   │   │   └── FaqController.cs         # REST endpoints
│   │   ├── Models/
│   │   │   ├── FaqItem.cs               # EF Core entity
│   │   │   ├── QueryRequest.cs          # Input model
│   │   │   └── QueryResponse.cs         # Output + Ollama DTOs
│   │   ├── Services/
│   │   │   ├── OllamaService.cs         # Ollama HTTP client
│   │   │   ├── EmbeddingService.cs      # Cosine similarity search
│   │   │   └── FaqService.cs            # Orchestrator
│   │   ├── Data/
│   │   │   ├── AppDbContext.cs          # EF Core context
│   │   │   └── faqs.json               # Seed data (15 FAQs)
│   │   ├── Middleware/
│   │   │   └── ErrorHandlingMiddleware.cs  # RFC 7807 error handler
│   │   └── Program.cs                  # DI, Swagger, rate limiting
│   └── FaqBot.VbNet/            ← VB.NET companion library
│       ├── OllamaClient.vb              # VB Ollama HTTP client
│       ├── SemanticSearch.vb            # VB cosine search + Q&A
│       └── FaqItem.vb                   # VB model classes
└── tests/
    └── FaqBot.Tests/            ← xUnit + Moq unit tests
        ├── EmbeddingServiceTests.cs     # Cosine similarity tests
        └── FaqServiceTests.cs           # Service layer tests
```

---

## Phases

### Phase 1 — Foundations
- ASP.NET Core 8 Web API with Swagger
- JSON-based FAQ seed data (`faqs.json`)
- Ollama API client (`OllamaService`)
- In-Memory DB fallback (zero-config dev)

### Phase 2 — AI Integration
- Text embeddings via `nomic-embed-text` model
- Cosine similarity semantic search (`EmbeddingService`)
- RAG-style answer generation via `llama3.2`
- Similarity score threshold + top-K ranking

### Phase 3 — Scale
- EF Core with SQL Server (swap-able to any provider)
- L1 cache: `IMemoryCache` (10-minute FAQ list, 5-minute answers, 1-hour embeddings)
- L2 cache: Redis (optional, wired via connection string)
- Automatic embedding generation on startup

### Phase 4 — Production Ready
- Global RFC 7807 error handling middleware
- Serilog structured logging (console + rolling file)
- Rate limiting (20 req/min on `/query`)
- xUnit + Moq unit tests with in-memory DB
- Docker + docker-compose (API + SQL + Redis + Ollama)

---

## Quick Start

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Ollama](https://ollama.ai) running locally

```bash
# Pull required models
ollama pull nomic-embed-text
ollama pull llama3.2
```

### Run (dev — in-memory DB, no SQL Server needed)

```bash
cd SemanticFaqBot
dotnet run --project src/FaqBot.Api
```

Open Swagger UI: http://localhost:5000/swagger

### Run with Docker (full stack)

```bash
docker-compose up -d

# Pull models into the Ollama container
docker exec faqbot-ollama ollama pull nomic-embed-text
docker exec faqbot-ollama ollama pull llama3.2
```

---

## API Reference

| Method | Endpoint | Description |
|--------|----------|-------------|
| `GET` | `/api/faq/health` | Health check (API + Ollama) |
| `POST` | `/api/faq/query` | Semantic question answering |
| `GET` | `/api/faq` | List all FAQ items |
| `GET` | `/api/faq/{id}` | Get FAQ by ID |
| `POST` | `/api/faq` | Add new FAQ (auto-embeds) |
| `PUT` | `/api/faq/{id}` | Update FAQ (re-embeds) |
| `DELETE` | `/api/faq/{id}` | Delete FAQ |
| `POST` | `/api/faq/embeddings/generate` | Regenerate missing embeddings |

### Example: Ask a question

```http
POST /api/faq/query
Content-Type: application/json

{
  "question": "How do I reset my password?",
  "topK": 3,
  "similarityThreshold": 0.5,
  "model": "llama3.2"
}
```

**Response:**
```json
{
  "answer": "To reset your password, click 'Forgot Password' on the login page...",
  "matchedFaqs": [
    {
      "id": 1,
      "question": "How do I reset my password?",
      "answer": "...",
      "category": "Account",
      "similarityScore": 0.9873
    }
  ],
  "model": "llama3.2",
  "processingTimeMs": 1240,
  "answerFromCache": false
}
```

---

## Configuration

Edit `appsettings.json` or set environment variables:

| Key | Default | Description |
|-----|---------|-------------|
| `Ollama:BaseUrl` | `http://localhost:11434` | Ollama server URL |
| `Ollama:EmbeddingModel` | `nomic-embed-text` | Embedding model |
| `Ollama:DefaultChatModel` | `llama3.2` | Chat/generation model |
| `ConnectionStrings:DefaultConnection` | *(empty = in-memory)* | SQL Server connection |
| `ConnectionStrings:Redis` | *(empty = disabled)* | Redis connection |

---

## Running Tests

```bash
dotnet test tests/FaqBot.Tests
```

Tests use an in-memory database and mocked Ollama — no external dependencies.

---

## Using the VB.NET Library

```vb
Imports FaqBot.VbNet

' Create client
Using client = New OllamaClient("http://localhost:11434")
    Dim search = New SemanticSearch(client)

    ' Load your FAQs (with EmbeddingJson populated)
    Dim faqs = LoadFaqsFromDatabase()

    ' Ask a question
    Dim answer = Await search.AnswerAsync(
        question:="How do I cancel my subscription?",
        faqs:=faqs,
        model:="llama3.2")

    Console.WriteLine(answer)
End Using
```

---

## Supported Models

Any model available via Ollama works. Recommended:

| Purpose | Model | Command |
|---------|-------|---------|
| Embeddings | `nomic-embed-text` | `ollama pull nomic-embed-text` |
| Chat (fast) | `llama3.2` | `ollama pull llama3.2` |
| Chat (quality) | `llama3.1:8b` | `ollama pull llama3.1:8b` |
| Code-focused | `codellama` | `ollama pull codellama` |
