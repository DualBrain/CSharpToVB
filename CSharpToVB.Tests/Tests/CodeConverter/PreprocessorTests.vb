' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    Public Class PreprocessorTests

        ''' <summary>
        ''' A declaration of an out variable is put above the statement that has it, the #endif in front of that statement
        ''' has to go in front of the declaration.
        ''' </summary>
        <Fact>
        Public Shared Sub EndIfStaysBeforeAHoistedOutVariable()
            Dim code As String = "class C
{
    void M(string s)
    {
#if X
        var a = 1;
#else
        var a = 2;
#endif
        if (int.TryParse(s, out int v))
        {
            System.Console.WriteLine(v);
        }
    }
}
"
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Dim converted As String = result.ConvertedCode.Replace(vbCrLf, vbLf)
            Dim endIfAt As Integer = converted.IndexOf("#End If", StringComparison.Ordinal)
            Assert.True(endIfAt > 0, converted)
            Assert.True(endIfAt < converted.IndexOf("Dim v As", StringComparison.Ordinal), converted)
        End Sub

    End Class

End Namespace
