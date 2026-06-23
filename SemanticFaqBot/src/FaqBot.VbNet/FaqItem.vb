Namespace FaqBot.VbNet

    ''' <summary>VB.NET mirror of the C# FaqItem model.</summary>
    Public Class FaqItem
        Public Property Id As Integer
        Public Property Question As String = String.Empty
        Public Property Answer As String = String.Empty
        Public Property Category As String = String.Empty
        Public Property EmbeddingJson As String = String.Empty
    End Class

    Public Class QueryRequest
        Public Property Question As String = String.Empty
        Public Property TopK As Integer = 3
        Public Property SimilarityThreshold As Single = 0.5F
        Public Property Model As String = "llama3.2"
    End Class

    Public Class QueryResponse
        Public Property Answer As String = String.Empty
        Public Property MatchedFaqs As List(Of MatchedFaq) = New List(Of MatchedFaq)()
        Public Property Model As String = String.Empty
        Public Property ProcessingTimeMs As Long
        Public Property AnswerFromCache As Boolean
    End Class

    Public Class MatchedFaq
        Public Property Id As Integer
        Public Property Question As String = String.Empty
        Public Property Answer As String = String.Empty
        Public Property Category As String = String.Empty
        Public Property SimilarityScore As Single
    End Class

End Namespace
