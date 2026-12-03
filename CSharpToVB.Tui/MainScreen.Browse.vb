' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' One dialog to choose a folder, laid out like the Open dialog of QuickBASIC: the folder is typed in the box at the top, which starts with the default one,
    ''' the folder that is listed is under it, and the Dirs/Drives list goes into a folder (Enter or a double click) and sets the box to it.
    ''' </summary>
    Partial Friend NotInheritable Class MainScreen

        Private _lastBrowsed As String

        ''' <summary>
        ''' Asks for a folder on the conversion thread, which waits until the dialog is answered. Nothing when it is canceled.
        ''' </summary>
        Friend Function PickFolder(title As String, label As String, initial As String, mustExist As Boolean) As String
            Dim result As String = Nothing
            Using done As New ManualResetEventSlim(False)
                Me.Post(Sub() Me.ShowFolderPicker(title, label, initial, mustExist, Sub(folder As String)
                                                                                         result = folder
                                                                                         done.Set()
                                                                                     End Sub, Sub() done.Set()))
                done.Wait()
            End Using
            Return result
        End Function

        Private Shared Function FirstExistingFolder(path As String) As String
            Try
                Dim folder As String = If(String.IsNullOrWhiteSpace(path), "", System.IO.Path.GetFullPath(path.Trim().Trim(ControlChars.Quote)))
                Do While folder.Length > 0 AndAlso Not Directory.Exists(folder)
                    folder = System.IO.Path.GetDirectoryName(folder)
                    If folder Is Nothing Then
                        Exit Do
                    End If
                Loop
                If Not String.IsNullOrEmpty(folder) Then
                    Return folder
                End If
            Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException OrElse TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                ' not a path: the folder the program is in is where it starts
            End Try
            Return Environment.CurrentDirectory
        End Function

        ''' <summary>The folders to go into from a folder: ".." first, then its folders; the drives when the folder is "" (Windows, above the drives).</summary>
        Private Shared Function FolderEntries(current As String) As List(Of String)
            Dim entries As New List(Of String)
            If current.Length = 0 Then
                For Each drive As DriveInfo In DriveInfo.GetDrives()
                    entries.Add(drive.Name)
                Next
                Return entries
            End If
            If System.IO.Path.GetDirectoryName(current) IsNot Nothing OrElse OperatingSystem.IsWindows() Then
                entries.Add("..")
            End If
            Try
                For Each folder As String In Directory.EnumerateDirectories(current).OrderBy(Function(f As String) f, StringComparer.OrdinalIgnoreCase)
                    entries.Add(System.IO.Path.GetFileName(folder))
                Next
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                ' a folder that can't be read has nothing to go into
            End Try
            Return entries
        End Function

        ''' <summary>Where an entry of the list goes from a folder: up, into a folder, or into a drive.</summary>
        Private Shared Function NextFolder(current As String, picked As String) As String
            If picked Is Nothing Then
                Return current
            End If
            If current.Length = 0 Then
                Return picked
            End If
            If picked = ".." Then
                Return If(System.IO.Path.GetDirectoryName(current), "")
            End If
            Return System.IO.Path.Combine(current, picked)
        End Function

        Private Sub ShowFolderPicker(title As String, label As String, initial As String, mustExist As Boolean, onSelected As Action(Of String), onCanceled As Action)
            Dim start As String = If(String.IsNullOrWhiteSpace(initial), If(_lastBrowsed, Environment.CurrentDirectory), initial)
            Dim current As String = FirstExistingFolder(start)
            Dim width As Integer = Math.Max(30, Math.Min(Me.Width - 14, 76))

            Dim dialog As New FormDialog With {.Title = title, .Size = FormDialogSize.Large, .TopPadding = 0, .BottomPadding = 1}
            Dim input As FormDialog.InputPart = dialog.AddInput(label, start)
            Dim where As FormDialog.TextPart = dialog.AddText("", centered:=False)
            dialog.AddText("Dirs/Drives", centered:=True)
            Dim list As FormDialog.ListPart = dialog.AddList(FolderEntries(current))
            list.BaseRows = Math.Max(6, Math.Min(12, Me.Height - 14))
            list.GrowsWithWindow = False
            list.FullWidth = True

            Dim show As Action = Sub()
                                     Dim text As String = If(current.Length = 0, "(drives)", current)
                                     If text.Length > width Then
                                         text = "..." & text.Substring(text.Length - (width - 3))
                                     End If
                                     where.Text = text
                                 End Sub
            show()

            ' Enter or a double click goes into the folder, and the box says which folder that is
            list.Activated = Sub()
                                 Dim target As String = NextFolder(current, list.SelectedText)
                                 If target Is Nothing OrElse (target.Length > 0 AndAlso Not Directory.Exists(target)) Then
                                     Return
                                 End If
                                 current = target
                                 list.SetItems(FolderEntries(current))
                                 If current.Length > 0 Then
                                     input.Text = current
                                     input.TextSelected = False
                                 End If
                                 show()
                             End Sub

            dialog.AddButton("< OK >", "O"c, Sub()
                                                 Dim folder As String = System.IO.Path.GetFullPath(input.Text.Trim().Trim(ControlChars.Quote))
                                                 _lastBrowsed = folder
                                                 onSelected(folder)
                                             End Sub,
                             Function()
                                 If String.IsNullOrWhiteSpace(input.Text) Then
                                     dialog.Message = "A folder is needed"
                                     Return False
                                 End If
                                 Try
                                     Dim folder As String = System.IO.Path.GetFullPath(input.Text.Trim().Trim(ControlChars.Quote))
                                     If mustExist AndAlso Not Directory.Exists(folder) Then
                                         dialog.Message = "That folder was not found"
                                         Return False
                                     End If
                                 Catch ex As Exception When TypeOf ex Is ArgumentException OrElse TypeOf ex Is NotSupportedException OrElse TypeOf ex Is IOException
                                     dialog.Message = "That is not a folder name"
                                     Return False
                                 End Try
                                 Return True
                             End Function, isDefault:=True)
            dialog.AddButton("< Cancel >", "C"c, onCanceled, isCancel:=True)
            dialog.Show(Me)
        End Sub

    End Class

End Namespace
