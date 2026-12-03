' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.IO
Imports System.Text
Imports System.Threading
Imports Microsoft.CodeAnalysis
Imports Microsoft.VisualBasic.FileIO

Partial Public Class Form1
    Implements IConversionHost
    Private Shared _loading As Boolean = True
    Friend _doNotFailOnError As Boolean
    ''' <summary>The files of the conversion of many files that have a problem, for the report at its end.</summary>
    ''' <summary>The TODO comments the converter left in the converted files: what is left to do by hand.</summary>
    ''' <summary>The number of files the conversion of many files left alone: on the ignore list, empty, or skipped by the converter (auto-generated).</summary>
    ''' <summary>What the conversion of many files did, for the summary of the report.</summary>
    ''' <summary>The folder the paths of the report are shown relative to.</summary>
    ''' <summary>The framework picked for the projects that target several, kept for the rest of the conversion.</summary>
    ''' <summary>When set, the paths in the progress panel are shown relative to it (the zip conversion works in a temporary folder).</summary>
    ' the title of the progress panel while a zip is converted, and where it is in its projects
    Friend _inColorize As Boolean
    Public Const ProjectGitHubUrl As String = "https://github.com/dualbrain/CSharpToVB/"
    Public CurrentThemeDictionary As Dictionary(Of String, ColorDescriptor)

    Public Sub New()
        Me.InitializeComponent()
    End Sub

    Private Property CurrentBuffer As RichTextBox = Nothing
    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property LanguageBuffersToSearch As LanguageBufferToSearch = LanguageBufferToSearch.Csharp
    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property ResourceManager As ComponentResourceManager = New ComponentResourceManager(GetType(Form1))
    Private Sub ProgressPanel1_AbortRequested(sender As Object, e As EventArgs) Handles ProgressPanel1.AbortRequested
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
        _cancellationTokenSource.Cancel()
        Application.DoEvents()
    End Sub

    Private Sub ProgressPanel1_AbortButtonEntered(sender As Object, e As EventArgs) Handles ProgressPanel1.AbortButtonEntered
        LocalUseWaitCursor(Me, waitCursorEnable:=False)
    End Sub

    Private Sub ProgressPanel1_AbortButtonLeft(sender As Object, e As EventArgs) Handles ProgressPanel1.AbortButtonLeft
        LocalUseWaitCursor(Me, waitCursorEnable:=Me.ProgressPanel1.IsBusy)
    End Sub

    Private Sub ContextMenuCopy_Click(sender As Object, e As EventArgs) Handles ContextMenuCopy.Click
        Dim sourceControl As RichTextBox
        Select Case True
            Case TypeOf Me.ContextMenuStrip1.SourceControl Is RichTextBox
                sourceControl = TryCast(Me.ContextMenuStrip1.SourceControl, RichTextBox)
            Case TypeOf Me.ContextMenuStrip1.SourceControl Is ListBox
                Dim selectedItem As NumberedListItem = CType(CType(Me.ContextMenuStrip1.SourceControl, ListBox).SelectedItem, NumberedListItem)
                Clipboard.SetText(selectedItem.SourceFileWithPath)
                Exit Sub
            Case Else
                If TypeOf Me.CurrentBuffer Is RichTextBox Then
                    sourceControl = Me.CurrentBuffer
                Else
                    Exit Sub
                End If
        End Select
        sourceControl.Copy()
    End Sub

    Private Sub ContextMenuCut_Click(sender As Object, e As EventArgs) Handles ContextMenuCut.Click
        Dim sourceControl As RichTextBox = TryCast(Me.ContextMenuStrip1.SourceControl, RichTextBox)
        If sourceControl Is Nothing Then
            If TypeOf Me.CurrentBuffer Is RichTextBox Then
                sourceControl = Me.CurrentBuffer
            Else
                Exit Sub
            End If
        End If
        sourceControl.Cut()
    End Sub

    Private Async Sub ContextMenuPaste_Click(sender As Object, e As EventArgs) Handles ContextMenuPaste.Click

        Dim sourceControl As RichTextBox = TryCast(Me.ContextMenuStrip1.SourceControl, RichTextBox)
        If sourceControl Is Nothing Then
            If TypeOf Me.CurrentBuffer Is RichTextBox Then
                sourceControl = Me.CurrentBuffer
            Else
                Exit Sub
            End If
        End If
        If sourceControl IsNot Nothing AndAlso (sourceControl.CanPaste(DataFormats.GetFormat(DataFormats.Rtf)) OrElse
                                                sourceControl.CanPaste(DataFormats.GetFormat(DataFormats.Text))
                                               ) Then
            Dim isWholeSnippet As Boolean = Me.IsWholeSnippetPaste(sourceControl, Clipboard.GetText(TextDataFormat.Text))
            If Me.IsLinkPasteTarget(sourceControl, Clipboard.GetText(TextDataFormat.Text)) AndAlso Await Me.OfferRemoteLinkAsync(Clipboard.GetText(TextDataFormat.Text)).ConfigureAwait(True) Then
                Exit Sub
            End If
            _inColorize = True
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            sourceControl.SelectedText = Clipboard.GetText(TextDataFormat.Text)
            _inColorize = False
            If Me.CurrentBuffer.Equals(Me.ConversionInput) Then
                Colorize(Me, GetClassifiedRanges(sourceControl.Text, LanguageNames.CSharp).ToList(), sourceControl, sourceControl.Lines.Length, New List(Of Diagnostic))
            Else
                If Me.CurrentBuffer.Equals(Me.ConversionOutput) Then
                    Colorize(Me, GetClassifiedRanges(sourceControl.Text, LanguageNames.VisualBasic).ToList(), sourceControl, sourceControl.Lines.Length, New List(Of Diagnostic))
                End If
            End If
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            If isWholeSnippet Then
                Await Me.ConvertSnippetAndCopyResultAsync()
            End If
        End If
    End Sub

    Private Sub ContextMenuRedo_Click(sender As Object, e As EventArgs) Handles ContextMenuRedo.Click
        Dim sourceControl As RichTextBox = TryCast(Me.ContextMenuStrip1.SourceControl, RichTextBox)
        If sourceControl Is Nothing Then
            If TypeOf Me.CurrentBuffer Is RichTextBox Then
                sourceControl = Me.CurrentBuffer
            Else
                Exit Sub
            End If
        End If
        If sourceControl.CanRedo Then
            sourceControl.Redo()
        End If
    End Sub

    Private Sub ContextMenuSelectAll_Click(sender As Object, e As EventArgs) Handles ContextMenuSelectAll.Click
        Dim sourceControl As RichTextBox = TryCast(Me.ContextMenuStrip1.SourceControl, RichTextBox)
        If sourceControl Is Nothing Then
            If TypeOf Me.CurrentBuffer Is RichTextBox Then
                sourceControl = Me.CurrentBuffer
            Else
                Exit Sub
            End If
        End If
        sourceControl.Focus()
        sourceControl.SelectAll()
    End Sub

    Private Sub ContextMenuStrip1_Opening(sender As Object, e As CancelEventArgs) Handles ContextMenuStrip1.Opening
        If Me.ProgressPanel1.IsBusy Then
            e.Cancel = True
            Return
        End If
        Dim contextMenu As ContextMenuStrip = CType(sender, ContextMenuStrip)
        ' the commands of a pane are only in its menu, and the lists only have the editing commands
        Dim isCSharpPane As Boolean = Me.ContextMenuStrip1.SourceControl Is Me.ConversionInput
        Dim isVisualBasicPane As Boolean = Me.ContextMenuStrip1.SourceControl Is Me.ConversionOutput
        Me.ContextMenuClear.Visible = isCSharpPane
        Me.ContextMenuConvertSnippet.Visible = isCSharpPane
        Me.ContextMenuConvertTopLevel.Visible = isCSharpPane
        Me.ContextMenuIgnoreFile.Visible = isCSharpPane
        Me.ContextMenuIgnoreFile.Enabled = My.Settings.MRU_Data IsNot Nothing AndAlso My.Settings.MRU_Data.Count > 0
        Me.ContextMenuCompile.Visible = isVisualBasicPane
        Me.ContextMenuSaveAs.Visible = isVisualBasicPane
        Me.ContextMenuSeparatorActions.Visible = isCSharpPane OrElse isVisualBasicPane
        Me.ContextMenuClear.Enabled = Me.ConversionInput.TextLength > 0
        Me.ContextMenuConvertSnippet.Enabled = Me.CanConvert()
        Me.ContextMenuConvertTopLevel.Enabled = Me.CanConvert()
        Me.ContextMenuCompile.Enabled = Me.ConversionOutput.TextLength > 0
        Me.ContextMenuSaveAs.Enabled = Me._resultOfConversion IsNot Nothing AndAlso Me._resultOfConversion.ResultStatus = ConversionResult.ResultTriState.Success
        Dim sourceRtb As RichTextBox = TryCast(Me.ContextMenuStrip1.SourceControl, RichTextBox)
        If sourceRtb IsNot Nothing Then
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuCopy))).Enabled = sourceRtb.TextLength > 0 And sourceRtb.SelectedText.Any
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuCut))).Enabled = sourceRtb.TextLength > 0 And sourceRtb.SelectedText.Any
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuPaste))).Enabled = sourceRtb.CanPaste(DataFormats.GetFormat(DataFormats.Rtf)) OrElse sourceRtb.CanPaste(DataFormats.GetFormat(DataFormats.Text))
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuRedo))).Enabled = sourceRtb.CanRedo
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuUndo))).Enabled = sourceRtb.CanUndo
            Exit Sub
        End If
        If TypeOf Me.ContextMenuStrip1.SourceControl Is ListBox Then
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuCut))).Enabled = False
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuPaste))).Enabled = False
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuRedo))).Enabled = False
            contextMenu.Items(contextMenu.IndexOf(NameOf(ContextMenuUndo))).Enabled = False
        End If
    End Sub

    Private Sub ContextMenuClear_Click(sender As Object, e As EventArgs) Handles ContextMenuClear.Click
        Me.ConversionInput.Clear()
        Me.ConversionInput.Focus()
    End Sub

    Private Sub ContextMenuCompile_Click(sender As Object, e As EventArgs) Handles ContextMenuCompile.Click
        Me.CompileOutput()
    End Sub

    ''' <summary>
    ''' True when there is C# to convert and no conversion is running.
    ''' </summary>
    Private Function CanConvert() As Boolean
        Return Me.ConversionInput.TextLength > 0 AndAlso Not Me.ProgressPanel1.IsBusy
    End Function

    ''' <summary>
    ''' Ctrl+S converts the snippet and Ctrl+T converts top-level statements, both copy the result, wherever the focus is.
    ''' </summary>
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = (Keys.Control Or Keys.S) Then
            If Me.CanConvert() Then Me.ContextMenuConvertSnippet.PerformClick()
            Return True
        End If
        If keyData = (Keys.Alt Or Keys.A) Then
            If Me._resultOfConversion IsNot Nothing AndAlso Me._resultOfConversion.ResultStatus = ConversionResult.ResultTriState.Success Then Me.ContextMenuSaveAs.PerformClick()
            Return True
        End If
        If keyData = (Keys.Control Or Keys.T) Then
            If Me.CanConvert() Then Me.ContextMenuConvertTopLevel.PerformClick()
            Return True
        End If
        If (keyData = (Keys.Control Or Keys.V) OrElse keyData = (Keys.Shift Or Keys.Insert)) AndAlso Me.ConversionInput.Focused AndAlso Clipboard.ContainsText() Then
            ' a link to code on GitHub or GitLab is offered for download, any other text is pasted by the editor
            Dim clipboardText As String = Clipboard.GetText(TextDataFormat.Text)
            Dim location As RemoteLocation = Nothing
            If Me.IsLinkPasteTarget(Me.ConversionInput, clipboardText) AndAlso RemoteSources.TryParse(clipboardText, location) Then
                Me.BeginInvoke(Async Sub()
                                   If Not Await Me.OfferRemoteLinkAsync(clipboardText).ConfigureAwait(True) Then
                                       Me.ConversionInput.Paste(DataFormats.GetFormat(DataFormats.Text))
                                   End If
                               End Sub)
                Return True
            End If
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Private Sub ContextMenuUndo_Click(sender As Object, e As EventArgs) Handles ContextMenuUndo.Click
        Dim sourceControl As RichTextBox = CType(Me.ContextMenuStrip1.SourceControl, RichTextBox)
        If sourceControl Is Nothing Then
            If TypeOf Me.CurrentBuffer Is RichTextBox Then
                sourceControl = Me.CurrentBuffer
            Else
                Exit Sub
            End If
        End If
        If sourceControl.CanUndo Then
            sourceControl.Undo()
        End If
    End Sub

    Private Sub ConversionInput_Enter(sender As Object, e As EventArgs) Handles ConversionInput.Enter
        Me.CurrentBuffer = CType(sender, RichTextBox)
    End Sub

    Private Sub ConversionInput_MouseEnter(sender As Object, e As EventArgs) Handles ConversionInput.MouseEnter
        Me.CurrentBuffer = CType(sender, RichTextBox)
    End Sub

    Private Sub ConversionInput_TextChanged(sender As Object, e As EventArgs) Handles ConversionInput.TextChanged
        Dim inputBufferInUse As Boolean = Me.SetSearchControls(True)
        If Not _inColorize Then
            Colorize1Range(Me.ConversionInput, LanguageNames.CSharp)
        End If
    End Sub

    Private Sub ConversionOutput_Enter(sender As Object, e As EventArgs) Handles ConversionOutput.Enter
        Me.CurrentBuffer = CType(sender, RichTextBox)
    End Sub

    Private Sub ConversionOutput_MouseEnter(sender As Object, e As EventArgs) Handles ConversionOutput.MouseEnter
        Me.CurrentBuffer = CType(sender, RichTextBox)
    End Sub

    Private Sub ConversionOutput_TextChanged(sender As Object, e As EventArgs) Handles ConversionOutput.TextChanged
        Dim outputBufferInUse As Boolean = CType(sender, RichTextBox).TextLength > 0
        If Not _inColorize Then
            Colorize1Range(Me.ConversionOutput, LanguageNames.VisualBasic)
        End If
        Me.SetSearchControls()
    End Sub

    ''' <summary>
    ''' The version without its trailing zeros: v6, v6.1 or v6.1.2.
    ''' </summary>
    Private Shared Function ShortVersion(version As Version) As String
        Dim build As Integer = Math.Max(version.Build, 0)
        If build <> 0 Then Return $"v{version.Major}.{version.Minor}.{build}"
        If version.Minor <> 0 Then Return $"v{version.Major}.{version.Minor}"
        Return $"v{version.Major}"
    End Function

    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles Me.Load
        UiThread.Initialize()
        Dim placementRestored As Boolean = Me.RestoreWindowPlacement()
