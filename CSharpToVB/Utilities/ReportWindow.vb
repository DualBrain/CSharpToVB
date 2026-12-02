' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text

Friend Module ReportWindow

    ''' <summary>
    ''' Tells how a conversion went: a message when all is well, otherwise a report that can be copied. With
    ''' <paramref name="actions"/> the report is always shown, with the choices that go with it.
    ''' </summary>
    Friend Sub ShowConversionResult(mainForm As Form1, headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing)
        ' the result of every conversion is told the same way: what happened and what is left to do
        Dim ownActions As Boolean = actions Is Nothing
        If ownActions Then
            Dim stopped As Boolean = headline.StartsWith("Conversion stopped", StringComparison.OrdinalIgnoreCase)
            Dim canceled As Boolean = headline.StartsWith("Conversion canceled", StringComparison.OrdinalIgnoreCase)
            actions = New ReportActions With {
                .Severity = If(failed OrElse stopped, ReportSeverity.Serious, If(canceled OrElse mainForm.Session.ConversionProblems.Count > 0, ReportSeverity.Warning, ReportSeverity.Success)),
                .TargetFolder = If(Not String.IsNullOrEmpty(targetFolder) AndAlso Directory.Exists(targetFolder) AndAlso Not stopped AndAlso Not canceled, targetFolder, Nothing)}
        End If
        Using dialog As New ReportDialog("Convert C# to Visual Basic", BuildReport(mainForm, headline, actions), actions)
            dialog.ShowDialog(mainForm)
        End Using
        If ownActions AndAlso actions.OpenFolder AndAlso Not String.IsNullOrEmpty(actions.TargetFolder) AndAlso Directory.Exists(actions.TargetFolder) Then
            OpenTargetFolder(actions.TargetFolder)
        End If
    End Sub

End Module

