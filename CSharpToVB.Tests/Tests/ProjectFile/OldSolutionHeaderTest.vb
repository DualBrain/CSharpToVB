' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' Solution files that older versions of Visual Studio wrote have a shorter header.
    ''' </summary>
    Public Class OldSolutionHeaderTest

        Private Const Body As String = "Project(""{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}"") = ""Chip8"", ""Chip8\Chip8.csproj"", ""{11111111-2222-3333-4444-555555555555}""
EndProject
Global
EndGlobal
"

        Private Shared Function Convert(header As String) As String
            Dim directory1 As String = Path.Combine(Path.GetTempPath(), "SlnHeader" & Guid.NewGuid().ToString("N"))
            Try
                Directory.CreateDirectory(directory1)
                Dim source As String = Path.Combine(directory1, "Chip8.sln")
                File.WriteAllText(source, header & Body)
                Dim saveRoot As String = Path.Combine(directory1, "out")
                Directory.CreateDirectory(saveRoot)
                ConvertSolutionFile(source, saveRoot, New List(Of String), testing:=True)
                Return File.ReadAllText(Path.Combine(saveRoot, "Chip8.sln"))
            Finally
                Directory.Delete(directory1, recursive:=True)
            End Try
        End Function

        <Fact>
        Public Shared Sub VisualStudio2015HeaderIsAccepted()
            Dim converted As String = Convert("Microsoft Visual Studio Solution File, Format Version 12.00" & vbCrLf & "# Visual Studio 14" & vbCrLf & "VisualStudioVersion = 14.0.25420.1" & vbCrLf & "MinimumVisualStudioVersion = 10.0.40219.1" & vbCrLf)
            Assert.Contains("# Visual Studio 14", converted, StringComparison.Ordinal)
            Assert.Contains("Chip8\Chip8.vbproj", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub VisualStudio2010HeaderWithoutVersionLinesIsAccepted()
            Dim converted As String = Convert("Microsoft Visual Studio Solution File, Format Version 11.00" & vbCrLf & "# Visual Studio 2010" & vbCrLf)
            Assert.Contains("# Visual Studio 2010", converted, StringComparison.Ordinal)
            Assert.Contains("Chip8\Chip8.vbproj", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
