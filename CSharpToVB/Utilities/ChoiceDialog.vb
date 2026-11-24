' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>
''' Asks the user to pick one of several options. Like <see cref="MessageDialog"/> it is an ordinary
''' WinForms form, so it follows the app theme (the native TaskDialog does not).
''' </summary>
Friend NotInheritable Class ChoiceDialog
    Inherits Form

    Private Const MaxTextWidth As Integer = 480

    Private ReadOnly _radioButtons As New List(Of RadioButton)

    Friend Sub New(prompt As String, title As String, options As IReadOnlyList(Of String), hasOwner As Boolean)
        Me.AutoScaleMode = AutoScaleMode.None
        Me.Text = title
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.AutoSize = True
        Me.AutoSizeMode = AutoSizeMode.GrowAndShrink
        Me.StartPosition = If(hasOwner, FormStartPosition.CenterParent, FormStartPosition.CenterScreen)
        Me.MinimumSize = New Size(Me.LogicalToDeviceUnits(300), 0)

        Dim gap As Integer = Me.LogicalToDeviceUnits(16)

        Dim message As New Label With {
            .AutoSize = True,
            .MaximumSize = New Size(Me.LogicalToDeviceUnits(MaxTextWidth), 0),
            .Text = prompt,
            .UseMnemonic = False,
            .Margin = New Padding(gap, gap, gap, gap \ 2)}

        Dim choices As New FlowLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .FlowDirection = FlowDirection.TopDown,
            .WrapContents = False,
            .Margin = New Padding(gap, 0, gap, gap)}
        For Each optionText As String In options
            Dim radio As New RadioButton With {
                .Text = optionText,
                .AutoSize = True,
                .UseMnemonic = False,
                .Checked = (_radioButtons.Count = 0),
                .Margin = New Padding(0, 0, 0, gap \ 4)}
            _radioButtons.Add(radio)
            choices.Controls.Add(radio)
        Next

        Dim okButton As New Button With {
            .Text = "OK",
            .DialogResult = DialogResult.OK,
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .MinimumSize = New Size(Me.LogicalToDeviceUnits(80), Me.LogicalToDeviceUnits(26)),
            .Margin = New Padding(gap \ 4, 0, gap \ 4, 0)}
        Dim cancelButton As New Button With {
            .Text = "Cancel",
            .DialogResult = DialogResult.Cancel,
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .MinimumSize = okButton.MinimumSize,
            .Margin = okButton.Margin}
        Dim buttonBar As New FlowLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .FlowDirection = FlowDirection.RightToLeft,
            .WrapContents = False,
            .Dock = DockStyle.Fill,
            .Margin = Padding.Empty,
            .Padding = New Padding(gap \ 2, 0, gap \ 2, gap \ 2)}
        buttonBar.Controls.Add(cancelButton)
        buttonBar.Controls.Add(okButton)

        Dim root As New TableLayoutPanel With {
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .ColumnCount = 1,
            .RowCount = 3,
            .Dock = DockStyle.Fill,
            .Margin = Padding.Empty}
        root.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        For row As Integer = 0 To 2
            root.RowStyles.Add(New RowStyle(SizeType.AutoSize))
        Next
        root.Controls.Add(message, 0, 0)
        root.Controls.Add(choices, 0, 1)
        root.Controls.Add(buttonBar, 0, 2)
        Me.Controls.Add(root)

        Me.AcceptButton = okButton
        Me.CancelButton = cancelButton
        Me.ActiveControl = _radioButtons.FirstOrDefault()
    End Sub

    Friend ReadOnly Property SelectedIndex As Integer
        Get
            Return _radioButtons.FindIndex(Function(r As RadioButton) r.Checked)
        End Get
    End Property

End Class

Friend Module ChoiceSupport

    ''' <summary>
    ''' Shows a themed single-choice dialog. Returns the chosen option, or Nothing when canceled.
    ''' </summary>
    Friend Function ThemedChoice(prompt As String, title As String, options As IReadOnlyList(Of String)) As String
        Dim owner As Form = Form.ActiveForm
        If owner Is Nothing Then
            owner = Application.OpenForms.Cast(Of Form)().LastOrDefault(Function(f As Form) f.Visible)
        End If

        If owner IsNot Nothing AndAlso owner.InvokeRequired Then
            Return CStr(owner.Invoke(New Func(Of String)(Function() ThemedChoice(prompt, title, options))))
        End If

        Using dialog As New ChoiceDialog(prompt, title, options, hasOwner:=owner IsNot Nothing)
            Dim result As DialogResult = If(owner IsNot Nothing, dialog.ShowDialog(owner), dialog.ShowDialog())
            If result <> DialogResult.OK OrElse dialog.SelectedIndex < 0 Then
                Return Nothing
            End If
            Return options(dialog.SelectedIndex)
        End Using
    End Function

End Module
