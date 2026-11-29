' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' Visual Studio is asked to open a .slnx, else a .sln, else a .vbproj of the converted folder.
    ''' </summary>
    Public Class VisualStudioTargetTest

        Private Shared Function Find(ParamArray files() As String) As String
            Dim root As String = Path.Combine(Path.GetTempPath(), "VsTarget" & Guid.NewGuid().ToString("N"))
            Try
                Directory.CreateDirectory(root)
                For Each file1 As String In files
                    Dim full As String = Path.Combine(root, file1.Replace("/"c, Path.DirectorySeparatorChar))
                    Directory.CreateDirectory(Path.GetDirectoryName(full))
                    File.WriteAllText(full, "")
                Next
                Dim found As String = FindVisualStudioTarget(root)
                Return If(found Is Nothing, Nothing, found.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, "/"c))
            Finally
                Directory.Delete(root, recursive:=True)
            End Try
        End Function

        <Fact>
        Public Shared Sub SlnxIsPreferredToSlnAndProject()
            Assert.Equal("A.slnx", Find("A.vbproj", "A.sln", "A.slnx"))
        End Sub

        <Fact>
        Public Shared Sub SlnIsPreferredToProject()
            Assert.Equal("A.sln", Find("src/A.vbproj", "A.sln"))
        End Sub

        <Fact>
        Public Shared Sub ProjectIsUsedWhenThereIsNoSolution()
            Assert.Equal("A/A.vbproj", Find("A/A.vbproj", "A/B/B.vbproj", "readme.md"))
        End Sub

        <Fact>
        Public Shared Sub BuildOutputIsIgnoredAndNothingMeansNone()
            Assert.Equal("src/A.sln", Find("bin/Debug/Old.sln", "obj/X.vbproj", "src/A.sln"))
            Assert.Null(Find("bin/Old.sln", "readme.md"))
        End Sub

    End Class

End Namespace
