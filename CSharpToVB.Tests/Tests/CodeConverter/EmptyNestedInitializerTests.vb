' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' An empty nested collection initializer (Items = {}) adds nothing, so nothing is written for it.
    ''' </summary>
    Public Class EmptyNestedInitializerTests

        <Fact>
        Public Shared Sub EmptyNestedCollectionInitializerIsLeftOut()
            Dim code As String = "using System.Collections.Generic; class S { public int N; public IList<object> Converters { get; } = new List<object>(); } class C { S M() { return new S { N = 1, Converters = { } }; } }"
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain("From {}", result.ConvertedCode, StringComparison.Ordinal)
            Assert.DoesNotContain("Converters =", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains(".N = 1", result.ConvertedCode, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
        End Sub

    End Class

End Namespace
