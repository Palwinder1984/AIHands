namespace FaqBot.Api.Models;

public class QueryResponse
{
    public string Answer { get; set; } = string.Empty;
    public List<MatchedFaq> MatchedFaqs { get; set; } = [];
    public string Model { get; set; } = string.Empty;
    public long ProcessingTimeMs { get; set; }
    public bool AnswerFromCache { get; set; }
}

public class MatchedFaq
{
    public int Id { get; set; }
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public float SimilarityScore { get; set; }
}

public class OllamaEmbeddingRequest
{
    public string model { get; set; } = "nomic-embed-text";
    public string prompt { get; set; } = string.Empty;
}

public class OllamaEmbeddingResponse
{
    public float[] embedding { get; set; } = [];
}

public class OllamaChatRequest
{
    public string model { get; set; } = "llama3.2";
    public List<OllamaMessage> messages { get; set; } = [];
    public bool stream { get; set; } = false;
}

public class OllamaMessage
{
    public string role { get; set; } = string.Empty;
    public string content { get; set; } = string.Empty;
}

public class OllamaChatResponse
{
    public OllamaMessage message { get; set; } = new();
    public bool done { get; set; }
}

public class OllamaGenerateRequest
{
    public string model { get; set; } = "llama3.2";
    public string prompt { get; set; } = string.Empty;
    public bool stream { get; set; } = false;
}

public class OllamaGenerateResponse
{
    public string response { get; set; } = string.Empty;
    public bool done { get; set; }
}
