Imports System.Text.Json

Namespace FaqBot.VbNet

    ''' <summary>
    ''' Phase 2 (VB.NET): Cosine similarity search and FAQ matching — same algorithm
    ''' as the C# EmbeddingService, written idiomatically in VB.NET for teams
    ''' that prefer it.
    ''' </summary>
    Public Class SemanticSearch

        Private ReadOnly _client As OllamaClient

        Public Sub New(client As OllamaClient)
            _client = client
        End Sub

        ''' <summary>Compute cosine similarity between two equal-length vectors.</summary>
        Public Function CosineSimilarity(a As Single(), b As Single()) As Single
            If a.Length <> b.Length Then
                Throw New ArgumentException("Vectors must be the same length.")
            End If

            Dim dot As Single = 0
            Dim normA As Single = 0
            Dim normB As Single = 0

            For i As Integer = 0 To a.Length - 1
                dot   += a(i) * b(i)
                normA += a(i) * a(i)
                normB += b(i) * b(i)
            Next

            If normA = 0 OrElse normB = 0 Then Return 0

            Return dot / (CSng(Math.Sqrt(normA)) * CSng(Math.Sqrt(normB)))
        End Function

        ''' <summary>
        ''' Find the top-K FAQ items most semantically similar to the query.
        ''' Each FaqItem must have its EmbeddingJson property populated.
        ''' </summary>
        Public Async Function FindTopMatchesAsync(
                query As String,
                faqs As IEnumerable(Of FaqItem),
                Optional topK As Integer = 3,
                Optional threshold As Single = 0.5F,
                Optional ct As CancellationToken = Nothing) As Task(Of List(Of (Item As FaqItem, Score As Single)))

            Dim queryEmbedding = Await _client.GetEmbeddingAsync(query, ct:=ct)
            Dim results As New List(Of (Item As FaqItem, Score As Single))()

            For Each faq In faqs
                If String.IsNullOrEmpty(faq.EmbeddingJson) Then Continue For

                Dim faqEmbedding = JsonSerializer.Deserialize(Of Single())(faq.EmbeddingJson)
                If faqEmbedding Is Nothing Then Continue For

                Dim score = CosineSimilarity(queryEmbedding, faqEmbedding)
                If score >= threshold Then
                    results.Add((faq, score))
                End If
            Next

            Return results.OrderByDescending(Function(r) r.Score).Take(topK).ToList()
        End Function

        ''' <summary>
        ''' Full semantic Q&amp;A pipeline: embed query → find matches → generate answer.
        ''' </summary>
        Public Async Function AnswerAsync(
                question As String,
                faqs As IEnumerable(Of FaqItem),
                Optional model As String = "llama3.2",
                Optional topK As Integer = 3,
                Optional threshold As Single = 0.5F,
                Optional ct As CancellationToken = Nothing) As Task(Of String)

            Dim matches = Await FindTopMatchesAsync(question, faqs, topK, threshold, ct)

            If matches.Count = 0 Then
                Return "I could not find a relevant answer. Please contact support."
            End If

            Dim context = String.Join(Environment.NewLine & Environment.NewLine,
                matches.Select(Function(m, i)
                    Return $"FAQ {i + 1}:{Environment.NewLine}Q: {m.Item.Question}{Environment.NewLine}A: {m.Item.Answer}"
                End Function))

            Dim systemPrompt =
                "You are a helpful customer support assistant. Answer only using the FAQ context below. " &
                "Be concise and friendly. If the context is insufficient, say so."

            Dim userPrompt =
                $"Context:{Environment.NewLine}{context}{Environment.NewLine}{Environment.NewLine}" &
                $"Question: {question}"

            Return Await _client.ChatAsync(systemPrompt, userPrompt, model, ct)
        End Function

    End Class

End Namespace
