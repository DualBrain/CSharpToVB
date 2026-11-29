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

    End Class

End Namespace
