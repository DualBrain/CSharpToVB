' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports Buildalyzer
Imports Buildalyzer.Workspaces
Imports CSharpToVBApp
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.CSharp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' The generators of the SDK are run on the C#, and what they write is there to be converted.
    ''' </summary>
    Public Class SourceGeneratorTests

        <Fact>
        Public Shared Async Function JsonContextIsCompletedByTheGenerator() As Task
            Dim folder As String = Path.Combine(Path.GetTempPath(), "CSharpToVBTests", Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(folder)
            Try
                File.WriteAllText(Path.Combine(folder, "App.csproj"), "<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>")
                Dim source As String = "using System.Text.Json.Serialization;
public class Item { public int Id { get; set; } }
[JsonSerializable(typeof(Item))]
public partial class ItemContext : JsonSerializerContext { }
"
                File.WriteAllText(Path.Combine(folder, "Item.cs"), source)
                Dim manager As New AnalyzerManager
                Dim analyzer As ProjectAnalyzer = CType(manager.GetProject(Path.Combine(folder, "App.csproj")), ProjectAnalyzer)
                Dim results As IAnalyzerResults = Await GetResultsAsync(analyzer)
                Dim result As IAnalyzerResult = results.First()
                Dim workspace As AdhocWorkspace = Await GetWorkspaceAsync(analyzer)
                Dim project As Project = workspace.CurrentSolution.Projects(0)
                Dim references As New List(Of MetadataReference)(result.References.Select(Function(r As String) CType(MetadataReference.CreateFromFile(r), MetadataReference)))
                Dim parseOptions As New CSharpParseOptions(LanguageVersion.Latest)
                Dim trees As New List(Of SyntaxTree) From {CSharpSyntaxTree.ParseText(source, parseOptions, Path.Combine(folder, "Item.cs"))}
                Dim generated As List(Of SourceGeneratorUtilities.GeneratedFile) = SourceGeneratorUtilities.RunSourceGenerators(result.AnalyzerReferences, trees, references, parseOptions, folder, Threading.CancellationToken.None)
                Assert.NotEmpty(generated)
                Assert.Contains(generated, Function(g As SourceGeneratorUtilities.GeneratedFile) g.Source.Contains("ItemContext", StringComparison.Ordinal))
            Finally
                Try
                    Directory.Delete(folder, True)
                Catch ex As IOException
                End Try
            End Try
        End Function

    End Class

End Namespace
