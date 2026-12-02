' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.IO
Imports System.Runtime.CompilerServices
Imports System.Text.RegularExpressions
Imports System.Threading
Imports Buildalyzer
Imports Buildalyzer.Workspaces
Imports Microsoft.CodeAnalysis

Public Module ProcessProjectUtilities

    Private Function CSharpMetaDataReferences(fileReferences As IEnumerable(Of String), projectReferences As IEnumerable(Of String)) As List(Of MetadataReference)
        Dim referenceList As New List(Of MetadataReference)
        For Each dllPath As String In fileReferences
            If dllPath.EndsWith("System.EnterpriseServices.Wrapper.dll", StringComparison.Ordinal) Then
                Continue For
            End If
            If Not File.Exists(dllPath) Then
                Continue For
            End If
            referenceList.Add(MetadataReference.CreateFromFile(dllPath))
        Next
        For Each projPath As String In projectReferences
            If projPath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) OrElse Not File.Exists(projPath) Then
                ' a project file is not an assembly: its source is read instead
                Continue For
            End If
            referenceList.Add(MetadataReference.CreateFromFile(projPath))
        Next
        Return referenceList
    End Function

    ''' <summary>
    ''' The framework to convert a project for. A project that targets several gets the newest .NET it targets, unless the
    ''' preferences ask for a choice: that is asked once per conversion, the answer is used for the other projects that target it too.
    ''' </summary>
    ''' <param name="projectFile">The project, so that the question says what it is about.</param>
    <Extension>
    Friend Function GetFrameworks(mainForm As Form1, targetFrameworks As List(Of String), Optional projectFile As String = Nothing) As List(Of String)
        ' The analyzer can report an empty entry (the outer build of a multi-targeted project); it can't be chosen.
        ' The order is the one of the project file, the author's.
        targetFrameworks = targetFrameworks.Where(Function(f As String) Not String.IsNullOrWhiteSpace(f)).Distinct().ToList()
        Select Case targetFrameworks.Count
            Case 0
                Return New List(Of String)
            Case 1
                Return New List(Of String)({targetFrameworks(0)})
            Case Else
                If Not My.Settings.FrameworkSelection.Equals("Manual", StringComparison.OrdinalIgnoreCase) Then
                    ' automatic: the newest .NET it targets is the primary, or the first one listed when it has none
                    Return New List(Of String)({PreferredFramework(targetFrameworks)})
                End If
                Dim remembered As String = targetFrameworks.FirstOrDefault(Function(f As String) f.Equals(mainForm.FrameworkChoice, StringComparison.OrdinalIgnoreCase))
                If remembered IsNot Nothing Then
                    Return New List(Of String)({remembered})
                End If
                Dim projectName As String = If(String.IsNullOrEmpty(projectFile), "This project", Path.GetFileNameWithoutExtension(projectFile))
                Dim preferred As String = PreferredFramework(targetFrameworks)
                Dim ordered As List(Of String) = {preferred}.Concat(targetFrameworks.Where(Function(f As String) Not f.Equals(preferred, StringComparison.OrdinalIgnoreCase))).ToList()
                Dim chosen As String = ThemedChoice(
                    $"{projectName} targets several frameworks. The converted project keeps all of them, but its code is converted for one, the primary. " &
                    "The primary decides which branches of the #if directives (NET6_0 and so on) are converted, the others are left as comments." & vbCrLf & vbCrLf &
                    "The first one in the list is the one that Automatic would pick: the newest .NET of the project. Your pick is used as the primary for the other projects of this conversion that target it too.",
                    "Select the primary framework",
                    ordered)
                If chosen IsNot Nothing Then
                    mainForm.FrameworkChoice = chosen
                End If
                Return If(chosen Is Nothing, New List(Of String), New List(Of String)({chosen}))
        End Select
    End Function

    Friend Async Function GetManagerAsync(solutionPath As String) As Task(Of AnalyzerManager)
        If IsSolutionFile(solutionPath) Then
            Return Await Task.Run(Function() New AnalyzerManager(solutionPath)).ConfigureAwait(True)
        End If
        Return Await Task.Run(Function() New AnalyzerManager()).ConfigureAwait(True)
    End Function

    Friend Async Function GetProjectAnalyzerAsync(sourceProjectNameWithPath As String, manager As IAnalyzerManager) As Task(Of IProjectAnalyzer)
        Return Await Task.Run(Function()
                                  Dim analyzer As IProjectAnalyzer = manager.GetProject(sourceProjectNameWithPath)
                                  Return analyzer
                              End Function).ConfigureAwait(True)
    End Function

    Friend Async Function GetResultsAsync(analyzer As ProjectAnalyzer) As Task(Of IAnalyzerResults)
        Return Await Task.Run(Function()
                                  ' the design-time build of a WPF project finds its generated .g.cs files twice (NETSDK1022) and then gives no references at all, the
                                  ' types of the packages would not be known. The references are what is needed from the build, so it goes on past errors.
                                  analyzer.SetGlobalProperty("ContinueOnError", "WarnAndContinue")
                                  ' the version task of GitVersion.MsBuild fails in a folder that is not a git repository (a download of a zip), and a failed build gives no references
                                  analyzer.SetGlobalProperty("DisableGitVersionTask", "true")
                                  Return analyzer.Build()
                              End Function).ConfigureAwait(True)
    End Function

    Friend Async Function GetWorkspaceAsync(taskProjectAnalyzer As IProjectAnalyzer) As Task(Of AdhocWorkspace)
        Return Await Task.Run(Function() CType(taskProjectAnalyzer, ProjectAnalyzer).GetWorkspace()).ConfigureAwait(True)
    End Function

    ''' <summary>
    ''' Convert 1 Project
    ''' </summary>
    ''' <param name="taskProjectAnalyzer"></param>
    ''' <param name="solutionRoot"></param>
    ''' <param name="cancelToken"></param>
    ''' <returns>Error String to be Displayed and list of products processed</returns>
    Friend Async Function ProcessProjectAsync(mainForm As Form1, taskProjectAnalyzer As IProjectAnalyzer, solutionRoot As String, processedProjects As Integer, totalProjects As Integer, cancelToken As CancellationTokenSource) As Task(Of (ErrorPrompt As String, ProjectsToBeAdded As List(Of String)))
        Application.DoEvents()
        mainForm.UpdateProgressLabels("Getting Analyzer Results")
        Dim taskResults As Task(Of IAnalyzerResults) = GetResultsAsync(CType(taskProjectAnalyzer, ProjectAnalyzer))
        While Not taskResults.IsCompleted
            If cancelToken.IsCancellationRequested Then
                Return ("", New List(Of String))
            End If
            Await Task.Delay(100).ConfigureAwait(True)
        End While
        Dim results As IAnalyzerResults = taskResults.Result
        mainForm.UpdateProgressLabels("Loading Workspace")
        Dim taskWorkspace As Task(Of AdhocWorkspace) = GetWorkspaceAsync(taskProjectAnalyzer)
        Dim frameworkList As List(Of String) = mainForm.GetFrameworks(results.TargetFrameworks.ToList, taskProjectAnalyzer.ProjectFile.Path)
        ' Under debugger each framework will be processed
        ' Under production the user will select one framework
        While Not taskWorkspace.IsCompleted
            If cancelToken.IsCancellationRequested Then
                Return ("", New List(Of String))
            End If
            Await Task.Delay(100).ConfigureAwait(True)
        End While
        If frameworkList.Count = 0 Then
            Return ($"no framework is specified, processing project will terminate!", New List(Of String))
        End If
        Dim projectsToBeAdd As New List(Of String)
        Using workspace As AdhocWorkspace = taskWorkspace.Result
            mainForm.UpdateProgressLabels("")

            If workspace.CurrentSolution.Projects.Count <> 1 Then
                Return ($"of an unexpected number of projects {workspace.CurrentSolution.Projects.Count}, processing project will terminate!", New List(Of String))
            End If
            For Each framework As IndexClass(Of String) In frameworkList.WithIndex
                Dim currentProject As Project = workspace.CurrentSolution.Projects(0)
                Dim statusPrefix As String = $"{processedProjects} of {totalProjects} projects, {framework.Value}"
                If mainForm.ProgressTitleBase Is Nothing Then mainForm.StatusStripCurrentFileName.Text = statusPrefix
                If framework.IsFirst Then
                    mainForm.Summary.AddProject(currentProject.Name, framework.Value, results.TargetFrameworks.ToList(), LegacyProjectTarget(currentProject.FilePath), currentProject.FilePath)
                End If
                If mainForm.ProgressTitleBase IsNot Nothing AndAlso framework.IsFirst Then
                    mainForm.ProgressProjectNumber += 1
                    mainForm.ProgressPanel1.Title = $"{mainForm.ProgressTitleBase}: project {Math.Min(mainForm.ProgressProjectNumber, mainForm.ProgressProjectCount)} of {mainForm.ProgressProjectCount}..."
                End If
                Application.DoEvents()
                Dim csReferences As MetadataReference() = CSharpMetaDataReferences(results(framework.Value).References, results(framework.Value).ProjectReferences).ToArray
                Dim taskConvertOneProject As Task(Of Boolean) =
                        ProcessProjectCoreAsync(mainForm,
                                                currentProject,
                                                solutionRoot,
                                                framework.Value,
                                                csReferences,
                                                statusPrefix,
                                                results.TargetFrameworks.Where(Function(f As String) Not String.IsNullOrWhiteSpace(f) AndAlso Not f.Equals(framework.Value, StringComparison.OrdinalIgnoreCase)).ToList(),
                                                results(framework.Value).AnalyzerReferences
                                               )
                Dim projectToBeAdd As String = ConvertProjectFile(currentProject.FilePath, solutionRoot, isProjectConversion:=True)
                If projectToBeAdd.Length > 0 AndAlso Not projectsToBeAdd.Contains(projectToBeAdd) Then
                    projectsToBeAdd.Add(projectToBeAdd)
                End If
                While Not taskConvertOneProject.IsCompleted
                    If cancelToken.IsCancellationRequested Then
                        Exit For
                    End If
                    Await Task.Delay(100).ConfigureAwait(True)
                End While
                If Not taskConvertOneProject.Result Then
                    Exit For
                End If
            Next
        End Using
        Return ("", projectsToBeAdd)
    End Function

    ''' <summary>
    ''' Converts all the files in a C# project
    ''' </summary>
    ''' <param name="mainForm"></param>
    ''' <param name="currentProject"></param>
    ''' <param name="solutionRoot"></param>
    ''' <param name="framework"></param>
    ''' <returns>False if failed</returns>
    ''' <param name="references"></param>
    Friend Async Function ProcessProjectCoreAsync(mainForm As Form1, currentProject As Project, solutionRoot As String, framework As String, references As MetadataReference(), statusPrefix As String, Optional otherFrameworks As List(Of String) = Nothing, Optional analyzerPaths As IEnumerable(Of String) = Nothing) As Task(Of Boolean)
        If mainForm._cancellationTokenSource.IsCancellationRequested Then
            Return False
        End If
        Dim filesProcessed As Integer = 0
        ' what a build generates in obj (AssemblyInfo, global usings) is not part of the project and is not converted
        Dim projectDirectory As String = If(String.IsNullOrEmpty(currentProject.FilePath), Nothing, Path.GetDirectoryName(currentProject.FilePath))
        Dim isBuildOutput As Func(Of Document, Boolean) = Function(document As Document) projectDirectory IsNot Nothing AndAlso Not String.IsNullOrEmpty(document.FilePath) AndAlso IsInBuildFolder(projectDirectory, document.FilePath)
        ' a file a package adds to the compilation (from the NuGet cache, say) is not part of the source
        Dim sourceRoot As String = If(solutionRoot IsNot Nothing AndAlso solutionRoot.EndsWith("_vb", StringComparison.OrdinalIgnoreCase), solutionRoot.Substring(0, solutionRoot.Length - 3), Nothing)
        Dim isOutsideSource As Func(Of Document, Boolean) = Function(document As Document) sourceRoot IsNot Nothing AndAlso Not String.IsNullOrEmpty(document.FilePath) AndAlso Not Path.GetFullPath(document.FilePath).StartsWith(Path.GetFullPath(sourceRoot).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
        Dim totalFilesToProcess As Integer = currentProject.Documents.Where(Function(document As Document) Not isBuildOutput(document) AndAlso Not isOutsideSource(document)).Count()
        ' the symbols the SDK defines for the framework: NET6_0, NET6_0_OR_GREATER, NETCOREAPP3_1_OR_GREATER ...
        Dim symbolsOfFramework As List(Of String) = FrameworkSymbols(framework)
        Dim csPreprocessorSymbols As New List(Of String)(symbolsOfFramework)
        Dim vbPreprocessorSymbols As New List(Of KeyValuePair(Of String, Object))(symbolsOfFramework.Where(Function(symbol As String) symbol.IndexOfAny({"."c, "-"c}) < 0).Distinct(StringComparer.OrdinalIgnoreCase).Select(Function(symbol As String) KeyValuePair.Create(Of String, Object)(symbol, True)))

        ' the branches of the #if directives that the other frameworks of the project take are converted too
        Dim alternateSymbolSets As List(Of List(Of String)) = If(otherFrameworks, New List(Of String)).Select(Function(f As String) FrameworkSymbols(f)).ToList()

        ' the files of the project are known to each other, so a base class or a partial part in another file is found
        Dim peerTrees As New List(Of SyntaxTree)
        For Each peerDocument As Document In currentProject.Documents
            If String.IsNullOrEmpty(peerDocument.FilePath) OrElse Not peerDocument.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            Try
                Dim peerText As String = ReadSourceText(peerDocument.FilePath)
                If Not String.IsNullOrWhiteSpace(peerText) Then
                    peerTrees.Add(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(peerText, New Microsoft.CodeAnalysis.CSharp.CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Latest, DocumentationMode.Parse, SourceCodeKind.Regular, csPreprocessorSymbols), Path.GetFullPath(peerDocument.FilePath)))
                End If
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                ' a file that can't be read is left out of what is known
            End Try
        Next

        ' what the source generators write for the C# (the context of System.Text.Json, for example) is converted as files of the project
        Dim generatedFiles As New List(Of (File As SourceGeneratorUtilities.GeneratedFile, Path As String))
        If projectDirectory IsNot Nothing AndAlso peerTrees.Count > 0 AndAlso analyzerPaths IsNot Nothing AndAlso CurrentRewriters().IsEnabled(RewriterOptions.SourceGenerators) Then
            Dim parseOptions As New Microsoft.CodeAnalysis.CSharp.CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Latest, DocumentationMode.Parse, SourceCodeKind.Regular, csPreprocessorSymbols)
            Dim generated As List(Of SourceGeneratorUtilities.GeneratedFile) = RunSourceGenerators(analyzerPaths, peerTrees, references, parseOptions, sourceRoot, mainForm._cancellationTokenSource.Token)
            If generated.Count > 0 Then
                Dim generatedFolder As String = Path.Combine(GeneratedRoot, Guid.NewGuid().ToString("N"), Path.GetFileNameWithoutExtension(currentProject.FilePath))
                Directory.CreateDirectory(generatedFolder)
                For Each generatedFile As SourceGeneratorUtilities.GeneratedFile In generated
                    Dim generatedPath As String = Path.Combine(generatedFolder, GeneratedFileName(generatedFile.HintName))
                    File.WriteAllText(generatedPath, generatedFile.Source)
                    peerTrees.Add(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(generatedFile.Source, parseOptions, generatedPath))
                    generatedFiles.Add((generatedFile, generatedPath))
                    Dim already As Integer = 0
                    mainForm.Summary.GeneratedByGenerator.TryGetValue(generatedFile.Generator, already)
                    mainForm.Summary.GeneratedByGenerator(generatedFile.Generator) = already + 1
                Next
            End If
        End If

        ' the projects this one refers to are known from their source
        Dim builtAssemblies As New HashSet(Of String)(references.Select(Function(r As MetadataReference) Path.GetFileNameWithoutExtension(If(TryCast(r, PortableExecutableReference)?.FilePath, ""))), StringComparer.OrdinalIgnoreCase)
        If CurrentRewriters().IsEnabled(RewriterOptions.ReferencedProjectSources) Then
            peerTrees.AddRange(ReferencedProjectTrees(currentProject.FilePath, New Microsoft.CodeAnalysis.CSharp.CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Latest, DocumentationMode.Parse, SourceCodeKind.Regular, csPreprocessorSymbols), builtAssemblies))
        End If

        For Each currentDocument As Document In currentProject.Documents
            If mainForm._cancellationTokenSource.IsCancellationRequested Then
                Return False
            End If
            If isBuildOutput(currentDocument) Then
                mainForm.Summary.BuildOutputSkipped += 1
                Continue For
            End If
            If isOutsideSource(currentDocument) Then
                mainForm.Summary.OutsideSkipped += 1
                Continue For
            End If
            Dim targetFileWithPath As String = DestinationFilePath(currentDocument.FilePath, solutionRoot)
            filesProcessed += 1
            If mainForm.ProgressTitleBase Is Nothing Then mainForm.StatusStripCurrentFileName.Text = $"{statusPrefix}, file {filesProcessed} of {totalFilesToProcess}: {currentDocument.Name}"
            mainForm.ProgressPanel1.SetStatus(ProgressPath(mainForm, currentDocument.FilePath))
            mainForm.ProgressPanel1.SetOverall(filesProcessed, totalFilesToProcess, $"Processed {filesProcessed:N0} of {totalFilesToProcess:N0} files...")
            Application.DoEvents()
            If Not Await ProcessFileAsync(mainForm,
                                          currentDocument.FilePath,
                                          targetFileWithPath,
                                          "cs",
                                          csPreprocessorSymbols,
                                          vbPreprocessorSymbols,
                                          references,
                                          skipAutoGenerated:=False,
                                          isProjectConversion:=True,
                                          cancelToken:=mainForm._cancellationTokenSource.Token,
                                          alternateSymbolSets:=alternateSymbolSets,
                                          peerTrees:=peerTrees).ConfigureAwait(True) _
                                                    OrElse mainForm._requestToConvert.CancelToken.IsCancellationRequested Then
                Return False
            End If
        Next
        For Each generatedFile As (File As SourceGeneratorUtilities.GeneratedFile, Path As String) In generatedFiles
            If mainForm._cancellationTokenSource.IsCancellationRequested Then
                Return False
            End If
            Dim generatedTarget As String = DestinationFilePath(Path.Combine(projectDirectory, "Generated", Path.GetFileName(generatedFile.Path)), solutionRoot)
            If Not Await ProcessFileAsync(mainForm,
                                          generatedFile.Path,
                                          generatedTarget,
                                          "cs",
                                          csPreprocessorSymbols,
                                          vbPreprocessorSymbols,
                                          references,
                                          skipAutoGenerated:=False,
                                          isProjectConversion:=True,
                                          cancelToken:=mainForm._cancellationTokenSource.Token,
                                          alternateSymbolSets:=alternateSymbolSets,
                                          peerTrees:=peerTrees).ConfigureAwait(True) _
                                                    OrElse mainForm._requestToConvert.CancelToken.IsCancellationRequested Then
                Return False
            End If
            ' what was generated for this framework is only for it: the other frameworks of the project do not have the types it uses
            If otherFrameworks IsNot Nothing AndAlso otherFrameworks.Count > 0 Then
                WrapInFrameworkCondition(Path.Combine(generatedTarget, Path.ChangeExtension(Path.GetFileName(generatedFile.Path), ".vb")), symbolsOfFramework)
            End If
        Next
        If projectDirectory IsNot Nothing Then
            WriteCompatFilesIfUsed(DestinationFilePath(Path.Combine(projectDirectory, SpanCompatFileName), solutionRoot), CurrentRewriters())
        End If
        Return True
    End Function

    ''' <summary>The code of a file written for one framework of a project is inside an #If of that framework.</summary>
    Private Sub WrapInFrameworkCondition(vbFile As String, symbolsOfFramework As List(Of String))
        If Not File.Exists(vbFile) Then
            Return
        End If
        Dim identity As String = symbolsOfFramework.FirstOrDefault(Function(symbol As String) Regex.IsMatch(symbol, "^(NET\d+(_\d+)?|NETSTANDARD\d_\d|NETCOREAPP\d_\d)$"))
        If identity Is Nothing Then
            Return
        End If
        Dim condition As String = If(symbolsOfFramework.Contains(identity & "_OR_GREATER"), identity & "_OR_GREATER", identity)
        Dim text As String = File.ReadAllText(vbFile)
        File.WriteAllText(vbFile, $"#If {condition} Then{vbCrLf}{text}{vbCrLf}#End If{vbCrLf}", New System.Text.UTF8Encoding(True))
    End Sub

    Friend Async Sub ProcessProjectOrSolutionAsync(mainForm As Form1, fileName As String)
        mainForm._cancellationTokenSource = New CancellationTokenSource
        Dim saveSolutionRoot As String = mainForm.GetSavePath(fileName, promptIfDirExists:=True).SolutionRoot
        If String.IsNullOrWhiteSpace(saveSolutionRoot) Then
            mainForm.UpdateProgress("")
            ThemedMsgBox($"Can't find {saveSolutionRoot}, exiting solution conversion")
            Exit Sub
        End If
        Await ConvertProjectOrSolutionAsync(mainForm, fileName, saveSolutionRoot, quiet:=False).ConfigureAwait(True)
    End Sub

    ''' <summary>
    ''' Converts a project or a solution into the folder <paramref name="saveSolutionRoot"/>, which is named like the folder
    ''' of the source with _vb added.
    ''' </summary>
    ''' <param name="quiet">
    ''' True when several conversions are run one after the other: nothing is announced when it is done and Explorer isn't opened.
    ''' </param>
    ''' <returns>True when everything was converted.</returns>
    Friend Async Function ConvertProjectOrSolutionAsync(mainForm As Form1, fileName As String, saveSolutionRoot As String, quiet As Boolean) As Task(Of Boolean)
        Dim succeeded As Boolean = False
        If quiet Then
            mainForm._cancellationTokenSource = New CancellationTokenSource
        Else
            mainForm.ConversionProblems.Clear()
            mainForm.WorkList.Clear()
            mainForm.SkippedCount = 0
            mainForm.Summary.Reset()
            mainForm.ReportRoot = Path.GetDirectoryName(fileName)
            mainForm.ProgressPathRoot = Nothing
            mainForm.FrameworkChoice = Nothing
        End If
        SetButtonStopCursorAndCancelToken(mainForm, stopButtonVisible:=True)
        If Not quiet Then
            mainForm.ProgressPanel1.Title = "Converting project or solution"
        End If
        mainForm.ErrorListListBox.Items.Clear()
        mainForm.FileListListBox.Items.Clear()
        mainForm.ConversionInput.Clear()
        mainForm.ConversionOutput.Clear()
        mainForm.UpdateProgressLabels($"Getting Analyzer Manger for {ProgressPath(mainForm, fileName)}")
        ' Allow user to read
        If Not quiet Then
            Await Task.Delay(5000, mainForm._cancellationTokenSource.Token).ConfigureAwait(True)
            mainForm.Summary.RestartClock()
        End If
        Try
            Dim taskAnalyzerManager As Task(Of AnalyzerManager) = GetManagerAsync(fileName)
            While Not taskAnalyzerManager.IsCompleted
                If mainForm._cancellationTokenSource.IsCancellationRequested Then
                    Exit Try
                End If
                Await Task.Delay(100, mainForm._cancellationTokenSource.Token).ConfigureAwait(True)
            End While
            ' awaited so that a failure, a project the solution lists that is not there, is the exception itself and not one wrapped in an AggregateException
            Dim solutionAnalyzerManager As AnalyzerManager = Await taskAnalyzerManager.ConfigureAwait(True)
            mainForm.UpdateProgress("")

            Dim prompt As String = "Conversion stopped."
            If IsSolutionFile(fileName) Then
                mainForm.MenuFileLastSolution.Enabled = True
                My.Settings.LastSolution = fileName
                mainForm.MenuFileLastSolution.Text = $"Last Solution - {fileName}"
                My.Settings.Save()
                Dim totalProjects As Integer = solutionAnalyzerManager.Projects.Count
                Dim processedProjects As Integer = 0
                Dim results As (resultsString As String, projectsToBeAdded As List(Of String)) = ("", New List(Of String))
                For Each proj As KeyValuePair(Of String, IProjectAnalyzer) In solutionAnalyzerManager.Projects
                    Dim projectFile As String = proj.Key
                    If Not projectFile.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) Then
                        totalProjects -= 1
                        Continue For
                    End If
                    processedProjects += 1

                    mainForm.MenuFileLastProject.Text = $"Last Project - {projectFile}"
                    mainForm.MenuFileLastProject.Enabled = True
                    My.Settings.LastProject = projectFile
                    My.Settings.Save()
                    Application.DoEvents()
                    results = Await ProcessProjectAsync(
                        mainForm,
                        taskProjectAnalyzer:=proj.Value,
                        saveSolutionRoot,
                        processedProjects,
                        totalProjects,
                        mainForm._cancellationTokenSource).ConfigureAwait(True)
                    If results.resultsString.Length = 0 Then
                        If mainForm._cancellationTokenSource.Token.IsCancellationRequested Then
                            prompt = $"Conversion canceled, files in {processedProjects} of {totalProjects} projects completed successfully."
                            Exit For
                        Else
                            prompt = $"Conversion completed, files in {totalProjects} projects completed successfully."
                        End If
                    Else
                        prompt = $"Conversion canceled because {results}, {processedProjects} of {totalProjects} projects completed successfully."
                        Exit For
                    End If
                Next
                RemoveSharedCompatFiles(solutionAnalyzerManager.Projects.Keys.Where(Function(p As String) p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)), saveSolutionRoot)
                If fileName.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase) Then
                    ConvertSlnxFile(fileName, saveSolutionRoot)
                Else
                    ConvertSolutionFile(fileName, saveSolutionRoot, results.projectsToBeAdded)
                End If
                succeeded = prompt.StartsWith("Conversion completed", StringComparison.Ordinal)
                If prompt.Length > 0 AndAlso Not quiet Then
                    ShowConversionResult(mainForm, prompt, failed:=prompt.Contains("terminated", StringComparison.OrdinalIgnoreCase) OrElse prompt.Contains("canceled because", StringComparison.OrdinalIgnoreCase), targetFolder:=saveSolutionRoot)
                End If
            Else
                ' Single project
                mainForm.UpdateProgressLabels($"Getting Project Analyzer for {ProgressPath(mainForm, fileName)}")
                Dim taskProjectAnalyzer As Task(Of IProjectAnalyzer) = GetProjectAnalyzerAsync(fileName, solutionAnalyzerManager)
                While Not taskProjectAnalyzer.IsCompleted
                    If mainForm._cancellationTokenSource.IsCancellationRequested Then
                        Return False
                    End If
                    Await Task.Delay(100).ConfigureAwait(True)
                End While
                mainForm.UpdateProgressLabels("")
                mainForm.MenuFileLastProject.Text = $"Last Project - {fileName}"
                mainForm.MenuFileLastProject.Enabled = True
                My.Settings.LastProject = fileName
                My.Settings.Save()
                prompt = (Await ProcessProjectAsync(mainForm, taskProjectAnalyzer.Result,
                    saveSolutionRoot,
                    processedProjects:=1,
                    totalProjects:=1,
                    mainForm._cancellationTokenSource).ConfigureAwait(True)).ErrorPrompt

                Dim conversionComplete As Boolean = prompt.Length = 0

                If conversionComplete Then
                    prompt = $"{If(mainForm._cancellationTokenSource.Token.IsCancellationRequested, "Conversion canceled", "Conversion completed")}, {mainForm.ProgressPanel1.ProgressText.ToLower(CultureInfo.CurrentCulture)} completed successfully."
                End If
                succeeded = conversionComplete AndAlso Not mainForm._cancellationTokenSource.Token.IsCancellationRequested
                If Not quiet Then
                    ShowConversionResult(mainForm, prompt, failed:=Not conversionComplete, targetFolder:=If(conversionComplete, DestinationFilePath(fileName, saveSolutionRoot), Nothing))
                End If
            End If
        Catch ex As ObjectDisposedException
            End
        Finally
            mainForm.UpdateProgress("")
            SetButtonStopCursorAndCancelToken(mainForm, stopButtonVisible:=False)
        End Try
        Return succeeded
    End Function

    <Extension>
    Friend Sub UpdateProgressLabels(mainForm As Form1, progressStr As String)
        If mainForm.InvokeRequired Then
            mainForm.Invoke(Sub()
                                mainForm.UpdateProgress(progressStr)
                            End Sub)
        Else
            mainForm.UpdateProgress(progressStr)
        End If
    End Sub

End Module
