Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.CSharpToVB

    Public Class LooseProjectTests

        <Fact>
        Public Shared Sub CscScriptMakesAProjectOfTheConvertedFiles()
            Dim folder As String = Path.Combine(Path.GetTempPath(), "LooseProject" & Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(Path.Combine(folder, "source"))
            Try
                Dim script As String = Path.Combine(folder, "source", "build.cmd")
                File.WriteAllText(script, "@echo off
setlocal
set ""CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe""
""%CSC%"" /nologo /optimize+ /target:winexe /platform:anycpu /r:System.Numerics.dll /out:""..\Play.exe"" Audio.cs Studio.cs
")
                Dim build As LooseProjectUtilities.CscBuild = LooseProjectUtilities.ReadCscBuild(script)
                Assert.NotNull(build)
                Assert.Equal({"Audio.cs", "Studio.cs"}, build.Files)
                Assert.Equal("winexe", build.Target)
                Dim project As String = LooseProjectUtilities.ProjectText(build, "net8.0")
                Assert.Contains("<OutputType>WinExe</OutputType>", project, StringComparison.Ordinal)
                Assert.Contains("<TargetFramework>net48</TargetFramework>", project, StringComparison.Ordinal)
                Assert.Contains("<AssemblyName>Play</AssemblyName>", project, StringComparison.Ordinal)
                Assert.Contains("<Compile Include=""Audio.vb"" />", project, StringComparison.Ordinal)
                Assert.Contains("<Reference Include=""System.Numerics"" />", project, StringComparison.Ordinal)
                Dim converted As String = LooseProjectUtilities.ConvertedScript(File.ReadAllText(script))
                Assert.Contains("vbc.exe", converted, StringComparison.Ordinal)
                Assert.Contains("Audio.vb Studio.vb", converted, StringComparison.Ordinal)
            Finally
                Directory.Delete(folder, recursive:=True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ProjectIsWrittenNextToTheCopiedScriptWhenTheFilesWereConverted()
            Dim folder As String = Path.Combine(Path.GetTempPath(), "LooseProject" & Guid.NewGuid().ToString("N"))
            Dim source As String = Path.Combine(folder, "src")
            Dim converted As String = Path.Combine(folder, "src_vb")
            Directory.CreateDirectory(Path.Combine(source, "app"))
            Directory.CreateDirectory(Path.Combine(converted, "app"))
            Try
                Dim script As String = "csc /target:exe /out:run.exe A.cs B.cs"
                File.WriteAllText(Path.Combine(source, "app", "make.cmd"), script)
                File.WriteAllText(Path.Combine(converted, "app", "make.cmd"), script)
                File.WriteAllText(Path.Combine(converted, "app", "A.vb"), "")
                Assert.Empty(LooseProjectUtilities.WriteProjectsForCscBuilds(source, converted, "net8.0"))
                File.WriteAllText(Path.Combine(converted, "app", "B.vb"), "")
                Dim written As List(Of String) = LooseProjectUtilities.WriteProjectsForCscBuilds(source, converted, "net8.0")
                Assert.Single(written)
                Assert.Equal(Path.Combine(converted, "app", "run.vbproj"), written(0))
                Assert.Contains("<TargetFramework>net8.0</TargetFramework>", File.ReadAllText(written(0)), StringComparison.Ordinal)
                Assert.Contains("csc", File.ReadAllText(Path.Combine(converted, "app", "make.cmd")).Replace("vbc", "csc"), StringComparison.Ordinal)
                Assert.Contains("A.vb B.vb", File.ReadAllText(Path.Combine(converted, "app", "make.cmd")), StringComparison.Ordinal)
            Finally
                Directory.Delete(folder, recursive:=True)
            End Try
        End Sub


        <Fact>
        Public Shared Sub SharedProjectItemsNameTheConvertedFiles()
            Dim folder As String = Path.Combine(Path.GetTempPath(), "SharedItems" & Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(folder)
            Try
                File.WriteAllText(Path.Combine(folder, "A.vb"), "")
                File.WriteAllText(Path.Combine(folder, "Lib.projitems"), "<Project>
  <ItemGroup>
    <Compile Include=""$(MSBuildThisFileDirectory)A.cs"" />
    <Compile Include=""$(MSBuildThisFileDirectory)Missing.cs"" />
    <Compile Include=""$(MSBuildThisFileDirectory)A.Designer.cs""><DependentUpon>A.cs</DependentUpon></Compile>
  </ItemGroup>
</Project>")
                ZipConversionUtilities.PointSharedItemsAtConvertedFiles(Path.Combine(folder, "Lib.projitems"))
                Dim result As String = File.ReadAllText(Path.Combine(folder, "Lib.projitems"))
                Assert.Contains("$(MSBuildThisFileDirectory)A.vb", result, StringComparison.Ordinal)
                Assert.Contains("Missing.cs", result, StringComparison.Ordinal)
                Assert.Contains("<DependentUpon>A.vb</DependentUpon>", result, StringComparison.Ordinal)
            Finally
                Directory.Delete(folder, recursive:=True)
            End Try
        End Sub

    End Class

End Namespace
