' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.IO.Compression
Imports System.Reflection

''' <summary>
''' Converts a zip file of C# code, such as the one GitHub offers as "Download ZIP", the way an extraction would
''' place its files, but with the C# files turned into Visual Basic.
''' </summary>
Public Module ZipConversionUtilities

    ''' <summary>Folders that hold what was built or fetched, their C# files are not converted.</summary>
    Private ReadOnly s_buildFolders As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {"bin", "obj", "node_modules"}

    ''' <summary>
    ''' Whether the file is in a folder that is left out: build output (bin, obj), fetched packages, and any folder that starts
    ''' with a dot (.git, .vs, .vscode, .idea...), which hold the settings of a tool and not the code. A file that starts with a
    ''' dot (.gitignore) is a file of the project and is kept.
    ''' </summary>
    Friend Function IsInBuildFolder(root As String, path As String) As Boolean
        Dim parts As String() = System.IO.Path.GetRelativePath(root, path).Split(System.IO.Path.DirectorySeparatorChar)
        For index As Integer = 0 To parts.Length - 1
            Dim isFolder As Boolean = index < parts.Length - 1
            If s_buildFolders.Contains(parts(index)) OrElse (isFolder AndAlso parts(index).Length > 1 AndAlso parts(index)(0) = "."c AndAlso parts(index) <> "..") Then
                Return True
            End If
        Next
        Return False
    End Function

    ''' <summary>
    ''' Extracts the zip into <paramref name="stageDirectory"/>.
    ''' </summary>
    ''' <returns>
    ''' The folder that holds the code: the one folder GitHub puts everything in, or else a folder named like the zip.
    ''' </returns>
    Friend Function ExtractZip(zipPath As String, stageDirectory As String) As String
        Dim extracted As String = System.IO.Path.Combine(stageDirectory, "extract")
        ' entries that would land outside of the folder are refused by the extraction
        ZipFile.ExtractToDirectory(zipPath, extracted)
        Dim folders As String() = Directory.GetDirectories(extracted)
        If folders.Length = 1 AndAlso Directory.GetFiles(extracted).Length = 0 Then
            Return folders(0)
        End If
        Dim named As String = System.IO.Path.Combine(stageDirectory, System.IO.Path.GetFileNameWithoutExtension(zipPath).Trim())
        Directory.Move(extracted, named)
        Return named
    End Function

    ''' <summary>
    ''' The files below a folder, those in build output folders left out.
    ''' </summary>
    ''' <summary>
    ''' Whether the text of the project files lists the file, by its name and the folder it is in.
    ''' </summary>
    Private Function IsListedByAProject(file As String, projectFileText As String) As Boolean
        If String.IsNullOrEmpty(projectFileText) Then
            Return False
        End If
        Dim name As String = System.IO.Path.GetFileName(file)
        Dim folder As String = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(file))
        Return projectFileText.Contains($"{folder}\{name}", StringComparison.OrdinalIgnoreCase) OrElse
               projectFileText.Contains($"{folder}/{name}", StringComparison.OrdinalIgnoreCase) OrElse
               projectFileText.Contains(ChrW(34) & name & ChrW(34), StringComparison.OrdinalIgnoreCase)
    End Function

    Friend Function SourceFilesOf(root As String, searchPattern As String) As List(Of String)
        Return Directory.EnumerateFiles(root, searchPattern, SearchOption.AllDirectories).
            Where(Function(f As String) Not IsInBuildFolder(root, f)).
            OrderBy(Function(f As String) f, StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    ''' <summary>
    ''' Copies a file even when another process has it open (the analysis of a project can keep files such as .editorconfig open).
    ''' </summary>
    Friend Sub CopyFileShared(source As String, target As String, overwrite As Boolean)
        ' a solution item such as ..\.editorconfig can lead out of the folder of the conversion, back to the source file itself
        If System.IO.Path.GetFullPath(source).Equals(System.IO.Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase) Then
            Return
        End If
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target))
        Using input As New FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite Or FileShare.Delete)
            Using output As New FileStream(target, If(overwrite, FileMode.Create, FileMode.CreateNew), FileAccess.Write, FileShare.None)
                input.CopyTo(output)
            End Using
        End Using
    End Sub

    ''' <summary>
    ''' Copies the files of a folder tree into another, the ones that are already there are replaced when asked to.
    ''' A file that can't be copied is added to <paramref name="problems"/> and the others are copied all the same.
    ''' </summary>
    Friend Function CopyTree(fromDirectory As String, toDirectory As String, overwrite As Boolean, problems As List(Of ConversionProblem)) As Integer
        Dim copied As Integer = 0
        For Each file As String In Directory.EnumerateFiles(fromDirectory, "*", SearchOption.AllDirectories)
            Dim target As String = System.IO.Path.Combine(toDirectory, System.IO.Path.GetRelativePath(fromDirectory, file))
            If Not overwrite AndAlso IO.File.Exists(target) Then
                Continue For
            End If
            Try
                CopyFileShared(file, target, overwrite:=True)
                copied += 1
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                problems.Add(New ConversionProblem(target, "Not copied to the target folder:", DescribeException(ex)))
            End Try
        Next
        Return copied
    End Function

    ''' <summary>
    ''' The items of a shared project (.projitems) list the C# files that the projects that import it compile. The files are Visual Basic now, so an item
    ''' whose C# file was converted names the Visual Basic file.
    ''' </summary>
    Friend Sub PointSharedItemsAtConvertedFiles(itemsFile As String)
        Dim folder As String = System.IO.Path.GetDirectoryName(itemsFile)
        Dim text As String = IO.File.ReadAllText(itemsFile)
        Dim exists As Func(Of String, Boolean) =
            Function(csFile As String) IO.File.Exists(System.IO.Path.ChangeExtension(System.IO.Path.Combine(folder, csFile.Replace("$(MSBuildThisFileDirectory)", "", StringComparison.OrdinalIgnoreCase).Replace("/"c, System.IO.Path.DirectorySeparatorChar).Replace("\"c, System.IO.Path.DirectorySeparatorChar)), ".vb"))
        Dim changed As String = System.Text.RegularExpressions.Regex.Replace(text, "(<Compile\s+Include="")([^""]+?)\.cs("")",
            Function(m As System.Text.RegularExpressions.Match) If(exists(m.Groups(2).Value & ".cs"), m.Groups(1).Value & m.Groups(2).Value & ".vb" & m.Groups(3).Value, m.Value),
            System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        changed = System.Text.RegularExpressions.Regex.Replace(changed, "(<DependentUpon>)([^<]+?)\.cs(</DependentUpon>)", "$1$2.vb$3", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        If Not String.Equals(changed, text, StringComparison.Ordinal) Then
            IO.File.WriteAllText(itemsFile, changed, New System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier:=text.Length > 0 AndAlso text(0) = ChrW(&HFEFF)))
        End If
    End Sub

    ''' <summary>
    ''' Copies everything the conversion left behind (documents, images, resources, props files...) so that the result
    ''' is the whole of the zip. C# files and projects are only there when they were converted.
    ''' </summary>
    Friend Function CopyRemainingFiles(sourceRoot As String, convertedRoot As String, problems As List(Of ConversionProblem), Optional summary As ConversionSummary = Nothing) As Integer
        Dim tally As IDictionary(Of String, Integer) = summary?.CopiedAsIs
        Dim copied As Integer = 0
        For Each file As String In Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories)
            Dim extension As String = System.IO.Path.GetExtension(file)
            If extension.Equals(".cs", StringComparison.OrdinalIgnoreCase) OrElse extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            ' what a build leaves in bin and obj is not part of the project
            If IsInBuildFolder(sourceRoot, file) Then
                If summary IsNot Nothing Then
                    summary.BuildOutputSkipped += 1
                End If
                Continue For
            End If
            Dim target As String = System.IO.Path.Combine(convertedRoot, System.IO.Path.GetRelativePath(sourceRoot, file))
            If IO.File.Exists(target) Then
                Continue For
            End If
            Try
                CopyFileShared(file, target, overwrite:=False)
                If extension.Equals(".projitems", StringComparison.OrdinalIgnoreCase) AndAlso CurrentRewriters().IsEnabled(RewriterOptions.SharedProjectItems) Then
                    PointSharedItemsAtConvertedFiles(target)
                End If
                copied += 1
                If tally IsNot Nothing Then
                    Dim key As String = If(extension.Length = 0, "(no extension)", extension.ToLowerInvariant())
                    tally(key) = If(tally.ContainsKey(key), tally(key), 0) + 1
                End If
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                problems.Add(New ConversionProblem(file, "Not copied, it is not a C# file and is copied as it is:", DescribeException(ex)))
            End Try
        Next
        Return copied
    End Function

    ''' <summary>
    ''' A conversion is saved in a folder next to the source named like it with _vb added, this moves it to where the
    ''' same folder is in the converted tree.
    ''' </summary>
    Private Sub MoveConverted(savedIn As String, sourceRoot As String, sourceDirectory As String, convertedRoot As String, problems As List(Of ConversionProblem))
        If Not Directory.Exists(savedIn) Then
            Return
        End If
        Dim destination As String = System.IO.Path.GetFullPath(System.IO.Path.Combine(convertedRoot, System.IO.Path.GetRelativePath(sourceRoot, sourceDirectory)))
        If Not savedIn.TrimEnd(System.IO.Path.DirectorySeparatorChar).Equals(destination.TrimEnd(System.IO.Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) Then
            CopyTree(savedIn, destination, overwrite:=True, problems)
            Directory.Delete(savedIn, recursive:=True)
        End If
    End Sub

    ''' <summary>
    ''' Sends everything in a folder to the Recycle Bin, the folder itself stays.
    ''' </summary>
    Private Sub SendContentsToRecycleBin(folder As String)
        For Each entry As String In Directory.EnumerateFileSystemEntries(folder).ToList()
            If Directory.Exists(entry) Then
                FileIO.FileSystem.DeleteDirectory(entry, FileIO.UIOption.OnlyErrorDialogs, FileIO.RecycleOption.SendToRecycleBin)
            Else
                FileIO.FileSystem.DeleteFile(entry, FileIO.UIOption.OnlyErrorDialogs, FileIO.RecycleOption.SendToRecycleBin)
            End If
        Next
    End Sub

    Friend Sub DeleteStage(stage As String)
        Try
            Directory.Delete(stage, recursive:=True)
        Catch ex As Exception
            ' it is in the temp folder, the system cleans it up
        End Try
    End Sub

    ''' <summary>
    ''' Puts the converted tree in the target folder, after moving what was there to the Recycle Bin when that was asked for.
    ''' </summary>
    ''' <returns>The number of files in the target folder that came from the conversion.</returns>
    Friend Async Function CopyToTargetAsync(mainForm As IConversionHost, convertedRoot As String, targetFolder As String, clearTarget As Boolean) As Task(Of Integer)
        mainForm.StatusText = $"Copying the result to {targetFolder}"
        If clearTarget Then
            ' only now that the conversion is done: if it had failed or been canceled the folder is as it was
            mainForm.StatusText = $"Moving the old contents of {targetFolder} to the Recycle Bin"
            Try
                SendContentsToRecycleBin(targetFolder)
                mainForm.Session.Summary.TargetCleared = True
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is OperationCanceledException
                mainForm.Session.ConversionProblems.Add(New ConversionProblem(targetFolder, "The old contents could not all be moved to the Recycle Bin, the new files were still copied:", DescribeException(ex)))
            End Try
        End If
        Return Await Task.Run(Function() CopyTree(convertedRoot, targetFolder, overwrite:=True, mainForm.Session.ConversionProblems)).ConfigureAwait(True)
    End Function

    ''' <summary>
    ''' Converts the zip and puts the result in <paramref name="targetFolder"/>.
    ''' </summary>
    ''' <returns>What to tell the user, and whether the whole of it was converted.</returns>
    ''' <param name="preparedStage">The temporary folder of files that are already in place, as when they were downloaded, instead of the zip being extracted.</param>
    ''' <param name="preparedRoot">The folder of the code in <paramref name="preparedStage"/>.</param>
    ''' <param name="sourceName">What the user is told the source is called, the name of the zip file when it is not given.</param>
    Friend Async Function ConvertZipAsync(mainForm As IConversionHost, zipPath As String, targetFolder As String, Optional clearTarget As Boolean = False,
                                          Optional preparedStage As String = Nothing, Optional preparedRoot As String = Nothing, Optional sourceName As String = Nothing,
                                          Optional downloadedFrom As String = Nothing, Optional downloadedFileCount As Integer = 0) As Task(Of ZipConversionOutcome)
        Dim keepStage As Boolean = False
        Dim displayName As String = If(sourceName, System.IO.Path.GetFileName(zipPath))
        Dim stage As String = If(preparedStage, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CSharpToVB", Guid.NewGuid().ToString("N")))
        Try
            Directory.CreateDirectory(stage)
            Dim sourceRoot As String = preparedRoot
            If sourceRoot Is Nothing Then
                mainForm.StatusText = $"Extracting {displayName}"
                sourceRoot = Await Task.Run(Function() ExtractZip(zipPath, stage)).ConfigureAwait(True)
            End If
            mainForm.Session.ConversionProblems.Clear()
            mainForm.Session.WorkList.Clear()
            mainForm.Session.SkippedCount = 0
            mainForm.Session.Summary.Reset()
            mainForm.Session.Summary.DownloadedFrom = downloadedFrom
            mainForm.Session.Summary.DownloadedFileCount = downloadedFileCount
            mainForm.Session.ReportRoot = sourceRoot
            mainForm.Session.ProgressPathRoot = sourceRoot
            mainForm.Session.ProgressProjectCount = Math.Max(1, SourceFilesOf(sourceRoot, "*.csproj").Count)
            mainForm.Session.ProgressProjectNumber = 0
            mainForm.Session.ProgressTitleBase = $"Converting {displayName}"
            mainForm.Progress.Title = $"{mainForm.Session.ProgressTitleBase}: {mainForm.Session.ProgressProjectCount} projects..."
            mainForm.Session.FrameworkChoice = Nothing
            ' the converted tree is next to the source and is named like it with _vb added, the conversion of projects depends on it
            Dim convertedRoot As String = sourceRoot.TrimEnd(System.IO.Path.DirectorySeparatorChar) & "_vb"
            Directory.CreateDirectory(convertedRoot)

            Dim solutions As List(Of String) = SourceFilesOf(sourceRoot, "*.sln").Concat(SourceFilesOf(sourceRoot, "*.slnx")).ToList()
            Dim converted As Integer = 0
            Dim failed As New List(Of String)
            For Each solution As String In solutions
                ' a solution of Visual Basic projects only has nothing to convert, it is copied as it is with the other files
                If Not IO.File.ReadAllText(solution).Contains(".csproj", StringComparison.OrdinalIgnoreCase) Then
                    Continue For
                End If
                Dim solutionDirectory As String = System.IO.Path.GetDirectoryName(solution)
                Dim savedIn As String = solutionDirectory.TrimEnd(System.IO.Path.DirectorySeparatorChar) & "_vb"
                If Await ConvertProjectOrSolutionAsync(mainForm, solution, savedIn, quiet:=True).ConfigureAwait(True) Then
                    converted += 1
                Else
                    failed.Add(System.IO.Path.GetRelativePath(sourceRoot, solution))
                End If
                If mainForm.Session.CancellationTokenSource.IsCancellationRequested Then
                    Return New ZipConversionOutcome(False, "Conversion canceled, nothing was copied to the target folder.", serious:=False, targetFolder:=Nothing)
                End If
                MoveConverted(savedIn, sourceRoot, solutionDirectory, convertedRoot, mainForm.Session.ConversionProblems)
            Next

            ' projects that no solution has: they have no converted project file yet
            For Each project As String In SourceFilesOf(sourceRoot, "*.csproj")
                Dim projectDirectory As String = System.IO.Path.GetDirectoryName(project)
                Dim expected As String = System.IO.Path.Combine(convertedRoot, System.IO.Path.GetRelativePath(sourceRoot, projectDirectory), System.IO.Path.GetFileNameWithoutExtension(project) & ".vbproj")
                If IO.File.Exists(expected) Then
                    Continue For
                End If
                Dim savedIn As String = projectDirectory.TrimEnd(System.IO.Path.DirectorySeparatorChar) & "_vb"
                If Await ConvertProjectOrSolutionAsync(mainForm, project, savedIn, quiet:=True).ConfigureAwait(True) Then
                    converted += 1
                Else
                    failed.Add(System.IO.Path.GetRelativePath(sourceRoot, project))
                End If
                If mainForm.Session.CancellationTokenSource.IsCancellationRequested Then
                    Return New ZipConversionOutcome(False, "Conversion canceled, nothing was copied to the target folder.", serious:=False, targetFolder:=Nothing)
                End If
                MoveConverted(savedIn, sourceRoot, projectDirectory, convertedRoot, mainForm.Session.ConversionProblems)
            Next

            ' C# files that no project took: there are no references to go by, so they are converted on their own
            Dim looseFiles As Integer = 0
            Dim leftOver As List(Of String) = SourceFilesOf(sourceRoot, "*.cs").
                Where(Function(f As String) Not IO.File.Exists(System.IO.Path.Combine(convertedRoot, System.IO.Path.GetRelativePath(sourceRoot, System.IO.Path.ChangeExtension(f, ".vb"))))).ToList()
            If leftOver.Count > 0 Then
                SetButtonStopCursorAndCancelToken(mainForm, stopButtonVisible:=True)
                Dim references As Microsoft.CodeAnalysis.MetadataReference() = CSharpReferences(Assembly.Load("System.Windows.Forms").Location, optionalReference:=Nothing).ToArray
                ' a generated file that a project lists (the designer of the resources, of the settings) is part of what the project compiles
                Dim projectFileText As String = String.Join(vbLf, SourceFilesOf(sourceRoot, "*.csproj").Select(Function(f As String) IO.File.ReadAllText(f)))
                ' the files of a folder that no project took are compiled together (as csc does with a list of files), so a type in another file is found
                Dim looseParse As New Microsoft.CodeAnalysis.CSharp.CSharpParseOptions(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Latest, Microsoft.CodeAnalysis.DocumentationMode.Parse, Microsoft.CodeAnalysis.SourceCodeKind.Regular, {CurrentSettings.Framework})
                Dim looseGroups As New Dictionary(Of String, List(Of Microsoft.CodeAnalysis.SyntaxTree))(StringComparer.OrdinalIgnoreCase)
                Dim groupLooseFiles As Boolean = CurrentRewriters().IsEnabled(RewriterOptions.LooseFilesTogether)
                Dim looseTreesOf As Func(Of String, List(Of Microsoft.CodeAnalysis.SyntaxTree)) =
                    Function(file As String) As List(Of Microsoft.CodeAnalysis.SyntaxTree)
                        Dim folder As String = System.IO.Path.GetDirectoryName(file)
                        Dim trees As List(Of Microsoft.CodeAnalysis.SyntaxTree) = Nothing
                        If looseGroups.TryGetValue(folder, trees) Then
                            Return trees
                        End If
                        trees = New List(Of Microsoft.CodeAnalysis.SyntaxTree)
                        For Each sibling As String In leftOver.Where(Function(f As String) String.Equals(System.IO.Path.GetDirectoryName(f), folder, StringComparison.OrdinalIgnoreCase))
                            Try
                                Dim siblingText As String = ReadSourceText(sibling)
                                If Not String.IsNullOrWhiteSpace(siblingText) Then
                                    trees.Add(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(siblingText, looseParse, System.IO.Path.GetFullPath(sibling)))
                                End If
                            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                                ' a file that can't be read is left out of what is known
                            End Try
                        Next
                        looseGroups(folder) = trees
                        Return trees
                    End Function
                For Each file As String In leftOver
                    If mainForm.Session.CancellationTokenSource.IsCancellationRequested Then
                        Exit For
                    End If
                    looseFiles += 1
                    mainForm.Progress.SetStatus(ProgressPath(mainForm, file))
                    mainForm.Progress.SetOverall(looseFiles, leftOver.Count, $"Processed {looseFiles:N0} of {leftOver.Count:N0} files...")
                    Dim targetDirectory As String = System.IO.Path.Combine(convertedRoot, System.IO.Path.GetRelativePath(sourceRoot, System.IO.Path.GetDirectoryName(file)))
                    Directory.CreateDirectory(targetDirectory)
                    If Not Await ProcessFileAsync(mainForm, file, targetDirectory, "cs",
                                                  New List(Of String) From {CurrentSettings.Framework},
                                                  New List(Of KeyValuePair(Of String, Object)) From {KeyValuePair.Create(Of String, Object)(CurrentSettings.Framework, True)},
                                                  references,
                                                  CurrentSettings.SkipAutoGenerated AndAlso Not IsListedByAProject(file, projectFileText),
                                                  False,
                                                  mainForm.Session.CancellationTokenSource.Token,
                                                  peerTrees:=If(groupLooseFiles, looseTreesOf(file), Nothing)).ConfigureAwait(True) Then
                        Exit For
                    End If
                Next
                SetButtonStopCursorAndCancelToken(mainForm, stopButtonVisible:=False)
                If mainForm.Session.CancellationTokenSource.IsCancellationRequested Then
                    Return New ZipConversionOutcome(False, "Conversion canceled, nothing was copied to the target folder.", serious:=False, targetFolder:=Nothing)
                End If
            End If

            Dim other As Integer = CopyRemainingFiles(sourceRoot, convertedRoot, mainForm.Session.ConversionProblems, mainForm.Session.Summary)
            ' a script that gives the files to csc is the project that the loose files never had
            If CurrentRewriters().IsEnabled(RewriterOptions.LooseFilesProject) Then
                For Each projectPath As String In WriteProjectsForCscBuilds(sourceRoot, convertedRoot, CurrentSettings.Framework)
                    mainForm.Session.Summary.GeneratedProjects.Add(System.IO.Path.GetRelativePath(convertedRoot, projectPath))
                Next
            End If
            For Each notCompleted As String In failed
                mainForm.Session.ConversionProblems.Add(New ConversionProblem(System.IO.Path.Combine(sourceRoot, notCompleted), "This solution or project was not converted completely, see the other entries and the messages shown while it ran.", Array.Empty(Of String)))
            Next
            If failed.Count > 0 Then
                ' what could be converted waits: the report offers to copy it anyway, and the target folder is as it was until then
                keepStage = True
                Return New ZipConversionOutcome(False,
                                                $"{failed.Count} of the solutions and projects could not be converted ({String.Join(", ", failed)}). Nothing was copied to {targetFolder}.",
                                                serious:=True, targetFolder:=targetFolder, stage:=stage, convertedRoot:=convertedRoot, clearTarget:=clearTarget)
            End If
            Dim total As Integer = Await CopyToTargetAsync(mainForm, convertedRoot, targetFolder, clearTarget).ConfigureAwait(True)
            Dim resultFiles As String() = Directory.GetFiles(convertedRoot, "*", SearchOption.AllDirectories)
            ' a .vb file that was in the source already is copied, it is not a converted C# file, the same goes for a .vbproj
            Dim vbFiles As Integer = mainForm.Session.Summary.FilesConverted
            ' a file the conversion says it wrote that is not in the result is told, not left as a count that does not add up
            Dim notInResult As List(Of String) = mainForm.Session.Summary.ConvertedFiles.
                Where(Function(source As String) source.StartsWith(sourceRoot, StringComparison.OrdinalIgnoreCase) AndAlso
                                                 Not File.Exists(System.IO.Path.ChangeExtension(System.IO.Path.Combine(convertedRoot, System.IO.Path.GetRelativePath(sourceRoot, source)), ".vb"))).
                OrderBy(Function(source As String) source, StringComparer.OrdinalIgnoreCase).ToList()
            If notInResult.Count > 0 Then
                mainForm.Session.ConversionProblems.Add(New ConversionProblem(sourceRoot, $"{notInResult.Count} converted {If(notInResult.Count = 1, "file is", "files are")} not in the result where expected:", notInResult))
            End If
            Dim outsideTree As List(Of String) = mainForm.Session.Summary.ConvertedFiles.Where(Function(source As String) Not source.StartsWith(sourceRoot, StringComparison.OrdinalIgnoreCase) AndAlso Not IsGeneratedPath(source)).OrderBy(Function(source As String) source, StringComparer.OrdinalIgnoreCase).ToList()
            If outsideTree.Count > 0 Then
                mainForm.Session.ConversionProblems.Add(New ConversionProblem(sourceRoot, $"{outsideTree.Count} converted {If(outsideTree.Count = 1, "file is", "files are")} outside the source folder:", outsideTree))
            End If
            Dim vbProjects As Integer = mainForm.Session.Summary.Projects.Count
            Dim solutionFiles As Integer = resultFiles.Count(Function(f As String) System.IO.Path.GetExtension(f).Equals(".sln", StringComparison.OrdinalIgnoreCase) OrElse System.IO.Path.GetExtension(f).Equals(".slnx", StringComparison.OrdinalIgnoreCase))
            Dim madeProjects As Integer = mainForm.Session.Summary.GeneratedProjects.Count
            Dim madeNote As String = If(madeProjects > 0, $", with {madeProjects:N0} project {If(madeProjects = 1, "file", "files")} made for the C# files", "")
            Dim message As String = $"{total:N0} files are in {targetFolder}: {vbFiles:N0} C# files were converted to Visual Basic, in {vbProjects:N0} {If(vbProjects = 1, "project", "projects")} ({solutionFiles:N0} {If(solutionFiles = 1, "solution", "solutions")}), and {total - vbFiles - vbProjects - solutionFiles - madeProjects:N0} other files were copied as they are{madeNote}."
            Return New ZipConversionOutcome(mainForm.Session.ConversionProblems.Count = 0, message, serious:=False, targetFolder:=targetFolder)
        Catch ex As InvalidDataException
            Return New ZipConversionOutcome(False, $"{displayName} is not a valid zip file.", serious:=True, targetFolder:=Nothing)
        Catch ex As IOException
            mainForm.Session.ConversionProblems.Add(New ConversionProblem(zipPath, "The conversion stopped:", DescribeException(ex)))
            Return New ZipConversionOutcome(False, $"The zip file could not be converted: {ex.Message}", serious:=True, targetFolder:=Nothing)
        Finally
            If Not keepStage Then
                DeleteStage(stage)
            End If
            mainForm.Session.ProgressPathRoot = Nothing
            mainForm.Session.ProgressTitleBase = Nothing
            mainForm.StatusText = ""
        End Try
    End Function

End Module

''' <summary>
''' How the conversion of a zip went. When a solution or project could not be converted the result is not copied to the
''' target folder yet: it waits in <see cref="ConvertedRoot"/> for the choice to copy what could be converted anyway.
''' </summary>
Friend NotInheritable Class ZipConversionOutcome

    Friend Sub New(succeeded As Boolean, message As String, serious As Boolean, targetFolder As String, Optional stage As String = Nothing, Optional convertedRoot As String = Nothing, Optional clearTarget As Boolean = False)
        Me.Succeeded = succeeded
        Me.Message = message
        Me.Serious = serious
        Me.TargetFolder = targetFolder
        Me.Stage = stage
        Me.ConvertedRoot = convertedRoot
        Me.ClearTarget = clearTarget
    End Sub

    ''' <summary>Everything went well.</summary>
    Friend ReadOnly Property Succeeded As Boolean

    Friend ReadOnly Property Message As String

    ''' <summary>Something went so wrong that the result was not copied (or the conversion stopped).</summary>
    Friend ReadOnly Property Serious As Boolean

    ''' <summary>The folder the result is in, or would be in; Nothing when there is no folder to show.</summary>
    Friend ReadOnly Property TargetFolder As String

    Friend ReadOnly Property Stage As String
    Friend ReadOnly Property ConvertedRoot As String
    Friend ReadOnly Property ClearTarget As Boolean

    ''' <summary>The converted files wait for the choice to copy them anyway.</summary>
    Friend ReadOnly Property CanExportAnyway As Boolean
        Get
            Return Me.ConvertedRoot IsNot Nothing
        End Get
    End Property

    ''' <summary>Throws away the files that waited.</summary>
    Friend Sub Discard()
        If Me.Stage IsNot Nothing Then
            DeleteStage(Me.Stage)
        End If
    End Sub

End Class
