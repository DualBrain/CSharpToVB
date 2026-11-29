' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>
    ''' The number of files a folder conversion shows as the total ("Processed 5 of 12 files").
    ''' </summary>
    Public Class FileCountTests

        Private Shared Function MakeTree() As String
            Dim root As String = Path.Combine(Path.GetTempPath(), "CsToVbCount_" & Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(Path.Combine(root, "src", "deep"))
            Directory.CreateDirectory(Path.Combine(root, "obj"))
            Directory.CreateDirectory(Path.Combine(root, "BIN"))
            File.WriteAllText(Path.Combine(root, "a.cs"), "class A {}")
            File.WriteAllText(Path.Combine(root, "readme.md"), "text")
            File.WriteAllText(Path.Combine(root, "src", "b.cs"), "class B {}")
            File.WriteAllText(Path.Combine(root, "src", "deep", "c.cs"), "class C {}")
            File.WriteAllText(Path.Combine(root, "obj", "gen.cs"), "class G {}")
            File.WriteAllText(Path.Combine(root, "BIN", "gen2.cs"), "class H {}")
            Return root
        End Function

        <Fact>
        Public Shared Sub CountsTheFilesOfTheLanguageInAllFolders()
            Dim root As String = MakeTree()
            Try
                Assert.Equal(5L, FilePathExtensions.GetFileCount(root, "cs", skipBinAndObjFolders:=False, skipTestResourceFiles:=False))
            Finally
                Directory.Delete(root, recursive:=True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub LeavesOutBinAndObjWhateverTheCase()
            Dim root As String = MakeTree()
            Try
                Assert.Equal(3L, FilePathExtensions.GetFileCount(root, "cs", skipBinAndObjFolders:=True, skipTestResourceFiles:=False))
            Finally
                Directory.Delete(root, recursive:=True)
            End Try
        End Sub

    End Class

End Namespace
