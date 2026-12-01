' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.RegularExpressions
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.CSharp

''' <summary>
''' A project that refers to another project of the source has no built assembly of it to read: the types of the other project come from its source,
''' which is only context for the conversion, it is converted as the project that it is.
''' </summary>
Public Module ReferencedProjectSources

    Private ReadOnly s_projectReference As New Regex("<ProjectReference\s+[^>]*?Include\s*=\s*""(?<path>[^""]+)""", RegexOptions.Compiled Or RegexOptions.IgnoreCase)

    Friend Function ProjectReferencePaths(projectFile As String) As List(Of String)
        Dim result As New List(Of String)
        Dim pending As New Queue(Of String)
        pending.Enqueue(projectFile)
        Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {Path.GetFullPath(projectFile)}
        Do While pending.Count > 0
            Dim current As String = pending.Dequeue()
            Dim text As String
            Try
                text = File.ReadAllText(current)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                Continue Do
            End Try
            For Each reference As Match In s_projectReference.Matches(text)
                Dim referenced As String
                Try
                    referenced = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(current), reference.Groups("path").Value.Replace("\"c, Path.DirectorySeparatorChar)))
                Catch ex As ArgumentException
                    Continue For
                End Try
                If referenced.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) AndAlso File.Exists(referenced) AndAlso seen.Add(referenced) Then
                    result.Add(referenced)
                    pending.Enqueue(referenced)
                End If
            Next
        Loop
        Return result
    End Function

    ''' <summary>The C# files of the projects that a project refers to, parsed.</summary>
    Friend Function ReferencedProjectTrees(projectFile As String, parseOptions As CSharpParseOptions, builtAssemblies As HashSet(Of String)) As List(Of SyntaxTree)
        Dim trees As New List(Of SyntaxTree)
        If String.IsNullOrEmpty(projectFile) OrElse Not File.Exists(projectFile) Then
            Return trees
        End If
        For Each referenced As String In ProjectReferencePaths(projectFile)
            If builtAssemblies.Contains(Path.GetFileNameWithoutExtension(referenced)) Then
                ' there is an assembly of it to read
                Continue For
            End If
            Dim directory As String = Path.GetDirectoryName(referenced)
            For Each file As String In System.IO.Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                If IsInBuildFolder(directory, file) Then
                    Continue For
                End If
                Try
                    Dim sourceText As String = ReadSourceText(file)
                    If Not String.IsNullOrWhiteSpace(sourceText) Then
                        trees.Add(CSharpSyntaxTree.ParseText(sourceText, parseOptions, file))
                    End If
                Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                    ' a file that can't be read is left out of what is known
                End Try
            Next
        Next
        Return trees
    End Function

End Module
