' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>Where the converted files of a project are put when the folder is not the source with _vb added (a command line says it).</summary>
    Public Class TargetRootTest

        <Fact>
        Public Sub ConvertedFilesFollowTheSourceFolderOfTheRegisteredTarget()
            Dim temp As String = Path.Combine(Path.GetTempPath(), "TargetRootTest-" & Guid.NewGuid().ToString("N"))
            Dim source As String = Path.Combine(temp, "src", "Sol")
            Dim target As String = Path.Combine(temp, "elsewhere", "result")
            Directory.CreateDirectory(Path.Combine(source, "App"))
            Try
                RegisterSourceRoot(target, source)
                Dim saved As String = DestinationFilePath(Path.Combine(source, "App", "Program.cs"), target)
                Assert.Equal(Path.Combine(target, "App"), saved)
                Assert.True(Directory.Exists(saved))
                Assert.False(Directory.Exists(Path.Combine(source, "App", "App")))
            Finally
                If Directory.Exists(temp) Then
                    Directory.Delete(temp, recursive:=True)
                End If
            End Try
        End Sub

        <Fact>
        Public Sub TargetNamedLikeTheSourceWithVbAddedNeedsNoRegistration()
            Dim temp As String = Path.Combine(Path.GetTempPath(), "TargetRootTest-" & Guid.NewGuid().ToString("N"))
            Dim source As String = Path.Combine(temp, "Sol")
            Directory.CreateDirectory(Path.Combine(source, "App"))
            Try
                Dim saved As String = DestinationFilePath(Path.Combine(source, "App", "Program.cs"), source & "_vb")
                Assert.Equal(Path.Combine(source & "_vb", "App"), saved)
            Finally
                If Directory.Exists(temp) Then
                    Directory.Delete(temp, recursive:=True)
                End If
            End Try
        End Sub

    End Class

End Namespace
