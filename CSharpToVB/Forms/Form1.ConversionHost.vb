' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Partial Public Class Form1

    Private _progress As MarshalledProgressDisplay

    ''' <summary>What the conversion keeps while it runs.</summary>
    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend ReadOnly Property Session As New ConversionSession

    Private ReadOnly Property IConversionHost_Session As ConversionSession Implements IConversionHost.Session
        Get
            Return Me.Session
        End Get
    End Property

    Private ReadOnly Property IConversionHost_Progress As IProgressDisplay Implements IConversionHost.Progress
        Get
            If _progress Is Nothing Then
                _progress = New MarshalledProgressDisplay(Me.ProgressPanel1)
            End If
            Return _progress
        End Get
    End Property

    Private Property IConversionHost_StatusText As String Implements IConversionHost.StatusText
        Get
            Return UiThread.Run(Function() Me.StatusStripCurrentFileName.Text)
        End Get
        Set(value As String)
            UiThread.Post(Sub() Me.StatusStripCurrentFileName.Text = value)
        End Set
    End Property

    Private Property IConversionHost_BusyCursor As Boolean Implements IConversionHost.BusyCursor
        Get
            Return UiThread.Run(Function() Me.UseWaitCursor)
        End Get
        Set(value As Boolean)
            UiThread.Run(Sub() Me.UseWaitCursor = value)
        End Set
    End Property

    Private Sub IConversionHost_RunOnUi(action As Action) Implements IConversionHost.RunOnUi
        UiThread.Run(action)
    End Sub

    Private Sub IConversionHost_ClearFileLists() Implements IConversionHost.ClearFileLists
        UiThread.Run(Sub()
            Me.ErrorListListBox.Items.Clear()
            Me.FileListListBox.Items.Clear()
                     End Sub)
    End Sub

    Private Sub IConversionHost_ClearBuffers() Implements IConversionHost.ClearBuffers
        UiThread.Run(Sub()
            Me.ConversionInput.Clear()
            Me.ConversionOutput.Clear()
                     End Sub)
    End Sub

    Private Sub IConversionHost_ResizeBuffers() Implements IConversionHost.ResizeBuffers
        UiThread.Run(Sub()
            Me.ResizeRichTextBuffers()
                     End Sub)
    End Sub

    Private Sub IConversionHost_SetEditingEnabled(enabled As Boolean) Implements IConversionHost.SetEditingEnabled
        UiThread.Run(Sub()
            Me.ConversionInput.ReadOnly = Not enabled
            ' the window waits: the menus, the editors (they keep their normal look, they only stop taking input, drops and
            ' their context menu) and the find bar, only the progress panel (with Abort) and the title bar stay usable
            Me.MenuStrip1.Enabled = enabled
            Me.MenuFile.Enabled = enabled
            Me.ConversionOutput.ReadOnly = Not enabled
            Me.TSFindToolStrip.Enabled = enabled
                     End Sub)
    End Sub

    Private Sub IConversionHost_ShowLastSolution(solutionFile As String) Implements IConversionHost.ShowLastSolution
        UiThread.Run(Sub()
            Me.MenuFileLastSolution.Enabled = True
            Me.MenuFileLastSolution.Text = $"Last Solution - {solutionFile}"
                     End Sub)
    End Sub

    Private Sub IConversionHost_ShowLastProject(projectFile As String) Implements IConversionHost.ShowLastProject
        UiThread.Run(Sub()
            Me.MenuFileLastProject.Text = $"Last Project - {projectFile}"
            Me.MenuFileLastProject.Enabled = True
                     End Sub)
    End Sub

    Private Sub IConversionHost_NoteRecentFile(path As String) Implements IConversionHost.NoteRecentFile
        UiThread.Run(Sub()
            My.Settings.MRU_Data.MenuAddToMru(path)
            Me.UpdateLastFileMenu()
            Me.MenuFileRecent.DropDownItems.FileMenuMruUpdateUi(AddressOf Me.Menu_MRUList_Click)
                     End Sub)
    End Sub

    Private Sub IConversionHost_ShowConvertedCode(convertedCode As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object))) Implements IConversionHost.ShowConvertedCode
        UiThread.Run(Sub()
            Compile_Colorize(Me, convertedCode, vbPreprocessorSymbols)
                     End Sub)
    End Sub

    Private Sub IConversionHost_ShowConversionFailure(message As String) Implements IConversionHost.ShowConversionFailure
        UiThread.Run(Sub()
            Dim selectionColor As ColorDescriptor = GetColorFromName(ThemeErrorColor)
            Me.ConversionOutput.SelectionBackColor = selectionColor.Background
            Me.ConversionOutput.SelectionColor = selectionColor.Foreground
            Me.ConversionOutput.Text = message
                     End Sub)
    End Sub

    Private Sub IConversionHost_ClearConvertedCode() Implements IConversionHost.ClearConvertedCode
        UiThread.Run(Sub()
            Me.ConversionOutput.Text = String.Empty
                     End Sub)
    End Sub

    Private Sub IConversionHost_ShowResult(headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing) Implements IConversionHost.ShowResult
        UiThread.Run(Sub()
            ShowConversionResult(Me, headline, failed, actions, targetFolder)
                     End Sub)
    End Sub

    Private Sub IConversionHost_CloseHost() Implements IConversionHost.CloseHost
        UiThread.Run(Sub()
            Me.Close()
                     End Sub)
    End Sub

End Class
