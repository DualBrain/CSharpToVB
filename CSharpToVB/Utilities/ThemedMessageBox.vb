' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Media

''' <summary>
''' A message box drawn as an ordinary WinForms form. The native MessageBox / MsgBox are drawn by
''' Windows and ignore WinForms dark mode; this one is a regular Form so it follows the app theme.
''' </summary>
Friend NotInheritable Class MessageDialog
    Inherits Form

    Private Const MaxTextWidth As Integer = 480
    Private Const IconSize As Integer = 32

    ''' <summary>
    ''' Added to the style for a green check mark in place of the information icon: something finished well.
    ''' </summary>
    Friend Const SuccessStyle As Integer = &H1000000

    Private ReadOnly _iconStyle As Integer
    Private ReadOnly _promptText As String
    Private _buttonTexts As String() = Array.Empty(Of String)()

    Friend Sub New(prompt As String, title As String, style As MsgBoxStyle, hasOwner As Boolean)
        _promptText = prompt
        Me.AutoScaleMode = AutoScaleMode.None
        Me.Text = title
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.AutoSize = True
        Me.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me.StartPosition = If(hasOwner, FormStartPosition.CenterParent, FormStartPosition.CenterScreen)
        Me.MinimumSize = New Size(Me.LogicalToDeviceUnits(260), 0)

        Dim gap As Integer = Me.LogicalToDeviceUnits(16)
        _iconStyle = CInt(style) And &HF0

        ' Text, with the icon (if any) to its left.
        Dim content As New TableLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .ColumnCount = 2,
            .RowCount = 1,
            .Dock = DockStyle.Fill,
            .Margin = Padding.Empty,
            .Padding = New Padding(gap)}
        content.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        content.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        content.RowStyles.Add(New RowStyle(SizeType.AutoSize))

        Dim iconId As StockIconId? = GetStockIconId(_iconStyle)
        If (CInt(style) And SuccessStyle) <> 0 Then
            Dim pixels As Integer = Me.LogicalToDeviceUnits(IconSize)
            Dim checkBox As New PictureBox With {
                .Image = CreateSuccessImage(pixels),
                .SizeMode = PictureBoxSizeMode.CenterImage,
                .Size = New Size(pixels, pixels),
                .Margin = New Padding(0, 0, gap, 0),
                .Anchor = AnchorStyles.Left}
            content.Controls.Add(checkBox, 0, 0)
        ElseIf iconId.HasValue Then
            Dim pixels As Integer = Me.LogicalToDeviceUnits(IconSize)
            Dim iconBox As New PictureBox With {
                .Image = SystemIcons.GetStockIcon(iconId.Value, pixels).ToBitmap(),
                .SizeMode = PictureBoxSizeMode.CenterImage,
                .Size = New Size(pixels, pixels),
                .Margin = New Padding(0, 0, gap, 0),
                .Anchor = AnchorStyles.Left}
            content.Controls.Add(iconBox, 0, 0)
        End If

        Dim message As New Label With {
            .AutoSize = True,
            .MaximumSize = New Size(Me.LogicalToDeviceUnits(MaxTextWidth), 0),
            .Text = prompt,
            .UseMnemonic = False,
            .Margin = Padding.Empty,
            .Anchor = AnchorStyles.Left}
        content.Controls.Add(message, 1, 0)

        ' Buttons, right aligned. Added in reverse because the flow runs right to left.
        Dim results As DialogResult() = GetButtonResults(CInt(style) And &H7)
        Dim buttonBar As New FlowLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .FlowDirection = FlowDirection.RightToLeft,
            .WrapContents = False,
            .Dock = DockStyle.Fill,
            .Margin = Padding.Empty,
            .Padding = New Padding(gap \ 2, 0, gap \ 2, gap \ 2)}
        Dim buttons(results.Length - 1) As Button
        For index As Integer = results.Length - 1 To 0 Step -1
            Dim b As New Button With {
                .Text = results(index).ToString(),
                .DialogResult = results(index),
                .AutoSize = True,
                .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                .MinimumSize = New Size(Me.LogicalToDeviceUnits(80), Me.LogicalToDeviceUnits(26)),
                .Margin = New Padding(gap \ 4, 0, gap \ 4, 0)}
            buttons(index) = b
            buttonBar.Controls.Add(b)
        Next

        _buttonTexts = buttons.Select(Function(b As Button) b.Text).ToArray()

        Dim root As New TableLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .ColumnCount = 1,
            .RowCount = 2,
            .Dock = DockStyle.Fill,
            .Margin = Padding.Empty}
        root.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        root.Controls.Add(content, 0, 0)
        root.Controls.Add(buttonBar, 0, 1)
        Me.Controls.Add(root)

        ' Default button (MsgBoxStyle.DefaultButton1/2/3), Esc and the close box behave like the native box.
        Dim defaultIndex As Integer = (CInt(style) And &HF00) \ 256
        If defaultIndex >= buttons.Length Then
            defaultIndex = 0
        End If
        Me.AcceptButton = buttons(defaultIndex)
        Me.ActiveControl = buttons(defaultIndex)

        Dim cancelIndex As Integer = Array.IndexOf(results, DialogResult.Cancel)
        If cancelIndex >= 0 Then
            Me.CancelButton = buttons(cancelIndex)
        ElseIf results.Length = 1 Then
            Me.CancelButton = buttons(0)
        Else
            ' Yes/No and similar: the user has to choose, as with the native box.
            Me.ControlBox = False
        End If
    End Sub

    Private Shared Function GetButtonResults(buttonKind As Integer) As DialogResult()
        Select Case buttonKind
            Case 1 ' OkCancel
                Return {DialogResult.OK, DialogResult.Cancel}
            Case 2 ' AbortRetryIgnore
                Return {DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore}
            Case 3 ' YesNoCancel
                Return {DialogResult.Yes, DialogResult.No, DialogResult.Cancel}
            Case 4 ' YesNo
                Return {DialogResult.Yes, DialogResult.No}
            Case 5 ' RetryCancel
                Return {DialogResult.Retry, DialogResult.Cancel}
            Case Else ' OkOnly
                Return {DialogResult.OK}
        End Select
    End Function

    ''' <summary>
    ''' A green disc with a white check mark.
    ''' </summary>
    Friend Shared Function CreateSuccessImage(size As Integer) As Bitmap
        Dim image As New Bitmap(size, size)
        Using g As Graphics = Graphics.FromImage(image)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            Using disc As New SolidBrush(Color.FromArgb(&H2E, &H9E, &H4F))
                g.FillEllipse(disc, 1, 1, size - 3, size - 3)
            End Using
            Using pen As New Pen(Color.White, size / 9.0!)
                pen.StartCap = Drawing2D.LineCap.Round
                pen.EndCap = Drawing2D.LineCap.Round
                pen.LineJoin = Drawing2D.LineJoin.Round
                g.DrawLines(pen, {New PointF(size * 0.27!, size * 0.52!), New PointF(size * 0.43!, size * 0.68!), New PointF(size * 0.74!, size * 0.34!)})
            End Using
        End Using
        Return image
    End Function

    ''' <summary>
    ''' A red disc with a white cross (serious trouble), or an amber disc with a white exclamation mark (something to look at).
    ''' </summary>
    Friend Shared Function CreateTroubleImage(size As Integer, serious As Boolean) As Bitmap
        Dim image As New Bitmap(size, size)
        Using g As Graphics = Graphics.FromImage(image)
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias
            Using disc As New SolidBrush(If(serious, Color.FromArgb(&HD1, &H34, &H38), Color.FromArgb(&HE0, &H9A, &H1B)))
                g.FillEllipse(disc, 1, 1, size - 3, size - 3)
            End Using
            Using pen As New Pen(Color.White, size / 9.0!)
                pen.StartCap = Drawing2D.LineCap.Round
                pen.EndCap = Drawing2D.LineCap.Round
                If serious Then
                    g.DrawLine(pen, size * 0.32!, size * 0.32!, size * 0.68!, size * 0.68!)
                    g.DrawLine(pen, size * 0.68!, size * 0.32!, size * 0.32!, size * 0.68!)
                Else
                    g.DrawLine(pen, size * 0.5!, size * 0.25!, size * 0.5!, size * 0.55!)
                    g.DrawLine(pen, size * 0.5!, size * 0.72!, size * 0.5!, size * 0.72!)
                End If
            End Using
        End Using
        Return image
    End Function

    Private Shared Function GetStockIconId(iconStyle As Integer) As StockIconId?
        Select Case iconStyle
            Case 16 ' Critical
                Return StockIconId.Error
            Case 32 ' Question
                Return StockIconId.Help
            Case 48 ' Exclamation
                Return StockIconId.Warning
            Case 64 ' Information
                Return StockIconId.Info
            Case Else
                Return Nothing
        End Select
    End Function

    ''' <summary>Ctrl+C copies the dialog text, in the same layout as the native message box.</summary>
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = (Keys.Control Or Keys.C) OrElse keyData = (Keys.Control Or Keys.Insert) Then
            Dim divider As String = New String("-"c, 27)
            Dim labels As String = String.Join("   ", _buttonTexts)
            Try
                Clipboard.SetText($"{divider}{vbCrLf}{Me.Text}{vbCrLf}{divider}{vbCrLf}{_promptText}{vbCrLf}{divider}{vbCrLf}{labels}{vbCrLf}{divider}{vbCrLf}")
            Catch ex As Runtime.InteropServices.ExternalException
                ' The clipboard is busy; nothing useful to do.
            End Try
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        Select Case _iconStyle
            Case 16
                SystemSounds.Hand.Play()
            Case 48
                SystemSounds.Exclamation.Play()
            Case 64
                SystemSounds.Asterisk.Play()
        End Select
    End Sub

