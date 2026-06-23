Imports System.Net.Http
Imports System.Text
Imports System.Text.Json

Namespace FaqBot.VbNet

    ''' <summary>
    ''' Phase 1 (VB.NET): Lightweight Ollama client demonstrating how to call
    ''' the local Ollama REST API from Visual Basic .NET.
    ''' </summary>
    Public Class OllamaClient
        Implements IDisposable

        Private ReadOnly _http As HttpClient
        Private ReadOnly _jsonOpts As JsonSerializerOptions

        Public Sub New(Optional baseUrl As String = "http://localhost:11434")
            _http = New HttpClient() With {
                .BaseAddress = New Uri(baseUrl),
                .Timeout = TimeSpan.FromSeconds(120)
            }
            _jsonOpts = New JsonSerializerOptions() With {
                .PropertyNameCaseInsensitive = True
            }
        End Sub

        ''' <summary>Request a text embedding vector from Ollama (nomic-embed-text model).</summary>
        Public Async Function GetEmbeddingAsync(
                text As String,
                Optional model As String = "nomic-embed-text",
                Optional ct As CancellationToken = Nothing) As Task(Of Single())

            Dim payload = New With {
                Key .model = model,
                Key .prompt = text
            }

            Dim json = JsonSerializer.Serialize(payload)
            Dim content As New StringContent(json, Encoding.UTF8, "application/json")
            Dim response = Await _http.PostAsync("/api/embeddings", content, ct)
            response.EnsureSuccessStatusCode()

            Dim body = Await response.Content.ReadAsStringAsync(ct)
            Dim result = JsonSerializer.Deserialize(Of EmbeddingResponse)(body, _jsonOpts)
            Return If(result?.Embedding, Array.Empty(Of Single)())
        End Function

        ''' <summary>Generate a chat completion using Ollama's /api/chat endpoint.</summary>
        Public Async Function ChatAsync(
                systemPrompt As String,
                userMessage As String,
                Optional model As String = "llama3.2",
                Optional ct As CancellationToken = Nothing) As Task(Of String)

            Dim payload = New With {
                Key .model = model,
                Key .stream = False,
                Key .messages = New Object() {
                    New With {Key .role = "system", Key .content = systemPrompt},
                    New With {Key .role = "user",   Key .content = userMessage}
                }
            }

            Dim json = JsonSerializer.Serialize(payload)
            Dim content As New StringContent(json, Encoding.UTF8, "application/json")
            Dim response = Await _http.PostAsync("/api/chat", content, ct)
            response.EnsureSuccessStatusCode()

            Dim body = Await response.Content.ReadAsStringAsync(ct)
            Dim result = JsonSerializer.Deserialize(Of ChatResponse)(body, _jsonOpts)
            Return result?.Message?.Content ?? String.Empty
        End Function

        ''' <summary>Simple health check against Ollama root endpoint.</summary>
        Public Async Function IsHealthyAsync(Optional ct As CancellationToken = Nothing) As Task(Of Boolean)
            Try
                Dim response = Await _http.GetAsync("/", ct)
                Return response.IsSuccessStatusCode
            Catch
                Return False
            End Try
        End Function

        Public Sub Dispose()
            _http.Dispose()
            GC.SuppressFinalize(Me)
        End Sub

        ' ── Inner DTOs ──────────────────────────────────────────────────────────

        Private Class EmbeddingResponse
            Public Property Embedding() As Single()
        End Class

        Private Class ChatResponse
            Public Property Message As ChatMessage
            Public Property Done As Boolean
        End Class

        Private Class ChatMessage
            Public Property Role As String = String.Empty
            Public Property Content As String = String.Empty
        End Class

    End Class

End Namespace
