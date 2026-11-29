' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' A C# record is written out as a class (or structure) with the members that make it a record.
    ''' </summary>
    Public Class RecordExpansionTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        <Fact>
        Public Shared Sub RecordIsNotReportedAsWorkToDo()
            Dim converted As String = Convert("record P(int X, string Y);")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub HashCodeIsMadeOfTheMembers()
            Dim converted As String = Convert("record P(int X, string Y);")
            Assert.Contains("Return HashCode.Combine(Me.X, Me.Y)", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Return MyBase.GetHashCode()", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MembersThatAreNothingAreComparedWithoutFailing()
            Dim converted As String = Convert("record P(int X, string Y);")
            Assert.Contains("Object.Equals(Me.Y, anotherRecord.Y)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MoreThanEightMembersAreCombinedInGroups()
            Dim converted As String = Convert("record P(int A, int B, int C, int D, int E, int F, int G, int H, int I, int J);")
            Assert.Contains("HashCode.Combine(HashCode.Combine(Me.A, Me.B, Me.C, Me.D, Me.E, Me.F, Me.G), Me.H, Me.I, Me.J)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DerivedRecordAddsTheHashCodeOfItsBase()
            Dim converted As String = Convert("record P(int X); record Q(int X, int Z) : P(X);")
            Assert.Contains("HashCode.Combine(MyBase.GetHashCode(), Me.X, Me.Z)", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
