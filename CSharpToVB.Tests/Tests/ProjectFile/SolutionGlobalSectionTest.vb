' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' A solution file can have sections the converter does not know, and entries for things that are not converted.
    ''' </summary>
    Public Class SolutionGlobalSectionTest

        Private Const Solution As String = "Microsoft Visual Studio Solution File, Format Version 12.00
# Visual Studio Version 17
VisualStudioVersion = 17.0.31903.59
MinimumVisualStudioVersion = 10.0.40219.1
Project(""{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}"") = ""Chip8"", ""Chip8\Chip8.csproj"", ""{11111111-2222-3333-4444-555555555555}""
EndProject
Global
	GlobalSection(SolutionConfigurationPlatforms) = preSolution
		Debug|Any CPU = Debug|Any CPU
	EndGlobalSection
	GlobalSection(TestCaseManagementSettings) = postSolution
		CategoryFile = Chip8.vsmdi
	EndGlobalSection
	GlobalSection(NestedProjects) = preSolution
		{11111111-2222-3333-4444-555555555555} = {99999999-8888-7777-6666-555555555555}
	EndGlobalSection
	GlobalSection(SourceCodeControl) = preSolution
		SccNumberOfProjects = 1
		SccProjectUniqueName0 = Chip8\Chip8.csproj
	EndGlobalSection
EndGlobal
"

        <Fact>
        Public Shared Sub UnknownSectionsAndUnmappedGuidsAreKept()
            Dim directory1 As String = Path.Combine(Path.GetTempPath(), "SlnGlobal" & Guid.NewGuid().ToString("N"))
            Try
                Directory.CreateDirectory(directory1)
                Dim source As String = Path.Combine(directory1, "Chip8.sln")
                File.WriteAllText(source, Solution)
                Dim saveRoot As String = Path.Combine(directory1, "out")
                Directory.CreateDirectory(saveRoot)
                ConvertSolutionFile(source, saveRoot, New List(Of String), testing:=True)
                Dim converted As String = File.ReadAllText(Path.Combine(saveRoot, "Chip8.sln"))
                Assert.Contains("Chip8\Chip8.vbproj", converted, StringComparison.Ordinal)
                Assert.Contains("GlobalSection(TestCaseManagementSettings) = postSolution", converted, StringComparison.Ordinal)
                Assert.Contains("CategoryFile = Chip8.vsmdi", converted, StringComparison.Ordinal)
                Assert.Contains("GlobalSection(SourceCodeControl) = preSolution", converted, StringComparison.Ordinal)
                Assert.Contains("SccProjectUniqueName0 = Chip8\Chip8.vbproj", converted, StringComparison.Ordinal)
                Assert.DoesNotContain("Chip8.csproj", converted, StringComparison.Ordinal)
                ' the solution folder is not a project that was converted, its GUID stays
                Assert.Contains("{99999999-8888-7777-6666-555555555555}", converted, StringComparison.Ordinal)
                Assert.EndsWith("EndGlobal" & vbCrLf, converted, StringComparison.Ordinal)
            Finally
                Directory.Delete(directory1, recursive:=True)
            End Try
        End Sub

    End Class

End Namespace