#If DEBUG Then
        Me.AddShowSplashMenuItem()
#End If
        Me.StatusStripVersion.Text = ShortVersion(My.Application.Info.Version)
        Me.SplitContainer1.SplitterDistance = Me.SplitContainer1.Height - (Me.SplitContainer1.Panel2.Height + 15)

        ' Load all settings
        If My.Settings.UpgradeRequired Then
            My.Settings.Upgrade()
            My.Settings.UpgradeRequired = False
            My.Settings.Save()
        End If
        If My.Settings.IgnoreFileList Is Nothing Then
            My.Settings.IgnoreFileList = New Specialized.StringCollection
        End If

        ConversionResult.IndentationSize = If(CliOptions.Startup?.IndentationSize, My.Settings.IndentationSize)
        Me.UpdateLastFileMenu()
        Me.TSFindFindWhatComboBox.TsFindWhatMruUpdateUi()

        ' display MRU if there are any items to display...
        Me.MenuFileRecent.DropDownItems.FileMenuMruUpdateUi(AddressOf Me.Menu_MRUList_Click)

        If String.IsNullOrWhiteSpace(My.Settings.DefaultProjectDirectory) Then
            My.Settings.DefaultProjectDirectory = GetLatestVisualStudioProjectPath()
        End If

        If My.Settings.EditorFont Is Nothing OrElse My.Settings.EditorFont.Name <> My.Settings.EditorFontName Then
            My.Settings.EditorFont = New Font("Consolas", 11.25!, FontStyle.Regular)
            My.Settings.EditorFontName = "Consolas"
        End If
        Me.ConversionInput.Font = My.Settings.EditorFont
        Me.ConversionOutput.Font = My.Settings.EditorFont
        My.Settings.Save()

        Me.FileListListBox.Height = Me.SplitContainer1.Panel2.ClientSize.Height
        Me.ErrorListListBox.Height = Me.SplitContainer1.Panel2.ClientSize.Height

        If My.Settings.LastProject.Length > 0 Then
            Me.MenuFileLastProject.Text = $"Last Project - {My.Settings.LastProject}"
            Me.MenuFileLastProject.Enabled = True
        End If
        If My.Settings.LastSolution.Length > 0 Then
            Me.MenuFileLastSolution.Text = $"Last Solution - {My.Settings.LastSolution}"
            Me.MenuFileLastSolution.Enabled = True
        End If
        If Not placementRestored Then Me.CenterToScreen()
        Me.ToolTipErrorList.SetToolTip(Me.ErrorListListBox, "Double-Click to scroll to VB error")
        Me.ToolTipFileList.SetToolTip(Me.FileListListBox, "Double-Click to open C# and corresponding VB file if available")
        Me.TSFindLookInComboBox.SelectedIndex = 0
        Me.TSFindMatchCaseCheckBox.Checked = My.Settings.TSFindMatchCase
        Me.TSFindMatchWholeWordCheckBox.Checked = My.Settings.TSFindMatchWholeWord
        Application.DoEvents()
        UpdateColorDictionariesFromFile()
        Me.CurrentThemeDictionary = If(IsDarkMode, _darkModeColorDictionary, _lightModeColorDictionary)
        If IsDarkMode Then Me.UseDarkMenuIcons()
        Me.ApplyContextMenuGlyphs()
        Me.ApplyEditorLook()
        _loading = False
        Me.LineNumbersForConversionInput.Visible = My.Settings.ShowSourceLineNumbers
        Me.LineNumbersForConversionOutput.Visible = My.Settings.ShowDestinationLineNumbers
        Me.SplitContainer1.SplitterIncrement = Me.FileListListBox.ItemHeight + 2
        Me.CreateEditorDivider()
        Me.ResizeRichTextBuffers()
        DefaultColor = CurrentThemeDictionary(ThemeDefaultColor)
    End Sub

    Private Sub Form1_Resize(sender As Object, e As EventArgs) Handles Me.Resize
        Me.ResizeRichTextBuffers()
    End Sub

    Private Sub Form1_FormClosing(sender As Object, e As FormClosingEventArgs) Handles Me.FormClosing
        ' RestoreBounds is the normal-state rectangle even while maximized or minimized.
        My.Settings.WindowBounds = If(Me.WindowState = FormWindowState.Normal, Me.Bounds, Me.RestoreBounds)
        My.Settings.WindowMaximized = (Me.WindowState = FormWindowState.Maximized)
        My.Settings.Save()
    End Sub

    Private Sub LineNumbers_For_RichTextBoxInput_Resize(sender As Object, e As EventArgs) Handles LineNumbersForConversionInput.Resize
        Me.ResizeRichTextBuffers()
    End Sub

    ' Don't save state here only if user changes
    Private Sub LineNumbers_For_RichTextBoxInput_VisibleChanged(sender As Object, e As EventArgs) Handles LineNumbersForConversionInput.VisibleChanged
        Me.ResizeRichTextBuffers()
    End Sub

    Private Sub LineNumbers_For_RichTextBoxOutput_Resize(sender As Object, e As EventArgs) Handles LineNumbersForConversionOutput.Resize
        Me.ResizeRichTextBuffers()
    End Sub

    ' Don't save state here only if user changes
    Private Sub LineNumbers_For_RichTextBoxOutput_VisibleChanged(sender As Object, e As EventArgs) Handles LineNumbersForConversionOutput.VisibleChanged
        Me.ResizeRichTextBuffers()
    End Sub

    Private Sub ListboxErrorList_DoubleClick(sender As Object, e As EventArgs) Handles ErrorListListBox.DoubleClick
        Dim box As ListBox = DirectCast(sender, ListBox)
        If box.Text.Length = 0 Then
            Exit Sub
        End If
        Dim lineText As String = box.Text
        If Not lineText.StartsWith("BC", StringComparison.Ordinal) Then
            Exit Sub
        End If
        Dim startIndex As Integer = lineText.IndexOf(" Line = ", StringComparison.OrdinalIgnoreCase) + 8
        If startIndex <= 0 Then
            Exit Sub
        End If
        Dim count As Integer = lineText.Substring(startIndex).IndexOf(" ", StringComparison.OrdinalIgnoreCase)
        Dim lineStartPosition As Integer = Me.ConversionOutput.GetFirstCharIndexFromLine(CInt(lineText.Substring(startIndex, count)) - 1)

        If lineStartPosition > 0 AndAlso Me.ConversionOutput.SelectionStart <> lineStartPosition Then
            Me.ConversionOutput.Select(lineStartPosition, 0)
            Me.ConversionOutput.ScrollToCaret()
        End If
    End Sub

    Private Sub ListBoxErrorList_SelectedValueChanged(sender As Object, e As EventArgs) Handles ErrorListListBox.SelectedValueChanged
        Me.ErrorListListBox.Enabled = Me.ErrorListListBox.Items.Count > 0
    End Sub

    Private Sub ListBoxFileList_DoubleClick(sender As Object, e As EventArgs) Handles FileListListBox.DoubleClick
        Using fileList As ListBox = CType(sender, ListBox)
            If fileList.Items.Count = 0 Then
                Exit Sub
            End If
            Dim item As NumberedListItem = CType(fileList.SelectedItem, NumberedListItem)

            Dim sourceFileNameWithPath As String = item.SourceFileWithPath
            If String.IsNullOrWhiteSpace(sourceFileNameWithPath) OrElse Not File.Exists(sourceFileNameWithPath) Then
                Exit Sub
            End If
            SetButtonStopCursorAndCancelToken(Me, True)
            LoadInputBufferFromStream(Me, sourceFileNameWithPath)
            Dim convertedFileNameWithPath As String = item.ValueItem
            If Not File.Exists(convertedFileNameWithPath) Then
                SetButtonStopCursorAndCancelToken(Me, False)
                Exit Sub
            End If

            LoadOutputBufferFromStream(Me, convertedFileNameWithPath)
            SetButtonStopCursorAndCancelToken(Me, False)
        End Using
    End Sub

    Private Sub ListBoxFileList_SelectedValueChanged(sender As Object, e As EventArgs) Handles FileListListBox.SelectedValueChanged
        Me.FileListListBox.Enabled = Me.FileListListBox.Items.Count > 0
    End Sub

    Private Sub CompileOutput()
        Me.ErrorListListBox.Items.Clear()

        If String.IsNullOrWhiteSpace(Me.ConversionOutput.Text) Then
            Exit Sub
        End If
        Me.ErrorListListBox.Text = ""
        Dim preprocessorSymbols As New List(Of KeyValuePair(Of String, Object)) From {
            New KeyValuePair(Of String, Object)(My.Settings.Framework, True)
        }
        Compile_Colorize(Me, Me.ConversionOutput.Text, preprocessorSymbols)
    End Sub

    ''' <summary>
    ''' Converts the snippet and, when that worked, copies the Visual Basic result as Ctrl+C would.
    ''' </summary>
    Private Async Sub MenuConvertConvertSnippet_Click(sender As Object, e As EventArgs) Handles ContextMenuConvertSnippet.Click
        Await Me.ConvertSnippetAsync()
        If _requestToConvert.CancelToken.IsCancellationRequested Then
            Exit Sub
        End If
        Me.CopyConversionResult()
    End Sub

    ''' <summary>
    ''' A file with statements outside of any type (no Main, no enclosing class) is a top level program.
    ''' </summary>
    Private Shared Function HasTopLevelStatements(code As String) As Boolean
        Try
            Dim root As Microsoft.CodeAnalysis.SyntaxNode = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code).GetRoot()
            Return root.ChildNodes().OfType(Of Microsoft.CodeAnalysis.CSharp.Syntax.GlobalStatementSyntax)().Any()
        Catch ex As Exception
            Return False
        End Try
    End Function

    Private Async Function ConvertSnippetAsync(Optional wrap As Boolean = False) As Task
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
        Me.ProgressPanel1.Title = If(wrap, "Converting top level statements", "Converting snippet")
        Await Me.ConvertSnippetOfTopLevelStmt(Me.ConversionInput.Text, wrapTopLevelStatements:=wrap)
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
    End Function

    ''' <summary>
    ''' A paste is a whole snippet when it goes into the C# pane and either the pane is empty or all of its text is selected,
    ''' so that the paste replaces everything.
    ''' </summary>
    Private Function IsWholeSnippetPaste(target As RichTextBox, pastedText As String) As Boolean
        Return target Is Me.ConversionInput AndAlso
               Not String.IsNullOrWhiteSpace(pastedText) AndAlso
               (target.TextLength = 0 OrElse target.SelectionLength = target.TextLength)
    End Function

    ''' <summary>
    ''' A link is offered for download whenever it is pasted into the C# pane, whatever is in the pane: the link is not code to put among the code.
    ''' </summary>
    Private Function IsLinkPasteTarget(target As RichTextBox, pastedText As String) As Boolean
        Return target Is Me.ConversionInput AndAlso Not String.IsNullOrWhiteSpace(pastedText)
    End Function

    ''' <summary>
    ''' Converts the snippet in the C# pane and puts the Visual Basic result on the clipboard, as Ctrl+S followed by Ctrl+C would.
    ''' </summary>
    Private Async Function ConvertSnippetAndCopyResultAsync(Optional isFile As Boolean = False) As Task
        Dim wrap As Boolean = False
        If HasTopLevelStatements(Me.ConversionInput.Text) Then
            If isFile Then
                ' a file of statements is a program
                wrap = True
            Else
                ' pasted statements are a snippet as well as the body of a program, only the user knows which
                Select Case ThemedMsgBox("The code has statements outside of any type, it can be converted as a top level program " &
                                         "(placed in Module Program and Sub Main) or as a snippet (the statements are left as they are)." & vbCrLf & vbCrLf &
                                         "Yes: convert as a top level program" & vbCrLf &
                                         "No: convert as a snippet",
                                         MsgBoxStyle.YesNoCancel Or MsgBoxStyle.Question Or MsgBoxStyle.MsgBoxSetForeground,
                                         "Convert C# to Visual Basic")
                    Case MsgBoxResult.Yes
                        wrap = True
                    Case MsgBoxResult.Cancel
                        Exit Function
                End Select
            End If
        End If
        Await Me.ConvertSnippetAsync(wrap)
        If _requestToConvert.CancelToken.IsCancellationRequested Then
            Exit Function
        End If
        Me.CopyConversionResult()
    End Function

    ''' <summary>
    ''' Puts the Visual Basic result on the clipboard when the conversion succeeded, and says in the status bar what happened.
    ''' </summary>
    Private Sub CopyConversionResult()
        If _resultOfConversion Is Nothing OrElse
           _resultOfConversion.ResultStatus = ConversionResult.ResultTriState.Failure OrElse
           String.IsNullOrWhiteSpace(Me.ConversionOutput.Text) Then
            Me.StatusStripCurrentFileName.Text = "Conversion failed, nothing was copied to the clipboard"
            Exit Sub
        End If
        Try
            Clipboard.SetText(Me.ConversionOutput.Text)
        Catch ex As System.Runtime.InteropServices.ExternalException
            ' the clipboard is in use by another process; the result is still shown in the output pane
            Me.StatusStripCurrentFileName.Text = "The clipboard is in use by another program, nothing was copied"
            Exit Sub
        End Try
        Dim errorCount As Integer = _resultOfConversion.GetFilteredListOfFailures().Count
        Me.StatusStripCurrentFileName.Text = If(errorCount = 0,
                                                "Copied to clipboard, compiled with no errors",
                                                $"Copied to clipboard, {errorCount} compile {If(errorCount = 1, "error", "errors")}")
    End Sub

    Private Async Sub MenuConvertConvertTopLevelStmts_Click(sender As Object, e As EventArgs) Handles ContextMenuConvertTopLevel.Click
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
        ' A top level program: the statements are placed in Module Program / Sub Main
        Await Me.ConvertSnippetOfTopLevelStmt(Me.ConversionInput.Text, wrapTopLevelStatements:=True)
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
        If _requestToConvert.CancelToken.IsCancellationRequested Then
            Exit Sub
        End If
        Me.CopyConversionResult()
    End Sub

    ''' <summary>
    ''' Looks for the project or solution that a folder holds. A solution is preferred to a project.
    ''' </summary>
    ''' <returns>
    ''' Nothing when the folder has neither, so that its C# files are converted on their own,
    ''' an empty string when there are several and none was chosen, otherwise the file to convert.
    ''' </returns>
    Private Function FindProjectOrSolution(folderName As String) As String
        Dim candidates As String() = Directory.GetFiles(folderName, "*.sln").Concat(Directory.GetFiles(folderName, "*.slnx")).ToArray
        If candidates.Length = 0 Then
            candidates = Directory.GetFiles(folderName, "*.csproj")
        End If
        Select Case candidates.Length
            Case 0
                Return Nothing
            Case 1
                Return candidates(0)
            Case Else
                With Me.OpenFileDialog1
                    .AddExtension = True
                    .CheckFileExists = True
                    .CheckPathExists = True
                    .FileName = ""
                    .Filter = "C# Project or Solution (*.csproj, *.sln, *.slnx)|*.csproj; *.sln; *.slnx"
                    .FilterIndex = 0
                    .InitialDirectory = folderName
                    .Multiselect = False
                    .Title = "More than one project or solution was found, select the one to convert"
                    .ValidateNames = True
                    Return If(.ShowDialog(Me) = DialogResult.OK, .FileName, "")
                End With
        End Select
    End Function

    Private Async Sub MenuFileOpenFolder_Click(sender As Object, e As EventArgs) Handles MenuFileOpenFolder.Click
        Dim sourceFolderName As String
        Using browseFolderDialog As New FolderBrowserDialog
            With browseFolderDialog
                .Description = $"Select folder to convert..."
                .SelectedPath = My.Settings.DefaultProjectDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
                .ShowNewFolderButton = False
                If .ShowDialog(Me) <> DialogResult.OK Then
                    Exit Sub
                End If
                sourceFolderName = .SelectedPath
            End With
        End Using
        Await Me.ConvertFolderAsync(sourceFolderName)
    End Sub

    ''' <summary>
    ''' Converts a folder, through the project or solution it holds when it has one,
    ''' otherwise file by file. Used by the Open Folder menu and by dropping a folder.
    ''' </summary>
    Private Async Function ConvertFolderAsync(sourceFolderName As String) As Task
        If Not Me.MenuFileOpenFolder.Enabled OrElse Me.ProgressPanel1.IsBusy Then
            Exit Function
        End If
        Me.MenuFileOpenFolder.Enabled = False
        Me.StatusStripCurrentFileName.Text = ""
        Try
            If Not Directory.Exists(sourceFolderName) Then
                ThemedMsgBox($"{sourceFolderName} is not a directory.",
                       MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation Or MsgBoxStyle.MsgBoxSetForeground,
                       Title:="Convert C# to Visual Basic")
                Exit Function
            End If
            ' a folder that holds a project or solution is converted through it, so that its references and frameworks are used
            Dim projectOrSolution As String = Me.FindProjectOrSolution(sourceFolderName)
            If projectOrSolution IsNot Nothing Then
                If projectOrSolution.Length > 0 Then
                    Me.StatusStripCurrentFileName.Text = $"Found {Path.GetFileName(projectOrSolution)}, converting it as a project"
                    ProcessProjectOrSolutionAsync(Me, projectOrSolution)
                End If
                Exit Function
            End If
            Dim fullFolderPath As (SolutionRoot As String, ProjectRelativePath As String) = Me.GetSavePath(sourceFolderName, promptIfDirExists:=True)
            Dim solutionSavePath As String = Path.Combine(fullFolderPath.SolutionRoot, fullFolderPath.ProjectRelativePath)
            If String.IsNullOrWhiteSpace(solutionSavePath) Then
                ThemedMsgBox($"Conversion aborted.",
                       MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation Or MsgBoxStyle.MsgBoxSetForeground,
                       Title:="Convert C# to Visual Basic")
                Exit Function
            End If
            Dim lastFileNameWithPath As String = Me.AskToResumeFolderConversion(sourceFolderName)
            Dim stats As New ProcessingStats(lastFileNameWithPath)
            Dim prompt As String
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            Me.ProgressPanel1.Title = "Converting folder"

            If Await Task.Run(Function() ProcessFilesAsync(Me,
                                                           sourceFolderName,
                                                           solutionSavePath,
                                                           sourceLanguageExtension:="cs",
                                                           stats,
                                                           cancelToken:=_cancellationTokenSource.Token
                                                          )).ConfigureAwait(True) Then
                stats._elapsedTimer.Stop()
                If _cancellationTokenSource.Token.IsCancellationRequested Then
                    prompt = $"Conversion canceled, {stats.FilesProcessed} files completed successfully."
                Else
                    prompt = $"Conversion completed, {stats.FilesProcessed} files completed, with {My.Settings.IgnoreFileList.Count} files ignored, in {stats._elapsedTimer.Elapsed:hh\:mm\:ss}."
                End If
            Else
                stats._elapsedTimer.Stop()
                prompt = "Conversion stopped."
            End If
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            ShowConversionResult(Me, prompt, targetFolder:=solutionSavePath)
        Finally
            Me.MenuFileOpenFolder.Enabled = True
        End Try
    End Function

    ''' <summary>
    ''' When the last file converted is in the folder, asks whether to carry on from it.
    ''' </summary>
    ''' <returns>The file to resume from, or an empty string to start over.</returns>
    Private Function AskToResumeFolderConversion(folderName As String) As String
        If My.Settings.MRU_Data Is Nothing OrElse My.Settings.MRU_Data.Count = 0 Then
            Return ""
        End If
        Dim lastFile As String = My.Settings.MRU_Data.Last
        If String.IsNullOrWhiteSpace(lastFile) OrElse Not File.Exists(lastFile) Then
            Return ""
        End If
        Dim root As String = Path.GetFullPath(folderName).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
        If Not Path.GetFullPath(lastFile).StartsWith(root, StringComparison.OrdinalIgnoreCase) Then
            Return ""
        End If
        Dim answer As MsgBoxResult = ThemedMsgBox($"Resume from the last file converted?{vbCrLf}{vbCrLf}{lastFile}{vbCrLf}{vbCrLf}Choose No to start over from the first file.",
                                                  MsgBoxStyle.YesNo Or MsgBoxStyle.Question Or MsgBoxStyle.MsgBoxSetForeground,
                                                  Title:="Convert C# to Visual Basic")
        Return If(answer = MsgBoxResult.Yes, lastFile, "")
    End Function

    Private Sub MenuEdit_DropDownOpening(sender As Object, e As EventArgs) Handles MenuEdit.DropDownOpening
        If Me.TSFindToolStrip.Visible Then
            Me.MenuEditFind.Text = $"Hide &Find Toolbar"
        Else
            Me.MenuEditFind.Text = $"Show &Find Toolbar"
        End If
        If TypeOf Me.CurrentBuffer Is RichTextBox Then
            Dim sourceBuffer As RichTextBox = Me.CurrentBuffer
            Me.MenuEditCopy.Enabled = sourceBuffer.TextLength > 0 AndAlso sourceBuffer.SelectedText.Length > 0
            Me.MenuEditCut.Enabled = sourceBuffer.TextLength > 0 AndAlso sourceBuffer.SelectedText.Length > 0
            Me.MenuEditPaste.Enabled = sourceBuffer.CanPaste(DataFormats.GetFormat(DataFormats.Rtf)) OrElse sourceBuffer.CanPaste(DataFormats.GetFormat(DataFormats.Text))
            Me.MenuEditUndo.Enabled = sourceBuffer.CanUndo
            Me.MenuEditRedo.Enabled = sourceBuffer.CanRedo
        Else
            Me.MenuEditCut.Enabled = False
            Me.MenuEditPaste.Enabled = False
            Me.MenuEditUndo.Enabled = False
            Me.MenuEditRedo.Enabled = False
        End If
    End Sub

    Private Sub MenuEditCopy_Click(sender As Object, e As EventArgs) Handles MenuEditCopy.Click
        If Me.CurrentBuffer IsNot Nothing Then
            Me.CurrentBuffer.Copy()
        End If
    End Sub

    Private Sub MenuEditCut_Click(sender As Object, e As EventArgs) Handles MenuEditCut.Click
        If Me.CurrentBuffer IsNot Nothing Then
            Me.CurrentBuffer.Cut()
        End If
    End Sub

    Private Sub MenuEditFind_Click(sender As Object, e As EventArgs) Handles MenuEditFind.Click
        Me.TSFindToolStrip.Visible = Not Me.TSFindToolStrip.Visible
    End Sub

    Private Async Sub MenuEditPaste_Click(sender As Object, e As EventArgs) Handles MenuEditPaste.Click
        If Me.CurrentBuffer IsNot Nothing Then
            Dim isWholeSnippet As Boolean = Me.IsWholeSnippetPaste(Me.CurrentBuffer, Clipboard.GetText(TextDataFormat.Text))
            If Me.IsLinkPasteTarget(Me.CurrentBuffer, Clipboard.GetText(TextDataFormat.Text)) AndAlso Await Me.OfferRemoteLinkAsync(Clipboard.GetText(TextDataFormat.Text)).ConfigureAwait(True) Then
                Exit Sub
            End If
            _inColorize = True
            Me.CurrentBuffer.SelectedText = Clipboard.GetText(TextDataFormat.Text)
            _inColorize = False
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            If Me.CurrentBuffer.Equals(Me.ConversionInput) Then
                Colorize(Me, GetClassifiedRanges(Me.CurrentBuffer.Text, LanguageNames.CSharp).ToList(), Me.CurrentBuffer, Me.CurrentBuffer.Lines.Length, New List(Of Diagnostic))
            Else
                If Me.CurrentBuffer.Equals(Me.ConversionOutput) Then
                    Colorize(Me, GetClassifiedRanges(Me.CurrentBuffer.Text, LanguageNames.VisualBasic).ToList(), Me.CurrentBuffer, Me.CurrentBuffer.Lines.Length, New List(Of Diagnostic))
                End If
            End If
            Me.CurrentBuffer.Focus()
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            If isWholeSnippet Then
                Await Me.ConvertSnippetAndCopyResultAsync()
            End If
        End If
    End Sub

    Private Sub MenuEditRedo_Click(sender As Object, e As EventArgs) Handles MenuEditRedo.Click
        Dim sourceControl As RichTextBox = Me.CurrentBuffer
        If sourceControl IsNot Nothing AndAlso sourceControl.CanRedo Then
            sourceControl.Focus()
            sourceControl.Redo()
        End If

    End Sub

    Private Sub MenuEditSelectAll_Click(sender As Object, e As EventArgs) Handles MenuEditSelectAll.Click
        Dim sourceControl As RichTextBox = Me.CurrentBuffer
        If sourceControl IsNot Nothing Then
            sourceControl.Focus()
            sourceControl.SelectAll()
        End If
    End Sub

    Private Sub MenuEditUndo_Click(sender As Object, e As EventArgs) Handles MenuEditUndo.Click
        Dim sourceControl As RichTextBox = Me.CurrentBuffer
        If sourceControl IsNot Nothing AndAlso sourceControl.CanUndo Then
            sourceControl.Undo()
        End If
    End Sub

    Private Sub MenuFileExit_Click(sender As Object, e As EventArgs) Handles MenuFileExit.Click
        Me.Close()
        End
    End Sub

    Private Async Sub MenuFileLastFolder_Click(sender As Object, e As EventArgs) Handles MenuFileLastFolder.Click
        If My.Settings.MRU_Data Is Nothing OrElse My.Settings.MRU_Data.Count = 0 Then
            Exit Sub
        End If
        Dim folderName As String = Path.GetDirectoryName(My.Settings.MRU_Data.Last)
        If Directory.Exists(folderName) Then
            Dim fullFolderPath As (SolutionRoot As String, ProjectRelativePath As String) = Me.GetSavePath(folderName, promptIfDirExists:=True)
            Dim targetSavePath As String = Path.Combine(fullFolderPath.SolutionRoot, fullFolderPath.ProjectRelativePath)
            If String.IsNullOrWhiteSpace(targetSavePath) Then
                Exit Sub
            End If
            ' This path is a directory.
            Dim lastFileNameWithPath As String = Me.AskToResumeFolderConversion(folderName)
            Dim stats As New ProcessingStats(lastFileNameWithPath)
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            Me.ProgressPanel1.Title = "Converting folder"
            If Await Task.Run(Function() ProcessFilesAsync(Me, folderName, targetSavePath, "cs", stats, _cancellationTokenSource.Token)).ConfigureAwait(True) Then
                ThemedMsgBox($"Conversion completed.",
                       MsgBoxStyle.OkOnly Or MsgBoxStyle.Information Or MsgBoxStyle.MsgBoxSetForeground)
            End If
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
        Else
            ThemedMsgBox($"{folderName} Is Not a directory.",
                   MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation Or MsgBoxStyle.MsgBoxSetForeground)
        End If
    End Sub

    Private Sub MenuFileLastProject_Click(sender As Object, e As EventArgs) Handles MenuFileLastProject.Click
        Dim projectFileName As String = My.Settings.LastProject
        ProcessProjectOrSolutionAsync(Me, projectFileName)
    End Sub

    Private Sub MenuFileLastSolution_Click(sender As Object, e As EventArgs) Handles MenuFileLastSolution.Click
        Dim solutionFileName As String = My.Settings.LastSolution
        ProcessProjectOrSolutionAsync(Me, solutionFileName)
    End Sub

    Private Async Sub MenuFileOpen_Click(sender As Object, e As EventArgs) Handles MenuFileOpen.Click
        Dim zipFileName As String = Nothing
        With Me.OpenFileDialog1
            .AddExtension = True
            .DefaultExt = "cs"
            .InitialDirectory = My.Settings.DefaultProjectDirectory
            .FileName = ""
            .Filter = $"C# Code Files (*.cs)|*.cs|Zip of C# code (*.zip)|*.zip"
            .FilterIndex = 0
            .Multiselect = False
            .ReadOnlyChecked = True
            .Title = $"Open C# Source file or a zip of C# code"
            .ValidateNames = True
            If .ShowDialog = DialogResult.OK Then
                If .FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) Then
                    zipFileName = .FileName
                Else
                    OpenSourceFile(Me, .FileName)
                End If
            End If
        End With
        If zipFileName IsNot Nothing Then
            Await Me.ConvertZipFileAsync(zipFileName)
        End If
    End Sub

    ''' <summary>
    ''' Asks where to put the result, then converts a zip of C# code (such as GitHub's Download ZIP) as an extraction
    ''' would place its files, with the C# turned into Visual Basic.
    ''' </summary>
    Private Async Function ConvertZipFileAsync(zipPath As String) As Task
        If Me.ProgressPanel1.IsBusy Then
            Exit Function
        End If
        Dim target As (TargetFolder As String, ClearTarget As Boolean)? = Me.AskForConvertedFilesFolder(Path.GetFileName(zipPath))
        If target Is Nothing Then
            Exit Function
        End If
        Dim outcome As ZipConversionOutcome = Await Task.Run(Function() ConvertZipAsync(Me, zipPath, target.Value.TargetFolder, target.Value.ClearTarget)).ConfigureAwait(True)
        Await Me.ShowZipOutcomeAsync(outcome, target.Value.TargetFolder)
    End Function

    ''' <summary>
    ''' Asks for the folder that gets the converted files, and what to do with what is in it.
    ''' </summary>
    ''' <returns>Nothing when the user cancels.</returns>
    Private Function AskForConvertedFilesFolder(sourceName As String) As (TargetFolder As String, ClearTarget As Boolean)?
        Dim targetFolder As String
        Using browseFolderDialog As New FolderBrowserDialog
            With browseFolderDialog
                .Description = $"Select the folder for the converted files of {sourceName}..."
                ' the dialog starts where the converted files were put the last time
                Dim startFolder As String = If(Not String.IsNullOrWhiteSpace(My.Settings.LastTargetFolder) AndAlso Directory.Exists(My.Settings.LastTargetFolder), My.Settings.LastTargetFolder, My.Settings.DefaultProjectDirectory)
                .SelectedPath = startFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
                .ShowNewFolderButton = True
                If .ShowDialog(Me) <> DialogResult.OK Then
                    Return Nothing
                End If
                targetFolder = .SelectedPath
                My.Settings.LastTargetFolder = targetFolder
                My.Settings.Save()
            End With
        End Using
        Dim clearTarget As Boolean = False
        Me.Session.TargetActionOverride = Nothing
        If Directory.Exists(targetFolder) AndAlso Directory.EnumerateFileSystemEntries(targetFolder).Any() Then
            ' what to do with the old contents is decided now, as the preferences say or by asking, and done once the conversion is over
            Dim action As ExistingTargetAction? = ExistingTargetUtilities.DecideAction(targetFolder)
            If action Is Nothing Then
                Return Nothing
            End If
            Me.Session.TargetActionOverride = action
            clearTarget = action.Value <> ExistingTargetAction.Overwrite
        End If
        Directory.CreateDirectory(targetFolder)
        Return (targetFolder, clearTarget)
    End Function

    Private Async Function ShowZipOutcomeAsync(outcome As ZipConversionOutcome, targetFolder As String) As Task
        Try
            Dim actions As New ReportActions With {
                .Severity = If(outcome.Serious, ReportSeverity.Serious, If(Me.ConversionProblems.Count > 0 OrElse Not outcome.Succeeded, ReportSeverity.Warning, ReportSeverity.Success)),
                .TargetFolder = outcome.TargetFolder,
                .CanExportAnyway = outcome.CanExportAnyway}
            ShowConversionResult(Me, outcome.Message, failed:=Not outcome.Succeeded, actions:=actions)
            If actions.ExportAnyway AndAlso outcome.CanExportAnyway Then
                Dim copied As Integer = Await CopyToTargetAsync(Me, outcome.ConvertedRoot, targetFolder, outcome.ClearTarget).ConfigureAwait(True)
                Me.StatusStripCurrentFileName.Text = $"{copied:N0} files were copied to {targetFolder}"
            End If
            If actions.OpenFolder AndAlso Directory.Exists(targetFolder) Then
                OpenTargetFolder(targetFolder)
            End If
        Finally
            outcome.Discard()
        End Try
    End Function

    ''' <summary>The client for the links, one for the whole run of the program.</summary>
    Private Shared ReadOnly s_remoteClient As Net.Http.HttpClient = RemoteSources.CreateClient()

    ''' <summary>
    ''' When the text is only a link to C# code on GitHub or GitLab, asks whether to download it and, when the answer is yes, converts
    ''' what is there as a zip of it would be: a single C# file is loaded into the editor, anything else is converted into a folder.
    ''' </summary>
    ''' <returns>True when the link was taken (downloaded, or the download was canceled), False when the text is to be pasted as it is.</returns>
    Private Async Function OfferRemoteLinkAsync(text As String) As Task(Of Boolean)
        Dim location As RemoteLocation = Nothing
        If Me.ProgressPanel1.IsBusy OrElse Not RemoteSources.TryParse(text, location) Then
            Return False
        End If
        Dim limits As New RemoteLimits
        Dim answer As MsgBoxResult
        If location.Host = RemoteHost.Zip Then
            answer = ThemedMsgBox($"The text is a link to the zip file {location.DisplayName} on {New Uri(location.Link).Host}.{vbCrLf}{vbCrLf}" &
                                  $"Download it and convert the C# code in it? The file is at most {RemoteZipMaxBytes \ (1024 * 1024)} MB, nothing is run, and the files are removed once they are converted.{vbCrLf}{vbCrLf}Choose No to paste the link as text.",
                                  MsgBoxStyle.YesNo Or MsgBoxStyle.Question Or MsgBoxStyle.MsgBoxSetForeground,
                                  Title:="Convert C# to Visual Basic")
        Else
            answer = ThemedMsgBox($"The text is a link to {location.DisplayName} on {New Uri(location.Link).Host}.{vbCrLf}{vbCrLf}" &
                                                  $"Download the C# code there and convert it? Only the files of a C# project are downloaded, at most {limits.MaxFiles:N0} files and {limits.MaxTotalBytes \ (1024 * 1024)} MB, " &
                                                  $"nothing is run, and the files are removed once they are converted.{vbCrLf}{vbCrLf}Choose No to paste the link as text.",
                                                  MsgBoxStyle.YesNo Or MsgBoxStyle.Question Or MsgBoxStyle.MsgBoxSetForeground,
                                                  Title:="Convert C# to Visual Basic")
        End If
        If answer <> MsgBoxResult.Yes Then
            Return False
        End If
        ' what was in the editors, and the lists of the last conversion, are not what the link is converted into
        Me.ConversionInput.Clear()
        Me.ConversionOutput.Clear()
        Me.ErrorListListBox.Items.Clear()
        Me.FileListListBox.Items.Clear()
        Await Me.DownloadAndConvertAsync(location).ConfigureAwait(True)
        Return True
    End Function

    ''' <summary>The most that is downloaded of a link to a zip file.</summary>
    Private Const RemoteZipMaxBytes As Long = 1024L * 1024 * 1024

    ''' <summary>A link to a zip file is downloaded and converted as the zip file is when it is opened.</summary>
    Private Async Function DownloadAndConvertZipAsync(location As RemoteLocation) As Task
        Dim stage As String = Path.Combine(Path.GetTempPath(), "CSharpToVB", Guid.NewGuid().ToString("N"))
        Dim zipName As String = RemoteFolderName(location)
        Dim zipPath As String = Path.Combine(stage, "download", If(zipName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase), zipName, zipName & ".zip"))
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
        Try
            Me.ProgressPanel1.Title = $"Downloading {location.DisplayName}"
            Dim progress As New Progress(Of String)(Sub(message As String) Me.ProgressPanel1.SetStatus(message))
            Await New RemoteSources(s_remoteClient).DownloadZipAsync(location, zipPath, RemoteZipMaxBytes, _cancellationTokenSource.Token, progress).ConfigureAwait(True)
        Catch ex As RemoteSourceException
            DeleteStage(stage)
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            ThemedMsgBox(ex.Message, MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation Or MsgBoxStyle.MsgBoxSetForeground, Title:="Convert C# to Visual Basic")
            Exit Function
        Catch ex As Exception When TypeOf ex Is OperationCanceledException OrElse TypeOf ex Is Net.Http.HttpRequestException
            DeleteStage(stage)
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            If TypeOf ex Is Net.Http.HttpRequestException Then
                ThemedMsgBox($"The zip file could not be downloaded: {ex.Message}", MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation Or MsgBoxStyle.MsgBoxSetForeground, Title:="Convert C# to Visual Basic")
            End If
            Exit Function
        End Try
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
        Dim target As (TargetFolder As String, ClearTarget As Boolean)? = Me.AskForConvertedFilesFolder(Path.GetFileNameWithoutExtension(zipPath))
        If target Is Nothing Then
            DeleteStage(stage)
            Exit Function
        End If
        Dim outcome As ZipConversionOutcome = Await Task.Run(Function() ConvertZipAsync(Me, zipPath, target.Value.TargetFolder, target.Value.ClearTarget, downloadedFrom:=location.Link)).ConfigureAwait(True)
        DeleteStage(stage)
        Await Me.ShowZipOutcomeAsync(outcome, target.Value.TargetFolder).ConfigureAwait(True)
    End Function

    Private Async Function DownloadAndConvertAsync(location As RemoteLocation) As Task
        If location.Host = RemoteHost.Zip Then
            Await Me.DownloadAndConvertZipAsync(location).ConfigureAwait(True)
            Exit Function
        End If
        Dim stage As String = Path.Combine(Path.GetTempPath(), "CSharpToVB", Guid.NewGuid().ToString("N"))
        Dim name As String = RemoteFolderName(location)
        ' a folder of GitHub is put where it is in the repository (below a folder of the stage), so that the Directory.Packages.props of the
        ' folders above it can be put above it too and the projects find the versions of their packages
        Dim downloadFolder As String = Path.Combine(stage, name)
        Dim ancestorLimit As String = Nothing
        If location.Host = RemoteHost.GitHub AndAlso Not location.IsFile AndAlso location.RefAndPath.Count > 1 Then
            Dim invalid As Char() = Path.GetInvalidFileNameChars()
            Dim segments As String() = location.RefAndPath.Skip(1).Select(Function(segment As String) New String(segment.Select(Function(c As Char) If(invalid.Contains(c), "_"c, c)).ToArray())).ToArray()
            downloadFolder = Path.Combine({stage, "repo"}.Concat(segments).ToArray())
            ancestorLimit = stage
        End If
        Dim result As RemoteDownloadResult = Nothing
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
        Try
            Me.ProgressPanel1.Title = $"Downloading {location.DisplayName}"
            Dim progress As New Progress(Of String)(Sub(message As String) Me.ProgressPanel1.SetStatus(message))
            result = Await New RemoteSources(s_remoteClient).DownloadAsync(location, downloadFolder, _cancellationTokenSource.Token, progress, ancestorLimit).ConfigureAwait(True)
        Catch ex As RemoteSourceException
            DeleteStage(stage)
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            ThemedMsgBox(ex.Message, MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation Or MsgBoxStyle.MsgBoxSetForeground, Title:="Convert C# to Visual Basic")
            Exit Function
        Catch ex As OperationCanceledException
            DeleteStage(stage)
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            Exit Function
        End Try
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
        If result.Skipped.Count > 0 Then
            Me.StatusStripCurrentFileName.Text = $"{result.Skipped.Count:N0} files were left out: {String.Join(", ", result.Skipped.Take(3))}{If(result.Skipped.Count > 3, ", ...", "")}"
        End If
        ' a single C# file is what the editor is for
        Dim files As String() = Directory.GetFiles(downloadFolder, "*", System.IO.SearchOption.AllDirectories)
        If files.Length = 1 AndAlso files(0).EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
            OpenSourceFile(Me, files(0))
            DeleteStage(stage)
            If Me.ConversionInput.TextLength > 0 Then
                Await Me.ConvertSnippetAndCopyResultAsync(isFile:=True).ConfigureAwait(True)
            End If
            Exit Function
        End If
        Dim target As (TargetFolder As String, ClearTarget As Boolean)? = Me.AskForConvertedFilesFolder(location.DisplayName)
        If target Is Nothing Then
            DeleteStage(stage)
            Exit Function
        End If
        Dim outcome As ZipConversionOutcome = Await Task.Run(Function() ConvertZipAsync(Me, downloadFolder, target.Value.TargetFolder, target.Value.ClearTarget,
                                                                    preparedStage:=stage, preparedRoot:=downloadFolder, sourceName:=location.DisplayName,
                                                                    downloadedFrom:=location.Link, downloadedFileCount:=result.FileCount)).ConfigureAwait(True)
        Await Me.ShowZipOutcomeAsync(outcome, target.Value.TargetFolder).ConfigureAwait(True)
    End Function

    ''' <summary>The name of the folder the files of a link are put in, which is what the converted result is called.</summary>
    Private Shared Function RemoteFolderName(location As RemoteLocation) As String
        Dim candidate As String = If(location.Host = RemoteHost.Gist, "gist-" & location.GistId, location.RefAndPath.LastOrDefault())
        If location.RefAndPath.Count <= 1 AndAlso location.Host <> RemoteHost.Gist Then
            candidate = location.Project.Split("/"c).Last()
        End If
        Dim invalid As Char() = Path.GetInvalidFileNameChars()
        Dim cleaned As String = New String(If(candidate, "download").Select(Function(c As Char) If(invalid.Contains(c), "_"c, c)).ToArray()).Trim().TrimEnd("."c)
        Return If(cleaned.Length = 0, "download", cleaned)
    End Function

    Private Sub MenuFileOpenProject_Click(sender As Object, e As EventArgs) Handles MenuFileConvertProject.Click
        With Me.OpenFileDialog1
            .AddExtension = True
            .CheckFileExists = True
            .CheckPathExists = True
            .FileName = ""
            .Filter = $"C# Project or Solution (*.csproj, *.sln, *.slnx)|*.csproj; *.sln; *.slnx"
            .FilterIndex = 0
            .Multiselect = False
            .ReadOnlyChecked = True
            .Title = $"Open Project/Solution"
            .ValidateNames = True
            If .ShowDialog <> DialogResult.OK Then
                Exit Sub
            End If
            ProcessProjectOrSolutionAsync(Me, .FileName)
        End With
    End Sub

    ''' <summary>
    ''' The paths in a drop. Explorer drops files, VS Code drops its own list of files, and other editors
    ''' drop the path as text or as a file URI.
    ''' </summary>
    Private Shared Function GetDroppedPaths(data As IDataObject) As List(Of String)
        Dim paths As New List(Of String)
        Dim files As String() = TryCast(data.GetData(DataFormats.FileDrop), String())
        If files IsNot Nothing Then
            paths.AddRange(files)
        End If
        If paths.Count = 0 AndAlso data.GetDataPresent("CodeFiles") Then
            Try
                Dim listed As String() = System.Text.Json.JsonSerializer.Deserialize(Of String())(Convert.ToString(data.GetData("CodeFiles")))
                paths.AddRange(listed.Where(Function(f As String) File.Exists(f) OrElse Directory.Exists(f)))
            Catch ex As Exception
                ' not a list of files, the other formats are tried
            End Try
        End If
        If paths.Count = 0 AndAlso data.GetDataPresent(DataFormats.UnicodeText) Then
            For Each line As String In Convert.ToString(data.GetData(DataFormats.UnicodeText)).Split({vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries)
                Dim candidate As String = line.Trim().Trim(ChrW(34))
                Dim fileUri As Uri = Nothing
                If Uri.TryCreate(candidate, UriKind.Absolute, fileUri) AndAlso fileUri.IsFile Then
                    candidate = fileUri.LocalPath
                End If
                If candidate.Length < 260 AndAlso Path.IsPathRooted(candidate) AndAlso (File.Exists(candidate) OrElse Directory.Exists(candidate)) Then
                    paths.Add(candidate)
                End If
            Next
        End If
        Return paths
    End Function

    ''' <summary>
    ''' What a dropped file is for: a C# file is loaded into the editor, while a zip of C# code, a project or a
    ''' solution is converted, and so is a folder, through the project or solution it holds or file by file.
    ''' Nothing is asked here, since this also runs while the item is dragged over the window.
    ''' </summary>
    Private Function GetDroppedItem(e As DragEventArgs) As String
        If Me.ProgressPanel1.IsBusy Then
            Return Nothing
        End If
        Dim dropped As List(Of String) = GetDroppedPaths(e.Data)
        If dropped.Count <> 1 Then
            Return Nothing
        End If
        Dim item As String = dropped(0)
        If Directory.Exists(item) Then
            Return item
        End If
        If item.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) OrElse
           item.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) OrElse
           item.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) OrElse
           IsSolutionFile(item) Then
            Return item
        End If
        Return Nothing
    End Function

    Private Sub ConversionInput_DragEnter(sender As Object, e As DragEventArgs) Handles ConversionInput.DragEnter, ConversionInputPanelEx.DragEnter
        If Me.ProgressPanel1.IsBusy Then
            e.Effect = DragDropEffects.None
            Return
        End If
        If Me.GetDroppedItem(e) IsNot Nothing Then
            e.Effect = DragDropEffects.Copy
        ElseIf sender Is Me.ConversionInputPanelEx OrElse e.Data.GetDataPresent(DataFormats.FileDrop) Then
            e.Effect = DragDropEffects.None
        End If
    End Sub

    Private Async Sub ConversionInput_DragDrop(sender As Object, e As DragEventArgs) Handles ConversionInput.DragDrop, ConversionInputPanelEx.DragDrop
        Dim item As String = Me.GetDroppedItem(e)
        If item Is Nothing Then
            ' dropped text is treated as a paste: the editor takes it and, when it is a whole snippet, it is converted and copied
            Dim droppedText As String = TryCast(e.Data.GetData(DataFormats.UnicodeText), String)
            Dim droppedLocation As RemoteLocation = Nothing
            If Me.IsLinkPasteTarget(Me.ConversionInput, droppedText) AndAlso RemoteSources.TryParse(droppedText, droppedLocation) Then
                If Await Me.OfferRemoteLinkAsync(droppedText).ConfigureAwait(True) Then
                    ' the editor has taken the text of the link by now, it is not code
                    Await Task.Delay(150)
                    If Me.ConversionInput.Text.Trim() = droppedText.Trim() Then
                        Me.ConversionInput.Clear()
                    End If
                    Exit Sub
                End If
            End If
            If Me.IsWholeSnippetPaste(Me.ConversionInput, droppedText) Then
                If Me.ConversionInput.TextLength > 0 Then
                    Me.ConversionInput.Clear()
                End If
                ' the editor inserts the text itself once this handler is done
                Await Task.Delay(150)
                If Me.ConversionInput.TextLength > 0 Then
                    Await Me.ConvertSnippetAndCopyResultAsync()
                End If
            End If
            Exit Sub
        End If
        Await Me.OpenItemAsync(item)
    End Sub

    ''' <summary>Opens what a path or link names, as dropping it on the window does: a file of C# is loaded and converted, a folder, zip, project or solution is converted.</summary>
    Private Async Function OpenItemAsync(item As String) As Task
        Dim location As RemoteLocation = Nothing
        If RemoteSources.TryParse(item, location) Then
            Await Me.DownloadAndConvertAsync(location).ConfigureAwait(True)
            Exit Function
        End If
        If Directory.Exists(item) Then
            Await Me.ConvertFolderAsync(item)
        ElseIf item.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) Then
            Await Me.ConvertZipFileAsync(item)
        ElseIf item.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
            OpenSourceFile(Me, item)
            ' a dropped file replaces the whole snippet, so it is converted and copied as a paste of a whole snippet is
            If Me.ConversionInput.TextLength > 0 Then
                Await Me.ConvertSnippetAndCopyResultAsync(isFile:=True)
            End If
        Else
            ProcessProjectOrSolutionAsync(Me, item)
        End If
    End Function

    ''' <summary>The input that the command line gave, opened as if it were dropped; the options that are not about an input were taken at startup.</summary>
    Friend Sub TakeInput(options As CliOptions)
        If options.Input Is Nothing OrElse options.Input = "-" Then
            Me.Activate()
            Return
        End If
        CliOptions.Startup = options
        If Me.WindowState = FormWindowState.Minimized Then Me.WindowState = FormWindowState.Normal
        Me.Activate()
        Dim location As RemoteLocation = Nothing
        Dim item As String = If(RemoteSources.TryParse(options.Input, location), options.Input, Path.GetFullPath(options.Input))
        Me.BeginInvoke(Async Sub() Await Me.OpenItemAsync(item))
    End Sub

    Private Sub Form1_Shown(sender As Object, e As EventArgs) Handles Me.Shown
        Dim input As String = CliOptions.Startup?.Input
        If input IsNot Nothing AndAlso input <> "-" Then
            Me.TakeInput(CliOptions.Startup)
        End If
    End Sub

    Private Sub ContextMenuSaveAs_Click(sender As Object, e As EventArgs) Handles ContextMenuSaveAs.Click

        Me.SaveFileDialog1.AddExtension = True
        Me.SaveFileDialog1.CreatePrompt = False
        Me.SaveFileDialog1.DefaultExt = "vb"
        Me.SaveFileDialog1.FileName = Path.ChangeExtension(Me.OpenFileDialog1.SafeFileName, "vb")
        Me.SaveFileDialog1.Filter = $"VB Code Files (*.vb)|*.vb"
        Me.SaveFileDialog1.FilterIndex = 0
        Me.SaveFileDialog1.OverwritePrompt = True
        Me.SaveFileDialog1.SupportMultiDottedExtensions = False
        Me.SaveFileDialog1.Title = $"Save {Me.SaveFileDialog1.DefaultExt} Output..."
        Me.SaveFileDialog1.ValidateNames = True
        Dim fileSaveResult As DialogResult = Me.SaveFileDialog1.ShowDialog
        If fileSaveResult = DialogResult.OK Then
            Me.ConversionOutput.SaveFile(Me.SaveFileDialog1.FileName, RichTextBoxStreamType.PlainText)
        End If
    End Sub

