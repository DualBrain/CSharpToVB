' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' A link to C# code on GitHub, GitLab or a gist, or to a zip file, in the C# window: the same offer as the Windows Forms app makes. When it is accepted the code
    ''' is downloaded (only the files of a C# project, nothing is run) and converted as a folder or a zip of it would be.
    ''' </summary>
    Partial Friend NotInheritable Class MainScreen

        ''' <summary>The client for the links, one for the whole run of the program.</summary>
        Private Shared ReadOnly s_remoteClient As Net.Http.HttpClient = RemoteSources.CreateClient()

        ''' <summary>The most that is downloaded of a link to a zip file.</summary>
        Private Const RemoteZipMaxBytes As Long = 1024L * 1024 * 1024

        Private _declinedLink As String
        Private _afterJob As Action

        ''' <summary>Offers to download and convert what the link names. Not offered again for the same text once it was declined.</summary>
        Private Sub StartRemote(location As RemoteLocation, text As String)
            If String.Equals(_declinedLink, text, StringComparison.Ordinal) Then
                Return
            End If
            RunJob(Function() Me.RemoteJobAsync(location, text))
        End Sub

        Private Async Function RemoteJobAsync(location As RemoteLocation, text As String) As Task
            Dim limits As New RemoteLimits
            Dim host As String = New Uri(location.Link).Host
            Dim question As String
            If location.Host = RemoteHost.Zip Then
                question = $"The text is a link to the zip file {location.DisplayName} on {host}.{vbLf}{vbLf}" &
                           $"Download it and convert the C# code in it? The file is at most {RemoteZipMaxBytes \ (1024 * 1024)} MB, nothing is run, and the files are removed once they are converted.{vbLf}{vbLf}Choose No to keep the link as text."
            Else
                question = $"The text is a link to {location.DisplayName} on {host}.{vbLf}{vbLf}" &
                           $"Download the C# code there and convert it? Only the files of a C# project are downloaded, at most {limits.MaxFiles:N0} files and {limits.MaxTotalBytes \ (1024 * 1024)} MB, " &
                           $"nothing is run, and the files are removed once they are converted.{vbLf}{vbLf}Choose No to keep the link as text."
            End If
            If CurrentPrompts.Ask(question, "Convert C# to Visual Basic", PromptButtons.YesNo, PromptIcon.Question) <> PromptAnswer.Yes Then
                _declinedLink = text
                Return
            End If
            ' what was in the windows is not what the link is converted into
            CSharpToVBApp.UiThread.Run(Sub()
                                           _sourceBuffer.Text = ""
                                           _sourceView.MoveCursor(0, 0)
                                           _convertedBuffer.Text = ""
                                           _convertedView.MoveCursor(0, 0)
                                           _errorBuffer.Text = ""
                                           _errorView.MoveCursor(0, 0)
                                           _errorPane.Title = "Errors"
                                           Me.Invalidate()
                                       End Sub)
            Dim stage As String = Path.Combine(Path.GetTempPath(), "CSharpToVB", Guid.NewGuid().ToString("N"))
            Try
                If location.Host = RemoteHost.Zip Then
                    Await Me.DownloadAndConvertZipAsync(location, stage).ConfigureAwait(False)
                Else
                    Await Me.DownloadAndConvertFolderAsync(location, stage).ConfigureAwait(False)
                End If
            Finally
                DeleteStage(stage)
            End Try
        End Function

        Private Sub DownloadFailed(message As String)
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            If message IsNot Nothing Then
                CurrentPrompts.Ask(message, "Convert C# to Visual Basic", PromptButtons.Ok, PromptIcon.Error)
            End If
        End Sub

        Private Async Function DownloadAndConvertZipAsync(location As RemoteLocation, stage As String) As Task
            Dim zipName As String = RemoteFolderName(location)
            Dim zipPath As String = Path.Combine(stage, "download", If(zipName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase), zipName, zipName & ".zip"))
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            Try
                _progress.Title = $"Downloading {location.DisplayName}"
                Dim progress As New Progress(Of String)(Sub(message As String) _progress.SetStatus(message))
                Await New RemoteSources(s_remoteClient).DownloadZipAsync(location, zipPath, RemoteZipMaxBytes, _session.CancellationTokenSource.Token, progress).ConfigureAwait(False)
            Catch ex As RemoteSourceException
                Me.DownloadFailed(ex.Message)
                Return
            Catch ex As OperationCanceledException
                Me.DownloadFailed(Nothing)
                Return
            Catch ex As Net.Http.HttpRequestException
                Me.DownloadFailed($"The zip file could not be downloaded: {ex.Message}")
                Return
            End Try
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            Dim target As (Folder As String, Clear As Boolean)? = Me.AskForTarget("Convert Zip", Path.GetFileNameWithoutExtension(zipPath))
            If target Is Nothing Then
                Return
            End If
            Dim outcome As ZipConversionOutcome = Await ConvertZipAsync(Me, zipPath, target.Value.Folder, target.Value.Clear, downloadedFrom:=location.Link).ConfigureAwait(False)
            Me.ShowZipOutcome(outcome)
        End Function

        Private Async Function DownloadAndConvertFolderAsync(location As RemoteLocation, stage As String) As Task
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
            Dim result As RemoteDownloadResult
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=True)
            Try
                _progress.Title = $"Downloading {location.DisplayName}"
                Dim progress As New Progress(Of String)(Sub(message As String) _progress.SetStatus(message))
                result = Await New RemoteSources(s_remoteClient).DownloadAsync(location, downloadFolder, _session.CancellationTokenSource.Token, progress, ancestorLimit).ConfigureAwait(False)
            Catch ex As RemoteSourceException
                Me.DownloadFailed(ex.Message)
                Return
            Catch ex As OperationCanceledException
                Me.DownloadFailed(Nothing)
                Return
            Catch ex As Net.Http.HttpRequestException
                Me.DownloadFailed($"The code could not be downloaded: {ex.Message}")
                Return
            End Try
            SetButtonStopCursorAndCancelToken(Me, stopButtonVisible:=False)
            If result.Skipped.Count > 0 Then
                Dim skippedText As String = $"{result.Skipped.Count:N0} files were left out: {String.Join(", ", result.Skipped.Take(3))}{If(result.Skipped.Count > 3, ", ...", "")}"
                CSharpToVBApp.UiThread.Post(Sub() Me.SetStatus(skippedText))
            End If
            ' a single C# file is what the window is for: it is shown and converted as a snippet
            Dim files As String() = Directory.GetFiles(downloadFolder, "*", SearchOption.AllDirectories)
            If files.Length = 1 AndAlso files(0).EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                Dim code As String = File.ReadAllText(files(0))
                CSharpToVBApp.UiThread.Run(Sub()
                                               _sourceBuffer.Text = code
                                               _sourceView.MoveCursor(0, 0)
                                               _activeView = _sourceView
                                               Me.ActiveControl = _sourceView
                                               Me.Invalidate()
                                           End Sub)
                _afterJob = Sub() Me.ConvertDownloadedFile(code)
                Return
            End If
            Dim target As (Folder As String, Clear As Boolean)? = Me.AskForTarget("Convert " & location.DisplayName, name)
            If target Is Nothing Then
                Return
            End If
            Dim outcome As ZipConversionOutcome = Await ConvertZipAsync(Me, downloadFolder, target.Value.Folder, target.Value.Clear,
                                                                       preparedStage:=stage, preparedRoot:=downloadFolder, sourceName:=location.DisplayName,
                                                                       downloadedFrom:=location.Link, downloadedFileCount:=result.FileCount).ConfigureAwait(False)
            Me.ShowZipOutcome(outcome)
        End Function

        ''' <summary>The name of the folder the files of a link are put in, which is what the converted result is called.</summary>
        Friend Shared Function RemoteFolderName(location As RemoteLocation) As String
            Dim candidate As String = If(location.Host = RemoteHost.Gist, "gist-" & location.GistId, location.RefAndPath.LastOrDefault())
            If location.RefAndPath.Count <= 1 AndAlso location.Host <> RemoteHost.Gist Then
                candidate = location.Project.Split("/"c).Last()
            End If
            Dim invalid As Char() = Path.GetInvalidFileNameChars()
            Dim cleaned As String = New String(If(candidate, "download").Select(Function(c As Char) If(invalid.Contains(c), "_"c, c)).ToArray()).Trim().TrimEnd("."c)
            Return If(cleaned.Length = 0, "download", cleaned)
        End Function

        ''' <summary>
        ''' A downloaded C# file is converted as the window does it: a file of statements is a program.
        ''' </summary>
        Private Sub ConvertDownloadedFile(code As String)
            Dim wrap As Boolean = False
            Try
                wrap = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code).GetRoot().ChildNodes().OfType(Of Microsoft.CodeAnalysis.CSharp.Syntax.GlobalStatementSyntax)().Any()
            Catch ex As Exception When Not TypeOf ex Is OutOfMemoryException
                wrap = False
            End Try
            Me.StartSnippet(wrap)
        End Sub

        ''' <summary>Copies the Visual Basic of a snippet that was converted, and says in the status line how it went.</summary>
        Private Sub CopyConversionResult()
            Dim result As ConversionResult = _session.ResultOfConversion
            If result Is Nothing OrElse result.ResultStatus = ConversionResult.ResultTriState.Failure OrElse String.IsNullOrWhiteSpace(_convertedBuffer.Text) Then
                Me.SetStatus("Conversion failed, nothing was copied to the clipboard")
                Return
            End If
            TextClipboard.SetText(_convertedBuffer.Text)
            Dim errorCount As Integer = result.GetFilteredListOfFailures().Count
            Me.SetStatus(If(errorCount = 0, "Copied to clipboard, compiled with no errors", $"Copied to clipboard, {errorCount} compile {If(errorCount = 1, "error", "errors")}"))
        End Sub

        ''' <summary>
        ''' Asks for the folder of the converted files, which starts where the last ones were put, and what to do with what is in it already.
        ''' Nothing when it is canceled.
        ''' </summary>
        Private Function AskForTarget(title As String, name As String) As (Folder As String, Clear As Boolean)?
            ' the dialog starts where the converted files were put the last time, as the window's does
            Dim suggestion As String = If(Not String.IsNullOrWhiteSpace(_state.LastTargetFolder), _state.LastTargetFolder, Environment.CurrentDirectory)
            Dim target As String = Me.PickFolder(title, "Folder for the converted files:", suggestion, mustExist:=False)
            If target Is Nothing Then
                Return Nothing
            End If
            target = Path.GetFullPath(target.Trim())
            _state.LastTargetFolder = target
            _session.TargetActionOverride = Nothing
            Dim clearTarget As Boolean = False
            If Directory.Exists(target) AndAlso Directory.EnumerateFileSystemEntries(target).Any() Then
                ' what to do with the old contents is decided now, as the settings say or by asking, and done once the conversion is over
                Dim action As ExistingTargetAction? = ExistingTargetUtilities.DecideAction(target)
                If action Is Nothing Then
                    Return Nothing
                End If
                _session.TargetActionOverride = action
                clearTarget = action.Value <> ExistingTargetAction.Overwrite
            End If
            Directory.CreateDirectory(target)
            Return (target, clearTarget)
        End Function

        Private Sub ShowZipOutcome(outcome As ZipConversionOutcome)
            Try
                Dim actions As New ReportActions With {
                    .Severity = If(outcome.Serious, ReportSeverity.Serious, If(_session.ConversionProblems.Count > 0 OrElse Not outcome.Succeeded, ReportSeverity.Warning, ReportSeverity.Success)),
                    .TargetFolder = outcome.TargetFolder,
                    .CanExportAnyway = outcome.CanExportAnyway}
                CType(Me, IConversionHost).ShowResult(outcome.Message, failed:=Not outcome.Succeeded, actions:=actions)
            Finally
                outcome.Discard()
            End Try
        End Sub

    End Class

End Namespace
