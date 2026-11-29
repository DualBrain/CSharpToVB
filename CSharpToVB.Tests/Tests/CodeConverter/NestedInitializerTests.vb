' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' new T { Inner = { A = 1 } } sets the members of the object Inner refers to.
    ''' </summary>
    Public Class NestedInitializerTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors)
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        Private Const Types As String = "class In { public int A; public int B; } class Outer { public int X; public In Inner = new In(); public System.Collections.Generic.List<int> Items = new System.Collections.Generic.List<int>(); } "

        <Fact>
        Public Shared Sub NestedObjectInitializerSetsTheMembersOfTheExistingObject()
            Dim converted As String = Convert(Types & "class C { Outer M() { return new Outer { X = 1, Inner = { A = 2, B = 3 } }; } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains("With created.Inner", converted, StringComparison.Ordinal)
            Assert.Contains(".A = 2", converted, StringComparison.Ordinal)
            Assert.Contains("Return created", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NestedCollectionInitializerAddsToTheExistingCollection()
            Dim converted As String = Convert(Types & "class C { Outer M() { return new Outer { Items = { 1, 2 } }; } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains(".Add(1)", converted, StringComparison.Ordinal)
            Assert.Contains(".Add(2)", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
