' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' The branches of #if directives that the symbols of a conversion leave inactive are converted too.
    ''' </summary>
    Public Class DirectiveVariantTests

        Private Shared Function Convert(code As String, symbols As List(Of String), alternates As List(Of List(Of String))) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim vbSymbols As New List(Of KeyValuePair(Of String, Object))(symbols.Select(Function(s As String) KeyValuePair.Create(Of String, Object)(s, True)))
            Dim result As ConversionResult = ConvertInputRequestWithVariants(request, New DefaultVbOptions, symbols, vbSymbols, references, Nothing, Nothing, alternates)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        <Fact>
        Public Shared Sub BlockOfMembersAtTheEndOfAClassKeepsItsDirectives()
            Dim converted As String = Convert("class C
{
    public int A() { return 1; }

#if NET6_0_OR_GREATER
    public int B() { return 2; }
#endif
}
", New List(Of String) From {"NET5_0"}, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0", "NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("does not allow directives", converted, StringComparison.Ordinal)
            Assert.Contains("#If NET6_0_OR_GREATER", converted, StringComparison.Ordinal)
            Assert.Contains("#End If", converted, StringComparison.Ordinal)
            Assert.Contains("Return 2", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ImportOfAnInactiveBranchCameInWithTheBranch()
            Dim converted As String = Convert("using System;
class C
{
#if NETFRAMEWORK
    public void M(out string name) { name = null; }
#else
    public void M() { }
#endif
}
", New List(Of String) From {"NET9_0"}, New List(Of List(Of String)) From {New List(Of String) From {"NETFRAMEWORK"}})
            Assert.Contains("<Out> ByRef name", converted, StringComparison.Ordinal)
            Assert.Contains("Imports System.Runtime.InteropServices", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AnAliasInsideADirectiveIsDeclaredOnce()
            Dim converted As String = Convert("using System;
#if NETFRAMEWORK
using Handle = System.Threading.EventWaitHandle;
#endif
class C
{
}
", New List(Of String) From {"NET9_0"}, New List(Of List(Of String)) From {New List(Of String) From {"NETFRAMEWORK"}})
            Assert.Equal(1, converted.Split({"Imports Handle"}, StringSplitOptions.None).Length - 1)
        End Sub

        <Fact>
        Public Shared Sub AnAttributeInADirectiveKeepsTheDirective()
            Dim converted As String = Convert("using System;
class C
{
#if NET5_0_OR_GREATER
    [Obsolete(""x"")]
#endif
    public static void M() { }
}
", New List(Of String) From {"NET5_0_OR_GREATER"}, New List(Of List(Of String)) From {New List(Of String) From {"NET46"}})
            Assert.Contains("#If NET5_0_OR_GREATER", converted, StringComparison.Ordinal)
            Assert.Contains("<Obsolete(""x"")>", converted, StringComparison.Ordinal)
            Assert.Contains("#Else", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("inactive branch not converted", converted, StringComparison.Ordinal)
            Assert.Equal(2, converted.Split({"Public Shared Sub M()"}, StringSplitOptions.None).Length - 1)
        End Sub

        <Fact>
        Public Shared Sub NestedUsingsWithADirectiveInEachHeaderKeepBothDirectives()
            Dim converted As String = Convert("using System;
class C
{
    void M()
    {
#if NETFRAMEWORK
        using (var a = new Uri(
#else
        using (var a = new UriBuilder(
#endif
            ""http://a""))
        {
#if NETFRAMEWORK
            using (var b = new Uri(
#else
            using (var b = new UriBuilder(
#endif
                ""http://b""))
            {
            }
        }
    }
}
", New List(Of String) From {"NET9_0"}, New List(Of List(Of String)) From {New List(Of String) From {"NETFRAMEWORK"}})
            Assert.Contains("#If NETFRAMEWORK", converted, StringComparison.Ordinal)
            Assert.Contains("Using a As New Uri(", converted, StringComparison.Ordinal)
            Assert.Contains("Using a As New UriBuilder(", converted, StringComparison.Ordinal)
            Assert.Equal(converted.Split({"#If "}, StringSplitOptions.None).Length, converted.Split({"#End If"}, StringSplitOptions.None).Length)
            Assert.DoesNotContain("inactive branch not converted", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DirectiveGroupBeforeTheClosingBraceOfAMethodIsKept()
            Dim converted As String = Convert("using System;
using System.Threading.Tasks;
namespace N {
public class Version { public string Name; }
static class U { public static Version Get() { return null; } }
class C
{
    private void M()
    {
#if !DEBUG
        Task.Run(U.Get).ContinueWith(r => { Console.WriteLine(r.Result.Name); });
#endif
    }
    private void P()
    {
        Console.WriteLine(0);
#if !DEBUG
        Console.WriteLine(1);
#endif
    }
}
}
", New List(Of String) From {"NET9_0", "DEBUG"}, New List(Of List(Of String)))
            Assert.DoesNotContain("inactive branch not converted", converted, StringComparison.Ordinal)
            Assert.Equal(2, converted.Split({"#If Not DEBUG"}, StringSplitOptions.None).Length - 1)
            Assert.Contains("Task.Run(AddressOf U.[Get])", converted, StringComparison.Ordinal)
            Assert.Contains("Console.WriteLine(1)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub InterfacesOfABaseListInADirectiveAreImplementsLines()
            Dim converted As String = Convert("class C : IDisposable
#if ASYNC_DISPOSE
    , IAsyncDisposable
#endif
{
    public void Dispose() { }
}
", New List(Of String) From {"NET6_0"}, New List(Of List(Of String)))
            Assert.DoesNotContain("inactive branch not converted", converted, StringComparison.Ordinal)
            Assert.Contains("Implements IAsyncDisposable", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AnAbstractSemicolonInAnInactiveBranchIsNotWorkToDo()
            Dim converted As String = Convert("interface I
{
    int GetCount()
#if NET6_0_OR_GREATER
    { return 1; }
#else
        ; // abstract
#endif
}
", New List(Of String) From {"NET6_0", "NET6_0_OR_GREATER"}, New List(Of List(Of String)))
            Assert.DoesNotContain("inactive branch not converted", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub BranchOfAnotherFrameworkIsConvertedToo()
            Dim converted As String = Convert("class C
{
#if NET6_0_OR_GREATER
    public int A() { return 1; }
#else
    public int A() { return 2; }
#endif
}
", New List(Of String) From {"NET5_0"}, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0", "NET6_0_OR_GREATER"}})
            Assert.Contains("Return 1", converted, StringComparison.Ordinal)
            Assert.Contains("Return 2", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("inactive branch", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub BranchOfACustomConditionIsConvertedToo()
            Dim converted As String = Convert("class C
{
    public int A()
    {
#if DEBUG
        return 1;
#else
        return 2;
#endif
    }
}
", New List(Of String) From {"NET6_0"}, Nothing)
            Assert.Contains("Return 1", converted, StringComparison.Ordinal)
            Assert.Contains("Return 2", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub FileWithoutDirectivesIsConvertedOnce()
            Dim converted As String = Convert("class C { public int A() { return 1; } }", New List(Of String) From {"NET6_0"}, Nothing)
            Assert.Contains("Return 1", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
