' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>What is done with a target folder that already has files in it.</summary>
    Public Class ExistingTargetTests

        Private Shared Sub Run(action As String, answer As PromptAnswer, check As Action(Of String, RecordingHost, AnsweringPrompts, Boolean))
            Dim temp As String = IO.Path.Combine(IO.Path.GetTempPath(), "Existing" & Guid.NewGuid().ToString("N"))
            Dim target As String = IO.Path.Combine(temp, "Proj_vb")
            Dim savedSettings As IConversionSettings = CurrentSettings
            Dim savedPrompts As IConversionPrompts = CurrentPrompts
            Try
                IO.Directory.CreateDirectory(target)
                IO.File.WriteAllText(IO.Path.Combine(target, "Old.vb"), "old")
                CurrentSettings = New FixedConversionSettings With {.ExistingTargetAction = action}
                Dim prompts As New AnsweringPrompts(answer)
                CurrentPrompts = prompts
                Dim host As New RecordingHost
                Dim proceed As Boolean = ExistingTargetUtilities.ApplyExistingTargetAction(host, target)
                check(temp, host, prompts, proceed)
            Finally
                CurrentSettings = savedSettings
                CurrentPrompts = savedPrompts
                IO.Directory.Delete(temp, recursive:=True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub OverwriteLeavesTheFolderAlone()
            Run("Overwrite", PromptAnswer.Yes, Sub(temp, host, prompts, proceed)
                                                   Assert.True(proceed)
                                                   Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb", "Old.vb")))
                                                   Assert.Empty(prompts.Messages)
                                               End Sub)
        End Sub

        <Fact>
        Public Shared Sub AbortStopsAndSaysWhy()
            Run("Abort", PromptAnswer.Ok, Sub(temp, host, prompts, proceed)
                                              Assert.False(proceed)
                                              Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb", "Old.vb")))
                                              Assert.Single(prompts.Messages)
                                              Assert.Contains("already has files", prompts.Messages(0), StringComparison.Ordinal)
                                          End Sub)
        End Sub

        <Fact>
        Public Shared Sub BackupFolderKeepsTheOldFolderAndNumbersTheNext()
            Run("BackupFolder", PromptAnswer.Yes, Sub(temp, host, prompts, proceed)
                                                      Assert.True(proceed)
                                                      Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak", "Old.vb")))
                                                      Assert.Empty(IO.Directory.GetFileSystemEntries(IO.Path.Combine(temp, "Proj_vb")))
                                                      Assert.Contains("Proj_vb-bak", host.Session.TargetNote, StringComparison.Ordinal)
                                                      ' the next conversion has something to back up again
                                                      IO.File.WriteAllText(IO.Path.Combine(temp, "Proj_vb", "New.vb"), "new")
                                                      Assert.True(ExistingTargetUtilities.ApplyExistingTargetAction(host, IO.Path.Combine(temp, "Proj_vb")))
                                                      Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak (2)", "New.vb")))
                                                      Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak", "Old.vb")))
                                                  End Sub)
        End Sub

        <Fact>
        Public Shared Sub ReplacingTheBackupAsksFirst()
            Run("BackupFolderReplace", PromptAnswer.No, Sub(temp, host, prompts, proceed)
                                                            Assert.True(proceed)
                                                            Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak", "Old.vb")))
                                                            IO.File.WriteAllText(IO.Path.Combine(temp, "Proj_vb", "New.vb"), "new")
                                                            Assert.False(ExistingTargetUtilities.ApplyExistingTargetAction(host, IO.Path.Combine(temp, "Proj_vb")))
                                                            Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak", "Old.vb")))
                                                            Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb", "New.vb")))
                                                        End Sub)
            Run("BackupFolderReplace", PromptAnswer.Yes, Sub(temp, host, prompts, proceed)
                                                             Assert.True(proceed)
                                                             IO.File.WriteAllText(IO.Path.Combine(temp, "Proj_vb", "New.vb"), "new")
                                                             Assert.True(ExistingTargetUtilities.ApplyExistingTargetAction(host, IO.Path.Combine(temp, "Proj_vb")))
                                                             Assert.False(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak", "Old.vb")))
                                                             Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak", "New.vb")))
                                                         End Sub)
        End Sub

        <Fact>
        Public Shared Sub ZipBackupKeepsTheOldContentsInAZip()
            Run("ZipBackup", PromptAnswer.Yes, Sub(temp, host, prompts, proceed)
                                                   Assert.True(proceed)
                                                   Dim zip As String = IO.Path.Combine(temp, "Proj_vb-bak.zip")
                                                   Assert.True(IO.File.Exists(zip))
                                                   Using archive As IO.Compression.ZipArchive = IO.Compression.ZipFile.OpenRead(zip)
                                                       Assert.Contains(archive.Entries, Function(e As IO.Compression.ZipArchiveEntry) e.FullName = "Old.vb")
                                                   End Using
                                                   Assert.Empty(IO.Directory.GetFileSystemEntries(IO.Path.Combine(temp, "Proj_vb")))
                                                   IO.File.WriteAllText(IO.Path.Combine(temp, "Proj_vb", "New.vb"), "new")
                                                   Assert.True(ExistingTargetUtilities.ApplyExistingTargetAction(host, IO.Path.Combine(temp, "Proj_vb")))
                                                   Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb-bak (2).zip")))
                                               End Sub)
        End Sub

        <Fact>
        Public Shared Sub DeleteAsksAndOnlyDeletesOnYes()
            Run("Delete", PromptAnswer.No, Sub(temp, host, prompts, proceed)
                                               Assert.False(proceed)
                                               Assert.True(IO.File.Exists(IO.Path.Combine(temp, "Proj_vb", "Old.vb")))
                                           End Sub)
            Run("Delete", PromptAnswer.Yes, Sub(temp, host, prompts, proceed)
                                                Assert.True(proceed)
                                                Assert.Empty(IO.Directory.GetFileSystemEntries(IO.Path.Combine(temp, "Proj_vb")))
                                            End Sub)
        End Sub

        <Fact>
        Public Shared Sub TheRecycleBinIsOnlyConfirmedNotChosen()
            If Not OperatingSystem.IsWindows() Then
                Return
            End If
            Dim savedSettings As IConversionSettings = CurrentSettings
            Dim savedPrompts As IConversionPrompts = CurrentPrompts
            Try
                CurrentSettings = New FixedConversionSettings With {.ExistingTargetAction = "RecycleBin"}
                Dim declined As New AnsweringPrompts(PromptAnswer.No)
                CurrentPrompts = declined
                Assert.Null(ExistingTargetUtilities.DecideAction("C:\Somewhere"))
                Assert.Single(declined.Messages)
                Assert.Contains("Recycle Bin", declined.Messages(0), StringComparison.Ordinal)
                Assert.Contains("continue", declined.Messages(0), StringComparison.Ordinal)
                CurrentPrompts = New AnsweringPrompts(PromptAnswer.Yes)
                Assert.Equal(ExistingTargetAction.RecycleBin, ExistingTargetUtilities.DecideAction("C:\Somewhere"))
            Finally
                CurrentSettings = savedSettings
                CurrentPrompts = savedPrompts
            End Try
        End Sub

        <Fact>
        Public Shared Sub AnEmptyOrMissingFolderIsNotAskedAbout()
            Dim temp As String = IO.Path.Combine(IO.Path.GetTempPath(), "Existing" & Guid.NewGuid().ToString("N"))
            Dim savedSettings As IConversionSettings = CurrentSettings
            Try
                CurrentSettings = New FixedConversionSettings With {.ExistingTargetAction = "Abort"}
                Dim host As New RecordingHost
                Assert.True(ExistingTargetUtilities.ApplyExistingTargetAction(host, IO.Path.Combine(temp, "Missing")))
                IO.Directory.CreateDirectory(temp)
                Assert.True(ExistingTargetUtilities.ApplyExistingTargetAction(host, temp))
            Finally
                CurrentSettings = savedSettings
                If IO.Directory.Exists(temp) Then
                    IO.Directory.Delete(temp, recursive:=True)
                End If
            End Try
        End Sub

        <Fact>
        Public Shared Sub TheDefaultIsTheRecycleBinOnWindowsAndStoppingElsewhere()
            Assert.Equal(If(OperatingSystem.IsWindows(), ExistingTargetAction.RecycleBin, ExistingTargetAction.Abort), ExistingTargetUtilities.Resolve(ExistingTargetUtilities.ParseAction("")))
            Assert.Equal(ExistingTargetAction.ZipBackup, ExistingTargetUtilities.ParseAction("zipbackup"))
            Assert.Equal(ExistingTargetAction.Default, ExistingTargetUtilities.ParseAction("nonsense"))
        End Sub

        <Fact>
        Public Shared Sub BackupsAreNotTakenForSource()
            Assert.True(ExistingTargetUtilities.IsBackupName("Proj_vb-bak"))
            Assert.True(ExistingTargetUtilities.IsBackupName("Proj_vb-bak (3)"))
            Assert.True(ExistingTargetUtilities.IsBackupName("Proj_vb-bak (2).zip"))
            Assert.False(ExistingTargetUtilities.IsBackupName("Proj_vb"))
            Assert.False(ExistingTargetUtilities.IsBackupName("Backup"))
        End Sub

    End Class

End Namespace
