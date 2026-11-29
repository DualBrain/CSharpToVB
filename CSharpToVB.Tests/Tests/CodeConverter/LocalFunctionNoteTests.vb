' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' A local function becomes a lambda; the note to check it is only for the cases where that can behave differently.
    ''' </summary>
    Public Class LocalFunctionNoteTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode
        End Function

        <Fact>
        Public Shared Sub PlainLocalFunctionHasNoNote()
            Dim converted As String = Convert("class C { int M(int a) { int Twice(int x) => x * 2; return Twice(a); } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RecursiveLocalFunctionKeepsTheNote()
            Dim converted As String = Convert("class C { int M(int a) { int F(int x) => x <= 1 ? 1 : x * F(x - 1); return F(a); } }")
            Assert.Contains("TODO Check: Local function was replaced with Lambda", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionUsedBeforeItsDeclarationKeepsTheNote()
            Dim converted As String = Convert("class C { int M(int a) { return Twice(a); int Twice(int x) => x * 2; } }")
            Assert.Contains("TODO Check: Local function was replaced with Lambda", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
