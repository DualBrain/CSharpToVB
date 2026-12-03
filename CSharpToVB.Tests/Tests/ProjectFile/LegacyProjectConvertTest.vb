' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Xml.Linq
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' An old style project (no Sdk, every file listed) is converted to an SDK style project.
    ''' </summary>
    Public Class LegacyProjectConvertTest

        Private Const LegacyProject As String = "<?xml version=""1.0"" encoding=""utf-8""?>
<Project ToolsVersion=""15.0"" DefaultTargets=""Build"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <Import Project=""$(MSBuildExtensionsPath)\$(MSBuildToolsVersion)\Microsoft.Common.props"" />
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <RootNamespace>Chip8</RootNamespace>
    <AssemblyName>Chip8</AssemblyName>
    <TargetFrameworkVersion>v4.7.2</TargetFrameworkVersion>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include=""System"" />
    <Reference Include=""System.Windows.Forms"" />
    <Reference Include=""Newtonsoft.Json, Version=12.0.0.0"">
      <HintPath>..\packages\Newtonsoft.Json.12.0.3\lib\net45\Newtonsoft.Json.dll</HintPath>
    </Reference>
  </ItemGroup>
  <ItemGroup>
    <Compile Include=""Form1.cs"">
      <SubType>Form</SubType>
    </Compile>
    <Compile Include=""Form1.Designer.cs"">
      <DependentUpon>Form1.cs</DependentUpon>
    </Compile>
    <Compile Include=""Program.cs"" />
    <Compile Include=""Properties\AssemblyInfo.cs"" />
    <EmbeddedResource Include=""Form1.resx"">
      <DependentUpon>Form1.cs</DependentUpon>
    </EmbeddedResource>
    <None Include=""packages.config"" />
  </ItemGroup>
  <Import Project=""$(MSBuildToolsPath)\Microsoft.CSharp.targets"" />
</Project>"

        <Fact>
        Public Shared Sub OldStyleProjectBecomesAnSdkProject()
            Dim tempDirectory As String = Path.Combine(Path.GetTempPath(), "LegacyTest" & Guid.NewGuid().ToString("N"))
            Dim sourceDirectory As String = Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = Path.Combine(tempDirectory, "Source_vb")
            Try
                Directory.CreateDirectory(sourceDirectory)
                Directory.CreateDirectory(destinationDirectory)
                File.WriteAllText(Path.Combine(sourceDirectory, "Chip8.csproj"), LegacyProject)
                File.WriteAllText(Path.Combine(sourceDirectory, "packages.config"), "<packages><package id=""Newtonsoft.Json"" version=""12.0.3"" targetFramework=""net472"" /></packages>")
                ConvertProjectFile(Path.Combine(sourceDirectory, "Chip8.csproj"), destinationDirectory, isProjectConversion:=False)
                Dim converted As XDocument = XDocument.Load(Path.Combine(destinationDirectory, "Chip8.vbproj"))
                Dim text As String = converted.ToString()
                Assert.Equal("Microsoft.NET.Sdk", converted.Root.Attribute("Sdk").Value)
                Assert.Contains("-windows</TargetFramework>", text, StringComparison.Ordinal)
                Assert.DoesNotContain("v4.7.2", text, StringComparison.Ordinal)
                Assert.Contains("<UseWindowsForms>true</UseWindowsForms>", text, StringComparison.Ordinal)
                Assert.Contains("<OutputType>WinExe</OutputType>", text, StringComparison.Ordinal)
                Assert.Contains("Include=""Form1.vb""", text, StringComparison.Ordinal)
                Assert.Contains("Include=""Properties\AssemblyInfo.vb""", text, StringComparison.Ordinal)
                Assert.Contains("<DependentUpon>Form1.vb</DependentUpon>", text, StringComparison.Ordinal)
                Assert.Contains("Include=""Form1.resx""", text, StringComparison.Ordinal)
                Assert.Contains("<PackageReference Include=""Newtonsoft.Json"" Version=""12.0.3"" />", text, StringComparison.Ordinal)
                ' the reference to System is not needed, the one to the package comes with it
                Assert.DoesNotContain("<Reference ", text, StringComparison.Ordinal)
                Assert.DoesNotContain("packages.config", text, StringComparison.Ordinal)
            Finally
                Directory.Delete(tempDirectory, recursive:=True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ProjectOfAnotherMsBuildSdkIsWrittenAsAProject()
            ' a template pack is a project of the NoTargets SDK: it has no code, and it is still an SDK project
            Dim tempDirectory As String = Path.Combine(Path.GetTempPath(), "NoTargets" & Guid.NewGuid().ToString("N"))
            Dim sourceDirectory As String = Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = Path.Combine(tempDirectory, "Source_vb")
            Try
                Directory.CreateDirectory(sourceDirectory)
                Directory.CreateDirectory(destinationDirectory)
                File.WriteAllText(Path.Combine(sourceDirectory, "Templates.csproj"), "<Project Sdk=""Microsoft.Build.NoTargets""><PropertyGroup><TargetFramework>net10.0</TargetFramework><PackageType>Template</PackageType></PropertyGroup><ItemGroup><Content Include=""templates/**/*"" /><Compile Remove=""**/*"" /></ItemGroup></Project>")
                ConvertProjectFile(Path.Combine(sourceDirectory, "Templates.csproj"), destinationDirectory, isProjectConversion:=True)
                Dim text As String = File.ReadAllText(Path.Combine(destinationDirectory, "Templates.vbproj"))
                Assert.Contains("Microsoft.Build.NoTargets", text, StringComparison.Ordinal)
                Assert.Contains("<PackageType>Template</PackageType>", text, StringComparison.Ordinal)
            Finally
                Directory.Delete(tempDirectory, recursive:=True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub WpfProjectWithAppXamlGetsItAsApplicationDefinition()
            Dim tempDirectory As String = Path.Combine(Path.GetTempPath(), "WpfApp" & Guid.NewGuid().ToString("N"))
            Dim sourceDirectory As String = Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = Path.Combine(tempDirectory, "Source_vb")
            Try
                Directory.CreateDirectory(sourceDirectory)
                Directory.CreateDirectory(destinationDirectory)
                File.WriteAllText(Path.Combine(sourceDirectory, "Wpf.csproj"), "<Project Sdk=""Microsoft.NET.Sdk.WindowsDesktop""><PropertyGroup><TargetFramework>net472</TargetFramework><UseWPF>true</UseWPF><OutputType>WinExe</OutputType><AssemblyName>Wpf</AssemblyName></PropertyGroup></Project>")
                File.WriteAllText(Path.Combine(sourceDirectory, "App.xaml"), "<Application />")
                ConvertProjectFile(Path.Combine(sourceDirectory, "Wpf.csproj"), destinationDirectory, isProjectConversion:=True)
                Dim text As String = File.ReadAllText(Path.Combine(destinationDirectory, "Wpf.vbproj"))
                Assert.Contains("<ApplicationDefinition Include=""App.xaml"" />", text, StringComparison.Ordinal)
            Finally
                Directory.Delete(tempDirectory, recursive:=True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub TargetOfAnOldStyleProjectIsTheNewestNet()
            Dim directory1 As String = Path.Combine(Path.GetTempPath(), "LegacyTarget" & Guid.NewGuid().ToString("N"))
            Try
                Directory.CreateDirectory(directory1)
                Dim legacyFile As String = Path.Combine(directory1, "Old.csproj")
                File.WriteAllText(legacyFile, LegacyProject)
                Dim sdkFile As String = Path.Combine(directory1, "New.csproj")
                File.WriteAllText(sdkFile, "<Project Sdk=""Microsoft.NET.Sdk""><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>")
                Assert.EndsWith("-windows", LegacyProjectTarget(legacyFile), StringComparison.Ordinal)
                Assert.Null(LegacyProjectTarget(sdkFile))
            Finally
                Directory.Delete(directory1, recursive:=True)
            End Try
        End Sub

    End Class

End Namespace
