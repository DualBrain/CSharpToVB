' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' The conversions the menus start. Each runs on a worker thread from the beginning to the end: the questions it asks are dialogs of the screen that it
    ''' waits for, what it reports is shown on the thread of the screen.
    ''' </summary>
    Partial Friend NotInheritable Class MainScreen

        ''' <summary>Runs a conversion on another thread, one at a time.</summary>
        Private Async Sub RunJob(job As Func(Of Task))
            If _jobRunning OrElse _progress.IsBusy Then
                Me.SetStatus("A conversion is running, Esc stops it.")
                Return
            End If
            _jobRunning = True
            Try
                Await Task.Run(job)
            Catch ex As OperationCanceledException
                ' stopped by the user
            Catch ex As Exception When Not TypeOf ex Is OutOfMemoryException
                Me.ShowMessage("Conversion stopped", TuiPrompts.Wrap(ex.Message, Math.Max(30, Me.Width - 16)).ToArray())
            Finally
                _jobRunning = False
                Dim afterJob As Action = _afterJob
                _afterJob = Nothing
                If _progress.IsBusy Then
                    _progress.Finish()
                End If
                CType(Me, IConversionHost).SetEditingEnabled(True)
                TuiSettingsStore.SaveState(_state)
                TuiSettingsStore.SaveSettings(_settings)
                afterJob?.Invoke()
            End Try
        End Sub

        ' ---- a file or folder dragged onto the terminal: the terminal types its path

        Private _dropVersion As Integer

        ''' <summary>
        ''' Dragging a file or folder onto the terminal types its path (in quotes when it has spaces). When the C# window holds nothing but such a path, once typing has
        ''' stopped, the path is taken as what to open and the window is cleared.
        ''' </summary>
        Private Sub MainScreen_AfterKeyDown(sender As Object, e As KeyEvent) Handles Me.AfterKeyDown
            If Me.PopupControl IsNot Nothing OrElse Not e.KeyDown OrElse _activeView IsNot _sourceView OrElse _progress.IsBusy OrElse _jobRunning Then
                Return
            End If
            Dim version As Integer = Interlocked.Increment(_dropVersion)
            Task.Delay(300).ContinueWith(Sub() Me.Post(Sub()
                                                           If version = _dropVersion Then
                                                               Me.OpenDroppedPath()
                                                           End If
                                                       End Sub), TaskScheduler.Default)
        End Sub

        Private Sub OpenDroppedPath()
            Dim text As String = _sourceBuffer.Text.Trim()
            If text.Length < 4 OrElse text.IndexOf(ControlChars.Lf) >= 0 OrElse text.IndexOf(ControlChars.Cr) >= 0 Then
                Return
            End If
            If text.Length > 2 AndAlso text(0) = ControlChars.Quote AndAlso text(text.Length - 1) = ControlChars.Quote Then
                text = text.Substring(1, text.Length - 2)
            End If
            ' a path starts with a drive or a share, or with a slash; anything else is code
            Dim location As RemoteLocation = Nothing
            If RemoteSources.TryParse(text, location) Then
                Me.StartRemote(location, text)
                Return
            End If
            ' a path starts with a drive or a share, or with a slash; anything else is code
            If Not (Char.IsLetter(text(0)) AndAlso text(1) = ":"c) AndAlso Not text.StartsWith("\", StringComparison.Ordinal) AndAlso text(0) <> "/"c Then
                Return
            End If
            Dim isFile As Boolean = File.Exists(text)
            If Not isFile AndAlso Not Directory.Exists(text) Then
                Return
            End If
            If isFile AndAlso Not {".CSPROJ", ".SLN", ".SLNX", ".ZIP", ".CS"}.Contains(System.IO.Path.GetExtension(text).ToUpperInvariant()) Then
                Return
            End If
            _sourceBuffer.Text = ""
            _sourceView.MoveCursor(0, 0)
            Me.Invalidate()
            Me.Open(System.IO.Path.GetFullPath(text))
        End Sub

        ' ---- what the menus start

        ''' <summary>What was named on the command line: a folder, a project, a solution, a zip or a C# file.</summary>
        Friend Sub Open(path As String)
            If Directory.Exists(path) Then
                Me.StartFolder(path)
                Return
            End If
            Select Case System.IO.Path.GetExtension(path).ToUpperInvariant()
                Case ".CSPROJ", ".SLN", ".SLNX"
                    Me.StartProject(path)
                Case ".ZIP"
                    Me.StartZip(path)
                Case Else
                    Me.LoadSourceFile(path)
            End Select
        End Sub

        Private Sub ConvertLastFolder()
            If Not String.IsNullOrEmpty(_state.LastFolder) Then
                Me.StartFolder(_state.LastFolder)
            End If
        End Sub

        Private Sub ConvertLastProject()
            If Not String.IsNullOrEmpty(_lastProject) Then
                Me.StartProject(_lastProject)
            End If
        End Sub

        Private Sub ConvertLastSolution()
            If Not String.IsNullOrEmpty(_lastSolution) Then
                Me.StartProject(_lastSolution)
            End If
        End Sub

        Private Sub StartFolder(folder As String)
            _state.LastFolder = folder
            RunJob(Function() Me.ConvertFolderJobAsync(folder))
        End Sub

        Private Sub StartProject(projectOrSolution As String)
            _state.LastFile = projectOrSolution
            RunJob(Function() Me.ConvertProjectJobAsync(projectOrSolution))
        End Sub

        Private Sub StartZip(zipPath As String)
            _state.LastFile = zipPath
            RunJob(Function() Me.ConvertZipJobAsync(zipPath))
        End Sub

        Private Sub ConvertSnippet()
            Me.StartSnippet(wrap:=False)
        End Sub

        Private Sub ConvertTopLevelStatements()
            Me.StartSnippet(wrap:=True)
        End Sub

        Private Sub StartSnippet(wrap As Boolean)
            Dim code As String = _sourceBuffer.Text
            If String.IsNullOrWhiteSpace(code) Then
                Me.SetStatus("Type or paste some C# in the C# window first, or open a file.")
                Return
            End If
            If _jobRunning OrElse _progress.IsBusy Then
                Me.SetStatus("A conversion is running, Esc stops it.")
                Return
            End If
            ' the result of a snippet is copied, as the window does
            _afterJob = Sub() Me.CopyConversionResult()
            RunJob(Function() Me.ConvertSnippetOfTopLevelStmt(code, wrap))
        End Sub

        ' ---- the jobs, as the Windows Forms window does them

        Private Async Function ConvertFolderJobAsync(sourceFolder As String) As Task
            Dim prompts As IConversionPrompts = CurrentPrompts
            If Not Directory.Exists(sourceFolder) Then
                prompts.Ask($"{sourceFolder} is not a directory.", "Convert C# to Visual Basic", PromptButtons.Ok, PromptIcon.Information)
                Return
            End If
            ' a folder that holds a project or solution is converted through it, so that its references and frameworks are used
            Dim projectOrSolution As String = Me.FindProjectOrSolution(sourceFolder)
            If projectOrSolution IsNot Nothing Then
                If projectOrSolution.Length > 0 Then
                    CType(Me, IConversionHost).StatusText = $"Found {Path.GetFileName(projectOrSolution)}, converting it as a project"
                    Await Me.ConvertProjectJobAsync(projectOrSolution)
                End If
                Return
            End If
            Dim fullFolderPath As (SolutionRoot As String, ProjectRelativePath As String) = Me.GetSavePath(sourceFolder, promptIfDirExists:=True)
            Dim solutionSavePath As String = Path.Combine(fullFolderPath.SolutionRoot, fullFolderPath.ProjectRelativePath)
            If String.IsNullOrWhiteSpace(fullFolderPath.SolutionRoot) Then
                ' stopped by the user, or by the way the existing folder is dealt with: it was said why
                Return
            End If
            Dim lastFile As String = Me.AskToResumeFolderConversion(sourceFolder)
            Dim stats As New ProcessingStats(lastFile)
            Dim prompt As String
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            _progress.Title = "Converting folder"
            If Await ProcessFilesAsync(Me, sourceFolder, solutionSavePath, sourceLanguageExtension:="cs", stats, cancelToken:=_session.CancellationTokenSource.Token).ConfigureAwait(False) Then
                stats._elapsedTimer.Stop()
                If _session.CancellationTokenSource.Token.IsCancellationRequested Then
                    prompt = $"Conversion canceled, {stats.FilesProcessed} files completed successfully."
                Else
                    prompt = $"Conversion completed, {stats.FilesProcessed} files completed, with {_settings.IgnoredFiles.Count} files ignored, in {stats._elapsedTimer.Elapsed:hh\:mm\:ss}."
                End If
            Else
                stats._elapsedTimer.Stop()
                prompt = "Conversion stopped."
            End If
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            CType(Me, IConversionHost).ShowResult(prompt, targetFolder:=solutionSavePath)
        End Function

        Private Async Function ConvertProjectJobAsync(fileName As String) As Task
            _session.CancellationTokenSource = New CancellationTokenSource
            Dim saveSolutionRoot As String = Me.GetSavePath(fileName, promptIfDirExists:=True).SolutionRoot
            If String.IsNullOrWhiteSpace(saveSolutionRoot) Then
                Me.UpdateProgress("")
                Return
            End If
            Await ConvertProjectOrSolutionAsync(Me, fileName, saveSolutionRoot, quiet:=False).ConfigureAwait(False)
        End Function

        Private Async Function ConvertZipJobAsync(zipPath As String) As Task
            Dim defaultTarget As String = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(zipPath)), Path.GetFileNameWithoutExtension(zipPath) & "_vb")
            Dim target As String = Me.PickFolder("Convert Zip", "Folder for the converted files:", If(_state.LastTargetFolder, defaultTarget), mustExist:=False)
            If target Is Nothing Then
                Return
            End If
            target = Path.GetFullPath(target.Trim())
            _state.LastTargetFolder = target
            _session.TargetActionOverride = Nothing
            Dim clearTarget As Boolean = False
            If Directory.Exists(target) AndAlso Directory.EnumerateFileSystemEntries(target).Any() Then
                ' what to do with the old contents is decided now, as the settings say or by asking, and done once the conversion is over
                Dim action As ExistingTargetAction? = ExistingTargetUtilities.DecideAction(target)
                If action Is Nothing Then
                    Return
                End If
                _session.TargetActionOverride = action
                clearTarget = action.Value <> ExistingTargetAction.Overwrite
            End If
            Directory.CreateDirectory(target)
            Dim outcome As ZipConversionOutcome = Await ConvertZipAsync(Me, zipPath, target, clearTarget).ConfigureAwait(False)
            Me.ShowZipOutcome(outcome)
        End Function

        Private Function FindProjectOrSolution(folderName As String) As String
            Dim candidates As String() = Directory.GetFiles(folderName, "*.sln").Concat(Directory.GetFiles(folderName, "*.slnx")).ToArray()
            If candidates.Length = 0 Then
                candidates = Directory.GetFiles(folderName, "*.csproj")
            End If
            Select Case candidates.Length
                Case 0
                    Return Nothing
                Case 1
                    Return candidates(0)
                Case Else
                    Dim names As List(Of String) = candidates.Select(AddressOf Path.GetFileName).ToList()
                    Dim chosen As String = CurrentPrompts.Choose("More than one project or solution was found, select the one to convert", "Convert C# to Visual Basic", names)
                    Return If(chosen Is Nothing, "", Path.Combine(folderName, chosen))
            End Select
        End Function

        ''' <summary>When the last file converted is in the folder, asks whether to carry on from it; an empty string starts over.</summary>
        Private Function AskToResumeFolderConversion(folderName As String) As String
            Dim lastFile As String = _state.Recent.FirstOrDefault()
            If String.IsNullOrWhiteSpace(lastFile) OrElse Not File.Exists(lastFile) Then
                Return ""
            End If
            Dim root As String = Path.GetFullPath(folderName).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & Path.DirectorySeparatorChar
            If Not Path.GetFullPath(lastFile).StartsWith(root, StringComparison.OrdinalIgnoreCase) Then
                Return ""
            End If
            Dim answer As PromptAnswer = CurrentPrompts.Ask($"Resume from the last file converted?{vbLf}{vbLf}{lastFile}{vbLf}{vbLf}Choose No to start over from the first file.", "Convert C# to Visual Basic", PromptButtons.YesNo, PromptIcon.Question)
            Return If(answer = PromptAnswer.Yes, lastFile, "")
        End Function

        ' ---- the dialogs that ask what to convert

        Private Sub ShowOpenFolderDialog()
            Me.ShowFolderPicker("Open Folder", "Folder to convert:", If(_state.LastFolder, Environment.CurrentDirectory), mustExist:=True, onSelected:=AddressOf Me.StartFolder, onCanceled:=Nothing)
        End Sub

        Private ReadOnly _projectDialog As New FileDialog With {.Title = "Convert Project or Solution", .Pattern = "*.sln;*.slnx;*.csproj"}
        Private ReadOnly _zipDialog As New FileDialog With {.Title = "Open Zip of C# Code", .Pattern = "*.zip"}
        Private ReadOnly _sourceDialog As New FileDialog With {.Title = "Open C# File", .Pattern = "*.cs"}

        Private Sub ShowOpenProjectDialog()
            _projectDialog.Show(Me, StartDirectory(), AddressOf Me.StartProject)
        End Sub

        Private Sub ShowOpenZipDialog()
            _zipDialog.Show(Me, StartDirectory(), AddressOf Me.StartZip)
        End Sub

        Private Sub ShowOpenSourceDialog()
            _sourceDialog.Show(Me, StartDirectory(), AddressOf Me.LoadSourceFile)
        End Sub

        Private Function StartDirectory() As String
            If Not String.IsNullOrEmpty(_state.LastFile) AndAlso File.Exists(_state.LastFile) Then
                Return Path.GetDirectoryName(_state.LastFile)
            End If
            If Not String.IsNullOrEmpty(_state.LastFolder) AndAlso Directory.Exists(_state.LastFolder) Then
                Return _state.LastFolder
            End If
            Return Environment.CurrentDirectory
        End Function

        ''' <summary>Opening a C# file shows it in the C# window, ready to be converted as a snippet.</summary>
        Private Sub LoadSourceFile(path As String)
            Try
                _sourceBuffer.Text = File.ReadAllText(path)
                _sourceView.MoveCursor(0, 0)
                _convertedBuffer.Text = ""
                _convertedView.MoveCursor(0, 0)
                _state.LastFile = path
                _activeView = _sourceView
                Me.ActiveControl = _sourceView
                Me.SetStatus(path)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                Me.ShowMessage("Open C# File", TuiPrompts.Wrap(ex.Message, Math.Max(30, Me.Width - 16)).ToArray())
            End Try
            Me.Invalidate()
        End Sub

        ''' <summary>Asks for a line of text on the conversion thread: it waits until the dialog is answered. Nothing when it is canceled.</summary>
        Friend Function InputBox(title As String, label As String, initial As String, validate As Func(Of String, String)) As String
            Dim result As String = Nothing
            Using done As New ManualResetEventSlim(False)
                Me.Post(Sub()
                            Dim dialog As New FormDialog With {.Title = title, .Size = FormDialogSize.Large, .TopPadding = 0}
                            Dim input As FormDialog.InputPart = dialog.AddInput(label, initial)
                            dialog.AddButton("< OK >", "O"c, Sub()
                                                                 result = input.Text
                                                                 done.Set()
                                                             End Sub,
                                             Function()
                                                 Dim problem As String = validate?.Invoke(input.Text)
                                                 If problem IsNot Nothing Then
                                                     dialog.Message = problem
                                                     Return False
                                                 End If
                                                 Return True
                                             End Function, isDefault:=True)
                            dialog.AddButton("< Cancel >", "C"c, Sub() done.Set(), isCancel:=True)
                            dialog.Show(Me)
                        End Sub)
                done.Wait()
            End Using
            Return result
        End Function

    End Class

End Namespace
