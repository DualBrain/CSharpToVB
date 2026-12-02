' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.IO
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.Diagnostics

''' <summary>
''' Some C# code is only complete once a source generator has written the rest of it (the context of System.Text.Json, for example),
''' and Visual Basic cannot run those generators. They are run on the C# code, and what they write is converted like the other files.
''' </summary>
Friend Module SourceGeneratorUtilities

    ''' <summary>One file that a generator wrote.</summary>
    Friend NotInheritable Class GeneratedFile
        Friend ReadOnly Property Generator As String
        Friend ReadOnly Property HintName As String
        Friend ReadOnly Property Source As String

        Friend Sub New(generator As String, hintName As String, source As String)
            Me.Generator = generator
            Me.HintName = hintName
            Me.Source = source
        End Sub
    End Class

    ''' <summary>Loads the assembly of a generator from where the package or the SDK has it.</summary>
    Private NotInheritable Class GeneratorLoader
        Implements IAnalyzerAssemblyLoader

        Public Sub AddDependencyLocation(fullPath As String) Implements IAnalyzerAssemblyLoader.AddDependencyLocation
        End Sub

        Public Function LoadFromPath(fullPath As String) As Reflection.Assembly Implements IAnalyzerAssemblyLoader.LoadFromPath
            Return Reflection.Assembly.LoadFrom(fullPath)
        End Function
    End Class

    Private NotInheritable Class EmptyOptions
        Inherits AnalyzerConfigOptions

        Public Overrides Function TryGetValue(key As String, ByRef value As String) As Boolean
            value = Nothing
            Return False
        End Function
    End Class

    Private NotInheritable Class EmptyOptionsProvider
        Inherits AnalyzerConfigOptionsProvider

        Private Shared ReadOnly s_empty As New EmptyOptions

        Public Overrides ReadOnly Property GlobalOptions As AnalyzerConfigOptions = s_empty

        Public Overrides Function GetOptions(tree As SyntaxTree) As AnalyzerConfigOptions
            Return s_empty
        End Function

        Public Overrides Function GetOptions(textFile As AdditionalText) As AnalyzerConfigOptions
            Return s_empty
        End Function
    End Class

    ''' <summary>
    ''' A generator is only run when it comes with the SDK or a package: a DLL inside the folder that is converted is code from the
    ''' source and is not run.
    ''' </summary>
    Friend Function IsTrustedGeneratorPath(generatorPath As String, sourceRoot As String) As Boolean
        If String.IsNullOrWhiteSpace(generatorPath) Then
            Return False
        End If
        Dim full As String = Path.GetFullPath(generatorPath)
        If Not String.IsNullOrWhiteSpace(sourceRoot) AndAlso full.StartsWith(Path.GetFullPath(sourceRoot).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then
            Return False
        End If
        Return full.Contains($"{Path.DirectorySeparatorChar}packs{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) OrElse
               full.Contains($"{Path.DirectorySeparatorChar}sdk{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) OrElse
               full.Contains($"{Path.DirectorySeparatorChar}.nuget{Path.DirectorySeparatorChar}packages{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) OrElse
               full.Contains($"{Path.DirectorySeparatorChar}NuGet{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>
    ''' Runs the generators of the project on its C# files. Nothing is returned when there are none, or when they have nothing to write.
    ''' </summary>
    Friend Function RunSourceGenerators(analyzerPaths As IEnumerable(Of String),
                                        trees As IReadOnlyList(Of SyntaxTree),
                                        references As IEnumerable(Of MetadataReference),
                                        parseOptions As CSharpParseOptions,
                                        sourceRoot As String,
                                        cancelToken As Threading.CancellationToken) As List(Of GeneratedFile)
        Dim result As New List(Of GeneratedFile)
        Try
            Dim generators As New List(Of ISourceGenerator)
            Dim loader As New GeneratorLoader
            For Each analyzerPath As String In analyzerPaths.Distinct(StringComparer.OrdinalIgnoreCase)
                If Not IsTrustedGeneratorPath(analyzerPath, sourceRoot) OrElse Not File.Exists(analyzerPath) Then
                    Continue For
                End If
                Try
                    generators.AddRange(New AnalyzerFileReference(Path.GetFullPath(analyzerPath), loader).GetGenerators(LanguageNames.CSharp))
                Catch ex As Exception When Not TypeOf ex Is OperationCanceledException
                    ' a generator that does not load is left out
                End Try
            Next
            If generators.Count = 0 OrElse trees.Count = 0 Then
                Return result
            End If
            Dim compilation As CSharpCompilation = CSharpCompilation.Create("Generation", trees, references, New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe:=True))
            Dim driver As GeneratorDriver = CSharpGeneratorDriver.Create(generators, ImmutableArray(Of AdditionalText).Empty, parseOptions, New EmptyOptionsProvider)
            driver = driver.RunGenerators(compilation, cancelToken)
            For Each generatorResult As GeneratorRunResult In driver.GetRunResult().Results
                For Each generated As GeneratedSourceResult In generatorResult.GeneratedSources
                    result.Add(New GeneratedFile(generatorResult.Generator.GetGeneratorType().Name, generated.HintName, generated.SourceText.ToString()))
                Next
            Next
        Catch ex As Exception When Not TypeOf ex Is OperationCanceledException
            ' what can't be generated is left out, the project is converted as it is
        End Try
        Return result
    End Function

    ''' <summary>The folder the files of the generators are written to, for the conversion.</summary>
    Friend ReadOnly Property GeneratedRoot As String = Path.Combine(Path.GetTempPath(), "CSharpToVB", "generated")

    ''' <summary>A file that a generator wrote, which is not a file of the source.</summary>
    Friend Function IsGeneratedPath(path As String) As Boolean
        Return path.StartsWith(GeneratedRoot & System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>A file name for the hint name of a generated file (it can have folders in it), the same for the same hint.</summary>
    Friend Function GeneratedFileName(hintName As String) As String
        Dim name As String = hintName.Replace("/"c, "."c).Replace("\"c, "."c)
        For Each invalid As Char In Path.GetInvalidFileNameChars()
            name = name.Replace(invalid, "_"c)
        Next
        If Not name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
            name &= ".cs"
        End If
        Return name
    End Function

End Module
