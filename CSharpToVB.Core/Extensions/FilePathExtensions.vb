' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Runtime.CompilerServices
Imports System.Threading
Imports Microsoft.CodeAnalysis


Public Module FilePathExtensions

    Private Sub CreateDirectoryIfNonexistent(solutionRoot As String)
        If Not Directory.Exists(solutionRoot) Then
            Directory.CreateDirectory(solutionRoot)
        End If
    End Sub

    <Extension>
    Private Function IsComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsSingleLineComment OrElse trivia.IsMultiLineComment
    End Function

    <Extension>
    Private Function IsDocComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsSingleLineDocComment() OrElse trivia.IsMultiLineDocComment()
    End Function

    <Extension>
    Private Function IsMultiLineComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsKind(CSharp.SyntaxKind.MultiLineCommentTrivia) OrElse
                trivia.IsKind(CSharp.SyntaxKind.DocumentationCommentExteriorTrivia) OrElse
                trivia.IsKind(CSharp.SyntaxKind.MultiLineDocumentationCommentTrivia)
    End Function

    <Extension>
    Private Function IsMultiLineDocComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsKind(CSharp.SyntaxKind.MultiLineDocumentationCommentTrivia)
    End Function

    <Extension>
    Private Function IsRegularOrDocComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsSingleLineComment() OrElse trivia.IsMultiLineComment() OrElse trivia.IsDocComment()
    End Function

    <Extension>
    Private Function IsSingleLineComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsKind(CSharp.SyntaxKind.SingleLineCommentTrivia) OrElse
                trivia.IsKind(CSharp.SyntaxKind.SingleLineDocumentationCommentTrivia) OrElse
                trivia.IsKind(VisualBasic.SyntaxKind.CommentTrivia)
    End Function

    <Extension>
    Private Function IsSingleLineDocComment(trivia As SyntaxTrivia) As Boolean
        Return trivia.IsKind(CSharp.SyntaxKind.SingleLineDocumentationCommentTrivia)
    End Function

    <Extension>
    Friend Function GetFileCount(dirPath As String, sourceLanguageExtension As String, skipBinAndObjFolders As Boolean, skipTestResourceFiles As Boolean, Optional depth As Integer = 0) As Long
        Dim totalFilesToProcess As Long = 0L

        Try
            For Each subDirectory As String In Directory.EnumerateDirectories(dirPath)
                If skipTestResourceFiles AndAlso
                        (subDirectory.EndsWith("Test\Resources", StringComparison.OrdinalIgnoreCase) OrElse
                         subDirectory.EndsWith("Setup\Templates", StringComparison.OrdinalIgnoreCase)) Then
                    Continue For
                End If
                Dim subDirectoryName As String = Path.GetFileName(subDirectory)
                ' a folder that starts with a dot (.git, .vs, .vscode...) is left out, as when converting
                If subDirectoryName.Length > 1 AndAlso subDirectoryName(0) = "."c Then
                    Continue For
                End If
                If IsBackupName(subDirectoryName) Then
                    Continue For
                End If
                ' the same folders the conversion leaves out (it ignores the case of the name)
                If skipBinAndObjFolders AndAlso (subDirectoryName.Equals("bin", StringComparison.OrdinalIgnoreCase) OrElse
                    subDirectoryName.Equals("obj", StringComparison.OrdinalIgnoreCase) OrElse
                    subDirectoryName.Equals("g", StringComparison.OrdinalIgnoreCase)) Then
                    Continue For
                End If
                totalFilesToProcess += subDirectory.GetFileCount(sourceLanguageExtension, skipBinAndObjFolders, skipTestResourceFiles, depth + 1)
            Next
            ' every file is counted, as every file is gone through when converting (a generated one is skipped then)
            totalFilesToProcess += Directory.EnumerateFiles(path:=dirPath, searchPattern:=$"*.{sourceLanguageExtension}").LongCount()
        Catch ex As ObjectDisposedException
            Throw New OperationCanceledException(ex.Message, ex)
        Catch ex As OperationCanceledException
            Throw
        Catch ua As UnauthorizedAccessException
            ' Ignore
        Catch ex As Exception
            Throw
        End Try

        Return totalFilesToProcess
    End Function

    ''' <summary>
    ''' To work with Git we need to create a new folder tree from the parent of this project
    ''' </summary>
    ''' <param name="myForm"></param>
    ''' <param name="dirOrFileToBeTranslated"></param>
    ''' <returns></returns>
    ''' <param name="promptIfDirExists"></param>
    ''' <summary>The folder of the source that is saved in a folder next to it with _vb added: the solution folder, or the folder of the file when there is none.</summary>
    Friend Function FindSolutionSourceFolder(dirOrFileToBeTranslated As String) As String
        Dim start As String = If(File.Exists(dirOrFileToBeTranslated), Directory.GetParent(dirOrFileToBeTranslated).FullName, dirOrFileToBeTranslated)
        Dim currentDirectory As String = start
        Dim systemRootDirectory As String = Directory.GetDirectoryRoot(currentDirectory)
        While systemRootDirectory <> currentDirectory
            If Directory.GetFiles(currentDirectory, "*.sln").Any OrElse Directory.GetFiles(currentDirectory, "*.slnx").Any Then
                Return currentDirectory
            End If
            currentDirectory = Directory.GetParent(currentDirectory).FullName
        End While
        Return start
    End Function

    <Extension>
    Friend Function GetSavePath(myForm As IConversionHost, dirOrFileToBeTranslated As String, promptIfDirExists As Boolean) As (SolutionRoot As String, ProjectRelativePath As String)
        Debug.Assert(Directory.GetDirectoryRoot(dirOrFileToBeTranslated) <> dirOrFileToBeTranslated, $"{dirOrFileToBeTranslated} does Not exist")
        Dim sourceRoot As String = dirOrFileToBeTranslated
        Dim currentDirectory As String = sourceRoot
        Dim systemRootDirectory As String = Directory.GetDirectoryRoot(currentDirectory)
        If File.Exists(dirOrFileToBeTranslated) Then
            sourceRoot = Directory.GetParent(dirOrFileToBeTranslated).FullName
            currentDirectory = sourceRoot
            dirOrFileToBeTranslated = sourceRoot
        End If
        Debug.Assert(Directory.Exists(sourceRoot), $"{dirOrFileToBeTranslated} does Not exist")

        While systemRootDirectory <> currentDirectory
            If Directory.GetFiles(currentDirectory, "*.sln").Any OrElse Directory.GetFiles(currentDirectory, "*.slnx").Any Then
                sourceRoot = Directory.GetParent(currentDirectory).FullName
                Exit While
            End If
            currentDirectory = Directory.GetParent(currentDirectory).FullName
        End While
        If systemRootDirectory = currentDirectory Then
            Dim defaultRoot As String = Directory.GetParent(dirOrFileToBeTranslated).FullName
            sourceRoot = defaultRoot
        End If
        ' At this point Solution Directory is the remainder of the path from SolutionRoot
        Dim pathFromSolutionRoot As List(Of String) = dirOrFileToBeTranslated.Replace(sourceRoot, "", StringComparison.OrdinalIgnoreCase) _
                                                                    .Trim(Path.DirectorySeparatorChar) _
                                                                    .Split(Path.DirectorySeparatorChar).ToList
        pathFromSolutionRoot(0) = pathFromSolutionRoot(0) & "_vb"
        Dim solutionRoot As String = $"{sourceRoot}{Path.DirectorySeparatorChar}{pathFromSolutionRoot(0)}"
        ' Remove top director because it will be change to end in _vb
        pathFromSolutionRoot.RemoveAt(0)
        If File.Exists(solutionRoot) Then
            CurrentPrompts.Ask($"A file exists at {solutionRoot}, where the converted project is to be saved. The conversion can't go on.", "Fatal Error", PromptButtons.Ok, PromptIcon.Error)
            Return (String.Empty, String.Empty)
        End If
        If promptIfDirExists AndAlso Not ApplyExistingTargetAction(myForm, solutionRoot) Then
            Return (String.Empty, String.Empty)
        End If
        Dim relativePath As String = String.Join(Path.DirectorySeparatorChar, pathFromSolutionRoot)
        CreateDirectoryIfNonexistent(Path.Combine(solutionRoot, relativePath))
        Return (solutionRoot, relativePath)
    End Function

    <Extension>
    Public Function GetFileTextFromStream(fileStream As Stream) As String
        Using sw As New StreamReader(fileStream)
            Dim sourceText As String = sw.ReadToEnd()
            sw.Close()
            Return sourceText
        End Using
    End Function

End Module
