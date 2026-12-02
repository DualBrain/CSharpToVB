' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp
Imports Xunit

Namespace Tests.CSharpToVB

    Public Class TargetFrameworkTests

        <Fact>
        Public Shared Sub ModernDotNetDefinesTheOrGreaterSymbolsOfEveryEarlierVersion()
            Dim symbols As List(Of String) = TargetFrameworkUtilities.FrameworkSymbols("net6.0")
            Assert.Contains("NET6_0", symbols)
            Assert.Contains("NET6_0_OR_GREATER", symbols)
            Assert.Contains("NET5_0_OR_GREATER", symbols)
            Assert.Contains("NETCOREAPP3_1_OR_GREATER", symbols)
            Assert.DoesNotContain("NET7_0_OR_GREATER", symbols)
            Assert.DoesNotContain("NETSTANDARD2_0", symbols)
        End Sub

        <Fact>
        Public Shared Sub NetStandardAndNetFrameworkHaveTheirOwnSymbols()
            Dim standard As List(Of String) = TargetFrameworkUtilities.FrameworkSymbols("netstandard2.0")
            Assert.Contains("NETSTANDARD2_0", standard)
            Assert.Contains("NETSTANDARD1_6_OR_GREATER", standard)
            Assert.DoesNotContain("NETSTANDARD2_1_OR_GREATER", standard)
            Dim classic As List(Of String) = TargetFrameworkUtilities.FrameworkSymbols("net472")
            Assert.Contains("NET472", classic)
            Assert.Contains("NETFRAMEWORK", classic)
            Assert.Contains("NET462_OR_GREATER", classic)
            Assert.DoesNotContain("NET48_OR_GREATER", classic)
        End Sub

        <Fact>
        Public Shared Sub UpgradeMovesModernFrameworksAndLeavesTheOthers()
            Assert.Equal("net10.0;netstandard2.1;netstandard2.0", TargetFrameworkUtilities.UpgradeFrameworkList("net6.0;netstandard2.1;netstandard2.0", "net10.0"))
            Assert.Equal("net10.0", TargetFrameworkUtilities.UpgradeFrameworkList("net6.0;net8.0;netcoreapp3.1", "net10.0"))
            Assert.Equal("net10.0-windows", TargetFrameworkUtilities.UpgradeFrameworkList("net6.0-windows", "net10.0"))
            Assert.Equal("net48;netstandard2.0", TargetFrameworkUtilities.UpgradeFrameworkList("net48;netstandard2.0", "net10.0"))
        End Sub

        <Fact>
        Public Shared Sub UpgradeNeverMovesAFrameworkDown()
            ' newer than the target stays
            Assert.Equal("net11.0", TargetFrameworkUtilities.UpgradeFrameworkList("net11.0", "net10.0"))
            Assert.Equal("net10.0;net11.0-windows", TargetFrameworkUtilities.UpgradeFrameworkList("net8.0;net11.0-windows", "net10.0"))
            Assert.Equal("net8.0", TargetFrameworkUtilities.UpgradeFrameworkList("net8.0", "net8.0"))
            ' an older .NET Core and net5.0 are upgraded to a target of net6.0
            Assert.Equal("net6.0", TargetFrameworkUtilities.UpgradeFrameworkList("netcoreapp3.1;net5.0", "net6.0"))
            ' no target leaves the modern frameworks as they are
            Assert.Equal("net6.0;net472", TargetFrameworkUtilities.UpgradeFrameworkList("net6.0;net472", Nothing))
        End Sub

        <Fact>
        Public Shared Sub NetFrameworkIsUpgradedOnItsOwn()
            Assert.Equal("net48", TargetFrameworkUtilities.UpgradeFrameworkList("net45", Nothing, "net48"))
            Assert.Equal("net48", TargetFrameworkUtilities.UpgradeFrameworkList("net472;net48", Nothing, "net48"))
            Assert.Equal("net481", TargetFrameworkUtilities.UpgradeFrameworkList("net481", Nothing, "net48"))
            Assert.Equal("net6.0;net48;netstandard2.0", TargetFrameworkUtilities.UpgradeFrameworkList("net6.0;net462;netstandard2.0", Nothing, "net48"))
            Assert.Equal("net10.0;net48", TargetFrameworkUtilities.UpgradeFrameworkList("net6.0;net472", "net10.0", "net48"))
        End Sub

        <Fact>
        Public Shared Sub ProjectFileIsUpgradedAsThePreferencesSay()
            Dim savedSettings As IConversionSettings = CurrentSettings
            Dim tempDirectory As String = IO.Path.GetTempPath() & "Upgrade" & Guid.NewGuid().ToString()
            Dim sourceDirectory As String = IO.Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = IO.Path.Combine(tempDirectory, "Source_vb")
            Try
                IO.Directory.CreateDirectory(sourceDirectory)
                IO.Directory.CreateDirectory(destinationDirectory)
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "Old.csproj"), "<Project Sdk=""Microsoft.NET.Sdk""><PropertyGroup><TargetFramework>netcoreapp3.1</TargetFramework></PropertyGroup></Project>")
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "Classic.csproj"), "<Project Sdk=""Microsoft.NET.Sdk""><PropertyGroup><TargetFramework>net472</TargetFramework></PropertyGroup></Project>")
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "Wpf.csproj"), "<Project Sdk=""Microsoft.NET.Sdk""><PropertyGroup><TargetFramework>netcoreapp3.1</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include=""Eto.Platform.Wpf"" Version=""2.5.2"" /></ItemGroup></Project>")
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "New.csproj"), "<Project Sdk=""Microsoft.NET.Sdk""><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>")
                Dim preferences As New FixedConversionSettings With {.FrameworkUpgrade = "Upgrade", .FrameworkUpgradeTarget = "net8.0", .NetFrameworkUpgrade = "Upgrade", .NetFrameworkUpgradeTarget = "net48"}
                CurrentSettings = preferences
                For Each name As String In {"Old", "Classic", "New", "Wpf"}
                    CSharpToVBApp.ConvertProjectFile(IO.Path.Combine(sourceDirectory, name & ".csproj"), destinationDirectory, isProjectConversion:=True)
                Next
                Assert.Contains("<TargetFramework>net8.0</TargetFramework>", IO.File.ReadAllText(IO.Path.Combine(destinationDirectory, "Old.vbproj")), StringComparison.Ordinal)
                Assert.Contains("<TargetFramework>net48</TargetFramework>", IO.File.ReadAllText(IO.Path.Combine(destinationDirectory, "Classic.vbproj")), StringComparison.Ordinal)
                Assert.Contains("<TargetFramework>net8.0-windows</TargetFramework>", IO.File.ReadAllText(IO.Path.Combine(destinationDirectory, "Wpf.vbproj")), StringComparison.Ordinal)
                Assert.Contains("<TargetFramework>net11.0</TargetFramework>", IO.File.ReadAllText(IO.Path.Combine(destinationDirectory, "New.vbproj")), StringComparison.Ordinal)
                preferences.FrameworkUpgrade = "Keep"
                preferences.NetFrameworkUpgrade = "Keep"
                CSharpToVBApp.ConvertProjectFile(IO.Path.Combine(sourceDirectory, "Old.csproj"), destinationDirectory, isProjectConversion:=True)
                Assert.Contains("<TargetFramework>netcoreapp3.1</TargetFramework>", IO.File.ReadAllText(IO.Path.Combine(destinationDirectory, "Old.vbproj")), StringComparison.Ordinal)
            Finally
                CurrentSettings = savedSettings
                If IO.Directory.Exists(tempDirectory) Then
                    IO.Directory.Delete(tempDirectory, recursive:=True)
                End If
            End Try
        End Sub

        <Fact>
        Public Shared Sub TheNewestDotNetIsThePrimaryFrameworkOtherwiseTheFirstListed()
            Assert.Equal("net6.0", TargetFrameworkUtilities.PreferredFramework({"net48", "net6.0"}))
            Assert.Equal("net8.0", TargetFrameworkUtilities.PreferredFramework({"net6.0", "netstandard2.0", "net8.0"}))
            Assert.Equal("net48", TargetFrameworkUtilities.PreferredFramework({"net48", "netstandard2.0"}))
            Assert.Equal("netstandard2.1", TargetFrameworkUtilities.PreferredFramework({"netstandard2.1", "netstandard2.0"}))
        End Sub

        <Fact>
        Public Shared Sub TodoCommentsOfTheCSharpAreToldFromTheOnesTheConverterLeft()
            Dim items As New List(Of String) From {
                "line 3: TODO: culture",
                "line 9: TODO: Visual Basic does not support unsafe Functions.",
                "line 12: TODO VB does not allow directives here, original statement #if X"}
            Dim split As (Converter As List(Of String), Author As List(Of String)) = ConversionReport.SplitWorkItems(items, "class C { // TODO: culture" & vbLf & "}")
            Assert.Equal({"line 3: TODO: culture"}, split.Author)
            Assert.Equal(2, split.Converter.Count)
        End Sub

        <Fact>
        Public Shared Sub VersionIsShownAsMajorMinorBuild()
            Assert.Equal("6.0.0", VersionUtilities.DisplayVersion(New Version(6, 0, 0, 0)))
            Assert.Equal("6.1.2", VersionUtilities.DisplayVersion(New Version(6, 1, 2, 0)))
            Assert.Equal("6.1.0", VersionUtilities.DisplayVersion(New Version(6, 1)))
        End Sub


        <Fact>
        Public Shared Sub ConversionTakesItsSettingsFromTheFrontEnd()
            Dim tempDirectory As String = IO.Path.GetTempPath() & "Front" & Guid.NewGuid().ToString()
            Dim sourceDirectory As String = IO.Path.Combine(tempDirectory, "Source")
            Dim destinationDirectory As String = IO.Path.Combine(tempDirectory, "Source_vb")
            Dim saved As IConversionSettings = CurrentSettings
            Try
                IO.Directory.CreateDirectory(sourceDirectory)
                IO.Directory.CreateDirectory(destinationDirectory)
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "Old.csproj"), "<Project Sdk=""Microsoft.NET.Sdk""><PropertyGroup><TargetFramework>netcoreapp3.1</TargetFramework></PropertyGroup></Project>")
                CurrentSettings = New FixedConversionSettings
                CSharpToVBApp.ConvertProjectFile(IO.Path.Combine(sourceDirectory, "Old.csproj"), destinationDirectory, isProjectConversion:=True)
                Assert.Contains("<TargetFramework>net9.0</TargetFramework>", IO.File.ReadAllText(IO.Path.Combine(destinationDirectory, "Old.vbproj")), StringComparison.Ordinal)
            Finally
                CurrentSettings = saved
                If IO.Directory.Exists(tempDirectory) Then
                    IO.Directory.Delete(tempDirectory, recursive:=True)
                End If
            End Try
        End Sub
    End Class

    ''' <summary>Settings that do not come from the user settings of the app, as a front end without a window would give them.</summary>
    Friend NotInheritable Class FixedConversionSettings
        Implements IConversionSettings

        Public Property Framework As String = "NET" Implements IConversionSettings.Framework
        Public Property FrameworkSelection As String = "Auto" Implements IConversionSettings.FrameworkSelection
        Public Property SkipAutoGenerated As Boolean = False Implements IConversionSettings.SkipAutoGenerated
        Public Property SkipBinAndObjFolders As Boolean = False Implements IConversionSettings.SkipBinAndObjFolders
        Public Property SkipTestResourceFiles As Boolean = False Implements IConversionSettings.SkipTestResourceFiles
        Public Property DisabledRewriters As String = "" Implements IConversionSettings.DisabledRewriters
        Public Property PauseConvertOnSuccess As Boolean = False Implements IConversionSettings.PauseConvertOnSuccess
        Public Property ConversionDelay As Integer = 0 Implements IConversionSettings.ConversionDelay
        Public Property OptionExplicit As String = "On" Implements IConversionSettings.OptionExplicit
        Public Property OptionExplicitIncludeInCode As Boolean = False Implements IConversionSettings.OptionExplicitIncludeInCode
        Public Property OptionInfer As String = "On" Implements IConversionSettings.OptionInfer
        Public Property OptionInferIncludeInCode As Boolean = False Implements IConversionSettings.OptionInferIncludeInCode
        Public Property OptionStrict As String = "On" Implements IConversionSettings.OptionStrict
        Public Property OptionStrictIncludeInCode As Boolean = False Implements IConversionSettings.OptionStrictIncludeInCode
        Public Property OptionCompare As String = "Binary" Implements IConversionSettings.OptionCompare
        Public Property OptionCompareIncludeInCode As Boolean = False Implements IConversionSettings.OptionCompareIncludeInCode
        Public Property WrapOverflow As Boolean = False Implements IConversionSettings.WrapOverflow
        Public Property OpenTargetWith As String = "Explorer" Implements IConversionSettings.OpenTargetWith
        Public Property ExistingTargetAction As String = "Default" Implements IConversionSettings.ExistingTargetAction
        Public Property FrameworkUpgrade As String = "Upgrade" Implements IConversionSettings.FrameworkUpgrade
        Public Property FrameworkUpgradeTarget As String = "net9.0" Implements IConversionSettings.FrameworkUpgradeTarget
        Public Property NetFrameworkUpgrade As String = "Keep" Implements IConversionSettings.NetFrameworkUpgrade
        Public Property NetFrameworkUpgradeTarget As String = "net48" Implements IConversionSettings.NetFrameworkUpgradeTarget

        Public Function IsIgnored(path As String) As Boolean Implements IConversionSettings.IsIgnored
            Return False
        End Function

        Public Sub RememberLastSolution(path As String) Implements IConversionSettings.RememberLastSolution
        End Sub

        Public Sub RememberLastProject(path As String) Implements IConversionSettings.RememberLastProject
        End Sub

    End Class

End Namespace
