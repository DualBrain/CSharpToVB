' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' The source of the projects that a project refers to is known to the conversion of the project.
    ''' </summary>
    Public Class ReferencedProjectSourcesTests

        <Fact>
        Public Shared Sub ReferencedProjectsAreFoundThroughOtherProjects()
            Dim root As String = Path.Combine(Path.GetTempPath(), "RefProj" & Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(Path.Combine(root, "A"))
            Directory.CreateDirectory(Path.Combine(root, "B"))
            Directory.CreateDirectory(Path.Combine(root, "C"))
            Try
                File.WriteAllText(Path.Combine(root, "A", "A.csproj"), "<Project><ItemGroup><ProjectReference Include=""..\B\B.csproj"" /></ItemGroup></Project>")
                File.WriteAllText(Path.Combine(root, "B", "B.csproj"), "<Project><ItemGroup><ProjectReference Include=""..\C\C.csproj""/></ItemGroup></Project>")
                File.WriteAllText(Path.Combine(root, "C", "C.csproj"), "<Project />")
                File.WriteAllText(Path.Combine(root, "C", "T.cs"), "class T { }")
                Dim found As List(Of String) = ReferencedProjectSources.ProjectReferencePaths(Path.Combine(root, "A", "A.csproj"))
                Assert.Equal(2, found.Count)
                Dim trees As List(Of Microsoft.CodeAnalysis.SyntaxTree) = ReferencedProjectSources.ReferencedProjectTrees(Path.Combine(root, "A", "A.csproj"), Microsoft.CodeAnalysis.CSharp.CSharpParseOptions.Default, New HashSet(Of String))
                Assert.Single(trees)
                Assert.Empty(ReferencedProjectSources.ReferencedProjectTrees(Path.Combine(root, "A", "A.csproj"), Microsoft.CodeAnalysis.CSharp.CSharpParseOptions.Default, New HashSet(Of String)({"B", "C"})))
            Finally
                Directory.Delete(root, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ProjectThatReferencesOneWithTheCompatFileDoesNotKeepItsOwn()
            Dim root As String = Path.Combine(Path.GetTempPath(), "RefProj" & Guid.NewGuid().ToString("N"))
            Dim target As String = root & "_vb"
            Directory.CreateDirectory(Path.Combine(root, "A"))
            Directory.CreateDirectory(Path.Combine(root, "B"))
            Directory.CreateDirectory(Path.Combine(target, "A"))
            Directory.CreateDirectory(Path.Combine(target, "B"))
            Try
                File.WriteAllText(Path.Combine(root, "A", "A.csproj"), "<Project><ItemGroup><ProjectReference Include=""..\B\B.csproj"" /></ItemGroup></Project>")
                File.WriteAllText(Path.Combine(root, "B", "B.csproj"), "<Project />")
                File.WriteAllText(Path.Combine(target, "A", "SpanCompat.vb"), "x")
                File.WriteAllText(Path.Combine(target, "B", "SpanCompat.vb"), "x")
                SpanCompatUtilities.RemoveSharedCompatFiles({Path.Combine(root, "A", "A.csproj"), Path.Combine(root, "B", "B.csproj")}, target)
                Assert.False(File.Exists(Path.Combine(target, "A", "SpanCompat.vb")))
                Assert.True(File.Exists(Path.Combine(target, "B", "SpanCompat.vb")))
            Finally
                Directory.Delete(root, True)
                Directory.Delete(target, True)
            End Try
        End Sub

    End Class

End Namespace
