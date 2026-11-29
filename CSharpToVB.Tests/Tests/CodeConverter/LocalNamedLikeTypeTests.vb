' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' VB does not tell wrapMode from WrapMode, a local named like a type it also uses must not hide the type.
    ''' </summary>
    Public Class LocalNamedLikeTypeTests

        <Fact>
        Public Shared Sub LocalDifferingFromTypeOnlyByCase()
            Dim code As String = "using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; class C { public static Bitmap ResizeImage(Image image, int width, int height) { var destRect = new Rectangle(0, 0, width, height); var destImage = new Bitmap(width, height); using (var graphics = Graphics.FromImage(destImage)) { graphics.CompositingMode = CompositingMode.SourceCopy; using (var wrapMode = new ImageAttributes()) { wrapMode.SetWrapMode(WrapMode.TileFlipXY); graphics.DrawImage(image, destRect, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, wrapMode); } } return destImage; } }"
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Assert.DoesNotContain("Using wrapMode As", result.ConvertedCode, StringComparison.Ordinal)
            Assert.Contains("WrapMode.TileFlipXY", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
