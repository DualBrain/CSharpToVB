' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>
''' A RichTextBox that shows a large, faint word in the middle of itself while it is empty.
''' The word goes away as soon as there is any text.
''' </summary>
Public Class WatermarkRichTextBox
    Inherits RichTextBox

    Private Const WM_PAINT As Integer = &HF

    Private _watermark As String = ""
    Private _wasEmpty As Boolean = True

    ''' <summary>
    ''' The text that is shown while the box is empty.
    ''' </summary>
    <System.ComponentModel.DefaultValue("")>
    <System.ComponentModel.Category("Appearance")>
    Public Property Watermark As String
        Get
            Return _watermark
        End Get
        Set
            _watermark = If(Value, "")
            Me.Invalidate()
        End Set
    End Property

    Protected Overrides Sub WndProc(ByRef m As Message)
        MyBase.WndProc(m)
        If m.Msg = WM_PAINT AndAlso _watermark.Length > 0 AndAlso Me.TextLength = 0 Then
            Me.DrawWatermark()
        End If
    End Sub

    Private Sub DrawWatermark()
        If Me.ClientSize.Width < 20 OrElse Me.ClientSize.Height < 20 Then
            Exit Sub
        End If
        ' about a fifth of the way from the background to the text color, so that it stays in the background
        Dim color As Color = System.Drawing.Color.FromArgb((Me.BackColor.R * 4 + Me.ForeColor.R) \ 5,
                                                           (Me.BackColor.G * 4 + Me.ForeColor.G) \ 5,
                                                           (Me.BackColor.B * 4 + Me.ForeColor.B) \ 5)
        ' the size follows the box, within limits
        Dim size As Single = Math.Max(24.0F, Math.Min(96.0F, Math.Min(Me.ClientSize.Width, Me.ClientSize.Height) / 3.0F))
        Using g As Graphics = Me.CreateGraphics()
            Using font As New Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point)
                TextRenderer.DrawText(g,
                                      _watermark,
                                      font,
                                      Me.ClientRectangle,
                                      color,
                                      TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine)
            End Using
        End Using
    End Sub

    Protected Overrides Sub OnTextChanged(e As EventArgs)
        MyBase.OnTextChanged(e)
        ' the watermark is drawn over the background, so the whole box has to be painted again when it appears or goes away
        Dim isEmpty As Boolean = Me.TextLength = 0
        If isEmpty <> _wasEmpty Then
            _wasEmpty = isEmpty
            Me.Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnResize(eventargs As EventArgs)
        MyBase.OnResize(eventargs)
        If Me.TextLength = 0 Then
            Me.Invalidate()
        End If
    End Sub

End Class
