' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Reflection
Imports System.Text.RegularExpressions

''' <summary>
''' Visual Basic can't use Span(Of T) and ReadOnlySpan(Of T). A converted project that uses them gets a file with two types of those names.
''' </summary>
Public Module SpanCompatUtilities

    Friend Const SpanCompatFileName As String = "SpanCompat.vb"

    Private ReadOnly s_spanUse As New Regex("\b(Read[Oo]nly)?Span\(Of\b|\.AsSpan\(", RegexOptions.Compiled)

    Friend Function SpanCompatSource() As String
        Using stream As Stream = GetType(SpanCompatUtilities).Assembly.GetManifestResourceStream("SpanCompat.vb.txt")
            If stream Is Nothing Then
                Return Nothing
            End If
            Using reader As New StreamReader(stream)
                Return reader.ReadToEnd()
            End Using
        End Using
    End Function

    ''' <summary>Does one of the converted files of the folder use a span?</summary>
    Friend Function UsesSpan(targetDirectory As String) As Boolean
        If String.IsNullOrEmpty(targetDirectory) OrElse Not Directory.Exists(targetDirectory) Then
            Return False
        End If
        For Each file As String In Directory.EnumerateFiles(targetDirectory, "*.vb", SearchOption.AllDirectories)
            If file.EndsWith(SpanCompatFileName, StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            If s_spanUse.IsMatch(System.IO.File.ReadAllText(file)) Then
                Return True
            End If
        Next
        Return False
    End Function

    ''' <summary>Writes the file with the two types into the folder of a converted project when the code of the project uses a span.</summary>
    ''' <returns>True when the file was written.</returns>
    Friend Function WriteSpanCompatIfUsed(targetDirectory As String) As Boolean
        If Not UsesSpan(targetDirectory) Then
            Return False
        End If
        Dim source As String = SpanCompatSource()
        If source Is Nothing Then
            Return False
        End If
        System.IO.File.WriteAllText(Path.Combine(targetDirectory, SpanCompatFileName), source)
        Return True
    End Function

    Friend Const RefCompatFileName As String = "RefCompat.vb"

    ''' <summary>Writes the files of the stand-ins that the code uses, except for the ones whose rewriter is off: that code has no use for them.</summary>
    Friend Sub WriteCompatFilesIfUsed(targetDirectory As String, rewriters As RewriterOptions)
        If rewriters.IsEnabled(RewriterOptions.SpanShim) Then
            WriteSpanCompatIfUsed(targetDirectory)
        End If
        If rewriters.IsEnabled(RewriterOptions.RefHandles) Then
            WriteRefCompatIfUsed(targetDirectory)
        End If
    End Sub

    ''' <summary>
    ''' The types of the files are public and global: a project that refers to another project that has them uses those, its own would be other types of the same names.
    ''' </summary>
    Friend Sub RemoveSharedCompatFiles(projectFiles As IEnumerable(Of String), solutionRoot As String)
        Dim projects As List(Of String) = projectFiles.ToList()
        For Each fileName As String In {SpanCompatFileName, RefCompatFileName}
            Dim owners As New List(Of (Project As String, Path As String))
            For Each projectFile As String In projects
                Dim compatPath As String = Path.Combine(DestinationFilePath(Path.Combine(Path.GetDirectoryName(projectFile), fileName), solutionRoot), fileName)
                If System.IO.File.Exists(compatPath) Then
                    owners.Add((projectFile, compatPath))
                End If
            Next
            For Each owner As (Project As String, Path As String) In owners
                Dim referenced As List(Of String) = ProjectReferencePaths(owner.Project)
                If owners.Any(Function(o As (Project As String, Path As String)) referenced.Contains(o.Project, StringComparer.OrdinalIgnoreCase)) Then
                    System.IO.File.Delete(owner.Path)
                End If
            Next
        Next
    End Sub

    Private ReadOnly s_refCompatUse As New Regex("\bRefCompat\(Of\b", RegexOptions.Compiled)

    ''' <summary>Writes the file with RefCompat into the folder of a converted project when the code of the project uses it.</summary>
    Friend Function WriteRefCompatIfUsed(targetDirectory As String) As Boolean
        If String.IsNullOrEmpty(targetDirectory) OrElse Not Directory.Exists(targetDirectory) Then
            Return False
        End If
        Dim used As Boolean = False
        For Each file As String In Directory.EnumerateFiles(targetDirectory, "*.vb", SearchOption.AllDirectories)
            If file.EndsWith(RefCompatFileName, StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            If s_refCompatUse.IsMatch(System.IO.File.ReadAllText(file)) Then
                used = True
                Exit For
            End If
        Next
        If Not used Then
            Return False
        End If
        Using stream As Stream = GetType(SpanCompatUtilities).Assembly.GetManifestResourceStream("RefCompat.vb.txt")
            If stream Is Nothing Then
                Return False
            End If
            Using reader As New StreamReader(stream)
                System.IO.File.WriteAllText(Path.Combine(targetDirectory, RefCompatFileName), reader.ReadToEnd())
            End Using
        End Using
        Return True
    End Function

End Module
