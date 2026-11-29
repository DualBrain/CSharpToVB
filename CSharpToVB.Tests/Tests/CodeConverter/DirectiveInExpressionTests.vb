' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' An #if between the items of an initializer or the arguments of a call is written as the statement once for each branch.
    ''' </summary>
    Public Class DirectiveInExpressionTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequestWithVariants(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing, New List(Of List(Of String)))
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        Private Shared Function Compact(code As String) As String
            Return String.Join(" ", code.Split({ControlChars.Lf, " "c}, StringSplitOptions.RemoveEmptyEntries))
        End Function

        <Fact>
        Public Shared Sub ArrayInitializerIsWrittenForEachBranch()
            Dim converted As String = Compact(Convert("class C {" & vbLf & "void M() {" & vbLf & "var a = new[] {" & vbLf & "1," & vbLf & "#if DEBUG" & vbLf & "2," & vbLf & "#endif" & vbLf & "3" & vbLf & "};" & vbLf & "}}"))
            Assert.Contains("#If DEBUG Dim a = { _ 1, 2, 3} #Else Dim a = { _ 1, 3} #End If", converted.Replace(" Then", ""), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CallArgumentsAreWrittenForEachBranch()
            Dim converted As String = Compact(Convert("class C {" & vbLf & "void M() {" & vbLf & "Foo(1," & vbLf & "#if DEBUG" & vbLf & "2" & vbLf & "#else" & vbLf & "3" & vbLf & "#endif" & vbLf & ");" & vbLf & "}}"))
            Assert.Contains("Foo(1, 2 _ )", converted, StringComparison.Ordinal)
            Assert.Contains("Foo(1, 3 _ )", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DirectiveBetweenStatementsIsLeftAlone()
            Dim converted As String = Convert("class C {" & vbLf & "void M() {" & vbLf & "Foo(1);" & vbLf & "#if DEBUG" & vbLf & "Foo(2);" & vbLf & "#endif" & vbLf & "Foo(3);" & vbLf & "}}")
            Assert.Equal(1, converted.Split({"Foo(1)"}, StringSplitOptions.None).Length - 1)
            Assert.True(converted.Split({"Foo(2)"}, StringSplitOptions.None).Length - 1 = 1, converted)
        End Sub

    End Class

End Namespace
