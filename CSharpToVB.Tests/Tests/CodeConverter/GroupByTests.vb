' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' A query that groups into a name, and goes on with more clauses.
    ''' </summary>
    Public Class GroupByTests

        <Fact>
        Public Shared Sub GroupIntoContinuesOnTheNextLine()
            Dim code As String = "using System.Linq; using System.Collections.Generic; class L { public string Sku; public int Qty; } class C { object M(IEnumerable<L> ls) { return from l in ls where l.Qty > 0 group l by new { l.Sku, l.Qty } into g orderby g.Key.Sku select g.Key.Sku; } }"
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors)
            Assert.Contains("Into g = Group", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
