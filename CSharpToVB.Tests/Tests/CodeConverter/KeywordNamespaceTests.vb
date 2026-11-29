' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' A namespace segment that is a Visual Basic keyword (Lib) is written in brackets.
    ''' </summary>
    Public Class KeywordNamespaceTests

        <Fact>
        Public Shared Sub KeywordNamespaceSegments()
            Dim code As String = "using Lib.Logging; using static Lib.Logging.Log; namespace Lib.Logging { public static class Log { public static void Write() { } } } namespace App { class C { void M() { Lib.Logging.Log.Write(); Lib.Logging.Log l = null; } } }"
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
        End Sub

    End Class

End Namespace
