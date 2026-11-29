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

    End Class

End Namespace