Friend Module TargetFolderLauncher

    ''' <summary>What the converted folder is opened with, as the preferences say: File Explorer, Visual Studio, Visual Studio Code or a terminal.</summary>
    Friend Function OpenTargetName() As String
        Select Case CurrentSettings.OpenTargetWith
            Case "VisualStudio"
                Return "Visual Studio"
            Case "VSCode"
                Return "Visual Studio Code"
            Case "Terminal"
                Return "a terminal"
            Case Else
                Return "File Explorer"
        End Select
    End Function

    ''' <summary>
    ''' Opens the converted folder with what the preferences say. When that can't be started the File Explorer is used,
    ''' and the user is told.
    ''' </summary>
    Friend Sub OpenTargetFolder(folder As String)
        Dim started As Boolean = True
        Select Case CurrentSettings.OpenTargetWith
            Case "VisualStudio"
                started = LaunchVisualStudio(folder)
            Case "VSCode"
                started = LaunchVsCode(folder)
            Case "Terminal"
                started = LaunchTerminal(folder)
        End Select
        If Not started Then
            ThemedMsgBox($"{OpenTargetName()} could not be started, the folder is shown in File Explorer instead. The choice is in the Preferences.", MsgBoxStyle.Information, "Open the converted folder")
        ElseIf CurrentSettings.OpenTargetWith = "VisualStudio" OrElse CurrentSettings.OpenTargetWith = "VSCode" OrElse CurrentSettings.OpenTargetWith = "Terminal" Then
            Return
        End If
        Process.Start("explorer.exe", $"/root,{folder}")
    End Sub

    Private ReadOnly s_visualStudioTargets As String() = {"*.slnx", "*.sln", "*.vbproj"}

    ''' <summary>
    ''' What Visual Studio is asked to open in a converted folder: a .slnx, else a .sln, else a .vbproj (the one nearest the top
    ''' of the folder when there are several). Nothing when there is none.
    ''' </summary>
    Friend Function FindVisualStudioTarget(folder As String) As String
        If String.IsNullOrEmpty(folder) OrElse Not Directory.Exists(folder) Then
            Return Nothing
        End If
        Try
            Dim buildFolders As String() = {Path.DirectorySeparatorChar & "bin" & Path.DirectorySeparatorChar, Path.DirectorySeparatorChar & "obj" & Path.DirectorySeparatorChar}
            For Each pattern As String In s_visualStudioTargets
                Dim found As String = Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories).
                    Where(Function(f As String) Not buildFolders.Any(Function(b As String) f.Contains(b, StringComparison.OrdinalIgnoreCase))).
                    OrderBy(Function(f As String) f.Count(Function(c As Char) c = Path.DirectorySeparatorChar)).
                    ThenBy(Function(f As String) f, StringComparer.OrdinalIgnoreCase).
                    FirstOrDefault()
                If found IsNot Nothing Then
                    Return found
                End If
            Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            ' a folder that can't be read has nothing to open
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' Opens the solution or project of the converted folder in Visual Studio: the newest installed one when vswhere finds it,
    ''' otherwise whatever the file type is opened with.
    ''' </summary>
    Friend Function LaunchVisualStudio(folder As String) As Boolean
        Dim target As String = FindVisualStudioTarget(folder)
        If target Is Nothing Then
            Return False
        End If
        Try
            Dim q As String = ChrW(34)
            Dim devenv As String = FindDevenv()
            If devenv IsNot Nothing Then
                Process.Start(New ProcessStartInfo(devenv, $"{q}{target}{q}") With {.UseShellExecute = False})
            Else
                Process.Start(New ProcessStartInfo(target) With {.UseShellExecute = True})
            End If
            Return True
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            Return False
        End Try
    End Function

    Private Function FindDevenv() As String
        Try
            Dim vswhere As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe")
            If Not File.Exists(vswhere) Then
                Return Nothing
            End If
            Dim startInfo As New ProcessStartInfo(vswhere, "-latest -property productPath") With {.UseShellExecute = False, .RedirectStandardOutput = True, .CreateNoWindow = True}
            Using process1 As Process = Process.Start(startInfo)
                Dim output As String = process1.StandardOutput.ReadToEnd().Trim()
                process1.WaitForExit(5000)
                Return If(output.Length > 0 AndAlso File.Exists(output), output, Nothing)
            End Using
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is IOException
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' A terminal in the folder: Windows Terminal where there is one, otherwise a console window.
    ''' </summary>
    Friend Function LaunchTerminal(folder As String) As Boolean
        Try
            Dim q As String = ChrW(34)
            Try
                Process.Start(New ProcessStartInfo("wt.exe", $"-d {q}{folder}{q}") With {.UseShellExecute = True})
                Return True
            Catch ex As System.ComponentModel.Win32Exception
                ' no Windows Terminal
            End Try
            Process.Start(New ProcessStartInfo("cmd.exe") With {.UseShellExecute = True, .WorkingDirectory = folder})
            Return True
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            Return False
        End Try
    End Function

    ''' <summary>
    ''' Opens a folder in Visual Studio Code: the program itself where it is usually installed, otherwise the code command.
    ''' </summary>
    Friend Function LaunchVsCode(folder As String) As Boolean
        Try
            Dim q As String = ChrW(34)
            Dim candidates As String() = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft VS Code", "Code.exe")}
            Dim exe As String = candidates.FirstOrDefault(Function(c As String) File.Exists(c))
            If exe IsNot Nothing Then
                Process.Start(New ProcessStartInfo(exe, $"{q}{folder}{q}") With {.UseShellExecute = False})
                Return True
            End If
            Process.Start(New ProcessStartInfo("cmd.exe", $"/c code {q}{folder}{q}") With {.UseShellExecute = False, .CreateNoWindow = True})
            Return True
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            Return False
        End Try
    End Function

End Module

''' <summary>
''' A dialog with text that can be selected, with a button that copies all of it, and the choices that go with the report.
''' </summary>
Friend NotInheritable Class ReportDialog
    Inherits Form

    Private ReadOnly _text As RichTextBox
    Private ReadOnly _markdown As String
    Private ReadOnly _actions As ReportActions
    Private ReadOnly _exportAnyway As CheckBox
    Private ReadOnly _openFolder As CheckBox
    Private ReadOnly _openUnavailable As Boolean
    Private ReadOnly _closeButton As Button

    Friend Sub New(title As String, report As String, Optional actions As ReportActions = Nothing)
        _actions = actions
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
        ' what is shown is the Markdown as rich text; what the Copy button copies is the Markdown itself
        _markdown = report
        _text = New RichTextBox With {
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Both,
            .WordWrap = False,
            .DetectUrls = False,
            .BackColor = SystemColors.Window,
            .ForeColor = SystemColors.WindowText,
            .Dock = DockStyle.Fill}
        MarkdownRenderer.Render(_text, report)

        ' both buttons get the same margins, so that they line up
        Dim buttonMargin As New Padding(gap \ 3, 0, 0, 0)
        Dim copyButton As New Button With {.Text = "Copy", .AutoSize = True, .Margin = buttonMargin}
        AddHandler copyButton.Click, AddressOf Me.CopyReport
        _closeButton = New Button With {.Text = "Close", .AutoSize = True, .Margin = buttonMargin}
        AddHandler _closeButton.Click, AddressOf Me.CloseWithChoices
        Dim buttons As New FlowLayoutPanel With {
            .FlowDirection = FlowDirection.RightToLeft,
            .AutoSize = True,
            .WrapContents = False,
            .Anchor = AnchorStyles.Right Or AnchorStyles.Bottom,
            .Margin = New Padding(0)}
        buttons.Controls.Add(_closeButton)
        buttons.Controls.Add(copyButton)

        ' at the left: the icon that tells how it went, and the choices, one above the other
        Dim bar As New TableLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .AutoSize = True,
            .ColumnCount = 3,
            .RowCount = 1,
            .Padding = New Padding(gap)}
        bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        bar.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0!))
        bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        bar.RowStyles.Add(New RowStyle(SizeType.AutoSize))

        If actions IsNot Nothing Then
            Dim pixels As Integer = Me.LogicalToDeviceUnits(28)
            Dim image As Bitmap
            Select Case actions.Severity
                Case ReportSeverity.Success
                    image = MessageDialog.CreateSuccessImage(pixels)
                Case ReportSeverity.Warning
                    image = MessageDialog.CreateTroubleImage(pixels, serious:=False)
                Case Else
                    image = MessageDialog.CreateTroubleImage(pixels, serious:=True)
            End Select
            bar.Controls.Add(New PictureBox With {
                .Image = image,
                .SizeMode = PictureBoxSizeMode.CenterImage,
                .Size = New Size(pixels, pixels),
                .Margin = New Padding(0, 0, gap, 0),
                .Anchor = AnchorStyles.Left Or AnchorStyles.Top}, 0, 0)

            Dim choices As New FlowLayoutPanel With {
                .FlowDirection = FlowDirection.TopDown,
                .AutoSize = True,
                .WrapContents = False,
                .Anchor = AnchorStyles.Left Or AnchorStyles.Top,
                .Margin = New Padding(0)}
            If actions.CanExportAnyway Then
                _exportAnyway = New CheckBox With {.Text = "Copy what could be converted to the target folder anyway", .AutoSize = True, .Margin = New Padding(0, 0, 0, gap \ 4)}
                AddHandler _exportAnyway.CheckedChanged, AddressOf Me.ChoicesChanged
                choices.Controls.Add(_exportAnyway)
            End If
            If Not String.IsNullOrEmpty(actions.TargetFolder) Then
                _openFolder = New CheckBox With {.Text = $"Open the target folder in {OpenTargetName()}", .AutoSize = True, .Margin = New Padding(0)}
                If CurrentSettings.OpenTargetWith = "VisualStudio" Then
                    ' Visual Studio opens a solution or a project, so it is only offered when the result has one (what is still to be copied is not there yet)
                    _openFolder.Text = "Open the converted project in Visual Studio"
                    _openUnavailable = Not actions.CanExportAnyway AndAlso FindVisualStudioTarget(actions.TargetFolder) Is Nothing
                    If _openUnavailable Then
                        _openFolder.Text = "Open in Visual Studio (there is no .slnx, .sln or .vbproj in the target)"
                        _openFolder.Enabled = False
                    End If
                End If
                ' it is the choice of the user: the result is what is looked at first, the folder is for later
                _openFolder.Checked = False
                AddHandler _openFolder.CheckedChanged, AddressOf Me.ChoicesChanged
                choices.Controls.Add(_openFolder)
            End If
            bar.Controls.Add(choices, 1, 0)
        End If
        bar.Controls.Add(buttons, 2, 0)

        Dim holder As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(gap, gap, gap, 0)}
        holder.Controls.Add(_text)
        Me.Controls.Add(holder)
        Me.Controls.Add(bar)
        Me.AcceptButton = _closeButton
        Me.ChoicesChanged(Me, EventArgs.Empty)
    End Sub

    ''' <summary>
    ''' The file explorer is only offered once the copy is chosen, when there is something to be copied; the button says
    ''' what it will do.
    ''' </summary>
    Private Sub ChoicesChanged(sender As Object, e As EventArgs)
        If _openFolder IsNot Nothing AndAlso _exportAnyway IsNot Nothing Then
            _openFolder.Enabled = _exportAnyway.Checked AndAlso Not _openUnavailable
            If Not _exportAnyway.Checked Then
                _openFolder.Checked = False
            End If
        End If
        Dim export As Boolean = _exportAnyway IsNot Nothing AndAlso _exportAnyway.Checked
        Dim open As Boolean = _openFolder IsNot Nothing AndAlso _openFolder.Checked
        _closeButton.Text = If(export, If(open, "Copy and open", "Copy"), If(open, "Open", "Close"))
    End Sub

    Private Sub CloseWithChoices(sender As Object, e As EventArgs)
        If _actions IsNot Nothing Then
            _actions.ExportAnyway = _exportAnyway IsNot Nothing AndAlso _exportAnyway.Checked
            _actions.OpenFolder = _openFolder IsNot Nothing AndAlso _openFolder.Checked
        End If
        Me.DialogResult = DialogResult.OK
    End Sub

    ' closing the window without the button makes no choice
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = Keys.Escape Then
            Me.DialogResult = DialogResult.Cancel
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _text.Select(0, 0)
    End Sub

    Private Sub CopyReport(sender As Object, e As EventArgs)
        Try
            Clipboard.SetText(_markdown)
            Me.Text = "Convert C# to Visual Basic - copied to the clipboard as Markdown"
        Catch ex As System.Runtime.InteropServices.ExternalException
            Me.Text = "Convert C# to Visual Basic - the clipboard is in use by another program"
        End Try
    End Sub

End Class
