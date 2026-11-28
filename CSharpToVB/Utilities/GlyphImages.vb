' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Drawing.Text

''' <summary>
''' Makes small menu images from the icon font that comes with Windows, so that menu items can have glyphs in the color of the theme.
''' </summary>
Friend Module GlyphImages

    Private ReadOnly s_fontName As String = FindIconFontName()

    Private Function FindIconFontName() As String
        Using fonts As New InstalledFontCollection
            Dim names As List(Of String) = fonts.Families.Select(Function(family As FontFamily) family.Name).ToList
            If names.Contains("Segoe Fluent Icons") Then
                Return "Segoe Fluent Icons"
            End If
            If names.Contains("Segoe MDL2 Assets") Then
                Return "Segoe MDL2 Assets"
            End If
        End Using
        Return Nothing
    End Function

    ''' <summary>
    ''' Draws a glyph of the icon font.
    ''' </summary>
    ''' <param name="glyph">The code point of the glyph in the icon font.</param>
    ''' <param name="color">The color of the glyph.</param>
    ''' <param name="size">The width and the height of the image.</param>
    ''' <returns>The image, or Nothing when the computer has no icon font, in which case the item is shown without one.</returns>
    Friend Function CreateGlyphImage(glyph As Integer, color As Color, Optional size As Integer = 16) As Image
        If s_fontName Is Nothing Then
            Return Nothing
        End If
        Dim bitmap As New Bitmap(size, size, PixelFormat.Format32bppArgb)
        Using g As Graphics = Graphics.FromImage(bitmap)
            Using font As New Font(s_fontName, size - 2, FontStyle.Regular, GraphicsUnit.Pixel)
                Using brush As New SolidBrush(color)
                    Using format As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                        g.SmoothingMode = SmoothingMode.AntiAlias
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit
                        g.DrawString(ChrW(glyph), font, brush, New RectangleF(0, 0, size, size), format)
                    End Using
                End Using
            End Using
        End Using
        Return bitmap
    End Function

End Module