#If DEBUG Then
    ''' <summary>
    ''' For testing the splash screen: only in a debug build.
    ''' </summary>
    Private Sub AddShowSplashMenuItem()
        Dim item As New ToolStripMenuItem("Show Splash Screen (debug)")
        AddHandler item.Click, AddressOf Me.MenuHelpShowSplashMenuItem_Click
        Me.MenuHelp.DropDownItems.Add(item)
    End Sub

    Private Sub MenuHelpShowSplashMenuItem_Click(sender As Object, e As EventArgs)
        Using splash As New SplashScreen1()
            splash.ShowDialog(Me)
        End Using
    End Sub
#End If

    Private Sub MenuHelpAboutMenuItem_Click(sender As Object, e As EventArgs) Handles MenuHelpAboutMenuItem.Click
        Using about As New AboutBox1()
            about.ShowDialog()
        End Using
    End Sub

    Private Sub MenuHelpReportIssueMenuItem_Click(sender As Object, e As EventArgs) Handles MenuHelpReportIssueMenuItem.Click
        OpenUrlInBrowser($"{ProjectGitHubUrl}issues")
    End Sub

    Private Sub MenuFilePreferences_Click(sender As Object, e As EventArgs) Handles MenuFilePreferences.Click
        Using preferences As New PreferencesDialog With {.MainForm = Me}
            If preferences.ShowDialog(Me) = DialogResult.OK AndAlso Not String.IsNullOrWhiteSpace(preferences.FileToLoad) Then
                OpenSourceFile(Me, preferences.FileToLoad)
            End If
        End Using
    End Sub

    ''' <summary>
    ''' The line numbers of an editor are shown when its preference is on and hidden when it is off, whatever the editor holds.
    ''' </summary>
    Friend Sub ApplyLineNumberPreferences()
        Me.LineNumbersForConversionInput.Visible = My.Settings.ShowSourceLineNumbers
        Me.LineNumbersForConversionOutput.Visible = My.Settings.ShowDestinationLineNumbers
        Me.ResizeRichTextBuffers()
    End Sub

    Private Sub ContextMenuIgnoreFile_Click(sender As Object, e As EventArgs) Handles ContextMenuIgnoreFile.Click
        If My.Settings.IgnoreFileList Is Nothing Then
            My.Settings.IgnoreFileList = New Specialized.StringCollection
        End If
        Dim srcFileNameWithPath As String = My.Settings.MRU_Data.Last
        If Not My.Settings.IgnoreFileList.Contains(srcFileNameWithPath) Then
            My.Settings.IgnoreFileList.Add(srcFileNameWithPath)
            My.Settings.Save()
        End If
    End Sub

    Private Sub SplitContainer1_SplitterMoved(sender As Object, e As SplitterEventArgs) Handles SplitContainer1.SplitterMoved
        Me.FileListPanelEx.Height = Me.SplitContainer1.Panel2.ClientSize.Height
        Me.ErrorListPanelEx.Height = Me.SplitContainer1.Panel2.ClientSize.Height
        Me.ResizeRichTextBuffers()
    End Sub

    Private Sub StatusStripCurrentFileName_MouseDown(sender As Object, e As MouseEventArgs) Handles StatusStripCurrentFileName.MouseDown
        If e.Button = MouseButtons.Right Then
            Clipboard.SetText(text:=CType(sender, ToolStripStatusLabel).Text)
        End If
    End Sub

    Protected Overrides Sub OnLoad(e As EventArgs)
        Me.SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.UserPaint Or ControlStyles.DoubleBuffer, True)
        ' enable events...
        MyBase.OnLoad(e)
    End Sub

