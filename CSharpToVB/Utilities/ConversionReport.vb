' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text

''' <summary>
''' A file that was not converted, or whose conversion does not compile, with what is needed to understand why.
''' </summary>
Friend NotInheritable Class ConversionProblem

    Friend Sub New(path As String, summary As String, details As IReadOnlyList(Of String))
        Me.Path = path
        Me.Summary = summary
        Me.Details = details
    End Sub

    Friend ReadOnly Property Path As String
    Friend ReadOnly Property Summary As String
    Friend ReadOnly Property Details As IReadOnlyList(Of String)

End Class

''' <summary>
''' Shows the result of a conversion of many files, with a report of the problems that can be copied.
''' </summary>
Friend Module ConversionReport

    Private Const MaxErrorsPerFile As Integer = 8

    ''' <summary>
    ''' Describes the compile errors of a converted file: the error, and the Visual Basic line it is about.
    ''' </summary>
    Friend Function DescribeCompileErrors(failures As IReadOnlyList(Of Microsoft.CodeAnalysis.Diagnostic), convertedCode As String) As List(Of String)
        Dim lines As String() = convertedCode.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0))
        Dim details As New List(Of String)
        For Each failure As Microsoft.CodeAnalysis.Diagnostic In failures.Take(MaxErrorsPerFile)
            Dim lineIndex As Integer = failure.Location.GetLineSpan.StartLinePosition.Line
            details.Add($"{failure.Id} line {lineIndex + 1}: {failure.GetMessage()}")
            If lineIndex >= 0 AndAlso lineIndex < lines.Length Then
                details.Add($"    VB: {lines(lineIndex).Trim()}")
            End If
        Next
        If failures.Count > MaxErrorsPerFile Then
            details.Add($"(and {failures.Count - MaxErrorsPerFile} more)")
        End If
        Return details
    End Function

    ''' <summary>
    ''' The first lines of an exception: what it is, what it says and where it came from.
    ''' </summary>
    Friend Function DescribeException(ex As Exception) As List(Of String)
        Return ex.ToString().Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0)).Take(14).Select(Function(line As String) line.TrimEnd()).ToList()
    End Function

    ''' <summary>
    ''' A path as the progress panel shows it: relative to the folder of a zip's contents, otherwise as it is.
    ''' </summary>
    Friend Function ProgressPath(mainForm As Form1, path As String) As String
        If Not String.IsNullOrEmpty(mainForm.ProgressPathRoot) AndAlso path.StartsWith(mainForm.ProgressPathRoot, StringComparison.OrdinalIgnoreCase) Then
            Return System.IO.Path.GetRelativePath(mainForm.ProgressPathRoot, path)
        End If
        Return path
    End Function

    Private Function RelativePath(mainForm As Form1, path As String) As String
        If Not String.IsNullOrEmpty(mainForm.ReportRoot) AndAlso path.StartsWith(mainForm.ReportRoot, StringComparison.OrdinalIgnoreCase) Then
            Return System.IO.Path.GetRelativePath(mainForm.ReportRoot, path)
        End If
        Return path
    End Function

    ''' <summary>
    ''' The text of the report: what was converted, and for each problem the file, the reason and the details,
    ''' so that it can be pasted somewhere and acted upon.
    ''' </summary>
    Friend Function BuildReport(mainForm As Form1, headline As String) As String
        Dim builder As New StringBuilder
        builder.AppendLine($"C# to Visual Basic converter {Application.ProductVersion}, framework symbol {My.Settings.Framework}")
        builder.AppendLine(headline)
        If mainForm.ConversionProblems.Count > 0 Then
            builder.AppendLine()
            builder.AppendLine($"{mainForm.ConversionProblems.Count} {If(mainForm.ConversionProblems.Count = 1, "file has a problem", "files have problems")}:")
            For Each entry As IndexClass(Of ConversionProblem) In mainForm.ConversionProblems.WithIndex
                builder.AppendLine()
                builder.AppendLine($"[{entry.Index + 1}] {RelativePath(mainForm, entry.Value.Path)}")
                builder.AppendLine($"    {entry.Value.Summary}")
                For Each detail As String In entry.Value.Details
                    builder.AppendLine($"      {detail}")
                Next
            Next
        End If
        Return builder.ToString()
    End Function

    ''' <summary>
    ''' Tells how a conversion went: a message when all is well, otherwise a report that can be copied.
    ''' </summary>
    Friend Sub ShowConversionResult(mainForm As Form1, headline As String, Optional failed As Boolean = False)
        If mainForm.ConversionProblems.Count = 0 Then
            ThemedMsgBox(headline,
                         MsgBoxStyle.OkOnly Or If(failed, MsgBoxStyle.Exclamation, CType(MessageDialog.SuccessStyle, MsgBoxStyle)) Or MsgBoxStyle.MsgBoxSetForeground,
                         Title:="Convert C# to Visual Basic")
            Return
        End If
        Using dialog As New ReportDialog("Convert C# to Visual Basic", BuildReport(mainForm, headline))
            dialog.ShowDialog(mainForm)
        End Using
    End Sub