End Class

Friend Module MessageBoxSupport

    ''' <summary>
    ''' Drop-in replacement for <see cref="Microsoft.VisualBasic.Interaction.MsgBox"/> that shows a themed dialog.
    ''' Uses the same <see cref="MsgBoxStyle"/> flags (buttons, icon, default button) and returns a <see cref="MsgBoxResult"/>.
    ''' </summary>
    Friend Function ThemedMsgBox(prompt As Object, Optional buttons As MsgBoxStyle = MsgBoxStyle.OkOnly, Optional title As Object = Nothing) As MsgBoxResult
        Dim owner As Form = Form.ActiveForm
        If owner Is Nothing Then
            owner = Application.OpenForms.Cast(Of Form)().LastOrDefault(Function(f As Form) f.Visible)
        End If

        ' Callers such as background work can arrive on another thread.
        If owner IsNot Nothing AndAlso owner.InvokeRequired Then
            Return CType(owner.Invoke(New Func(Of MsgBoxResult)(Function() ThemedMsgBox(prompt, buttons, title))), MsgBoxResult)
        End If

        Dim text As String = Convert.ToString(prompt, CultureInfo.CurrentCulture)
        Dim caption As String = If(title Is Nothing, DefaultCaption(), Convert.ToString(title, CultureInfo.CurrentCulture))
        Using dialog As New MessageDialog(text, caption, buttons, hasOwner:=owner IsNot Nothing)
            Dim result As DialogResult = If(owner IsNot Nothing, dialog.ShowDialog(owner), dialog.ShowDialog())
            ' The close box on an OK-only dialog still means OK.
            If (CInt(buttons) And &H7) = 0 Then
                Return MsgBoxResult.Ok
            End If
            ' DialogResult and MsgBoxResult share the same numeric values (OK=1 ... No=7).
            Return CType(CInt(result), MsgBoxResult)
        End Using
    End Function

    Private Function DefaultCaption() As String
        Dim appTitle As String = My.Application.Info.Title
        Return If(String.IsNullOrWhiteSpace(appTitle), IO.Path.GetFileNameWithoutExtension(My.Application.Info.AssemblyName), appTitle)
    End Function

End Module
