' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' An assignment used as a value (if ((n = Read()) != 0), a = b = 0) is written as the assignment, then its use, as one would by hand.
    ''' </summary>
    Public Class InlineAssignTests

        <Fact>
        Public Shared Sub AssignmentInAnIfConditionComesFirst()
            Dim code As String = "using System; using System.IO; class C { void M(Stream stream, byte[] buffer, int wanted) { int read; if ((read = stream.Read(buffer, 0, wanted)) != wanted) { throw new Exception(""short: "" + read); } } }"
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain("__InlineAssignHelper", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("read = stream1.Read(buffer, 0, wanted)", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("If read <> wanted Then", result.ConvertedCode, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
        End Sub

        <Fact>
        Public Shared Sub ChainedAssignmentIsTwoAssignments()
            Dim code As String = "class C { int _width, _height; void M() { _width = _height = -1; } }"
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain("__InlineAssignHelper", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("_height = -1", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("_width = _height", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub WhileConditionAssignmentBecomesDoLoop()
            Dim code As String = "using System.IO; class C { void M(TextReader reader) { string line; int n = 0; while ((line = reader.ReadLine()) != null) { if (line.Length == 0) continue; if (line == ""x"") break; n++; } } }"
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain("__InlineAssignHelper", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("line = reader.ReadLine()", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("If line Is Nothing Then Exit Do", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("Continue Do", result.ConvertedCode, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
        End Sub

        <Fact>
        Public Shared Sub DoWhileConditionAssignmentComesAfterTheBody()
            Dim code As String = "using System.IO; class C { void M(TextReader reader) { string line = null; int n = 0; do { n++; } while ((line = reader.ReadLine()) != null); } }"
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain("__InlineAssignHelper", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("Loop While line IsNot Nothing", result.ConvertedCode, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
        End Sub

    End Class

End Namespace