End Module

''' <summary>
''' A dialog with text that can be selected, with a button that copies all of it.
''' </summary>
Friend NotInheritable Class ReportDialog
    Inherits Form

    Private ReadOnly _text As TextBox

    Friend Sub New(title As String, report As String)
        Me.AutoScaleMode = AutoScaleMode.None
        Me.Text = title
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ShowInTaskbar = False
        Me.MinimizeBox = False
        ' the icon of the main window
        Me.Icon = Application.OpenForms.Cast(Of Form)().FirstOrDefault(Function(f As Form) TypeOf f Is Form1)?.Icon
        Me.Size = New Size(Me.LogicalToDeviceUnits(900), Me.LogicalToDeviceUnits(600))
        Me.MinimumSize = New Size(Me.LogicalToDeviceUnits(500), Me.LogicalToDeviceUnits(300))

        Dim gap As Integer = Me.LogicalToDeviceUnits(12)
        _text = New TextBox With {
            .Multiline = True,
            .ReadOnly = True,
            .ScrollBars = ScrollBars.Both,
            .WordWrap = False,
            .Font = New Font("Consolas", 9.5!),
            .Text = report,
            .Dock = DockStyle.Fill}

        ' both buttons get the same margins, so that they line up
        Dim buttonMargin As New Padding(gap \ 3, 0, 0, 0)
        Dim copyButton As New Button With {.Text = "Copy", .AutoSize = True, .Margin = buttonMargin}
        AddHandler copyButton.Click, AddressOf Me.CopyReport
        Dim closeButton As New Button With {.Text = "Close", .DialogResult = DialogResult.OK, .AutoSize = True, .Margin = buttonMargin}
        Dim buttonBar As New FlowLayoutPanel With {
            .FlowDirection = FlowDirection.RightToLeft,
            .Dock = DockStyle.Bottom,
            .AutoSize = True,
            .Padding = New Padding(gap)}
        buttonBar.Controls.Add(closeButton)
        buttonBar.Controls.Add(copyButton)

        Dim holder As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(gap, gap, gap, 0)}
        holder.Controls.Add(_text)
        Me.Controls.Add(holder)
        Me.Controls.Add(buttonBar)
        Me.AcceptButton = closeButton
        Me.CancelButton = closeButton
    End Sub

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _text.Select(0, 0)
    End Sub

    Private Sub CopyReport(sender As Object, e As EventArgs)
        Try
            Clipboard.SetText(_text.Text)
            Me.Text = "Convert C# to Visual Basic - copied to the clipboard"
        Catch ex As System.Runtime.InteropServices.ExternalException
            Me.Text = "Convert C# to Visual Basic - the clipboard is in use by another program"
        End Try
    End Sub

End Class
