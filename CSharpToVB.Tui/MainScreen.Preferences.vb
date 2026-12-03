' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' The preferences, the same choices as the Preferences window of the Windows Forms app. A list of the groups of choices opens the dialog of the group.
    ''' </summary>
    Partial Friend NotInheritable Class MainScreen

        Private Shared ReadOnly s_existingLabels As String() = {"Recycle Bin on Windows, stop elsewhere", "Ask each time", "Stop", "Keep what is there and overwrite",
                                                                 "Move to the Recycle Bin (Windows only)", "Keep as a backup folder (-bak, numbered)",
                                                                 "Keep as a backup folder (-bak, replaced each time)", "Keep as a backup zip (-bak.zip, numbered)",
                                                                 "Delete for good"}
        Private Shared ReadOnly s_existingValues As String() = {"Default", "Prompt", "Abort", "Overwrite", "RecycleBin", "BackupFolder", "BackupFolderReplace", "ZipBackup", "Delete"}
        Private Shared ReadOnly s_groups As String() = {"Conversion...", "Frameworks...", "Folders...", "Visual Basic options...", "Rewriters...", "Ignore list..."}

        Private _lastPreferenceGroup As Integer
        Private _skipReturnToPreferences As Boolean

        Private Sub ShowPreferences()
            Dim dialog As New FormDialog With {.Title = "Preferences", .Size = FormDialogSize.Medium, .TopPadding = 1, .BottomPadding = 0}
            dialog.AddText("Pick a group of choices and press Enter (or Open) to change them.", centered:=False)
            dialog.AddText("Each group has its own OK and Cancel; you come back to this list.", centered:=False)
            Dim list As FormDialog.ListPart = dialog.AddList(s_groups)
            ' every group when the window has the rows for them, otherwise the list scrolls
            list.BaseRows = Math.Min(s_groups.Length + 2, Math.Max(5, Me.Height - 11))
            list.GrowsWithWindow = False
            list.FullWidth = True
            list.Select_(_lastPreferenceGroup)
            Dim open As Action = Sub()
                                     _lastPreferenceGroup = Math.Max(0, list.SelectedIndex)
                                     Me.Post(Sub() Me.OpenPreferenceGroup(_lastPreferenceGroup))
                                 End Sub
            dialog.AddButton("< Open >", "O"c, open, isDefault:=True)
            dialog.AddButton("< Close >", "C"c, isCancel:=True)
            dialog.Show(Me)
        End Sub

        ''' <summary>Shows the dialog of a group of choices; when it closes the list of the groups is shown again, unless the dialog went on to another one.</summary>
        Private Sub ShowGroupDialog(dialog As FormDialog)
            dialog.OnClosed = Sub()
                                  If _skipReturnToPreferences Then
                                      _skipReturnToPreferences = False
                                  Else
                                      Me.Post(AddressOf Me.ShowPreferences)
                                  End If
                              End Sub
            dialog.Show(Me)
        End Sub

        Private Sub OpenPreferenceGroup(index As Integer)
            Select Case index
                Case 0 : Me.ShowConversionPreferences()
                Case 1 : Me.ShowFrameworkPreferences()
                Case 2 : Me.ShowFolderPreferences()
                Case 3 : Me.ShowVisualBasicOptions()
                Case 4 : Me.ShowRewriters()
                Case 5 : Me.ShowIgnoreList()
            End Select
        End Sub

        Private Sub SavePreferences()
            TuiSettingsStore.SaveSettings(_settings)
            ConversionResult.IndentationSize = _settings.IndentationSize
            Me.ApplyLineNumberPreferences()
        End Sub

        Private Shared Function IsWholeNumber(text As String, minimum As Integer, maximum As Integer) As Boolean
            Dim value As Integer
            Return Integer.TryParse(text.Trim(), value) AndAlso value >= minimum AndAlso value <= maximum
        End Function

        ' ---- Conversion

        Private Sub ShowConversionPreferences()
            Dim dialog As New FormDialog With {.Title = "Conversion", .Size = FormDialogSize.Large, .TopPadding = 0}
            Dim sourceNumbers As FormDialog.CheckRowPart = dialog.AddChecks("Show line numbers in the C# editor")
            Dim convertedNumbers As FormDialog.CheckRowPart = dialog.AddChecks("Show line numbers in the Visual Basic editor")
            sourceNumbers.Items(0).Checked = _settings.ShowSourceLineNumbers
            convertedNumbers.Items(0).Checked = _settings.ShowDestinationLineNumbers
            Dim pause As FormDialog.CheckRowPart = dialog.AddChecks("Pause conversion on success")
            pause.Items(0).Checked = _settings.PauseConvertOnSuccess
            Dim delay As FormDialog.InputPart = dialog.AddInput("Delay between conversions (0, 5 or 10 seconds):", _settings.ConversionDelay.ToString())
            Dim indentation As FormDialog.InputPart = dialog.AddInput("Spaces per indentation level in the Visual Basic (1 to 8):", _settings.IndentationSize.ToString())
            dialog.AddButton("< OK >", "O"c, Sub()
                                                 _settings.ShowSourceLineNumbers = sourceNumbers.Items(0).Checked
                                                 _settings.ShowDestinationLineNumbers = convertedNumbers.Items(0).Checked
                                                 _settings.PauseConvertOnSuccess = pause.Items(0).Checked
                                                 _settings.ConversionDelay = Integer.Parse(delay.Text.Trim())
                                                 _settings.IndentationSize = Integer.Parse(indentation.Text.Trim())
                                                 Me.SavePreferences()
                                             End Sub,
                             Function()
                                 If Not IsWholeNumber(delay.Text, 0, 10) OrElse Not {0, 5, 10}.Contains(Integer.Parse(delay.Text.Trim())) Then
                                     dialog.Message = "The delay is 0, 5 or 10 seconds"
                                     Return False
                                 End If
                                 If Not IsWholeNumber(indentation.Text, 1, 8) Then
                                     dialog.Message = "The indentation is 1 to 8 spaces"
                                     Return False
                                 End If
                                 Return True
                             End Function, isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

        ' ---- Frameworks

        Private Sub ShowFrameworkPreferences()
            Dim dialog As New FormDialog With {.Title = "Frameworks", .Size = FormDialogSize.Large, .TopPadding = 0}
            dialog.AddText("Upgrade the target framework (never downgrades):", centered:=False)
            Dim dotnetUpgrade As FormDialog.RadioPart = dialog.AddRadios(If(String.Equals(_settings.FrameworkUpgrade, "Upgrade", StringComparison.OrdinalIgnoreCase), 1, 0),
                                                                        {"Leave .NET and .NET Core as they are", "Upgrade .NET and .NET Core to the version below"})
            Dim dotnet As FormDialog.InputPart = dialog.AddInput(".NET version to upgrade to:", _settings.FrameworkUpgradeTarget)
            Dim frameworkUpgrade As FormDialog.RadioPart = dialog.AddRadios(If(String.Equals(_settings.NetFrameworkUpgrade, "Upgrade", StringComparison.OrdinalIgnoreCase), 1, 0),
                                                                           {"Leave .NET Framework as it is", "Upgrade .NET Framework to the version below"})
            Dim framework As FormDialog.InputPart = dialog.AddInput(".NET Framework version to upgrade to:", _settings.NetFrameworkUpgradeTarget)
            dialog.AddButton("< OK >", "O"c, Sub()
                                                 _settings.FrameworkUpgrade = If(dotnetUpgrade.SelectedIndex = 1, "Upgrade", "Keep")
                                                 _settings.NetFrameworkUpgrade = If(frameworkUpgrade.SelectedIndex = 1, "Upgrade", "Keep")
                                                 _settings.FrameworkUpgradeTarget = dotnet.Text.Trim()
                                                 _settings.NetFrameworkUpgradeTarget = framework.Text.Trim()
                                                 Me.SavePreferences()
                                             End Sub,
                             Function()
                                 If Not IsFrameworkMoniker(dotnet.Text.Trim(), "net") OrElse Not IsFrameworkMoniker(framework.Text.Trim(), "net") Then
                                     dialog.Message = "A framework such as net10.0 or net48 is expected"
                                     Return False
                                 End If
                                 Return True
                             End Function, isDefault:=True)
            dialog.AddButton("< Default... >", "D"c, Sub()
                                                         _skipReturnToPreferences = True
                                                         Me.Post(AddressOf Me.ShowDefaultFramework)
                                                     End Sub)
            dialog.AddButton("< Cancel >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

        ''' <summary>The framework that is used when a project does not say, and which one of the several that a project targets is the primary one.</summary>
        Private Sub ShowDefaultFramework()
            Dim choices As New List(Of String)
            Try
                choices.AddRange(GetAllCoreVersions())
            Catch ex As Exception When Not TypeOf ex Is OutOfMemoryException
                ' no SDK list is available, the saved framework is still offered
            End Try
            Try
                For Each version As String In GetAllFrameworkVersions()
                    If Not choices.Contains(version) Then
                        choices.Add(version)
                    End If
                Next
            Catch ex As Exception When Not TypeOf ex Is OutOfMemoryException
                ' the registry has no .NET Framework entries
            End Try
            If Not String.IsNullOrWhiteSpace(_settings.Framework) AndAlso Not choices.Contains(_settings.Framework) Then
                choices.Add(_settings.Framework)
            End If
            Dim dialog As New FormDialog With {.Title = "Default framework", .Size = FormDialogSize.Wide, .TopPadding = 0, .BottomPadding = 0}
            dialog.AddText("Default framework:", centered:=False)
            Dim list As FormDialog.ListPart = dialog.AddList(choices)
            list.BaseRows = Math.Min(Math.Max(choices.Count, 3), 8) + 2
            list.GrowsWithWindow = False
            list.FullWidth = True
            list.Select_(Math.Max(0, choices.IndexOf(_settings.Framework)))
            dialog.AddText("Projects that target several frameworks, the primary one is:", centered:=False)
            Dim primary As FormDialog.RadioPart = dialog.AddRadios(If(String.Equals(_settings.FrameworkSelection, "Manual", StringComparison.OrdinalIgnoreCase), 1, 0),
                                                                  {"Automatic: the newest .NET in the project (else the first listed)", "Manual: ask for each project"})
            dialog.AddButton("< OK >", "O"c, Sub()
                                                 If list.SelectedText IsNot Nothing Then
                                                     _settings.Framework = list.SelectedText
                                                 End If
                                                 _settings.FrameworkSelection = If(primary.SelectedIndex = 1, "Manual", "Auto")
                                                 Me.SavePreferences()
                                             End Sub, isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

        Private Shared Function IsFrameworkMoniker(text As String, prefix As String) As Boolean
            Return text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) AndAlso text.Length > prefix.Length AndAlso Char.IsDigit(text(prefix.Length))
        End Function

        ' ---- Folders

        Private Sub ShowFolderPreferences()
            Dim dialog As New FormDialog With {.Title = "Folder conversions", .Size = FormDialogSize.Large, .TopPadding = 0}
            Dim skipGenerated As FormDialog.CheckRowPart = dialog.AddChecks("Skip auto-generated files")
            Dim skipBinObj As FormDialog.CheckRowPart = dialog.AddChecks("Skip bin and obj folders")
            Dim skipTests As FormDialog.CheckRowPart = dialog.AddChecks("Skip test and resource files")
            skipGenerated.Items(0).Checked = _settings.SkipAutoGenerated
            skipBinObj.Items(0).Checked = _settings.SkipBinAndObjFolders
            skipTests.Items(0).Checked = _settings.SkipTestResourceFiles
            dialog.AddText("When the target folder has files in it:", centered:=False)
            Dim existing As FormDialog.ListPart = dialog.AddList(s_existingLabels)
            existing.BaseRows = s_existingLabels.Length + 2
            existing.GrowsWithWindow = False
            existing.FullWidth = True
            existing.Select_(Math.Max(0, Array.FindIndex(s_existingValues, Function(v As String) v.Equals(_settings.ExistingTargetAction, StringComparison.OrdinalIgnoreCase))))
            dialog.AddButton("< OK >", "O"c, Sub()
                                                 _settings.SkipAutoGenerated = skipGenerated.Items(0).Checked
                                                 _settings.SkipBinAndObjFolders = skipBinObj.Items(0).Checked
                                                 _settings.SkipTestResourceFiles = skipTests.Items(0).Checked
                                                 _settings.ExistingTargetAction = s_existingValues(Math.Max(0, existing.SelectedIndex))
                                                 Me.SavePreferences()
                                             End Sub, isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

        ' ---- Visual Basic options

        Private Sub ShowVisualBasicOptions()
            ' name, value, the other value, include in the code
            Dim names As String() = {"Option Explicit", "Option Infer", "Option Strict", "Option Compare"}
            Dim values As String() = {_settings.OptionExplicit, _settings.OptionInfer, _settings.OptionStrict, _settings.OptionCompare}
            Dim others As String() = {"Off", "Off", "Off", "Text"}
            Dim include As Boolean() = {_settings.OptionExplicitIncludeInCode, _settings.OptionInferIncludeInCode, _settings.OptionStrictIncludeInCode, _settings.OptionCompareIncludeInCode}
            For i As Integer = 0 To values.Length - 1
                If String.IsNullOrWhiteSpace(values(i)) Then
                    values(i) = If(i = 3, "Binary", "On")
                End If
            Next
            Dim first As String() = {"On", "On", "On", "Binary"}

            Dim dialog As New FormDialog With {.Title = "Visual Basic options", .Size = FormDialogSize.Wide, .TopPadding = 0, .BottomPadding = 0}
            dialog.AddText("The options the converted code is compiled with, and whether they are written into the code:", centered:=False)
            Dim list As FormDialog.ListPart = dialog.AddList(New String(names.Length - 1) {})
            list.BaseRows = names.Length + 2
            list.GrowsWithWindow = False
            list.FullWidth = True
            Dim refresh As Action = Sub()
                                        For i As Integer = 0 To names.Length - 1
                                            list.Items(i) = $"{names(i),-16} {values(i),-8} {If(include(i), "[X] in the code", "[ ] in the code")}"
                                        Next
                                    End Sub
            refresh()
            Dim wrap As FormDialog.CheckRowPart = dialog.AddChecks("Wrap arithmetic overflow (unchecked)")
            wrap.Items(0).Checked = _settings.WrapOverflow
            dialog.AddButton("< Value >", "V"c, Sub()
                                                    Dim i As Integer = Math.Max(0, list.SelectedIndex)
                                                    values(i) = If(String.Equals(values(i), first(i), StringComparison.OrdinalIgnoreCase), others(i), first(i))
                                                    refresh()
                                                End Sub, closes:=False)
            dialog.AddButton("< In code >", "I"c, Sub()
                                                      Dim i As Integer = Math.Max(0, list.SelectedIndex)
                                                      include(i) = Not include(i)
                                                      refresh()
                                                  End Sub, closes:=False)
            dialog.AddButton("< OK >", "O"c, Sub()
                                                 _settings.OptionExplicit = values(0)
                                                 _settings.OptionInfer = values(1)
                                                 _settings.OptionStrict = values(2)
                                                 _settings.OptionCompare = values(3)
                                                 _settings.OptionExplicitIncludeInCode = include(0)
                                                 _settings.OptionInferIncludeInCode = include(1)
                                                 _settings.OptionStrictIncludeInCode = include(2)
                                                 _settings.OptionCompareIncludeInCode = include(3)
                                                 _settings.WrapOverflow = wrap.Items(0).Checked
                                                 Me.SavePreferences()
                                             End Sub, isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

        ' ---- Rewriters

        Private Sub ShowRewriters()
            Dim catalog As IReadOnlyList(Of RewriterInfo) = RewriterOptions.Catalog
            Dim enabled As Boolean() = New Boolean(catalog.Count - 1) {}
            Dim current As RewriterOptions = RewriterOptions.FromSetting(_settings.DisabledRewriters)
            For i As Integer = 0 To catalog.Count - 1
                enabled(i) = current.IsEnabled(catalog(i).Key)
            Next
            Dim textWidth As Integer = Math.Max(30, Math.Min(Me.Width - 14, 76))

            Dim dialog As New FormDialog With {.Title = "Rewriters", .Size = FormDialogSize.Wide, .TopPadding = 0, .BottomPadding = 0}
            dialog.AddText("These go beyond a straight translation; switch one off when it is not wanted.", centered:=False)
            Dim list As FormDialog.ListPart = dialog.AddList(New String(catalog.Count - 1) {})
            list.BaseRows = Math.Max(5, Math.Min(12, Me.Height - 18))
            list.GrowsWithWindow = False
            list.FullWidth = True
            Dim description(3) As FormDialog.TextPart
            For i As Integer = 0 To description.Length - 1
                description(i) = dialog.AddText("", centered:=False)
            Next
            Dim refresh As Action = Sub()
                                        For i As Integer = 0 To catalog.Count - 1
                                            list.Items(i) = $"{If(enabled(i), "[X]", "[ ]")} {catalog(i).Title}"
                                        Next
                                        Dim lines As List(Of String) = TuiPrompts.Wrap(catalog(Math.Max(0, list.SelectedIndex)).Description, textWidth)
                                        For i As Integer = 0 To description.Length - 1
                                            description(i).Text = If(i < lines.Count, lines(i), "")
                                        Next
                                    End Sub
            refresh()
            list.SelectionChanged = refresh
            dialog.AddButton("< Toggle >", "T"c, Sub()
                                                      Dim i As Integer = Math.Max(0, list.SelectedIndex)
                                                      enabled(i) = Not enabled(i)
                                                      refresh()
                                                  End Sub, closes:=False)
            dialog.AddButton("< All on >", "A"c, Sub()
                                                      For i As Integer = 0 To enabled.Length - 1
                                                          enabled(i) = True
                                                      Next
                                                      refresh()
                                                  End Sub, closes:=False)
            dialog.AddButton("< OK >", "O"c, Sub()
                                                 Dim off As New List(Of String)
                                                 For i As Integer = 0 To catalog.Count - 1
                                                     If Not enabled(i) Then
                                                         off.Add(catalog(i).Key)
                                                     End If
                                                 Next
                                                 _settings.DisabledRewriters = New RewriterOptions(off).ToSetting()
                                                 Me.SavePreferences()
                                             End Sub, isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

        ' ---- Ignore list

        Private Sub ShowIgnoreList()
            Dim files As New List(Of String)(_settings.IgnoredFiles.OrderBy(Function(f As String) f, StringComparer.OrdinalIgnoreCase))
            Dim dialog As New FormDialog With {.Title = "Files that are left alone", .Size = FormDialogSize.Wide, .TopPadding = 0, .BottomPadding = 0}
            dialog.AddText("These did not convert, so a folder conversion skips them.", centered:=False)
            Dim list As FormDialog.ListPart = dialog.AddList(If(files.Count > 0, files, New List(Of String) From {"(none)"}))
            list.BaseRows = 10
            list.GrowsWithWindow = False
            list.FullWidth = True
            dialog.AddButton("< Remove >", "R"c, Sub()
                                                      Dim i As Integer = list.SelectedIndex
                                                      If files.Count = 0 OrElse i < 0 OrElse i >= files.Count Then
                                                          Return
                                                      End If
                                                      _settings.IgnoredFiles.Remove(files(i))
                                                      files.RemoveAt(i)
                                                      list.Items.RemoveAt(i)
                                                      If list.Items.Count = 0 Then
                                                          list.Items.Add("(none)")
                                                      End If
                                                      list.Select_(Math.Min(i, list.Items.Count - 1))
                                                      Me.SavePreferences()
                                                  End Sub, closes:=False)
            dialog.AddButton("< Clear >", "L"c, Sub()
                                                     _settings.IgnoredFiles.Clear()
                                                     files.Clear()
                                                     list.Items.Clear()
                                                     list.Items.Add("(none)")
                                                     list.Select_(0)
                                                     Me.SavePreferences()
                                                 End Sub, closes:=False)
            dialog.AddButton("< Load >", "O"c, Sub()
                                                   Dim i As Integer = list.SelectedIndex
                                                   If i >= 0 AndAlso i < files.Count AndAlso File.Exists(files(i)) Then
                                                       Dim path As String = files(i)
                                                       _skipReturnToPreferences = True
                                                       Me.Post(Sub() Me.LoadSourceFile(path))
                                                   End If
                                               End Sub, isDefault:=True)
            dialog.AddButton("< Close >", "C"c, isCancel:=True)
            Me.ShowGroupDialog(dialog)
        End Sub

    End Class

End Namespace
