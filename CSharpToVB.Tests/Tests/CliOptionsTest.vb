' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp
Imports Xunit

Namespace Tests

    ''' <summary>The command line of cs2vb, which the terminal program and the Windows app read alike, and the report as the terminal shows it.</summary>
    Public Class CliOptionsTest

        <Fact>
        Public Sub AnInputAloneIsNotAskForNoWindow()
            Dim options As CliOptions = CliOptions.Parse({"."})
            Assert.Null(options.Error)
            Assert.Equal(".", options.Input)
            Assert.False(options.WantsCli)
        End Sub

        <Fact>
        Public Sub OptionsAreRead()
            Dim options As CliOptions = CliOptions.Parse({"App.sln", "-o", "out", "--existing=backup", "--option-strict", "off", "--indent", "2", "--disable-rewriter", "A", "--disable-rewriter", "B", "--include-bin-obj"})
            Assert.Null(options.Error)
            Assert.Equal("App.sln", options.Input)
            Assert.Equal("out", options.Output)
            Assert.Equal(ExistingTargetAction.BackupFolder, options.Existing)
            Assert.Equal("Off", options.OptionStrict)
            Assert.Equal(2, options.IndentationSize)
            Assert.Equal({"A", "B"}, options.DisabledRewriters)
            Assert.True(options.IncludeBinAndObj)
            Assert.True(options.WantsCli)
        End Sub

        <Theory>
        <InlineData("--indent", "9")>
        <InlineData("--option-explicit", "maybe")>
        <InlineData("--existing", "burn")>
        <InlineData("--option-compare", "fuzzy")>
        Public Sub WrongValuesAreRefused(name As String, value As String)
            Assert.NotNull(CliOptions.Parse({name, value}).Error)
        End Sub

        <Fact>
        Public Sub AMissingValueAnUnknownOptionAndASecondInputAreRefused()
            Assert.NotNull(CliOptions.Parse({"--output"}).Error)
            Assert.NotNull(CliOptions.Parse({"--nonsense"}).Error)
            Assert.NotNull(CliOptions.Parse({"a", "b"}).Error)
        End Sub

        <Fact>
        Public Sub TheTerminalAndTheWindowCanNotBeAskedForTogether()
            Assert.NotNull(CliOptions.Parse({"--tui", "--gui"}).Error)
            Assert.True(CliOptions.Parse({"--gui", "x.cs"}).Gui)
        End Sub

        <Fact>
        Public Sub TheReportBecomesPlainText()
            Dim text As String = ConsoleReport.ToText("# Title" & vbLf & vbLf & "**Bold** and `code` and [a link](http://x.y)." & vbLf & vbLf &
                                                      "| Name | Value |" & vbLf & "|---|---|" & vbLf & "| a | `bb` |" & vbLf)
            Assert.DoesNotContain("**", text)
            Assert.DoesNotContain("`", text)
            Assert.DoesNotContain("|", text)
            Assert.Contains("Title" & Environment.NewLine & "=====", text)
            Assert.Contains("a link (http://x.y)", text)
            Assert.Contains("Name  Value", text)
        End Sub

    End Class

End Namespace
