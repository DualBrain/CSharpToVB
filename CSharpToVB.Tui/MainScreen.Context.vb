' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp
Imports Microsoft.CodeAnalysis

Namespace CSharpToVB.Tui

    ''' <summary>The menu that opens where an editor is clicked with the right button, with the commands of the window's context menu.</summary>
    Partial Friend NotInheritable Class MainScreen

        Private Sub MainScreen_ContextMouseDown(sender As Object, e As MouseEvent) Handles Me.MouseDown
            If Me.PopupControl IsNot Nothing OrElse _progress.IsBusy OrElse _jobRunning Then
                Return
            End If
            Dim view As TextBufferView = TryCast(Me.HitTest(CInt(e.X), CInt(e.Y)), TextBufferView)
            If view Is Nothing Then
                Return
            End If
            ' a press in an editor, with either button, is where the keys go from then on
            _activeView = view
            Me.ActiveControl = view
            If (e.ButtonState And ButtonState.RIGHTMOST_BUTTON_PRESSED) <> 0 Then
                Me.ShowContextMenu(view, CInt(e.X), CInt(e.Y))
            End If
        End Sub

        Private Shared Function ContextItem(name As String, enabled As Boolean, action As Action) As MenuItem
            Dim item As New MenuItem(Name:=name, Action:=If(enabled, action, Nothing))
            item.Dimmed = Not enabled
            Return item
        End Function

        Private Sub ShowContextMenu(view As TextBufferView, x As Integer, y As Integer)
            Dim isSource As Boolean = ReferenceEquals(view, _sourceView)
            Dim isConverted As Boolean = ReferenceEquals(view, _convertedView)
            Dim hasSource As Boolean = _sourceBuffer.Text.Length > 0
            Dim hasConverted As Boolean = _convertedBuffer.Text.Length > 0
            Dim editable As Boolean = Not view.IsReadOnly
            Dim items As New List(Of MenuItem)
            If isSource Then
                items.Add(ContextItem("C&lear", hasSource, Sub() Me.Post(AddressOf Me.ClearSource)))
                items.Add(ContextItem("Convert &Snippet           F5", hasSource, Sub() Me.Post(AddressOf Me.ConvertSnippet)))
                items.Add(ContextItem("Convert &Top Level Statements", hasSource, Sub() Me.Post(AddressOf Me.ConvertTopLevelStatements)))
                items.Add(ContextItem("&Ignore File In Folder Conversions", _state.Recent.Count > 0, Sub() Me.Post(AddressOf Me.IgnoreLastFile)))
                items.Add(New MenuItem(Separator:=True))
            ElseIf isConverted Then
                items.Add(ContextItem("Co&mpile", hasConverted, Sub() Me.Post(AddressOf Me.CompileOutput)))
                items.Add(ContextItem("Save &As...", hasConverted, Sub() Me.Post(AddressOf Me.ShowSaveConverted)))
                items.Add(New MenuItem(Separator:=True))
            End If
            items.Add(ContextItem("&Undo", editable AndAlso view.CanUndo, Sub() Me.Post(AddressOf view.Undo)))
            items.Add(ContextItem("&Redo", editable AndAlso view.CanRedo, Sub() Me.Post(AddressOf view.Redo)))
            items.Add(New MenuItem(Separator:=True))
            items.Add(ContextItem("Cu&t       Shift+Del", editable AndAlso view.HasTextSelection, Sub() Me.Post(Sub() view.Edit(AddressOf view.CutSelectedText))))
            items.Add(ContextItem("&Copy       Ctrl+Ins", view.HasTextSelection, Sub() Me.Post(AddressOf view.CopySelectedText)))
            items.Add(ContextItem("&Paste     Shift+Ins", editable, Sub() Me.Post(Sub() view.Edit(AddressOf view.PasteFromClipboard))))
            items.Add(ContextItem("Select A&ll", view.Buffer.Text.Length > 0, Sub() Me.Post(AddressOf view.SelectAll)))

            ' the menu starts below the pointer: the press that opened it must not land on its first command
            Dim menu As New Menu With {.DropDownMenu = True, .Left = x - 1, .Top = y}
            menu.SetMenuItems(items.ToArray())
            menu.Layout()
            menu.Activate(Me, view)
        End Sub

        Private Sub ClearSource()
            _sourceBuffer.Text = ""
            _sourceView.MoveCursor(0, 0)
            Me.Invalidate()
        End Sub

        ''' <summary>The file that was loaded last is left out of the conversions of folders from now on.</summary>
        Private Sub IgnoreLastFile()
            Dim file As String = _state.Recent.FirstOrDefault()
            If String.IsNullOrEmpty(file) Then
                Return
            End If
            _settings.IgnoredFiles.Add(file)
            TuiSettingsStore.SaveSettings(_settings)
            Me.SetStatus($"{Path.GetFileName(file)} is left out of folder conversions.")
        End Sub

        ''' <summary>Compiles the Visual Basic of the window and lists what the compiler says.</summary>
        Private Sub CompileOutput()
            Dim code As String = _convertedBuffer.Text
            Dim result As ConversionResult = _session.ResultOfConversion
            If String.IsNullOrWhiteSpace(code) Then
                Return
            End If
            If result Is Nothing Then
                Me.SetStatus("Convert some C# first, there is nothing to compile.")
                Return
            End If
            Me.SetStatus("Compiling...")
            Dim symbols As New List(Of KeyValuePair(Of String, Object)) From {New KeyValuePair(Of String, Object)(_settings.Framework, True)}
            Task.Run(Sub()
                         Dim lines As New List(Of String)
                         Dim marks As New List(Of (Row As Integer, Column As Integer, Length As Integer))
                         Try
                             CompileVisualBasicString(code, symbols, DiagnosticSeverity.Error, result)
                             For Each diagnostic As Diagnostic In result.GetFilteredListOfFailures()
                                 marks.Add(ErrorMark(diagnostic))
                                 lines.Add($"{diagnostic.Id} Line = {diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1} {diagnostic.GetMessage()}")
                             Next
                         Catch ex As Exception When TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is OperationCanceledException
                             lines.Add($"The code could not be checked: {ex.Message}")
                         End Try
                         Me.Post(Sub()
                                     _convertedMarks = marks
                                     Me.ScheduleColorizing(_convertedBuffer, Microsoft.CodeAnalysis.LanguageNames.VisualBasic)
                                     _errorBuffer.Text = String.Join(vbLf, lines)
                                     _errorView.MoveCursor(0, 0)
                                     _errorPane.Title = If(lines.Count > 0, $"Errors ({lines.Count})", "Errors")
                                     Me.SetStatus(If(lines.Count = 0, "Compiled with no errors.", $"Compiled with {lines.Count} {If(lines.Count = 1, "error", "errors")}."))
                                     Me.Invalidate()
                                 End Sub)
                     End Sub)
        End Sub

        Private Sub ShowSaveConverted()
            Dim name As String = If(String.IsNullOrEmpty(_state.LastFile), "Converted.vb", Path.ChangeExtension(Path.GetFileName(_state.LastFile), "vb"))
            Dim dialog As New FileDialog With {.Title = "Save Visual Basic", .Mode = FileDialogMode.Save, .Pattern = "*.vb", .DefaultExtension = ".vb", .SuggestedName = name}
            dialog.Show(Me, Me.StartDirectory(), Sub(path As String)
                                                    Try
                                                        File.WriteAllText(path, _convertedBuffer.Text)
                                                        Me.SetStatus($"Saved {path}")
                                                    Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                                                        Me.ShowMessage("Save As", ex.Message)
                                                    End Try
                                                End Sub)
        End Sub

    End Class

End Namespace
