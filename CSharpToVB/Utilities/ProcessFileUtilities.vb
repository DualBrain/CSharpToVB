' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Diagnostics.CodeAnalysis
Imports System.Globalization
Imports System.IO
Imports System.Reflection
Imports System.Runtime.CompilerServices
Imports System.Text
Imports System.Threading
Imports ConversionResult
Imports Microsoft.CodeAnalysis
Imports ProgressReportLibrary

Friend Module ProcessFileUtilities

    ''' <summary>The rewriters that the user left on: all of them, unless some were switched off in the options.</summary>
    Friend Function CurrentRewriters() As RewriterOptions
        Return RewriterOptions.FromSetting(CurrentSettings.DisabledRewriters)
    End Function

    Private Function CreateDefaultVbOptions() As DefaultVbOptions
        With CurrentSettings
            Return New DefaultVbOptions(.OptionCompare,
                                        .OptionCompareIncludeInCode,
                                        .OptionExplicit,
                                        .OptionExplicitIncludeInCode,
                                        .OptionInfer,
                                        .OptionInferIncludeInCode,
                                        .OptionStrict,
                                        .OptionStrictIncludeInCode,
                                        .WrapOverflow,
                                        CurrentRewriters())
        End With
    End Function

    ''' <summary>
    ''' The text of a file, empty when there is no such file.
    ''' </summary>
    Friend Function ReadSourceText(path As String) As String
        If Not File.Exists(path) Then
            Return ""
        End If
        Using myFileStream As FileStream = File.OpenRead(path)
            Return myFileStream.GetFileTextFromStream()
        End Using
    End Function

    Private Async Function Convert_Compile_ColorizeAsync(
        mainForm As IConversionHost,
        requestToConvert As ConvertRequest,
        csPreprocessorSymbols As List(Of String),
        vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)),
        optionalReferences() As MetadataReference) As Task(Of Boolean)
        Dim reportException As Action(Of Exception) =
            Sub(ex As Exception)
                ' Use the Windows Forms synchronization context in order to call MsgBox from the UI thread.
                UiThread.Post(Sub() ThemedMsgBox(ex.Message,
                                                      MsgBoxStyle.OkOnly Or MsgBoxStyle.Critical Or MsgBoxStyle.MsgBoxSetForeground,
                                                      "Stack Overflow"))
            End Sub

        Dim defaultVbOptions As DefaultVbOptions = CreateDefaultVbOptions()
        ' The System.Progress class invokes the callback on the UI thread. It does this because we create the
        ' System.Progress object on the main thread. During creation, it reads SynchronizationContext.Current so
        ' that it knows how to get back to the main thread to invoke the callback there no matter what thread calls
        ' IProgress.Report.
        Dim progress As New Progress(Of ProgressReport)(AddressOf mainForm.Progress.ReportStep)
        ' the branches of the #if directives that the symbols leave inactive are converted with other symbols, as for a file of a project
        mainForm.Session.ResultOfConversion = Await Task.Run(Function() ConvertInputRequestWithVariants(requestToConvert,
                                                                                                  defaultVbOptions,
                                                                                                  csPreprocessorSymbols,
                                                                                                  vbPreprocessorSymbols,
                                                                                                  optionalReferences,
                                                                                                  reportException,
                                                                                                  progress,
                                                                                                  alternateSymbolSets:=Nothing)
                                                                                    ).ConfigureAwait(True)

        If mainForm.Session.ResultOfConversion Is Nothing Then
            Return False
        End If
        Select Case mainForm.Session.ResultOfConversion.ResultStatus
            Case ResultTriState.Success
                mainForm.ShowConvertedCode(mainForm.Session.ResultOfConversion.ConvertedCode, vbPreprocessorSymbols)
                Dim filteredErrorCount As Integer = mainForm.Session.ResultOfConversion.GetFilteredListOfFailures().Count
                Return filteredErrorCount = 0
            Case ResultTriState.Failure
                If TypeOf mainForm.Session.ResultOfConversion.Exceptions(0) IsNot OperationCanceledException Then
                    mainForm.ShowConversionFailure(GetExceptionsAsString(mainForm.Session.ResultOfConversion.Exceptions))
                End If
            Case ResultTriState.Ignore
                mainForm.ClearConvertedCode()
                mainForm.StatusText = "File skipped"
        End Select
        Return mainForm.Session.ResultOfConversion.ResultStatus <> ResultTriState.Failure
    End Function

    <ExcludeFromCodeCoverage>
    Private Function GetExceptionsAsString(exceptions As IReadOnlyList(Of Exception)) As String
        If exceptions Is Nothing OrElse Not exceptions.Any Then
            Return String.Empty
        End If

        Dim builder As New StringBuilder()
        For index As Integer = 0 To exceptions.Count - 1
            builder.AppendFormat(CultureInfo.InvariantCulture, "----- Exception {0} Of {1} -----" & Environment.NewLine, index + 1, exceptions.Count)
            builder.AppendLine(exceptions(index).ToString())
        Next index
        Return builder.ToString()
    End Function

    <Extension>
    Friend Async Function ConvertSnippetOfTopLevelStmt(mainForm As IConversionHost, sourceCode As String, wrapTopLevelStatements As Boolean) As Task
        SetButtonStopCursorAndCancelToken(mainForm:=mainForm, stopButtonVisible:=True)
        mainForm.Progress.Title = If(wrapTopLevelStatements, "Converting top level statements", "Converting snippet")
        mainForm.ClearFileLists()
        mainForm.StatusText = ""
        mainForm.ResizeBuffers()

        mainForm.Session.RequestToConvert = New ConvertRequest(CurrentSettings.SkipAutoGenerated, isProjectConverstion:=False, New Progress(Of ProgressReport)(AddressOf mainForm.Progress.ReportStep), mainForm.Session.CancellationTokenSource.Token) With
                {
                .SourceCode = sourceCode,
                .WrapTopLevelStatements = wrapTopLevelStatements
                }

        Dim doNotDisplayLineNumbers As Boolean = Await Convert_Compile_ColorizeAsync(mainForm,
                                                                                     mainForm.Session.RequestToConvert,
                                                                                     FrameworkSymbols(CurrentSettings.Framework),
                                                                                     FrameworkVbSymbols(CurrentSettings.Framework),
                                                                                     CSharpReferences(Assembly.Load("System.Windows.Forms").Location,
                                                                                     optionalReference:=Nothing).ToArray
                                                                                    ).ConfigureAwait(True)
        If mainForm.Session.RequestToConvert.CancelToken.IsCancellationRequested Then
            ThemedMsgBox($"Conversion canceled.",
                       MsgBoxStyle.OkOnly Or MsgBoxStyle.Information Or MsgBoxStyle.MsgBoxSetForeground,
                       Title:="C# to Visual Basic")
        End If
        SetButtonStopCursorAndCancelToken(mainForm, stopButtonVisible:=False)
    End Function

    ''' <summary>
    ''' Convert one file
    ''' </summary>
    ''' <param name="mainForm"></param>
    ''' <param name="sourceFileNameWithPath">Complete path including file name to file to be converted</param>
    ''' <param name="targetDirectory">Complete path up to File to be converted</param>
    ''' <param name="sourceLanguageExtension">vb or cs</param>
    ''' <param name="csPreprocessorSymbols"></param>
    ''' <param name="vbPreprocessorSymbols"></param>
    ''' <param name="optionalReferences"></param>
    ''' <param name="skipAutoGenerated"></param>
    ''' <param name="cancelToken"></param>
    ''' <returns>False if error and user wants to stop, True if success or user wants to ignore error.</returns>
    Friend Async Function ProcessFileAsync(mainForm As IConversionHost, sourceFileNameWithPath As String, targetDirectory As String, sourceLanguageExtension As String, csPreprocessorSymbols As List(Of String), vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)), optionalReferences() As MetadataReference, skipAutoGenerated As Boolean, isProjectConversion As Boolean, cancelToken As CancellationToken, Optional alternateSymbolSets As IReadOnlyList(Of List(Of String)) = Nothing, Optional peerTrees As IReadOnlyList(Of SyntaxTree) = Nothing) As Task(Of Boolean)
        If CurrentSettings.IsIgnored(sourceFileNameWithPath) Then
            mainForm.Session.SkippedCount += 1
            Return True
        End If
        ' a file that several projects link is converted once, as the first project that has it: it is one file in the result
        ' (a link can be written with .. in it, the same file is not always the same text)
        Dim fullPath As String = Path.GetFullPath(sourceFileNameWithPath)
        If mainForm.Session.Summary.SkippedFiles.Contains(fullPath) Then
            Return True
        End If
        If Not mainForm.Session.Summary.ConvertedFiles.Add(fullPath) Then
            mainForm.Session.Summary.SharedFiles.Add(fullPath)
            Return True
        End If
        With mainForm
            .NoteRecentFile(sourceFileNameWithPath)
            ' Many files are converted one after the other: the editors are left alone, the progress panel shows
            ' where the conversion is and the files that have a problem are collected for the report at the end.
            Dim sourceText As String = ReadSourceText(sourceFileNameWithPath)
            If String.IsNullOrWhiteSpace(sourceText) Then
                .Session.SkippedCount += 1
                .Session.Summary.ConvertedFiles.Remove(fullPath)
                .Session.Summary.SkippedFiles.Add(fullPath)
                Return True
            End If
            .Session.RequestToConvert = New ConvertRequest(skipAutoGenerated, isProjectConversion, New Progress(Of ProgressReport)(AddressOf mainForm.Progress.ReportStep), cancelToken) With {
                    .SourceCode = sourceText,
                    .SourcePath = fullPath,
                    .PeerTrees = If(peerTrees Is Nothing, Nothing, peerTrees.Where(Function(t As SyntaxTree) Not String.Equals(t.FilePath, fullPath, StringComparison.OrdinalIgnoreCase)).ToList()),
                    .DesignerWirings = If(sourceLanguageExtension = "cs", FindDesignerWirings(mainForm.Session.Summary, fullPath, skipAutoGenerated, cancelToken), Nothing)
                }
            Dim outcome As (Skipped As Boolean, ConvertedCode As String, Problem As ConversionProblem) =
                Await ConvertWithoutDisplayAsync(mainForm, .Session.RequestToConvert, sourceFileNameWithPath, csPreprocessorSymbols, vbPreprocessorSymbols, optionalReferences, alternateSymbolSets).ConfigureAwait(True)
            If .Session.RequestToConvert.CancelToken.IsCancellationRequested Then
                Return False
            End If
            If outcome.Skipped Then
                .Session.SkippedCount += 1
                ' a file that is left alone is not one that was converted
                .Session.Summary.ConvertedFiles.Remove(fullPath)
                .Session.Summary.SkippedFiles.Add(fullPath)
                Return True
            End If
            If outcome.Problem IsNot Nothing Then
                .Session.ConversionProblems.Add(outcome.Problem)
            End If
            If outcome.ConvertedCode IsNot Nothing Then
                Dim workItems As (Converter As List(Of String), Author As List(Of String)) = SplitWorkItems(FindWorkItems(outcome.ConvertedCode), sourceText)
                If workItems.Converter.Count > 0 Then
                    .Session.WorkList.Add(New ConversionProblem(sourceFileNameWithPath, DescribeWorkItems(workItems.Converter), workItems.Converter))
                End If
                If workItems.Author.Count > 0 Then
                    .Session.Summary.AuthorTodos.Add(New ConversionProblem(sourceFileNameWithPath, $"{workItems.Author.Count} {If(workItems.Author.Count = 1, "comment", "comments")}:", workItems.Author))
                End If
            End If
            ' a file that was converted is written even when what it says does not compile, there is something to fix up
            If outcome.ConvertedCode IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(targetDirectory) Then
                Dim newFileName As String = Path.ChangeExtension(New FileInfo(sourceFileNameWithPath).Name, If(sourceLanguageExtension = "vb", "cs", "vb"))
                WriteTextToStream(targetDirectory, newFileName, outcome.ConvertedCode)
                If .Session.Summary.WrittenFiles.Add(Path.GetFullPath(Path.Combine(targetDirectory, newFileName))) Then
                    .Session.Summary.FilesConverted += 1
                Else
                    .Session.ConversionProblems.Add(New ConversionProblem(sourceFileNameWithPath, "Another file converted to the same Visual Basic file, which was written over:", {Path.Combine(targetDirectory, newFileName)}))
                End If
            End If
            If outcome.Problem Is Nothing AndAlso CurrentSettings.PauseConvertOnSuccess Then
                If ThemedMsgBox($"{sourceFileNameWithPath} successfully converted, Continue?",
                                MsgBoxStyle.YesNo Or MsgBoxStyle.Question Or MsgBoxStyle.MsgBoxSetForeground) = MsgBoxResult.No Then
                    Return False
                End If
            End If

            ' a pause between the files, as the preferences say
            If CurrentSettings.ConversionDelay > 0 Then
                Try
                    Await Task.Delay(1000 * CurrentSettings.ConversionDelay, cancelToken).ConfigureAwait(True)
                Catch ex As OperationCanceledException
                    Return False
                End Try
            End If
        End With
        Return True
    End Function

    ''' <summary>
    ''' The event hookups of the designers of the project a file is in (the folder with the nearest .csproj, else its own folder), read
    ''' once for all the files of the conversion.
    ''' </summary>
    Friend Function FindDesignerWirings(summary As ConversionSummary, filePath As String, skipAutoGenerated As Boolean, cancelToken As CancellationToken) As DesignerWirings
        Dim folder As String = Path.GetDirectoryName(filePath)
        Dim current As String = folder
        Do While Not String.IsNullOrEmpty(current)
            If Directory.EnumerateFiles(current, "*.csproj").Any Then
                folder = current
                Exit Do
            End If
            current = Path.GetDirectoryName(current)
        Loop
        Dim wirings As DesignerWirings = Nothing
        If Not summary.DesignerWiringsByFolder.TryGetValue(folder, wirings) Then
            wirings = DesignerWirings.Scan(folder, skipAutoGenerated, cancelToken)
            summary.DesignerWiringsByFolder(folder) = wirings
        End If
        Return If(wirings.IsEmpty, Nothing, wirings)
    End Function

    ''' <summary>
    ''' Converts the C# of a request and compiles the result, without showing any of it.
    ''' </summary>
    ''' <returns>
    ''' Whether the file is skipped, the Visual Basic (Nothing when it could not be converted) and what is wrong with it, if anything.
    ''' </returns>
    Private Async Function ConvertWithoutDisplayAsync(
        mainForm As IConversionHost,
        requestToConvert As ConvertRequest,
        sourceFileName As String,
        csPreprocessorSymbols As List(Of String),
        vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)),
        optionalReferences() As MetadataReference,
        alternateSymbolSets As IReadOnlyList(Of List(Of String))) As Task(Of (Skipped As Boolean, ConvertedCode As String, Problem As ConversionProblem))
        Dim progress As New Progress(Of ProgressReport)(AddressOf mainForm.Progress.ReportStep)
        ' made here, on the thread of the window: the passes are reported from the thread that converts
        Dim passProgress As IProgress(Of (Current As Integer, Total As Integer)) = New Progress(Of (Current As Integer, Total As Integer))(Sub(p As (Current As Integer, Total As Integer)) mainForm.Progress.SetPass(p.Current, p.Total))
        Dim passes As Integer = 1
        Dim onPass As Action(Of Integer, Integer) = Sub(current As Integer, total As Integer)
                                                        passes = Math.Max(passes, total)
                                                        passProgress.Report((current, total))
                                                    End Sub
        Dim defaultVbOptions As DefaultVbOptions = CreateDefaultVbOptions()
        Dim result As ConversionResult = Await Task.Run(Function() ConvertInputRequestWithVariants(requestToConvert,
                                                                                       defaultVbOptions,
                                                                                       csPreprocessorSymbols,
                                                                                       vbPreprocessorSymbols,
                                                                                       optionalReferences,
                                                                                       Nothing,
                                                                                       progress,
                                                                                       alternateSymbolSets,
                                                                                       onPass)
                                                       ).ConfigureAwait(True)
        mainForm.Session.ResultOfConversion = result
        If passes > 1 Then
            mainForm.Session.Summary.MultiPassFiles += 1
        End If
        If result Is Nothing Then
            Return (False, Nothing, New ConversionProblem(sourceFileName, "Not converted: the converter returned no result.", Array.Empty(Of String)))
        End If
        Select Case result.ResultStatus
            Case ResultTriState.Success
                Dim code As String = result.ConvertedCode
                Dim compileResult As (CompileSuccess As Boolean, EmitResult As Microsoft.CodeAnalysis.Emit.EmitResult) =
                    Await Task.Run(Function() CompileVisualBasicString(code, vbPreprocessorSymbols, DiagnosticSeverity.Error, result)).ConfigureAwait(True)
                Dim failures As List(Of Diagnostic) = result.GetFilteredListOfFailures()
                mainForm.Session.Summary.AddCompileErrors(failures, sourceFileName)
                If failures.Count = 0 Then
                    Return (False, code, Nothing)
                End If
                Return (False,
                        code,
                        New ConversionProblem(sourceFileName,
                                              $"Converted, but the Visual Basic has {failures.Count} compile {If(failures.Count = 1, "error", "errors")}:",
                                              DescribeCompileErrors(failures, code)))
            Case ResultTriState.Failure
                If result.Exceptions IsNot Nothing AndAlso result.Exceptions.Count > 0 Then
                    If TypeOf result.Exceptions(0) Is OperationCanceledException Then
                        Return (False, Nothing, Nothing)
                    End If
                    Return (False, Nothing, New ConversionProblem(sourceFileName, "Not converted:", DescribeException(result.Exceptions(0))))
                End If
                Return (False, Nothing, New ConversionProblem(sourceFileName, "Not converted, no reason was given.", Array.Empty(Of String)))
            Case Else
                Return (True, Nothing, Nothing)
        End Select
    End Function

    ''' <summary>
    ''' Process all files in the directory passed in, recurse on any directories
    ''' that are found, and process the files they contain.
    ''' </summary>
    ''' <param name="mainForm"></param>
    ''' <param name="sourceDirectory">Start location of where to process directories</param>
    ''' <param name="targetDirectory">Start location of where to process directories</param>
    ''' <param name="sourceLanguageExtension">vb or cs</param>
    ''' <param name="stats"></param>
    ''' <param name="cancelToken"></param>
    ''' <returns>
    ''' False if error and user wants to stop, True if success or user wants to ignore error
    ''' </returns>
    Friend Async Function ProcessFilesAsync(mainForm As IConversionHost, sourceDirectory As String, targetDirectory As String, sourceLanguageExtension As String, stats As ProcessingStats, cancelToken As CancellationToken) As Task(Of Boolean)
        With mainForm
            Try
                .Session.ConversionProblems.Clear()
                .Session.WorkList.Clear()
                .Session.SkippedCount = 0
                .Session.Summary.Reset()
                .Session.ReportRoot = sourceDirectory
                .ClearFileLists()
                mainForm.UpdateProgress("Getting Files List to Process")
                Dim fileCount As Task(Of Long) = Task.Run(Function() As Long
                                                              Return sourceDirectory.GetFileCount(sourceLanguageExtension,
                                                                 CurrentSettings.SkipBinAndObjFolders,
                                                                 CurrentSettings.SkipTestResourceFiles
                                                                 )
                                                          End Function
                                                          )
                While Not fileCount.IsCompleted
                    If mainForm.Session.CancellationTokenSource.IsCancellationRequested Then
                        Exit Try
                    End If
                    Await Task.Delay(100, mainForm.Session.CancellationTokenSource.Token).ConfigureAwait(True)
                End While
                stats.TotalFilesToProcess = fileCount.Result

                mainForm.UpdateProgress("")
                ' Process the list of files found in the directory.
                Return Await ProcessDirectoryAsync(mainForm,
                                                   sourceDirectory,
                                                   targetDirectory,
                                                   sourceLanguageExtension,
                                                   stats,
                                                   AddressOf ProcessFileAsync,
                                                   cancelToken).ConfigureAwait(True)
            Catch ex As OperationCanceledException
            Catch ex As Exception
                ' don't crash on exit
                End
            Finally
                mainForm.UpdateProgress("")
                SetButtonStopCursorAndCancelToken(mainForm, stopButtonVisible:=False)
            End Try
        End With
        Return False
    End Function

    <Extension>
    Friend Sub UpdateProgress(mainForm As IConversionHost, progressStr As String)
        mainForm.Progress.SetStatus(progressStr)
        If progressStr.Any Then
            mainForm.ClearBuffers()
        End If
    End Sub

End Module
