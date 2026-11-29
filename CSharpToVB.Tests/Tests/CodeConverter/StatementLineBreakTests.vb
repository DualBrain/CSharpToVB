' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' C# with a body on the line of its declaration still gives Visual Basic with a line for each statement.
    ''' </summary>
    Public Class StatementLineBreakTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        <Fact>
        Public Shared Sub DestructorOnOneLineBecomesFinalizeWithItsStatementBelow()
            Dim converted As String = Convert("class R { ~R() { System.Console.WriteLine(""x""); } }")
            Assert.Contains("Protected Overrides Sub Finalize()" & vbLf, converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Finalize() Console", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub BlockOnOneLineKeepsItsStatementsOnTheirOwnLines()
            Dim converted As String = Convert("class C { int M() { int x = 1; { int y = 2; x += y; } return x; } }")
            Assert.DoesNotContain("Then Dim", converted, StringComparison.Ordinal)
            Assert.Contains("End If" & vbLf, converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionOnOneLineIsFollowedByALine()
            Dim converted As String = Convert("class C { int S(int[] v) { int Sq(int x) => x * x; int t = 0; foreach (var i in v) t += Sq(i); return t; } }")
            Assert.DoesNotContain("End Function Dim", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EventAccessorsOnOneLineHaveTheirBodyBelow()
            Dim converted As String = Convert("using System; class S { EventHandler _c; public event EventHandler C { add { _c += value; } remove { _c -= value; } } }")
            Assert.DoesNotContain("As Object, e As EventArgs) _", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("AddHandler(value As EventHandler) _", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub TypesOnOneLineAreOnSeparateLines()
            Dim converted As String = Convert("public struct V { public int N; } public static class U { public static int F() { return 1; } }")
            Assert.DoesNotContain("End Structure Public", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub StatementsThatAreAlreadyOnSeparateLinesAreNotChanged()
            Dim converted As String = Convert("class C
{
    void M()
    {
        int a = 1;
        int b = 2;
    }
}
")
            Assert.DoesNotContain(vbLf & vbLf & vbLf, converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ForEachDeconstructionOfAnUnresolvedTypeIsTakenAsATuple()
            ' Missing is not defined: the element type of the loop cannot be found
            Dim converted As String = Convert("class C { Missing _items; void M() { foreach (var (a, b) in _items) { System.Console.WriteLine(a); } } }")
            Assert.Contains("For Each", converted, StringComparison.Ordinal)
            Assert.Contains("Item1", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub PointerPropertyIsAnIntPtr()
            Dim converted As String = Convert("unsafe struct S { public int* P { get { return null; } } }")
            Assert.Contains("As IntPtr", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CommentsInAMultiLineConditionDoNotLeaveABlankLine()
            Dim converted As String = Convert("class C
{
    int F(int i)
    {
        var q = i > 0 // cond
            ? 1 // yes
            : 2; // no
        return q;
    }
}
")
            Assert.DoesNotContain("' yes" & vbLf & vbLf, converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub StatementThatStartsWithAParenthesisIsACall()
            Dim converted As String = Convert("static class X { public static void Times(this int n, System.Action<int> a) { } }
class C { void M() { 5.Times(i => System.Console.WriteLine(i)); } }")
            Assert.Contains("Call (5).Times", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub UsingGlobalAliasStartsFromTheRoot()
            Dim converted As String = Convert("using global::System.Text;
class C { }")
            Assert.Contains("Imports System.Text", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Imports Global", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
