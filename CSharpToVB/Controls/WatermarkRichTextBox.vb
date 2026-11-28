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
    Private Const EM_SETMARGINS As Integer = &HD3
    Private Const EC_LEFTMARGIN As Integer = &H1

    <System.Runtime.InteropServices.DllImport("user32.dll", CharSet:=System.Runtime.InteropServices.CharSet.Auto)>
    Private Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
    End Function

    Private _highlightCurrentLine As Boolean
    Private _leftPadding As Integer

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

    ''' <summary>
    ''' Tints the line the caret is on, as code editors do.
    ''' </summary>
    <System.ComponentModel.DefaultValue(False)>
    <System.ComponentModel.Category("Appearance")>
    Public Property HighlightCurrentLine As Boolean
        Get
            Return _highlightCurrentLine
        End Get
        Set
            _highlightCurrentLine = Value
            Me.Invalidate()
        End Set
    End Property

    ''' <summary>
    ''' The space in pixels between the left edge of the box and the text.
    ''' </summary>
    <System.ComponentModel.DefaultValue(0)>
    <System.ComponentModel.Category("Appearance")>
    Public Property LeftPadding As Integer
        Get
            Return _leftPadding
        End Get
        Set
            _leftPadding = Math.Max(0, Value)
            Me.ApplyLeftPadding()
        End Set
    End Property

    Private Sub ApplyLeftPadding()
        If Me.IsHandleCreated Then
            SendMessage(Me.Handle, EM_SETMARGINS, New IntPtr(EC_LEFTMARGIN), New IntPtr(_leftPadding))
        End If
    End Sub

    Protected Overrides Sub OnHandleCreated(e As EventArgs)
        MyBase.OnHandleCreated(e)
        Me.ApplyLeftPadding()
    End Sub

    Protected Overrides Sub OnSelectionChanged(e As EventArgs)
        MyBase.OnSelectionChanged(e)
        If _highlightCurrentLine Then
            Me.Invalidate()
        End If
    End Sub

    Protected Overrides Sub OnEnter(e As EventArgs)
        MyBase.OnEnter(e)
        If _highlightCurrentLine Then Me.Invalidate()
    End Sub

    Protected Overrides Sub OnLeave(e As EventArgs)
        MyBase.OnLeave(e)
        If _highlightCurrentLine Then Me.Invalidate()
    End Sub

    Protected Overrides Sub WndProc(ByRef m As Message)
        MyBase.WndProc(m)
        If m.Msg = WM_PAINT Then
            If _watermark.Length > 0 AndAlso Me.TextLength = 0 Then
                Me.DrawWatermark()
            ElseIf _highlightCurrentLine AndAlso Me.Focused AndAlso Me.SelectionLength = 0 AndAlso Me.TextLength > 0 Then
                Me.DrawCurrentLine()
            End If
        End If
    End Sub

    Private Sub DrawCurrentLine()
        Dim position As Point = Me.GetPositionFromCharIndex(Me.GetFirstCharIndexOfCurrentLine())
        Dim lineHeight As Integer = Me.Font.Height
        If position.Y + lineHeight < 0 OrElse position.Y > Me.ClientSize.Height Then
            Exit Sub
        End If
        Using g As Graphics = Me.CreateGraphics()
            Using brush As New SolidBrush(Color.FromArgb(22, Me.ForeColor))
                g.FillRectangle(brush, 0, position.Y, Me.ClientSize.Width, lineHeight)
            End Using
        End Using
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
