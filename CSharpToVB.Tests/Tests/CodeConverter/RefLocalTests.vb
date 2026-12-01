' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' A ref local is written as the variable it refers to.
    ''' </summary>
    Public Class RefLocalTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        <Fact>
        Public Shared Sub AliasOfAnArrayElementIsTheElement()
            Dim converted As String = Convert("class C { void M(int[] a, int i) { ref int s = ref a[i]; s = 5; s++; } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains("a(i) = 5", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub IndexThatChangesLaterIsKeptInAVariable()
            Dim converted As String = Convert("class C { void M(int[] a, int i) { ref int s = ref a[i]; i++; s = 5; } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains("Dim iSnapshot = i", converted, StringComparison.Ordinal)
            Assert.Contains("a(iSnapshot) = 5", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub IndexThatChangesBeforeIsNotCopied()
            Dim converted As String = Convert("class C { void M(int[] a, int i) { i++; ref int s = ref a[i]; s = 5; } }")
            Assert.DoesNotContain("Snapshot", converted, StringComparison.Ordinal)
            Assert.Contains("a(i) = 5", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AliasThatIsPointedElsewhereIsAHandle()
            Dim converted As String = Convert("class C { void M(int[] a, int i) { ref int s = ref a[0]; s = ref a[1]; s = 5; } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains("= New RefCompat(Of Integer)(Function() a(0)", converted, StringComparison.Ordinal)
            Assert.Contains("sRef.Value = 5", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
