' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' System.Windows.Forms names keep their System, Windows.Forms.X does not resolve in a project.
    ''' </summary>
    Public Class WindowsFormsNameTests

        <Fact>
        Public Shared Sub ImplementsAndFieldTypesKeepSystem()
            Dim code As String = "class W : System.Windows.Forms.IWin32Window { public System.IntPtr Handle { get { return System.IntPtr.Zero; } } private System.Windows.Forms.Timer t; }"
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location),
                                                     MetadataReference.CreateFromFile(GetType(System.Windows.Forms.Form).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain(" Windows.Forms.", result.ConvertedCode.Replace("System.Windows.Forms.", "", StringComparison.Ordinal), StringComparison.Ordinal)
            Assert.Contains("System.Windows.Forms.IWin32Window", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