#Region "TSFind Events"

    Private Sub TSFindClearHighlightsButton_Click(sender As Object, e As EventArgs) Handles TSFindClearHighlightsButton.Click
        Dim selectionStart As Integer
        _inColorize = True
        If Me.LanguageBuffersToSearch.IsFlagSet(LanguageBufferToSearch.Csharp) Then
            selectionStart = Me.ConversionInput.SelectionStart
            Me.ConversionInput.SelectAll()
            Me.ConversionInput.SelectionBackColor = DefaultColor.Background
            Me.ConversionInput.Select(selectionStart, 0)
            Me.ConversionInput.ScrollToCaret()
        End If
        If Me.LanguageBuffersToSearch.IsFlagSet(LanguageBufferToSearch.VisualBasic) Then
            selectionStart = Me.ConversionOutput.SelectionStart
            Me.ConversionOutput.SelectAll()
            Me.ConversionOutput.SelectionBackColor = DefaultColor.Background
            Me.ConversionOutput.Select(selectionStart, 0)
            Me.ConversionOutput.ScrollToCaret()
        End If
        Application.DoEvents()
        _inColorize = False
    End Sub

    Private Sub TSFindFindNextButton_Click(sender As Object, e As EventArgs) Handles TSFindFindNextButton.Click
        Me.DoFind(searchForward:=True)
    End Sub

    Private Sub TSFindFindPreviousButton_Click(sender As Object, e As EventArgs) Handles TSFindFindPreviousButton.Click
        Me.DoFind(searchForward:=False)
    End Sub

    Private Sub TSFindFindWhatComboBox_Click(sender As Object, e As EventArgs) Handles TSFindFindWhatComboBox.Click
        If Me.TSFindFindWhatComboBox.Text = $"Search..." Then
            Me.TSFindFindWhatComboBox.Text = ""
            Me.TSFindFindWhatComboBox.ForeColor = SystemColors.ControlText
        End If
    End Sub

    Private Sub TSFindFindWhatComboBox_Leave(sender As Object, e As EventArgs) Handles TSFindFindWhatComboBox.Leave
        If Not Me.TSFindFindWhatComboBox.Text.Any Then
            Me.TSFindFindWhatComboBox.ForeColor = SystemColors.GrayText
            Me.TSFindFindWhatComboBox.Text = $"Search..."
        End If
    End Sub

    Private Sub TSFindFindWhatComboBox_SelectedIndexChanged(sender As Object, e As EventArgs) Handles TSFindFindWhatComboBox.SelectedIndexChanged
        Me.SetSearchControls()
    End Sub

    Private Sub TSFindFindWhatComboBox_TextChanged(sender As Object, e As EventArgs) Handles TSFindFindWhatComboBox.TextChanged
        Me.SetSearchControls()
    End Sub

    Private Sub TSFindLookInComboBox_Click(sender As Object, e As EventArgs) Handles TSFindLookInComboBox.Click
        Me.SetSearchControls()
    End Sub

    Private Sub TSFindLookInComboBox_SelectedIndexChanged(sender As Object, e As EventArgs) Handles TSFindLookInComboBox.SelectedIndexChanged
        Select Case Me.TSFindLookInComboBox.SelectedIndex
            Case 0
                Me.LanguageBuffersToSearch = LanguageBufferToSearch.Csharp
            Case 1
                Me.LanguageBuffersToSearch = LanguageBufferToSearch.VisualBasic
            Case 2
                Me.LanguageBuffersToSearch = {LanguageBufferToSearch.Csharp, LanguageBufferToSearch.VisualBasic}.CombineFlags()
        End Select
        Me.SetSearchControls()
    End Sub

    Private Sub TSFindMatchCaseCheckBox_Click(sender As Object, e As EventArgs) Handles TSFindMatchCaseCheckBox.Click
        My.Settings.TSFindMatchCase = Me.TSFindMatchCaseCheckBox.Checked
        My.Settings.Save()
    End Sub

    Private Sub TSFindMatchWholeWordCheckBox_Click(sender As Object, e As EventArgs) Handles TSFindMatchWholeWordCheckBox.Click
        My.Settings.TSFindMatchWholeWord = Me.TSFindMatchWholeWordCheckBox.Checked
        My.Settings.Save()
    End Sub

