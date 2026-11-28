' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    Public Class TopLevelProgramTests

        <Fact>
        Public Shared Sub LocalFunctionsOfATopLevelProgramAreMethodsOfItsModule()
            Dim code As String = "using System;

Console.WriteLine(Greet(""x""));

string Greet(string name) => $""Hello, {name}!"";
"
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code, .WrapTopLevelStatements = True}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Dim converted As String = result.ConvertedCode.Replace(vbCrLf, vbLf)
            Assert.True(converted.IndexOf("Function Greet", StringComparison.Ordinal) > 0)
            Assert.True(converted.IndexOf("Function Greet", StringComparison.Ordinal) < converted.IndexOf("End Module", StringComparison.Ordinal), converted)
        End Sub

    End Class

End Namespace
