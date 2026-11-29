' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' Folders that start with a dot hold the settings of tools, they are left out of a zip conversion; files that start with a dot are kept.
    ''' </summary>
    Public Class DotFolderSkipTest

        Private Shared ReadOnly Root As String = Path.Combine(Path.GetTempPath(), "dotroot")

        Private Shared Function Skipped(relative As String) As Boolean
            Return IsInBuildFolder(Root, Path.Combine(Root, relative.Replace("/"c, Path.DirectorySeparatorChar)))
        End Function

        <Fact>
        Public Shared Sub FoldersThatStartWithADotAreSkipped()
            Assert.True(Skipped(".vscode/tasks.json"))
            Assert.True(Skipped(".git/config"))
            Assert.True(Skipped("src/.idea/workspace.xml"))
            Assert.True(Skipped(".github/workflows/build.yml"))
        End Sub

        <Fact>
        Public Shared Sub BuildFoldersAreStillSkipped()
            Assert.True(Skipped("App/bin/Debug/App.dll"))
            Assert.True(Skipped("App/obj/project.assets.json"))
        End Sub

        <Fact>
        Public Shared Sub FilesThatStartWithADotAreKept()
            Assert.False(Skipped(".gitignore"))
            Assert.False(Skipped("src/.editorconfig"))
            Assert.False(Skipped("src/Program.cs"))
        End Sub

        <Fact>
        Public Shared Sub ARootThatStartsWithADotIsNotSkipped()
            Dim dotRoot As String = Path.Combine(Path.GetTempPath(), ".converted")
            Assert.False(IsInBuildFolder(dotRoot, Path.Combine(dotRoot, "src", "Program.cs")))
        End Sub

    End Class

End Namespace