#End Region

#Region "Form Support Routines"

    ''' <summary>
    ''' Restores the window position, size and maximized state from the last run.
    ''' Returns False (leaving the default size and centered position) when nothing was saved,
    ''' or when the saved position is no longer on a connected screen.
    ''' </summary>
    Private Function RestoreWindowPlacement() As Boolean
        Dim saved As Rectangle = My.Settings.WindowBounds
        If saved.Width <= 0 OrElse saved.Height <= 0 Then
            Return False
        End If

        ' Make sure enough of the title bar is still reachable (a monitor may have been removed or rearranged).
        Dim titleBar As New Rectangle(saved.Left, saved.Top, saved.Width, SystemInformation.CaptionHeight)
        Dim isReachable As Boolean = Screen.AllScreens.Any(
            Function(s As Screen)
                Dim visible As Rectangle = Rectangle.Intersect(s.WorkingArea, titleBar)
                Return visible.Width >= 100 AndAlso visible.Height >= 10
            End Function)
        If Not isReachable Then
            Return False
        End If

        Me.StartPosition = FormStartPosition.Manual
        Me.Bounds = saved
        If My.Settings.WindowMaximized Then
            Me.WindowState = FormWindowState.Maximized
        End If
        Return True
    End Function

    ''' <summary>
    ''' The default menu icons are drawn for a light background; swap in the light-on-dark set.
    ''' </summary>
    ''' <summary>
    ''' Gives the items of the context menu glyphs in the color of the theme.
    ''' </summary>
    Private Sub ApplyContextMenuGlyphs()
        Dim glyphColor As Color = If(IsDarkMode, Color.Gainsboro, Color.FromArgb(64, 64, 64))
        Me.ContextMenuCompile.Image = CreateGlyphImage(&HE943, glyphColor)
        Me.ContextMenuSaveAs.Image = CreateGlyphImage(&HE74E, glyphColor)
        Me.ContextMenuClear.Image = CreateGlyphImage(&HE894, glyphColor)
        Me.ContextMenuConvertSnippet.Image = CreateGlyphImage(&HE768, glyphColor)
        Me.ContextMenuConvertTopLevel.Image = CreateGlyphImage(&HE72A, glyphColor)
        Me.ContextMenuIgnoreFile.Image = CreateGlyphImage(&HE7BA, glyphColor)
        Me.ContextMenuUndo.Image = CreateGlyphImage(&HE7A7, glyphColor)
        Me.ContextMenuRedo.Image = CreateGlyphImage(&HE7A6, glyphColor)
        Me.ContextMenuCut.Image = CreateGlyphImage(&HE8C6, glyphColor)
        Me.ContextMenuCopy.Image = CreateGlyphImage(&HE8C8, glyphColor)
        Me.ContextMenuPaste.Image = CreateGlyphImage(&HE77F, glyphColor)
        Me.ContextMenuSelectAll.Image = CreateGlyphImage(&HE8B3, glyphColor)
        Me.MenuFileOpen.Image = CreateGlyphImage(&HE8E5, glyphColor)
        Me.MenuFileOpenFolder.Image = CreateGlyphImage(&HE838, glyphColor)
        Me.MenuFileConvertProject.Image = CreateGlyphImage(&HE8F1, glyphColor)
        Me.MenuFileRecent.Image = CreateGlyphImage(&HE81C, glyphColor)
        Me.MenuFilePreferences.Image = CreateGlyphImage(&HE713, glyphColor)
        Me.MenuFileExit.Image = CreateGlyphImage(&HE7E8, glyphColor)
        Me.MenuHelpAboutMenuItem.Image = CreateGlyphImage(&HE946, glyphColor)
        Me.MenuHelpReportIssueMenuItem.Image = CreateGlyphImage(&HE8BD, glyphColor)
    End Sub

    ''' <summary>
    ''' The look of both editors: quiet line numbers without boxes or lines, a tinted current line and some space before the code.
    ''' </summary>
    Private Sub ApplyEditorLook()
        Dim theme As ColorDescriptor = GetColorFromName(ThemeDefaultColor)
        For Each gutter As LineNumbersForRichTextBox In {Me.LineNumbersForConversionInput, Me.LineNumbersForConversionOutput}
        With gutter
                .ShowBackgroundGradient = False
                .ShowGridLines = False
                .ShowBorderLines = False
                .ShowMarginLines = False
                .LineNrsLeadingZeroes = False
                .LineNrsAlignment = ContentAlignment.MiddleRight
                .BackColor = theme.Background
                ' about half way from the background to the text, so that the numbers stay in the background
                .ForeColor = Color.FromArgb((theme.Background.R + theme.Foreground.R) \ 2,
                                            (theme.Background.G + theme.Foreground.G) \ 2,
                                            (theme.Background.B + theme.Foreground.B) \ 2)
                .Padding = New Padding(0, 0, 10, 0)
            End With
        Next
        ' both sides start with the color the colorizing gives them, or the side that was colorized first is darker than the other
        Me.ConversionInput.BackColor = theme.Background
        Me.ConversionOutput.BackColor = theme.Background
        Me.ConversionInput.HighlightCurrentLine = True
        Me.ConversionInput.LeftPadding = 8
        Me.ConversionOutput.HighlightCurrentLine = True
        Me.ConversionOutput.LeftPadding = 8
    End Sub

    Private Sub UseDarkMenuIcons()
        Me.MenuEditCopy.Image = Global.CSharpToVBApp.My.Resources.Resources.CopyDark
        Me.MenuEditCut.Image = Global.CSharpToVBApp.My.Resources.Resources.CutDark
        Me.MenuEditFind.Image = Global.CSharpToVBApp.My.Resources.Resources.FindNextDark
        Me.MenuEditPaste.Image = Global.CSharpToVBApp.My.Resources.Resources.PasteDark
        Me.MenuEditRedo.Image = Global.CSharpToVBApp.My.Resources.Resources.RedoDark
        Me.MenuEditSelectAll.Image = Global.CSharpToVBApp.My.Resources.Resources.SelectAllDark
        Me.MenuEditUndo.Image = Global.CSharpToVBApp.My.Resources.Resources.UndoDark
        Me.MenuFileConvertProject.Image = Global.CSharpToVBApp.My.Resources.Resources.OpenProjectFolderDark
        Me.MenuFileExit.Image = Global.CSharpToVBApp.My.Resources.Resources.ExitDark
        Me.MenuFileOpen.Image = Global.CSharpToVBApp.My.Resources.Resources.OpenFileDark
        Me.MenuHelpAboutMenuItem.Image = Global.CSharpToVBApp.My.Resources.Resources.AboutBoxDark
        Me.MenuHelpReportIssueMenuItem.Image = Global.CSharpToVBApp.My.Resources.Resources.FeedbackSmile_16xDark
    End Sub

    ''' <summary>
    ''' This will be used at runtime to add this Event to all items on MenuFileMRU list
    ''' </summary>
    ''' <param name="sender"></param>
    ''' <param name="e"></param>
    Friend Sub Menu_MRUList_Click(sender As Object, e As EventArgs)
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
        ' open the file...
        OpenSourceFile(Me, DirectCast(sender, ToolStripItem).Tag.ToString().Substring(startIndex:=4))
        SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
    End Sub

    ' The share of the width the C# side has. Resizing keeps it, so both sides grow and shrink together.
    Private _splitRatio As Double = 0.5
    Private ReadOnly _editorDivider As New Panel With {.Cursor = Cursors.VSplit, .Dock = DockStyle.Fill}
    Private Const DividerWidth As Integer = 6

    Private Sub CreateEditorDivider()
        _splitRatio = Math.Min(0.85, Math.Max(0.15, My.Settings.SplitRatio))
        _editorDivider.BackColor = Me.ConversionInputPanelEx.BackColor
        Me.SplitContainer1.Panel1.Controls.Add(_editorDivider)
        _editorDivider.BringToFront()
        AddHandler _editorDivider.MouseMove, AddressOf Me.EditorDivider_MouseMove
        AddHandler _editorDivider.MouseUp, AddressOf Me.EditorDivider_MouseUp
        AddHandler _editorDivider.MouseEnter, Sub() _editorDivider.BackColor = SystemColors.Highlight
        AddHandler _editorDivider.MouseLeave, Sub() _editorDivider.BackColor = Me.ConversionInputPanelEx.BackColor
        AddHandler _editorDivider.DoubleClick, Sub()
                                                   _splitRatio = 0.5
                                                   My.Settings.SplitRatio = _splitRatio
                                                   Me.ResizeRichTextBuffers()
                                               End Sub
    End Sub

    Private Sub EditorDivider_MouseMove(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Left Then Exit Sub
        Dim total As Integer = Me.SplitContainer1.Panel1.ClientSize.Width
        If total <= DividerWidth Then Exit Sub
        Dim x As Integer = Me.SplitContainer1.Panel1.PointToClient(Cursor.Position).X - DividerWidth \ 2
        _splitRatio = Math.Min(0.85, Math.Max(0.15, x / (total - DividerWidth)))
        Me.ResizeRichTextBuffers()
    End Sub

    Private Sub EditorDivider_MouseUp(sender As Object, e As MouseEventArgs)
        My.Settings.SplitRatio = _splitRatio
    End Sub

    Friend Sub ResizeRichTextBuffers()
        If _loading OrElse _inColorize Then
            Exit Sub
        End If
        Try
            _loading = True
            ' Position all 4 panels
            Dim total As Integer = Me.SplitContainer1.ClientRectangle.Width - DividerWidth
            Dim halfClientWidth As Integer = CInt(total * _splitRatio)
            Dim rightWidth As Integer = total - halfClientWidth
            Me.ConversionInputPanelEx.Width = halfClientWidth
            Me.ConversionInputPanelEx.Height = Me.SplitContainer1.Panel1.ClientRectangle.Height
            Me.ConversionOutputPanelEx.Width = rightWidth
            Me.ConversionOutputPanelEx.Height = Me.SplitContainer1.Panel1.Height
            Me.FileListPanelEx.Width = halfClientWidth
            Me.FileListPanelEx.Height = Me.SplitContainer1.Panel2.Height
            Me.ErrorListPanelEx.Width = rightWidth
            Me.ErrorListPanelEx.Height = Me.SplitContainer1.Panel2.Height

            ' the editors fill what the line numbers, which are docked on their left, leave free

            'Me.FileListListBox.Left = 2
            'Me.FileListListBox.Width = Me.FileListPanelEx.ClientRectangle.Width - 4
            'Me.FileListListBox.Height = Me.FileListPanelEx.ClientRectangle.Height - 2

            'Me.ErrorListListBox.Left = 2
            'Me.ErrorListListBox.Width = Me.ErrorListPanelEx.ClientRectangle.Width - 4
            'Me.ErrorListListBox.Height = Me.ErrorListPanelEx.ClientRectangle.Height - 2

            Me.StatusStripCurrentFileName.Width = halfClientWidth
            _loading = False
        Catch ex As ObjectDisposedException
            End
        Catch ex As Exception
            Stop
        End Try
    End Sub

#End Region

End Class
