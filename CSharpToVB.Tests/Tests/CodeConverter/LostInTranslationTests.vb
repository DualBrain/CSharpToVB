' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' Things the converted Rune.cs of Markdig lost or changed: each of these compiled, and did the wrong thing.
    ''' </summary>
    Public Class LostInTranslationTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(False, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
            Return result.ConvertedCode
        End Function

        <Fact>
        Public Shared Sub ParameterNamedValueDoesNotHideTheFieldCalledUnderscoreValue()
            Dim vb As String = Convert("struct R { private readonly uint _value; public R(uint value) { _value = value; } }")
            ' _value = _value would assign the parameter to itself
            Assert.DoesNotContain("_value = _value" & vbCrLf, vb & vbCrLf, StringComparison.Ordinal)
            Assert.Contains("_value = _value1", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub IsWithAnEnumMemberIsAComparison()
            Dim vb As String = Convert("using System; class C { bool M(StringComparison c) { return c is StringComparison.Ordinal; } }")
            Assert.Contains("Return c1 = StringComparison.Ordinal", vb, StringComparison.Ordinal)
            Assert.DoesNotContain("Return True", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CollectionExpressionForAReadOnlySpanIsAnArray()
            Dim vb As String = Convert("using System; class C { static ReadOnlySpan<byte> Info => [1, 2, 3]; }")
            Assert.Contains("New Byte() {1, 2, 3}", vb, StringComparison.Ordinal)
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DirectiveInTheMiddleOfAReturnGivesBothBranches()
            Dim vb As String = Convert("class C { bool M(int v) {
        return v > 3 &&
#if FOO
            v > 10;
#else
            v < 100;
#endif
    } }")
            Assert.Contains("#If FOO", vb, StringComparison.Ordinal)
            Assert.Contains("v > 10", vb, StringComparison.Ordinal)
            Assert.Contains("v < 100", vb, StringComparison.Ordinal)
            Assert.DoesNotContain("does not allow", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DirectiveAmongTheModifiersOfAStructGivesBothDeclarations()
            Dim code As String = "namespace N {
    [System.Serializable]
#if SYSTEM_PRIVATE_CORELIB
    public
#else
    internal
#endif
    readonly struct Rune { }
}"
            Dim request As New ConvertRequest(False, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequestWithVariants(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim vb As String = result.ConvertedCode
            Assert.Contains("Public ReadOnly Structure Rune", vb, StringComparison.Ordinal)
            Assert.Contains("Friend ReadOnly Structure Rune", vb, StringComparison.Ordinal)
            Assert.Contains("#If SYSTEM_PRIVATE_CORELIB", vb, StringComparison.Ordinal)
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(vb).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & vb)
        End Sub

        <Fact>
        Public Shared Sub CommentLinesInTheMiddleOfAConditionAreAboveTheIf()
            Dim vb As String = Convert("using System; class C { string BaseUrl; void M(string content) {
        if (BaseUrl != null
            // According to
            // this is the proper way:
            && Uri.TryCreate(content, UriKind.RelativeOrAbsolute, out var u) && !u.IsAbsoluteUri)
        { content = u.ToString(); } } }")
            Assert.Contains("' According to", vb, StringComparison.Ordinal)
            Assert.Contains("' this is the proper way:", vb, StringComparison.Ordinal)
            Assert.Contains("If BaseUrl IsNot Nothing AndAlso Uri.TryCreate", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CallsAfterACommentInsideArgumentsAreOnOneLine()
            Dim vb As String = Convert("class B { public B A() => this; public B C() => this; public int Build() => 1; }
class K { int M(B b) {
    return M2(b
        .A()
        //.Skipped()
        .C().Build());
}
int M2(int a) => a; }")
            Assert.Contains(".A().C().Build()", vb, StringComparison.Ordinal)
            Assert.Contains("'.Skipped()", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub StaticGenericLocalFunctionIsAMethodWithoutStrayModifierTrivia()
            Dim vb As String = Convert("using System; class C {
    void M() {
        int x = 1;

        Test(x);

        static void Test<T>(T iterator) where T : IComparable { iterator.CompareTo(iterator); }
    } }")
            Assert.Contains("Private Sub Test(Of T As IComparable)", vb, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
