' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' Forms found converting a real project that used to fail or to produce Visual Basic that does not compile.
    ''' </summary>
    Public Class SyntaxGapTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success, String.Join(vbLf, result.Exceptions.Select(Function(e As Exception) e.Message)))
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        <Fact>
        Public Shared Sub ArrayOfNullableArraysIsAJaggedArray()
            Dim converted As String = Convert("class C { char[]?[] blocks = new char[]?[8]; }")
            Assert.Contains("Char()()", converted, StringComparison.Ordinal)
            Assert.Contains("New Char(7)() {}", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalNamedLikeAVbTypeKeywordCanBeReturned()
            Dim converted As String = Convert("class C { System.DateTime M() { var date = System.DateTime.Now; return date; } }")
            Assert.Contains("Return [date]", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NewWithItsTypeOnTheNextLinesStaysOnOneLine()
            Dim converted As String = Convert("class C { void M() { var sb = new 
    System.Text
    .StringBuilder(); } }")
            Assert.Matches("As New \S*StringBuilder", converted)
        End Sub

        <Fact>
        Public Shared Sub ReadonlyStructAfterAMethodKeepsItsDeclarationTogether()
            Dim converted As String = Convert("class C {
    void M() { }

    readonly struct S { readonly int x; }
}")
            Assert.Contains("Private ReadOnly Structure S", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DirectiveWhoseOtherHalfWasDroppedIsNotLeftBehind()
            Dim converted As String = Convert("interface I
{
    int M()
#if NET6_0_OR_GREATER
    { return 1; }
#else
    ;
#endif
}")
            Assert.DoesNotContain("#End If", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RangeOnASpanIsASlice()
            Dim converted As String = Convert("using System;
class C
{
    void M(Span<char> s, ReadOnlySpan<byte> b, int n)
    {
        var a = s[2..5];
        var c = b[n..];
        var d = s[..^1];
        var e = s[1..^2];
    }
}")
            Assert.DoesNotContain("does not support Range", converted, StringComparison.Ordinal)
            Assert.Contains("s.Slice(2, 3)", converted, StringComparison.Ordinal)
            Assert.Contains("b.Slice(n)", converted, StringComparison.Ordinal)
            Assert.Contains("s.Slice(0, s.Length - 1)", converted, StringComparison.Ordinal)
            Assert.Contains("s.Slice(1, s.Length - 2 - 1)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub YieldedObjectInitializerOfAnAsyncIteratorStaysOnOneLine()
            Dim converted As String = Convert("using System.Collections.Generic;
using System.Threading.Tasks;
class R { public string Name; public int? NullId; }
class C
{
    static async IAsyncEnumerable<R> Get(int c)
    {
        for (int i = 0; i < c; i++)
        {
            await Task.Yield();
            yield return new R
            {
                Name = ""Hi"" + i,
                NullId = i % 2 == 1 ? i : (int?)null,
            };
        }
    }
}")
            Assert.Contains("YieldAsync(New R With {.Name =", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
