' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' The questions of a conversion as dialogs of the screen. The conversion asks from its own thread: the dialog is shown on the thread of the screen and
    ''' the conversion waits for the answer. Asked on the thread of the screen itself nothing can wait, so the answer that stops what is asked is given.
    ''' </summary>
    Friend NotInheritable Class TuiPrompts
        Implements IConversionPrompts

        Private ReadOnly _screen As MainScreen

        Friend Sub New(screen As MainScreen)
            _screen = screen
        End Sub

        Public Function Ask(message As String, title As String, buttons As PromptButtons, icon As PromptIcon) As PromptAnswer Implements IConversionPrompts.Ask
            Dim cancelled As PromptAnswer = If(buttons = PromptButtons.Ok, PromptAnswer.Ok, If(buttons = PromptButtons.YesNo, PromptAnswer.No, PromptAnswer.Cancel))
            Dim answer As PromptAnswer = cancelled
            If UiThread.IsUiThread Then
                ShowAsk(message, title, buttons, Nothing)
                Return answer
            End If
            Using done As New ManualResetEventSlim(False)
                _screen.Post(Sub()
                                 _screen.PutAwayProgress()
                                 ShowAsk(message, title, buttons, Sub(chosen As PromptAnswer)
                                                                      answer = chosen
                                                                      _screen.BringBackProgress()
                                                                      done.Set()
                                                                  End Sub)
                             End Sub)
                done.Wait()
            End Using
            Return answer
        End Function

        Public Function Choose(prompt As String, title As String, options As IReadOnlyList(Of String)) As String Implements IConversionPrompts.Choose
            Dim chosen As String = Nothing
            If UiThread.IsUiThread Then
                Return Nothing
            End If
            Using done As New ManualResetEventSlim(False)
                _screen.Post(Sub()
                                 _screen.PutAwayProgress()
                                 ShowChoose(prompt, title, options, Sub(picked As String)
                                                                        chosen = picked
                                                                        _screen.BringBackProgress()
                                                                        done.Set()
                                                                    End Sub)
                             End Sub)
                done.Wait()
            End Using
            Return chosen
        End Function

        Private Sub ShowAsk(message As String, title As String, buttons As PromptButtons, onAnswer As Action(Of PromptAnswer))
            Dim dialog As New FormDialog With {.Title = If(title, "C# to Visual Basic"), .Size = FormDialogSize.Medium, .TopPadding = 1, .BottomPadding = 0}
            For Each line As String In Wrap(message, MaximumTextWidth())
                dialog.AddText(line, centered:=False)
            Next
            Dim answer As Action(Of PromptAnswer) = Sub(a As PromptAnswer) onAnswer?.Invoke(a)
            Select Case buttons
                Case PromptButtons.Ok
                    dialog.AddButton("< OK >", "O"c, Sub() answer(PromptAnswer.Ok), isDefault:=True, isCancel:=True)
                Case PromptButtons.YesNo
                    dialog.AddButton("< Yes >", "Y"c, Sub() answer(PromptAnswer.Yes), isDefault:=True)
                    dialog.AddButton("< No >", "N"c, Sub() answer(PromptAnswer.No), isCancel:=True)
                Case Else
                    dialog.AddButton("< Yes >", "Y"c, Sub() answer(PromptAnswer.Yes), isDefault:=True)
                    dialog.AddButton("< No >", "N"c, Sub() answer(PromptAnswer.No))
                    dialog.AddButton("< Cancel >", "C"c, Sub() answer(PromptAnswer.Cancel), isCancel:=True)
            End Select
            dialog.Show(_screen)
        End Sub

        Private Sub ShowChoose(prompt As String, title As String, options As IReadOnlyList(Of String), onPicked As Action(Of String))
            Dim dialog As New FormDialog With {.Title = If(title, "C# to Visual Basic"), .Size = FormDialogSize.Wide, .TopPadding = 1, .BottomPadding = 0}
            For Each line As String In Wrap(prompt, MaximumTextWidth())
                dialog.AddText(line, centered:=False)
            Next
            Dim list As FormDialog.ListPart = dialog.AddList(options)
            list.BaseRows = Math.Min(Math.Max(options.Count, 3), 8) + 2
            list.GrowsWithWindow = False
            list.FullWidth = True
            dialog.AddButton("< OK >", "O"c, Sub() onPicked(list.SelectedText), isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, Sub() onPicked(Nothing), isCancel:=True)
            dialog.Show(_screen)
        End Sub

        Private Function MaximumTextWidth() As Integer
            Return Math.Max(30, Math.Min(_screen.Width - 12, 74))
        End Function

        ''' <summary>The text broken into lines of at most <paramref name="width"/> characters, at the spaces where there are any.</summary>
        Friend Shared Function Wrap(text As String, width As Integer) As List(Of String)
            Dim lines As New List(Of String)
            For Each paragraph As String In If(text, "").Replace(vbCrLf, vbLf).Split(ControlChars.Lf)
                Dim line As String = ""
                For Each word As String In paragraph.Split(" "c)
                    Dim candidate As String = If(line.Length = 0, word, line & " " & word)
                    If candidate.Length <= width OrElse line.Length = 0 Then
                        line = candidate
                        While line.Length > width
                            lines.Add(line.Substring(0, width))
                            line = line.Substring(width)
                        End While
                    Else
                        lines.Add(line)
                        line = word
                    End If
                Next
                lines.Add(line)
            Next
            Return lines
        End Function

    End Class

End Namespace
