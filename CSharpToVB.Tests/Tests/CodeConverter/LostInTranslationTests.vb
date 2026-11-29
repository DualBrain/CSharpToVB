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

        <Fact>
        Public Shared Sub BranchesFromAnotherPassGoToTheirOwnGroups()
            ' The first group has no #else, so a conversion without CORELIB leaves it out: counting the groups that are alike
            ' would put the body of the first into the second.
            Dim code As String = "class C {
#if CORELIB
    int OnlyCorelib() { return 1; }
#endif
    int Second() {
#if CORELIB
        return 2;
#else
        return 22;
#endif
    }
    bool Third(int v) {
        return v > 0 &&
#if CORELIB
            v > 3;
#else
            v > 4;
#endif
    }
}"
            Dim request As New ConvertRequest(False, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequestWithVariants(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim vb As String = result.ConvertedCode
            Assert.DoesNotContain("TODO: inactive branch", vb, StringComparison.Ordinal)
            Assert.DoesNotContain("@dvg", vb, StringComparison.Ordinal)
            Dim second As String = vb.Substring(vb.IndexOf("Function Second", StringComparison.Ordinal), vb.IndexOf("Function Third", StringComparison.Ordinal) - vb.IndexOf("Function Second", StringComparison.Ordinal))
            Assert.Contains("Return 2", second, StringComparison.Ordinal)
            Assert.Contains("Return 22", second, StringComparison.Ordinal)
            Assert.DoesNotContain("Return 1", second, StringComparison.Ordinal)
            Dim third As String = vb.Substring(vb.IndexOf("Function Third", StringComparison.Ordinal))
            Assert.Contains("v > 3", third, StringComparison.Ordinal)
            Assert.Contains("v > 4", third, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(vb).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & vb)
        End Sub

        <Fact>
        Public Shared Sub UnsignedMathWrapsAroundWithoutTheOption()
            Dim vb As String = Convert("struct R {
    uint G(uint x) { return x - 'A'; }
    bool IsLetter(uint v) { return ((v - 'A') & ~0x20u) <= 25; }
    uint F(int v) { return (uint)v; }
    uint Sum(uint a, uint b) { return a + b; }
    uint Next(uint a) { return a + 1; }
    byte Low(int v) { return (byte)(v & 0xFF); }
    int Top(uint v) { return (int)v; }
}")
            ' below zero is a large number in C#, an OverflowException in VB
            Assert.Contains("CUInt((CLng(x) - (AscW(""A""c))) And &HFFFFFFFFL)", vb, StringComparison.Ordinal)
            Assert.Contains("CUInt((CLng(v) - (AscW(""A""c))) And &HFFFFFFFFL)", vb, StringComparison.Ordinal)
            Assert.Contains("CUInt((CLng(v) And &HFFFFFFFFL))", vb, StringComparison.Ordinal)
            Assert.Contains("CUInt((CLng(a) + b) And &HFFFFFFFFL)", vb, StringComparison.Ordinal)
            ' a small constant is added without the mask, and a value that fits is cast as it is
            Assert.Contains("Return a + 1UI", vb, StringComparison.Ordinal)
            Assert.Contains("CByte((v And &HFF))", vb, StringComparison.Ordinal)
        End Sub

        Private Shared Function ConvertWithProject(code As String, ParamArray otherFiles() As String) As String
            Dim trees As New List(Of Microsoft.CodeAnalysis.SyntaxTree) From {Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code)}
            trees.AddRange(otherFiles.Select(Function(f As String) Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(f)))
            Dim request As New ConvertRequest(False, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code, .DesignerWirings = DesignerWirings.FromTrees(trees)}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Return ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing).ConvertedCode
        End Function

        <Fact>
        Public Shared Sub CharArgumentsToNumberParametersOfAnotherFileAreNumbers()
            Dim vb As String = ConvertWithProject("struct R {
    uint _v;
    bool D() => U.InRange(_v, '0', '9');
    bool E(char c) => U.InRange(_v, c, 'z');
}", "static class U { public static bool InRange(uint v, uint lo, uint hi) => v - lo <= hi - lo; }")
            Assert.Contains("U.InRange(_v, AscW(""0""c), AscW(""9""c))", vb, StringComparison.Ordinal)
            Assert.Contains("U.InRange(_v, CUInt(AscW(c)), AscW(""z""c))", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CharArgumentsStayWhenTheOverloadsDisagree()
            Dim vb As String = ConvertWithProject("class R { bool D() => U.F('0'); }", "static class U { public static bool F(uint a) => true; public static bool F(char a) => true; }")
            Assert.Contains("U.F(""0""c)", vb, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RenamedParameterIsNamedByItsDocumentation()
            Dim vb As String = ConvertWithProject("struct R {
    uint _value;
    /// <summary>Makes one from <paramref name=""value""/>.</summary>
    /// <param name=""value"">The number.</param>
    public R(uint value) { _value = value; }
}")
            Assert.Contains("Sub New(_value1 As UInteger)", vb, StringComparison.Ordinal)
            Assert.Contains("<paramref name=""_value1""/>", vb, StringComparison.Ordinal)
            Assert.Contains("<param name=""_value1"">", vb, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
