Imports System.Diagnostics
Imports Microsoft.VisualBasic
<CompilerServices.DesignerGenerated()>
Partial Class Form1
    Inherits Form

    'Form overrides dispose to clean up the component list.
    <DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(disposing As Boolean)
        Try
            If disposing Then
                If components IsNot Nothing Then
                    components.Dispose()
                End If
                If _cancellationTokenSource IsNot Nothing Then
                    _cancellationTokenSource.Dispose()
                End If
            End If
        Finally
            MyBase.Dispose(disposing)
        End Try
    End Sub

    'Required by the Windows Form Designer
    Private components As ComponentModel.IContainer

    'NOTE: The following procedure is required by the Windows Form Designer
    'It can be modified using the Windows Form Designer.
    'Do not modify it using the code editor.
    <System.Diagnostics.DebuggerStepThrough()>
    Private Sub InitializeComponent()
        Me.components = New System.ComponentModel.Container()
        Dim resources As System.ComponentModel.ComponentResourceManager = New System.ComponentModel.ComponentResourceManager(GetType(Form1))
        Me.MenuStrip1 = New System.Windows.Forms.MenuStrip()
        Me.MenuFile = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileOpen = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileLoadLastSnippet = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileSaveSnippet = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileSep1 = New System.Windows.Forms.ToolStripSeparator()
        Me.MenuFileSep2 = New System.Windows.Forms.ToolStripSeparator()
        Me.MenuFileLastFolder = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileConvertProject = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileLastProject = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileLastSolution = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileRecent = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileSaveAs = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileSep4 = New System.Windows.Forms.ToolStripSeparator()
        Me.MenuFilePreferences = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileExit = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEdit = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditFind = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditSep1 = New System.Windows.Forms.ToolStripSeparator()
        Me.MenuEditUndo = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditRedo = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditSep2 = New System.Windows.Forms.ToolStripSeparator()
        Me.MenuEditCut = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditCopy = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditPaste = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuEditSelectAll = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuFileOpenFolder = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuHelp = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuHelpReportIssueMenuItem = New System.Windows.Forms.ToolStripMenuItem()
        Me.MenuHelpAboutMenuItem = New System.Windows.Forms.ToolStripMenuItem()
        Me.TSFindToolStrip = New System.Windows.Forms.ToolStrip()
        Me.TSFindFindWhatComboBox = New System.Windows.Forms.ToolStripComboBox()
        Me.TSFindSeparator1 = New System.Windows.Forms.ToolStripSeparator()
        Me.TSFindLookInLabel = New System.Windows.Forms.ToolStripLabel()
        Me.TSFindLookInComboBox = New System.Windows.Forms.ToolStripComboBox()
        Me.TSFindSeparator2 = New System.Windows.Forms.ToolStripSeparator()
        Me.TSFindFindPreviousButton = New System.Windows.Forms.ToolStripButton()
        Me.TSFindFindNextButton = New System.Windows.Forms.ToolStripButton()
        Me.TSFindSeparator3 = New System.Windows.Forms.ToolStripSeparator()
        Me.TSFindMatchCaseCheckBox = New CSharpToVBApp.ToolStripCheckBox()
        Me.TSFindMatchWholeWordCheckBox = New CSharpToVBApp.ToolStripCheckBox()
        Me.TSFindSeparator4 = New System.Windows.Forms.ToolStripSeparator()
        Me.TSFindClearHighlightsButton = New System.Windows.Forms.ToolStripButton()
        Me.SaveFileDialog1 = New System.Windows.Forms.SaveFileDialog()
        Me.ContextMenuStrip1 = New System.Windows.Forms.ContextMenuStrip(Me.components)
        Me.ContextMenuUndo = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuCompile = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuSaveAs = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuClear = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuConvertSnippet = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuConvertTopLevel = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuIgnoreFile = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuSeparatorActions = New System.Windows.Forms.ToolStripSeparator()
        Me.ContextMenuRedo = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuSeparator1 = New System.Windows.Forms.ToolStripSeparator()
        Me.ContextMenuCut = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuCopy = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuPaste = New System.Windows.Forms.ToolStripMenuItem()
        Me.ContextMenuSelectAll = New System.Windows.Forms.ToolStripMenuItem()
        Me.InputFolderBrowserDialog1 = New System.Windows.Forms.FolderBrowserDialog()
        Me.LabelErrorCount = New System.Windows.Forms.Label()
        Me.SplitContainer1 = New System.Windows.Forms.SplitContainer()
        Me.ConversionInputPanelEx = New System.Windows.Forms.Panel()
        Me.ConversionInput = New CSharpToVBApp.WatermarkRichTextBox()
        Me.LineNumbersForConversionInput = New CSharpToVBApp.LineNumbersForRichTextBox()
        Me.ConversionOutputPanelEx = New System.Windows.Forms.Panel()
        Me.ConversionOutput = New CSharpToVBApp.WatermarkRichTextBox()
        Me.LineNumbersForConversionOutput = New CSharpToVBApp.LineNumbersForRichTextBox()
        Me.FileListPanelEx = New System.Windows.Forms.Panel()
        Me.FileListListBox = New System.Windows.Forms.ListBox()
        Me.ErrorListPanelEx = New System.Windows.Forms.Panel()
        Me.ErrorListListBox = New System.Windows.Forms.ListBox()
        Me.StatusStrip1 = New System.Windows.Forms.StatusStrip()
        Me.StatusStripElapasedTimeLabel = New System.Windows.Forms.ToolStripStatusLabel()
        Me.StatusStripCurrentFileName = New System.Windows.Forms.ToolStripStatusLabel()
        Me.StatusStripSpacer = New System.Windows.Forms.ToolStripStatusLabel()
        Me.OpenFileDialog1 = New System.Windows.Forms.OpenFileDialog()
        Me.ProgressPanel1 = New CSharpToVBApp.ProgressPanel()
        Me.ToolTipFileList = New System.Windows.Forms.ToolTip(Me.components)
        Me.ToolTipErrorList = New System.Windows.Forms.ToolTip(Me.components)
        Me.MenuStrip1.SuspendLayout()
        Me.TSFindToolStrip.SuspendLayout()
        Me.ContextMenuStrip1.SuspendLayout()
        CType(Me.SplitContainer1, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.SplitContainer1.Panel1.SuspendLayout()
        Me.SplitContainer1.Panel2.SuspendLayout()
        Me.SplitContainer1.SuspendLayout()
        Me.ConversionInputPanelEx.SuspendLayout()
        Me.ConversionOutputPanelEx.SuspendLayout()
        Me.FileListPanelEx.SuspendLayout()
        Me.ErrorListPanelEx.SuspendLayout()
        Me.StatusStrip1.SuspendLayout()
        Me.SuspendLayout()
        '
        'MenuStrip1
        '
        Me.MenuStrip1.ImageScalingSize = New System.Drawing.Size(36, 36)
        Me.MenuStrip1.Items.AddRange(New System.Windows.Forms.ToolStripItem() {Me.MenuFile, Me.MenuEdit, Me.MenuHelp})
        Me.MenuStrip1.Location = New System.Drawing.Point(0, 0)
        Me.MenuStrip1.Name = "MenuStrip1"
        Me.MenuStrip1.Padding = New System.Windows.Forms.Padding(7, 2, 0, 2)
        Me.MenuStrip1.RenderMode = System.Windows.Forms.ToolStripRenderMode.Professional
        Me.MenuStrip1.Size = New System.Drawing.Size(1923, 24)
        Me.MenuStrip1.TabIndex = 0
        '
        'MenuFile
        '
        Me.MenuFile.DropDownItems.AddRange(New System.Windows.Forms.ToolStripItem() {Me.MenuFileOpen, Me.MenuFileLoadLastSnippet, Me.MenuFileSaveSnippet, Me.MenuFileSep1, Me.MenuFileSep2, Me.MenuFileOpenFolder, Me.MenuFileConvertProject, Me.MenuFileRecent, Me.MenuFileSaveAs, Me.MenuFileSep4, Me.MenuFilePreferences, Me.MenuFileExit})
        Me.MenuFile.Name = "MenuFile"
        Me.MenuFile.Size = New System.Drawing.Size(37, 20)
        Me.MenuFile.Text = "&File"
        '
        'MenuFileOpen
        '
        Me.MenuFileOpen.Image = Global.CSharpToVBApp.My.Resources.Resources.OpenFile
        Me.MenuFileOpen.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileOpen.Name = "MenuFileOpen"
        Me.MenuFileOpen.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.O), System.Windows.Forms.Keys)
        Me.MenuFileOpen.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileOpen.Text = "Open C# File..."
        '
        'MenuFileLoadLastSnippet
        '
        Me.MenuFileLoadLastSnippet.Enabled = False
        Me.MenuFileLoadLastSnippet.Image = Global.CSharpToVBApp.My.Resources.Resources.Snippet
        Me.MenuFileLoadLastSnippet.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileLoadLastSnippet.Name = "MenuFileLoadLastSnippet"
        Me.MenuFileLoadLastSnippet.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileLoadLastSnippet.Text = "Load Last Snippet"
        '
        'MenuFileSaveSnippet
        '
        Me.MenuFileSaveSnippet.Enabled = False
        Me.MenuFileSaveSnippet.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileSaveSnippet.Name = "MenuFileSaveSnippet"
        Me.MenuFileSaveSnippet.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileSaveSnippet.Text = "Save Snippet"
        '
        'MenuFileSep1
        '
        Me.MenuFileSep1.Name = "MenuFileSep1"
        Me.MenuFileSep1.Size = New System.Drawing.Size(286, 6)
        '
        'MenuFileSep2
        '
        Me.MenuFileSep2.Name = "MenuFileSep2"
        Me.MenuFileSep2.Size = New System.Drawing.Size(286, 6)
        '
        'MenuFileLastFolder
        '
        Me.MenuFileLastFolder.Name = "MenuFileLastFolder"
        Me.MenuFileLastFolder.Text = "Last Folder"
        Me.MenuFileLastFolder.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileLastFolder.Visible = False
        '
        'MenuFileConvertProject
        '
        Me.MenuFileConvertProject.Image = Global.CSharpToVBApp.My.Resources.Resources.OpenProjectFolder
        Me.MenuFileConvertProject.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileConvertProject.Name = "MenuFileConvertProject"
        Me.MenuFileConvertProject.ShortcutKeys = CType(((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Shift) _
            Or System.Windows.Forms.Keys.O), System.Windows.Forms.Keys)
        Me.MenuFileConvertProject.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileConvertProject.Text = "Open Project/Solution..."
        '
        'MenuFileLastProject
        '
        Me.MenuFileLastProject.Enabled = False
        Me.MenuFileLastProject.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileLastProject.Name = "MenuFileLastProject"
        Me.MenuFileLastProject.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileLastProject.Text = "Open Last Project"
        '
        'MenuFileLastSolution
        '
        Me.MenuFileLastSolution.Enabled = False
        Me.MenuFileLastSolution.Name = "MenuFileLastSolution"
        Me.MenuFileLastSolution.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileLastSolution.Text = "Open Last Solution"
        '
        'MenuFileRecent
        '
        Me.MenuFileRecent.DropDownItems.AddRange(New System.Windows.Forms.ToolStripItem() {Me.MenuFileLastFolder, Me.MenuFileLastProject, Me.MenuFileLastSolution})
        Me.MenuFileRecent.Name = "MenuFileRecent"
        Me.MenuFileRecent.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileRecent.Text = "&Recent"
        '
        'MenuFilePreferences
        '
        Me.MenuFilePreferences.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFilePreferences.Name = "MenuFilePreferences"
        Me.MenuFilePreferences.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Oemcomma), System.Windows.Forms.Keys)
        Me.MenuFilePreferences.Size = New System.Drawing.Size(289, 22)
        Me.MenuFilePreferences.Text = "Preferences..."
        '
        'MenuFileSaveAs
        '
        Me.MenuFileSaveAs.Enabled = False
        Me.MenuFileSaveAs.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileSaveAs.Name = "MenuFileSaveAs"
        Me.MenuFileSaveAs.ShortcutKeys = CType((System.Windows.Forms.Keys.Alt Or System.Windows.Forms.Keys.A), System.Windows.Forms.Keys)
        Me.MenuFileSaveAs.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileSaveAs.Text = "Save Visual Basic File &As..."
        '
        'MenuFileSep4
        '
        Me.MenuFileSep4.Name = "MenuFileSep4"
        Me.MenuFileSep4.Size = New System.Drawing.Size(286, 6)
        '
        'MenuFileExit
        '
        Me.MenuFileExit.Image = Global.CSharpToVBApp.My.Resources.Resources._Exit
        Me.MenuFileExit.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileExit.Name = "MenuFileExit"
        Me.MenuFileExit.ShortcutKeys = CType((System.Windows.Forms.Keys.Alt Or System.Windows.Forms.Keys.X), System.Windows.Forms.Keys)
        Me.MenuFileExit.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileExit.Text = "E&xit"
        '
        'MenuEdit
        '
        Me.MenuEdit.DropDownItems.AddRange(New System.Windows.Forms.ToolStripItem() {Me.MenuEditFind, Me.MenuEditSep1, Me.MenuEditUndo, Me.MenuEditRedo, Me.MenuEditSep2, Me.MenuEditCut, Me.MenuEditCopy, Me.MenuEditPaste, Me.MenuEditSelectAll})
        Me.MenuEdit.Name = "MenuEdit"
        Me.MenuEdit.Visible = False
        Me.MenuEdit.Size = New System.Drawing.Size(39, 20)
        Me.MenuEdit.Text = "&Edit"
        '
        'MenuEditFind
        '
        Me.MenuEditFind.Image = Global.CSharpToVBApp.My.Resources.Resources.FindNext
        Me.MenuEditFind.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditFind.Enabled = False
        Me.MenuEditFind.Name = "MenuEditFind"
        Me.MenuEditFind.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.F), System.Windows.Forms.Keys)
        Me.MenuEditFind.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditFind.Text = "&Find..."
        Me.MenuEditFind.Visible = False
        '
        'MenuEditSep1
        '
        Me.MenuEditSep1.Name = "MenuEditSep1"
        Me.MenuEditSep1.Visible = False
        Me.MenuEditSep1.Size = New System.Drawing.Size(161, 6)
        '
        'MenuEditUndo
        '
        Me.MenuEditUndo.Image = Global.CSharpToVBApp.My.Resources.Resources.Undo
        Me.MenuEditUndo.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditUndo.Name = "MenuEditUndo"
        Me.MenuEditUndo.ShortcutKeyDisplayString = "Ctrl+Z"
        Me.MenuEditUndo.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Z), System.Windows.Forms.Keys)
        Me.MenuEditUndo.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditUndo.Text = "Undo"
        '
        'MenuEditRedo
        '
        Me.MenuEditRedo.Image = Global.CSharpToVBApp.My.Resources.Resources.Redo
        Me.MenuEditRedo.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditRedo.Name = "MenuEditRedo"
        Me.MenuEditRedo.ShortcutKeyDisplayString = "Ctrl+Y"
        Me.MenuEditRedo.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Y), System.Windows.Forms.Keys)
        Me.MenuEditRedo.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditRedo.Text = "Redo"
        '
        'MenuEditSep2
        '
        Me.MenuEditSep2.Name = "MenuEditSep2"
        Me.MenuEditSep2.Size = New System.Drawing.Size(161, 6)
        '
        'MenuEditCut
        '
        Me.MenuEditCut.Image = Global.CSharpToVBApp.My.Resources.Resources.Cut
        Me.MenuEditCut.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditCut.Name = "MenuEditCut"
        Me.MenuEditCut.ShortcutKeyDisplayString = "Ctrl+X"
        Me.MenuEditCut.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.X), System.Windows.Forms.Keys)
        Me.MenuEditCut.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditCut.Text = "Cut"
        '
        'MenuEditCopy
        '
        Me.MenuEditCopy.Image = Global.CSharpToVBApp.My.Resources.Resources.Copy
        Me.MenuEditCopy.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditCopy.Name = "MenuEditCopy"
        Me.MenuEditCopy.ShortcutKeyDisplayString = "Ctrl+C"
        Me.MenuEditCopy.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.C), System.Windows.Forms.Keys)
        Me.MenuEditCopy.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditCopy.Text = "Copy"
        '
        'MenuEditPaste
        '
        Me.MenuEditPaste.Image = Global.CSharpToVBApp.My.Resources.Resources.Paste
        Me.MenuEditPaste.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditPaste.Name = "MenuEditPaste"
        Me.MenuEditPaste.ShortcutKeyDisplayString = "Ctrl+V"
        Me.MenuEditPaste.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.V), System.Windows.Forms.Keys)
        Me.MenuEditPaste.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditPaste.Text = "Paste"
        '
        'MenuEditSelectAll
        '
        Me.MenuEditSelectAll.Image = Global.CSharpToVBApp.My.Resources.Resources.SelectAll
        Me.MenuEditSelectAll.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuEditSelectAll.Name = "MenuEditSelectAll"
        Me.MenuEditSelectAll.ShortcutKeyDisplayString = "Ctrl+A"
        Me.MenuEditSelectAll.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.A), System.Windows.Forms.Keys)
        Me.MenuEditSelectAll.Size = New System.Drawing.Size(164, 22)
        Me.MenuEditSelectAll.Text = "Select All"
        '
        'MenuFileOpenFolder
        '
        Me.MenuFileOpenFolder.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuFileOpenFolder.Name = "MenuFileOpenFolder"
        Me.MenuFileOpenFolder.ShortcutKeys = CType(((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Shift) _
            Or System.Windows.Forms.Keys.F), System.Windows.Forms.Keys)
        Me.MenuFileOpenFolder.Size = New System.Drawing.Size(289, 22)
        Me.MenuFileOpenFolder.Text = "Open Folder..."
        '
        'MenuHelp
        '
        Me.MenuHelp.DropDownItems.AddRange(New System.Windows.Forms.ToolStripItem() {Me.MenuHelpReportIssueMenuItem, Me.MenuHelpAboutMenuItem})
        Me.MenuHelp.Name = "MenuHelp"
        Me.MenuHelp.Size = New System.Drawing.Size(44, 20)
        Me.MenuHelp.Text = "&Help"
        '
        'MenuHelpReportIssueMenuItem
        '
        Me.MenuHelpReportIssueMenuItem.Image = Global.CSharpToVBApp.My.Resources.Resources.FeedbackSmile_16x
        Me.MenuHelpReportIssueMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuHelpReportIssueMenuItem.Name = "MenuHelpReportIssueMenuItem"
        Me.MenuHelpReportIssueMenuItem.Size = New System.Drawing.Size(180, 22)
        Me.MenuHelpReportIssueMenuItem.Text = "Report a Problem..."
        '
        'MenuHelpAboutMenuItem
        '
        Me.MenuHelpAboutMenuItem.Image = Global.CSharpToVBApp.My.Resources.Resources.AboutBox
        Me.MenuHelpAboutMenuItem.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.MenuHelpAboutMenuItem.Name = "MenuHelpAboutMenuItem"
        Me.MenuHelpAboutMenuItem.Size = New System.Drawing.Size(180, 22)
        Me.MenuHelpAboutMenuItem.Text = "About..."
        '
        'TSFindToolStrip
        '
        '
        Me.TSFindToolStrip.Items.AddRange(New System.Windows.Forms.ToolStripItem() {Me.TSFindFindWhatComboBox, Me.TSFindSeparator1, Me.TSFindLookInLabel, Me.TSFindLookInComboBox, Me.TSFindSeparator2, Me.TSFindFindPreviousButton, Me.TSFindFindNextButton, Me.TSFindSeparator3, Me.TSFindMatchCaseCheckBox, Me.TSFindMatchWholeWordCheckBox, Me.TSFindSeparator4, Me.TSFindClearHighlightsButton})
        Me.TSFindToolStrip.Location = New System.Drawing.Point(0, 24)
        Me.TSFindToolStrip.Name = "TSFindToolStrip"
        Me.TSFindToolStrip.Visible = False
        Me.TSFindToolStrip.RenderMode = System.Windows.Forms.ToolStripRenderMode.System
        Me.TSFindToolStrip.Size = New System.Drawing.Size(1923, 25)
        Me.TSFindToolStrip.TabIndex = 2
        Me.TSFindToolStrip.Text = "ToolStrip1"
        '
        'TSFindFindWhatComboBox
        '
        Me.TSFindFindWhatComboBox.AutoSize = False
        Me.TSFindFindWhatComboBox.ForeColor = System.Drawing.SystemColors.GrayText
        Me.TSFindFindWhatComboBox.Name = "TSFindFindWhatComboBox"
        Me.TSFindFindWhatComboBox.Size = New System.Drawing.Size(400, 23)
        Me.TSFindFindWhatComboBox.Text = "Search..."
        '
        'TSFindSeparator1
        '
        Me.TSFindSeparator1.Margin = New System.Windows.Forms.Padding(5, 0, 5, 0)
        Me.TSFindSeparator1.Name = "TSFindSeparator1"
        Me.TSFindSeparator1.Size = New System.Drawing.Size(6, 25)
        '
        'TSFindLookInLabel
        '
        Me.TSFindLookInLabel.Margin = New System.Windows.Forms.Padding(1, 0, 1, 0)
        Me.TSFindLookInLabel.Name = "TSFindLookInLabel"
        Me.TSFindLookInLabel.Size = New System.Drawing.Size(49, 25)
        Me.TSFindLookInLabel.Text = "Look In:"
        '
        'TSFindLookInComboBox
        '
        Me.TSFindLookInComboBox.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.ListItems
        Me.TSFindLookInComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList
        Me.TSFindLookInComboBox.Items.AddRange(New Object() {"C# Source", "Visual Basic Output", "Both"})
        Me.TSFindLookInComboBox.MaxDropDownItems = 3
        Me.TSFindLookInComboBox.Name = "TSFindLookInComboBox"
        Me.TSFindLookInComboBox.Size = New System.Drawing.Size(130, 25)
        '
        'TSFindSeparator2
        '
        Me.TSFindSeparator2.Margin = New System.Windows.Forms.Padding(5, 0, 5, 0)
        Me.TSFindSeparator2.Name = "TSFindSeparator2"
        Me.TSFindSeparator2.Size = New System.Drawing.Size(6, 25)
        '
        'TSFindFindPreviousButton
        '
        Me.TSFindFindPreviousButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
        Me.TSFindFindPreviousButton.ImageTransparentColor = System.Drawing.Color.Magenta
        Me.TSFindFindPreviousButton.Margin = New System.Windows.Forms.Padding(1, 0, 1, 0)
        Me.TSFindFindPreviousButton.Name = "TSFindFindPreviousButton"
        Me.TSFindFindPreviousButton.Size = New System.Drawing.Size(82, 25)
        Me.TSFindFindPreviousButton.Text = "Find Previous"
        '
        'TSFindFindNextButton
        '
        Me.TSFindFindNextButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
        Me.TSFindFindNextButton.ImageTransparentColor = System.Drawing.Color.Magenta
        Me.TSFindFindNextButton.Margin = New System.Windows.Forms.Padding(1, 0, 1, 0)
        Me.TSFindFindNextButton.Name = "TSFindFindNextButton"
        Me.TSFindFindNextButton.Size = New System.Drawing.Size(62, 25)
        Me.TSFindFindNextButton.Text = "Find Next"
        '
        'TSFindSeparator3
        '
        Me.TSFindSeparator3.Margin = New System.Windows.Forms.Padding(5, 0, 5, 0)
        Me.TSFindSeparator3.Name = "TSFindSeparator3"
        Me.TSFindSeparator3.Size = New System.Drawing.Size(6, 25)
        '
        'TSFindMatchCaseCheckBox
        '
        Me.TSFindMatchCaseCheckBox.Checked = False
        Me.TSFindMatchCaseCheckBox.Margin = New System.Windows.Forms.Padding(1, 0, 1, 0)
        Me.TSFindMatchCaseCheckBox.Name = "TSFindMatchCaseCheckBox"
        Me.TSFindMatchCaseCheckBox.Size = New System.Drawing.Size(88, 25)
        Me.TSFindMatchCaseCheckBox.Text = "Match Case"
        '
        'TSFindMatchWholeWordCheckBox
        '
        Me.TSFindMatchWholeWordCheckBox.Checked = False
        Me.TSFindMatchWholeWordCheckBox.Margin = New System.Windows.Forms.Padding(1, 0, 1, 0)
        Me.TSFindMatchWholeWordCheckBox.Name = "TSFindMatchWholeWordCheckBox"
        Me.TSFindMatchWholeWordCheckBox.Size = New System.Drawing.Size(129, 25)
        Me.TSFindMatchWholeWordCheckBox.Text = "Match Whole Word"
        '
        'TSFindSeparator4
        '
        Me.TSFindSeparator4.Margin = New System.Windows.Forms.Padding(5, 0, 5, 0)
        Me.TSFindSeparator4.Name = "TSFindSeparator4"
        Me.TSFindSeparator4.Size = New System.Drawing.Size(6, 25)
        '
        'TSFindClearHighlightsButton
        '
        Me.TSFindClearHighlightsButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text
        Me.TSFindClearHighlightsButton.ImageTransparentColor = System.Drawing.Color.Magenta
        Me.TSFindClearHighlightsButton.Margin = New System.Windows.Forms.Padding(1, 0, 1, 0)
        Me.TSFindClearHighlightsButton.Name = "TSFindClearHighlightsButton"
        Me.TSFindClearHighlightsButton.Size = New System.Drawing.Size(96, 25)
        Me.TSFindClearHighlightsButton.Text = "Clear Highlights"
        '
        'ContextMenuStrip1
        '
        Me.ContextMenuStrip1.ImageScalingSize = New System.Drawing.Size(16, 16)
        Me.ContextMenuStrip1.Items.AddRange(New System.Windows.Forms.ToolStripItem() {Me.ContextMenuCompile, Me.ContextMenuSaveAs, Me.ContextMenuClear, Me.ContextMenuConvertSnippet, Me.ContextMenuConvertTopLevel, Me.ContextMenuIgnoreFile, Me.ContextMenuSeparatorActions, Me.ContextMenuUndo, Me.ContextMenuRedo, Me.ContextMenuSeparator1, Me.ContextMenuCut, Me.ContextMenuCopy, Me.ContextMenuPaste, Me.ContextMenuSelectAll})
        Me.ContextMenuStrip1.Name = "ContextMenuStrip1"
        Me.ContextMenuStrip1.RenderMode = System.Windows.Forms.ToolStripRenderMode.Professional
        Me.ContextMenuStrip1.Size = New System.Drawing.Size(165, 142)
        '
        'ContextMenuCompile
        '
        Me.ContextMenuCompile.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuCompile.Name = "ContextMenuCompile"
        Me.ContextMenuCompile.Size = New System.Drawing.Size(200, 22)
        Me.ContextMenuCompile.Text = "Compile"
        '
        'ContextMenuSaveAs
        '
        Me.ContextMenuSaveAs.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuSaveAs.Name = "ContextMenuSaveAs"
        Me.ContextMenuSaveAs.ShortcutKeyDisplayString = "Alt+A"
        Me.ContextMenuSaveAs.Size = New System.Drawing.Size(200, 22)
        Me.ContextMenuSaveAs.Text = "Save As..."
        '
        'ContextMenuClear
        '
        Me.ContextMenuClear.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuClear.Name = "ContextMenuClear"
        Me.ContextMenuClear.Size = New System.Drawing.Size(200, 22)
        Me.ContextMenuClear.Text = "Clear"
        '
        'ContextMenuConvertSnippet
        '
        Me.ContextMenuConvertSnippet.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuConvertSnippet.Name = "ContextMenuConvertSnippet"
        Me.ContextMenuConvertSnippet.ShortcutKeyDisplayString = "Ctrl+S"
        Me.ContextMenuConvertSnippet.Size = New System.Drawing.Size(200, 22)
        Me.ContextMenuConvertSnippet.Text = "Convert Snippet"
        '
        'ContextMenuConvertTopLevel
        '
        Me.ContextMenuConvertTopLevel.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuConvertTopLevel.Name = "ContextMenuConvertTopLevel"
        Me.ContextMenuConvertTopLevel.ShortcutKeyDisplayString = "Ctrl+T"
        Me.ContextMenuConvertTopLevel.Size = New System.Drawing.Size(200, 22)
        Me.ContextMenuConvertTopLevel.Text = "Convert Top-Level"
        '
        'ContextMenuIgnoreFile
        '
        Me.ContextMenuIgnoreFile.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuIgnoreFile.Name = "ContextMenuIgnoreFile"
        Me.ContextMenuIgnoreFile.Size = New System.Drawing.Size(200, 22)
        Me.ContextMenuIgnoreFile.Text = "Ignore File In Folder Conversions"
        '
        'ContextMenuSeparatorActions
        '
        Me.ContextMenuSeparatorActions.Name = "ContextMenuSeparatorActions"
        Me.ContextMenuSeparatorActions.Size = New System.Drawing.Size(197, 6)
        '
        'ContextMenuUndo
        '
        Me.ContextMenuUndo.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuUndo.Name = "ContextMenuUndo"
        Me.ContextMenuUndo.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Z), System.Windows.Forms.Keys)
        Me.ContextMenuUndo.Size = New System.Drawing.Size(164, 22)
        Me.ContextMenuUndo.Text = "Undo"
        '
        'ContextMenuRedo
        '
        Me.ContextMenuRedo.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuRedo.Name = "ContextMenuRedo"
        Me.ContextMenuRedo.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.Y), System.Windows.Forms.Keys)
        Me.ContextMenuRedo.Size = New System.Drawing.Size(164, 22)
        Me.ContextMenuRedo.Text = "Redo"
        '
        'ContextMenuSeparator1
        '
        Me.ContextMenuSeparator1.Name = "ContextMenuSeparator1"
        Me.ContextMenuSeparator1.Size = New System.Drawing.Size(161, 6)
        '
        'ContextMenuCut
        '
        Me.ContextMenuCut.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuCut.Name = "ContextMenuCut"
        Me.ContextMenuCut.ShortcutKeyDisplayString = "Ctrl+X"
        Me.ContextMenuCut.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.X), System.Windows.Forms.Keys)
        Me.ContextMenuCut.Size = New System.Drawing.Size(164, 22)
        Me.ContextMenuCut.Text = "Cut"
        '
        'ContextMenuCopy
        '
        Me.ContextMenuCopy.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuCopy.Name = "ContextMenuCopy"
        Me.ContextMenuCopy.ShortcutKeyDisplayString = "Ctrl+C"
        Me.ContextMenuCopy.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.C), System.Windows.Forms.Keys)
        Me.ContextMenuCopy.Size = New System.Drawing.Size(164, 22)
        Me.ContextMenuCopy.Text = "Copy"
        '
        'ContextMenuPaste
        '
        Me.ContextMenuPaste.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuPaste.Name = "ContextMenuPaste"
        Me.ContextMenuPaste.ShortcutKeyDisplayString = "Ctrl+V"
        Me.ContextMenuPaste.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.V), System.Windows.Forms.Keys)
        Me.ContextMenuPaste.Size = New System.Drawing.Size(164, 22)
        Me.ContextMenuPaste.Text = "Paste"
        '
        'ContextMenuSelectAll
        '
        Me.ContextMenuSelectAll.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None
        Me.ContextMenuSelectAll.Name = "ContextMenuSelectAll"
        Me.ContextMenuSelectAll.ShortcutKeyDisplayString = "Ctrl+A"
        Me.ContextMenuSelectAll.ShortcutKeys = CType((System.Windows.Forms.Keys.Control Or System.Windows.Forms.Keys.A), System.Windows.Forms.Keys)
        Me.ContextMenuSelectAll.Size = New System.Drawing.Size(164, 22)
        Me.ContextMenuSelectAll.Text = "Select All"
        '
        'InputFolderBrowserDialog1
        '
        Me.InputFolderBrowserDialog1.RootFolder = System.Environment.SpecialFolder.CommonDocuments
        Me.InputFolderBrowserDialog1.ShowNewFolderButton = False
        '
        'LabelErrorCount
        '
        Me.LabelErrorCount.AutoSize = True
        Me.LabelErrorCount.Location = New System.Drawing.Point(1463, 4)
        Me.LabelErrorCount.Name = "LabelErrorCount"
        Me.LabelErrorCount.Size = New System.Drawing.Size(101, 15)
        Me.LabelErrorCount.TabIndex = 5
        Me.LabelErrorCount.Text = "Number of Errors:"
        '
        'SplitContainer1
        '
        Me.SplitContainer1.BackColor = System.Drawing.SystemColors.Control
        Me.SplitContainer1.Dock = System.Windows.Forms.DockStyle.Fill
        Me.SplitContainer1.FixedPanel = System.Windows.Forms.FixedPanel.Panel2
        Me.SplitContainer1.Location = New System.Drawing.Point(0, 49)
        Me.SplitContainer1.Name = "SplitContainer1"
        Me.SplitContainer1.Orientation = System.Windows.Forms.Orientation.Horizontal
        '
        'SplitContainer1.Panel1
        '
        Me.SplitContainer1.Panel1.Controls.Add(Me.ConversionInputPanelEx)
        Me.SplitContainer1.Panel1.Controls.Add(Me.ConversionOutputPanelEx)
        '
        'SplitContainer1.Panel2
        '
        Me.SplitContainer1.Panel2.Controls.Add(Me.FileListPanelEx)
        Me.SplitContainer1.Panel2.Controls.Add(Me.ErrorListPanelEx)
        Me.SplitContainer1.Size = New System.Drawing.Size(1923, 751)
        Me.SplitContainer1.SplitterDistance = 710
        Me.SplitContainer1.SplitterWidth = 2
        Me.SplitContainer1.TabIndex = 22
        '
        'ConversionInputPanelEx
        '
        Me.ConversionInputPanelEx.Controls.Add(Me.ConversionInput)
        Me.ConversionInputPanelEx.Controls.Add(Me.LineNumbersForConversionInput)
        Me.ConversionInputPanelEx.Dock = System.Windows.Forms.DockStyle.Left
        Me.ConversionInputPanelEx.Location = New System.Drawing.Point(0, 0)
        Me.ConversionInputPanelEx.Margin = New System.Windows.Forms.Padding(0)
        Me.ConversionInputPanelEx.Name = "ConversionInputPanelEx"
        Me.ConversionInputPanelEx.BackColor = System.Drawing.SystemColors.ControlDark
        Me.ConversionInputPanelEx.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.ConversionInputPanelEx.Padding = New System.Windows.Forms.Padding(1)
        Me.ConversionInputPanelEx.Size = New System.Drawing.Size(950, 710)
        Me.ConversionInputPanelEx.TabIndex = 24
        '
        'ConversionInput
        '
        Me.ConversionInput.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.ConversionInput.ContextMenuStrip = Me.ContextMenuStrip1
        Me.ConversionInput.DetectUrls = False
        Me.ConversionInput.Dock = System.Windows.Forms.DockStyle.Fill
        Me.ConversionInput.Font = New System.Drawing.Font("Consolas", 11.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point)
        Me.ConversionInput.Location = New System.Drawing.Point(1, 1)
        Me.ConversionInput.Name = "ConversionInput"
        Me.ConversionInput.Size = New System.Drawing.Size(948, 708)
        Me.ConversionInput.TabIndex = 0
        Me.ConversionInput.Text = ""
        Me.ConversionInput.Watermark = "C# →"
        Me.ConversionInput.WordWrap = False
        '
        'LineNumbersForConversionInput
        '
        Me.LineNumbersForConversionInput.BackgroundGradientAlphaColor = System.Drawing.Color.FromArgb(CType(CType(0, Byte), Integer), CType(CType(0, Byte), Integer), CType(CType(0, Byte), Integer), CType(CType(0, Byte), Integer))
        Me.LineNumbersForConversionInput.BorderLinesThickness = 1.0!
        Me.LineNumbersForConversionInput.GridLinesThickness = 1.0!
        Me.LineNumbersForConversionInput.LineNrsOffset = New System.Drawing.Size(0, 0)
        Me.LineNumbersForConversionInput.Location = New System.Drawing.Point(-23, 1)
        Me.LineNumbersForConversionInput.Margin = New System.Windows.Forms.Padding(0)
        Me.LineNumbersForConversionInput.MarginLinesSide = CSharpToVBApp.LineNumbersForRichTextBox.LineNumberDockSides.Right
        Me.LineNumbersForConversionInput.MarginLinesThickness = 1.0!
        Me.LineNumbersForConversionInput.Name = "LineNumbersForConversionInput"
        Me.LineNumbersForConversionInput.Padding = New System.Windows.Forms.Padding(0, 0, 2, 0)
        Me.LineNumbersForConversionInput.ParentRichTextBox = Me.ConversionInput
        Me.LineNumbersForConversionInput.Size = New System.Drawing.Size(23, 708)
        Me.LineNumbersForConversionInput.TabIndex = 1
        '
        'ConversionOutputPanelEx
        '
        Me.ConversionOutputPanelEx.Controls.Add(Me.ConversionOutput)
        Me.ConversionOutputPanelEx.Controls.Add(Me.LineNumbersForConversionOutput)
        Me.ConversionOutputPanelEx.Dock = System.Windows.Forms.DockStyle.Right
        Me.ConversionOutputPanelEx.Location = New System.Drawing.Point(966, 0)
        Me.ConversionOutputPanelEx.Margin = New System.Windows.Forms.Padding(0)
        Me.ConversionOutputPanelEx.Name = "ConversionOutputPanelEx"
        Me.ConversionOutputPanelEx.BackColor = System.Drawing.SystemColors.ControlDark
        Me.ConversionOutputPanelEx.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.ConversionOutputPanelEx.Padding = New System.Windows.Forms.Padding(1)
        Me.ConversionOutputPanelEx.Size = New System.Drawing.Size(957, 710)
        Me.ConversionOutputPanelEx.TabIndex = 26
        '
        'ConversionOutput
        '
        Me.ConversionOutput.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.ConversionOutput.ContextMenuStrip = Me.ContextMenuStrip1
        Me.ConversionOutput.DetectUrls = False
        Me.ConversionOutput.Dock = System.Windows.Forms.DockStyle.Fill
        Me.ConversionOutput.Font = New System.Drawing.Font("Consolas", 11.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point)
        Me.ConversionOutput.Location = New System.Drawing.Point(1, 1)
        Me.ConversionOutput.Name = "ConversionOutput"
        Me.ConversionOutput.Size = New System.Drawing.Size(955, 708)
        Me.ConversionOutput.TabIndex = 1
        Me.ConversionOutput.Text = ""
        Me.ConversionOutput.Watermark = "VB"
        Me.ConversionOutput.WordWrap = False
        '
        'LineNumbersForConversionOutput
        '
        Me.LineNumbersForConversionOutput.BackgroundGradientAlphaColor = System.Drawing.Color.FromArgb(CType(CType(0, Byte), Integer), CType(CType(0, Byte), Integer), CType(CType(0, Byte), Integer), CType(CType(0, Byte), Integer))
        Me.LineNumbersForConversionOutput.BorderLinesThickness = 1.0!
        Me.LineNumbersForConversionOutput.GridLinesThickness = 1.0!
        Me.LineNumbersForConversionOutput.LineNrsOffset = New System.Drawing.Size(0, 0)
        Me.LineNumbersForConversionOutput.Location = New System.Drawing.Point(-23, 1)
        Me.LineNumbersForConversionOutput.Margin = New System.Windows.Forms.Padding(0)
        Me.LineNumbersForConversionOutput.MarginLinesSide = CSharpToVBApp.LineNumbersForRichTextBox.LineNumberDockSides.Right
        Me.LineNumbersForConversionOutput.MarginLinesThickness = 1.0!
        Me.LineNumbersForConversionOutput.Name = "LineNumbersForConversionOutput"
        Me.LineNumbersForConversionOutput.Padding = New System.Windows.Forms.Padding(0, 0, 2, 0)
        Me.LineNumbersForConversionOutput.ParentRichTextBox = Me.ConversionOutput
        Me.LineNumbersForConversionOutput.Size = New System.Drawing.Size(23, 708)
        Me.LineNumbersForConversionOutput.TabIndex = 25
        '
        'FileListPanelEx
        '
        Me.FileListPanelEx.Controls.Add(Me.FileListListBox)
        Me.FileListPanelEx.Dock = System.Windows.Forms.DockStyle.Left
        Me.FileListPanelEx.Location = New System.Drawing.Point(0, 0)
        Me.FileListPanelEx.Margin = New System.Windows.Forms.Padding(0)
        Me.FileListPanelEx.Name = "FileListPanelEx"
        Me.FileListPanelEx.BackColor = System.Drawing.SystemColors.ControlDark
        Me.FileListPanelEx.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.FileListPanelEx.Padding = New System.Windows.Forms.Padding(1)
        Me.FileListPanelEx.Size = New System.Drawing.Size(950, 39)
        Me.FileListPanelEx.TabIndex = 2
        '
        'FileListListBox
        '
        Me.FileListListBox.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.FileListListBox.ContextMenuStrip = Me.ContextMenuStrip1
        Me.FileListListBox.Dock = System.Windows.Forms.DockStyle.Fill
        Me.FileListListBox.Enabled = False
        Me.FileListListBox.ItemHeight = 15
        Me.FileListListBox.Location = New System.Drawing.Point(1, 1)
        Me.FileListListBox.Name = "FileListListBox"
        Me.FileListListBox.Size = New System.Drawing.Size(948, 37)
        Me.FileListListBox.TabIndex = 0
        '
        'ErrorListPanelEx
        '
        Me.ErrorListPanelEx.Controls.Add(Me.ErrorListListBox)
        Me.ErrorListPanelEx.Dock = System.Windows.Forms.DockStyle.Right
        Me.ErrorListPanelEx.Location = New System.Drawing.Point(969, 0)
        Me.ErrorListPanelEx.Margin = New System.Windows.Forms.Padding(0)
        Me.ErrorListPanelEx.Name = "ErrorListPanelEx"
        Me.ErrorListPanelEx.BackColor = System.Drawing.SystemColors.ControlDark
        Me.ErrorListPanelEx.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.ErrorListPanelEx.Padding = New System.Windows.Forms.Padding(1)
        Me.ErrorListPanelEx.Size = New System.Drawing.Size(954, 39)
        Me.ErrorListPanelEx.TabIndex = 3
        '
        'ErrorListListBox
        '
        Me.ErrorListListBox.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.ErrorListListBox.ContextMenuStrip = Me.ContextMenuStrip1
        Me.ErrorListListBox.Dock = System.Windows.Forms.DockStyle.Fill
        Me.ErrorListListBox.Enabled = False
        Me.ErrorListListBox.ItemHeight = 15
        Me.ErrorListListBox.Location = New System.Drawing.Point(1, 1)
        Me.ErrorListListBox.Name = "ErrorListListBox"
        Me.ErrorListListBox.Size = New System.Drawing.Size(952, 37)
        Me.ErrorListListBox.TabIndex = 1
        '
        'StatusStrip1
        '
        Me.StatusStrip1.Items.AddRange(New System.Windows.Forms.ToolStripItem() {Me.StatusStripElapasedTimeLabel, Me.StatusStripCurrentFileName, Me.StatusStripSpacer})
        Me.StatusStrip1.Location = New System.Drawing.Point(0, 800)
        Me.StatusStrip1.Name = "StatusStrip1"
        Me.StatusStrip1.RenderMode = System.Windows.Forms.ToolStripRenderMode.System
        Me.StatusStrip1.ShowItemToolTips = True
        Me.StatusStrip1.Size = New System.Drawing.Size(1923, 22)
        Me.StatusStrip1.TabIndex = 6
        Me.StatusStrip1.Text = "StatusStrip1"
        '
        'StatusStripElapasedTimeLabel
        '
        Me.StatusStripElapasedTimeLabel.AutoSize = False
        Me.StatusStripElapasedTimeLabel.Name = "StatusStripElapasedTimeLabel"
        Me.StatusStripElapasedTimeLabel.Size = New System.Drawing.Size(150, 17)
        '
        'StatusStripCurrentFileName
        '
        Me.StatusStripCurrentFileName.AutoSize = False
        Me.StatusStripCurrentFileName.Name = "StatusStripCurrentFileName"
        Me.StatusStripCurrentFileName.Size = New System.Drawing.Size(500, 17)
        Me.StatusStripCurrentFileName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
        '
        'StatusStripSpacer
        '
        Me.StatusStripSpacer.Name = "StatusStripSpacer"
        Me.StatusStripSpacer.Size = New System.Drawing.Size(840, 17)
        Me.StatusStripSpacer.Spring = True
        '
        'OpenFileDialog1
        '
        Me.OpenFileDialog1.FileName = "OpenFileDialog1"
        '
        'ProgressPanel1
        '
        Me.ProgressPanel1.Location = New System.Drawing.Point(385, 206)
        Me.ProgressPanel1.Name = "ProgressPanel1"
        Me.ProgressPanel1.Size = New System.Drawing.Size(560, 190)
        Me.ProgressPanel1.TabIndex = 28
        Me.ProgressPanel1.Visible = False
        '
        'ToolTipFileList
        '
        Me.ToolTipFileList.ToolTipIcon = System.Windows.Forms.ToolTipIcon.Info
        '
        'ToolTipErrorList
        '
        Me.ToolTipErrorList.ToolTipIcon = System.Windows.Forms.ToolTipIcon.Info
        '
        'Form1
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(7.0!, 15.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(800, 600)
        Me.Controls.Add(Me.ProgressPanel1)
        Me.Controls.Add(Me.LabelErrorCount)
        Me.Controls.Add(Me.SplitContainer1)
        Me.Controls.Add(Me.TSFindToolStrip)
        Me.Controls.Add(Me.MenuStrip1)
        Me.Controls.Add(Me.StatusStrip1)
        Me.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point)
        Me.Icon = CType(resources.GetObject("$this.Icon"), System.Drawing.Icon)
        Me.KeyPreview = True
        Me.MainMenuStrip = Me.MenuStrip1
        Me.Name = "Form1"
        Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen
        Me.Text = "Convert C# to Visual Basic"
        Me.MenuStrip1.ResumeLayout(False)
        Me.MenuStrip1.PerformLayout()
        Me.TSFindToolStrip.ResumeLayout(False)
        Me.TSFindToolStrip.PerformLayout()
        Me.ContextMenuStrip1.ResumeLayout(False)
        Me.SplitContainer1.Panel1.ResumeLayout(False)
        Me.SplitContainer1.Panel2.ResumeLayout(False)
        CType(Me.SplitContainer1, System.ComponentModel.ISupportInitialize).EndInit()
        Me.SplitContainer1.ResumeLayout(False)
        Me.ConversionInputPanelEx.ResumeLayout(False)
        Me.ConversionOutputPanelEx.ResumeLayout(False)
        Me.FileListPanelEx.ResumeLayout(False)
        Me.ErrorListPanelEx.ResumeLayout(False)
        Me.StatusStrip1.ResumeLayout(False)
        Me.StatusStrip1.PerformLayout()
        Me.ResumeLayout(False)
        Me.PerformLayout()

    End Sub

    Friend WithEvents ContextMenuCompile As ToolStripMenuItem
    Friend WithEvents ContextMenuSaveAs As ToolStripMenuItem
    Friend WithEvents ContextMenuClear As ToolStripMenuItem
    Friend WithEvents ContextMenuConvertSnippet As ToolStripMenuItem
    Friend WithEvents ContextMenuConvertTopLevel As ToolStripMenuItem
    Friend WithEvents ContextMenuIgnoreFile As ToolStripMenuItem
    Friend WithEvents ContextMenuSeparatorActions As ToolStripSeparator
    Friend WithEvents ContextMenuCopy As ToolStripMenuItem
    Friend WithEvents ContextMenuCut As ToolStripMenuItem
    Friend WithEvents ContextMenuPaste As ToolStripMenuItem
    Friend WithEvents ContextMenuRedo As ToolStripMenuItem
    Friend WithEvents ContextMenuSelectAll As ToolStripMenuItem
    Friend WithEvents ContextMenuSeparator1 As ToolStripSeparator
    Friend WithEvents ContextMenuStrip1 As ContextMenuStrip
    Friend WithEvents ContextMenuUndo As ToolStripMenuItem
    Friend WithEvents ConversionInput As WatermarkRichTextBox
    Friend WithEvents ConversionInputPanelEx As Panel
    Friend WithEvents ConversionOutput As WatermarkRichTextBox
    Friend WithEvents ConversionOutputPanelEx As Panel
    Friend WithEvents ErrorListListBox As ListBox
    Friend WithEvents FileListListBox As ListBox
    Friend WithEvents InputFolderBrowserDialog1 As FolderBrowserDialog
    Friend WithEvents LabelErrorCount As Label
    Friend WithEvents LineNumbersForConversionInput As LineNumbersForRichTextBox
    Friend WithEvents LineNumbersForConversionOutput As LineNumbersForRichTextBox
    Friend WithEvents MenuFileOpenFolder As ToolStripMenuItem
    Friend WithEvents MenuEdit As ToolStripMenuItem
    Friend WithEvents MenuEditCopy As ToolStripMenuItem
    Friend WithEvents MenuEditCut As ToolStripMenuItem
    Friend WithEvents MenuEditFind As ToolStripMenuItem
    Friend WithEvents MenuEditPaste As ToolStripMenuItem
    Friend WithEvents MenuEditRedo As ToolStripMenuItem
    Friend WithEvents MenuEditSelectAll As ToolStripMenuItem
    Friend WithEvents MenuEditSep1 As ToolStripSeparator
    Friend WithEvents MenuEditSep2 As ToolStripSeparator
    Friend WithEvents MenuEditUndo As ToolStripMenuItem
    Friend WithEvents MenuFile As ToolStripMenuItem
    Friend WithEvents MenuFileConvertProject As ToolStripMenuItem
    Friend WithEvents MenuFileExit As ToolStripMenuItem
    Friend WithEvents MenuFileLastFolder As ToolStripMenuItem
    Friend WithEvents MenuFileLastProject As ToolStripMenuItem
    Friend WithEvents MenuFileLastSolution As ToolStripMenuItem
    Friend WithEvents MenuFileRecent As ToolStripMenuItem
    Friend WithEvents MenuFileLoadLastSnippet As ToolStripMenuItem
    Friend WithEvents MenuFileOpen As ToolStripMenuItem
    Friend WithEvents MenuFileSaveAs As ToolStripMenuItem
    Friend WithEvents MenuFilePreferences As ToolStripMenuItem
    Friend WithEvents MenuFileSaveSnippet As ToolStripMenuItem
    Friend WithEvents MenuFileSep1 As ToolStripSeparator
    Friend WithEvents MenuFileSep2 As ToolStripSeparator
    Friend WithEvents MenuFileSep4 As ToolStripSeparator
    Friend WithEvents MenuHelp As ToolStripMenuItem
    Friend WithEvents MenuHelpAboutMenuItem As ToolStripMenuItem
    Friend WithEvents MenuHelpReportIssueMenuItem As ToolStripMenuItem
    Friend WithEvents MenuStrip1 As MenuStrip
    Friend WithEvents OpenFileDialog1 As OpenFileDialog
    Friend WithEvents ProgressPanel1 As ProgressPanel
    Friend WithEvents SaveFileDialog1 As SaveFileDialog
    Friend WithEvents SplitContainer1 As SplitContainer
    Friend WithEvents StatusStrip1 As StatusStrip
    Friend WithEvents StatusStripCurrentFileName As ToolStripStatusLabel
    Friend WithEvents StatusStripElapasedTimeLabel As ToolStripStatusLabel
    Friend WithEvents StatusStripSpacer As ToolStripStatusLabel
    Friend WithEvents ToolTipErrorList As ToolTip
    Friend WithEvents ToolTipFileList As ToolTip
    Friend WithEvents TSFindClearHighlightsButton As ToolStripButton
    Friend WithEvents TSFindFindNextButton As ToolStripButton
    Friend WithEvents TSFindFindPreviousButton As ToolStripButton
    Friend WithEvents TSFindFindWhatComboBox As ToolStripComboBox
    Friend WithEvents TSFindLookInComboBox As ToolStripComboBox
    Friend WithEvents TSFindLookInLabel As ToolStripLabel
    Friend WithEvents TSFindMatchCaseCheckBox As ToolStripCheckBox
    Friend WithEvents TSFindMatchWholeWordCheckBox As ToolStripCheckBox
    Friend WithEvents TSFindSeparator1 As ToolStripSeparator
    Friend WithEvents TSFindSeparator2 As ToolStripSeparator
    Friend WithEvents TSFindSeparator3 As ToolStripSeparator
    Friend WithEvents TSFindSeparator4 As ToolStripSeparator
    Friend WithEvents TSFindToolStrip As ToolStrip
    Friend WithEvents FileListPanelEx As Panel
    Friend WithEvents ErrorListPanelEx As Panel
End Class
