' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' A project file that names the MSBuild namespace on its root still gets the elements that are added in that namespace, not with xmlns="".
    ''' </summary>
    Public NotInheritable Class ProjectXmlNamespaceTest

        <Fact>
        Public Shared Sub AddedElementsAreInTheNamespaceOfTheProject()
            Dim tempDirectory As String = Path.GetTempPath() & "Test" & Guid.NewGuid().ToString()
            Dim sourceDirectory As String = Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = Path.Combine(tempDirectory, "Source_vb")
            Dim originalProjectFileName As String = sourceDirectory & Path.DirectorySeparatorChar & "Test.csproj"
            Try
                Directory.CreateDirectory(sourceDirectory)
                Directory.CreateDirectory(destinationDirectory)
                File.WriteAllText(originalProjectFileName, "<Project Sdk=""Microsoft.NET.Sdk"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <DefineConstants>DEBUG;</DefineConstants>
  </PropertyGroup>
</Project>")
                ConvertProjectFile(originalProjectFileName, destinationDirectory, isProjectConversion:=True)
                Dim result As String = File.ReadAllText(Path.Combine(destinationDirectory, "Test.vbproj"))
                Assert.Contains("OptionStrict", result, StringComparison.Ordinal)
                Assert.DoesNotContain("xmlns=""""", result, StringComparison.Ordinal)
                Assert.Contains("<DefineConstants>DEBUG</DefineConstants>", result, StringComparison.Ordinal)
            Finally
                If Directory.Exists(tempDirectory) Then
                    Directory.Delete(tempDirectory, recursive:=True)
                End If
            End Try
        End Sub


        <Fact>
        Public Shared Sub AddedElementsAreIndentedLikeTheOnesThatWereThere()
            Dim tempDirectory As String = Path.GetTempPath() & "Test" & Guid.NewGuid().ToString()
            Dim sourceDirectory As String = Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = Path.Combine(tempDirectory, "Source_vb")
            Dim originalProjectFileName As String = sourceDirectory & Path.DirectorySeparatorChar & "Test.csproj"
            Try
                Directory.CreateDirectory(sourceDirectory)
                Directory.CreateDirectory(destinationDirectory)
                ' a blank line after <Project> is what the elements were added with before
                File.WriteAllText(originalProjectFileName, "<Project Sdk=""Microsoft.NET.Sdk"">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net5</TargetFramework>
  </PropertyGroup>

</Project>")
                ConvertProjectFile(originalProjectFileName, destinationDirectory, isProjectConversion:=True)
                Dim lines As String() = File.ReadAllLines(Path.Combine(destinationDirectory, "Test.vbproj"))
                Dim added As String() = lines.Where(Function(l As String) l.Contains("<Option", StringComparison.Ordinal) OrElse l.Contains("<RemoveIntegerChecks", StringComparison.Ordinal) OrElse l.Contains("<RootNamespace", StringComparison.Ordinal)).ToArray()
                Assert.NotEmpty(added)
                Assert.All(added, Sub(l As String) Assert.StartsWith("    <", l, StringComparison.Ordinal))
                Dim groupStart As Integer = Array.FindIndex(lines, Function(x As String) x.Contains("<PropertyGroup>", StringComparison.Ordinal))
                Dim groupEnd As Integer = Array.FindIndex(lines, Function(x As String) x.Contains("</PropertyGroup>", StringComparison.Ordinal))
                Assert.DoesNotContain(lines.Skip(groupStart).Take(groupEnd - groupStart), Function(l As String) l.Trim().Length = 0)
            Finally
                If Directory.Exists(tempDirectory) Then
                    Directory.Delete(tempDirectory, recursive:=True)
                End If
            End Try
        End Sub

    End Class

End Namespace
