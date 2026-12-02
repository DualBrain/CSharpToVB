' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.IO.Compression
Imports System.Text.RegularExpressions

''' <summary>What to do with a target folder that already has files in it.</summary>
Public Enum ExistingTargetAction
    ''' <summary>Move the old contents to the Recycle Bin on Windows, stop on any other system.</summary>
    [Default]
    Prompt
    Abort
    Overwrite
    RecycleBin
    BackupFolder
    BackupFolderReplace
    ZipBackup
    Delete
End Enum

''' <summary>
''' Deals with a target folder that is not empty before the converted files are written to it: the choice is the user's, the setting says which,
''' and what was done is told in the report.
''' </summary>
Friend Module ExistingTargetUtilities

    Private ReadOnly s_backupName As New Regex("-bak( \(\d+\))?(\.zip)?$", RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)

    Private Const BackupFolderLabel As String = "Keep the old folder as a backup folder (-bak)"
    Private Const BackupReplaceLabel As String = "Keep the old folder as the backup folder (-bak), replacing the earlier one"
    Private Const ZipLabel As String = "Keep the old contents as a backup zip (-bak.zip)"
    Private Const RecycleLabel As String = "Move the old contents to the Recycle Bin"
    Private Const OverwriteLabel As String = "Keep what is there: only files with the same name are replaced"
    Private Const DeleteLabel As String = "Delete the old contents for good"
    Private Const StopLabel As String = "Stop, change nothing"

    ''' <summary>The action a setting value names; an empty or unknown value is the default.</summary>
    Friend Function ParseAction(value As String) As ExistingTargetAction
        Dim action As ExistingTargetAction
        If Not String.IsNullOrWhiteSpace(value) AndAlso [Enum].TryParse(value.Trim(), ignoreCase:=True, action) AndAlso [Enum].IsDefined(action) Then
            Return action
        End If
        Return ExistingTargetAction.Default
    End Function

    ''' <summary>The action that is carried out: on Windows the default is the Recycle Bin, elsewhere it is to stop, as there is no Recycle Bin.</summary>
    Friend Function Resolve(action As ExistingTargetAction) As ExistingTargetAction
        If action = ExistingTargetAction.Default Then
            Return If(OperatingSystem.IsWindows(), ExistingTargetAction.RecycleBin, ExistingTargetAction.Abort)
        End If
        Return action
    End Function

    ''' <summary>Whether a folder or zip is a backup that this makes, so that a conversion does not take it for source.</summary>
    Friend Function IsBackupName(name As String) As Boolean
        Return Not String.IsNullOrEmpty(name) AndAlso name.Contains("_vb-bak", StringComparison.OrdinalIgnoreCase) AndAlso s_backupName.IsMatch(name)
    End Function

    ''' <summary>The first free name: <c>-bak</c>, then <c>-bak (2)</c>, <c>-bak (3)</c>...</summary>
    Friend Function NextBackupPath(folder As String, extension As String) As String
        Dim basePath As String = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & "-bak"
        Dim candidate As String = basePath & extension
        Dim number As Integer = 2
        While Directory.Exists(candidate) OrElse File.Exists(candidate)
            candidate = $"{basePath} ({number}){extension}"
            number += 1
        End While
        Return candidate
    End Function

    ''' <summary>
    ''' What is to be done with the old contents, as the setting says or as the user chooses when it says to ask. Nothing when the conversion is not to go on,
    ''' the user is told why when it was not the user who stopped it.
    ''' </summary>
    ''' <param name="alreadyAsked">The user has already said to replace what is there, so that Prompt is not asked again.</param>
    Friend Function DecideAction(folder As String, Optional alreadyAsked As Boolean = False) As ExistingTargetAction?
        Dim action As ExistingTargetAction = Resolve(ParseAction(CurrentSettings.ExistingTargetAction))
        Dim fromList As Boolean = False
        If action = ExistingTargetAction.Prompt Then
            action = If(alreadyAsked, Resolve(ExistingTargetAction.Default), AskWhichAction(folder))
            fromList = Not alreadyAsked
            If action = ExistingTargetAction.Default Then
                Return Nothing
            End If
        End If
        If action = ExistingTargetAction.Abort Then
            Dim why As String = If(OperatingSystem.IsWindows(), "", " There is no Recycle Bin on this system to move the old contents to, so nothing is changed.")
            CurrentPrompts.Ask($"{folder} already has files in it, and the converted files are not written there.{why} Choose what to do with an existing folder (the backup folder, the backup zip, overwrite or delete) to go on.", "Target folder exists", PromptButtons.Ok, PromptIcon.Information)
            Return Nothing
        End If
        If action = ExistingTargetAction.RecycleBin AndAlso Not OperatingSystem.IsWindows() Then
            CurrentPrompts.Ask($"{folder} already has files in it. The Recycle Bin is only on Windows, so nothing is changed. Choose a backup folder, a backup zip, overwrite or delete instead.", "Target folder exists", PromptButtons.Ok, PromptIcon.Information)
            Return Nothing
        End If
        ' the Recycle Bin is not a choice, only to be confirmed (what is chosen from the list has been confirmed by choosing it)
        If action = ExistingTargetAction.RecycleBin AndAlso Not fromList Then
            If CurrentPrompts.Ask($"{folder} already has files in it.{Environment.NewLine}{Environment.NewLine}Do you want to continue? What is there now will be moved to the Recycle Bin, and the converted files are written to the folder.", "Target folder exists", PromptButtons.YesNo, PromptIcon.Question) <> PromptAnswer.Yes Then
                Return Nothing
            End If
        End If
        Return action
    End Function

    ''' <summary>
    ''' Does what the setting says with the old contents of <paramref name="folder"/>.
    ''' </summary>
    ''' <param name="alreadyAsked">The user has already said to replace what is there, so that Prompt is not asked again.</param>
    ''' <returns>False when the conversion is not to go on, the folder is then as it was.</returns>
    Friend Function ApplyExistingTargetAction(mainForm As IConversionHost, folder As String, Optional alreadyAsked As Boolean = False) As Boolean
        mainForm.Session.TargetNote = Nothing
        If Not Directory.Exists(folder) OrElse Not Directory.EnumerateFileSystemEntries(folder).Any() Then
            Return True
        End If
        Dim chosen As ExistingTargetAction? = mainForm.Session.TargetActionOverride
        mainForm.Session.TargetActionOverride = Nothing
        Dim decided As ExistingTargetAction? = If(chosen, DecideAction(folder, alreadyAsked))
        If decided Is Nothing Then
            Return False
        End If
        Dim action As ExistingTargetAction = decided.Value
        Try
            Select Case action
                Case ExistingTargetAction.Overwrite
                    Return True
                Case ExistingTargetAction.Abort
                    Return False
                Case ExistingTargetAction.RecycleBin
                    SendContentsToRecycleBin(folder)
                    mainForm.Session.TargetNote = "What was in the target folder before was moved to the Recycle Bin."
                Case ExistingTargetAction.BackupFolder, ExistingTargetAction.BackupFolderReplace
                    Dim backup As String = If(action = ExistingTargetAction.BackupFolder, NextBackupPath(folder, ""), folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) & "-bak")
                    If action = ExistingTargetAction.BackupFolderReplace AndAlso Directory.Exists(backup) Then
                        If CurrentPrompts.Ask($"{backup} is the backup of an earlier conversion. Replace it with the folder that is there now?", "Replace the backup", PromptButtons.YesNo, PromptIcon.Question) <> PromptAnswer.Yes Then
                            Return False
                        End If
                        Directory.Delete(backup, recursive:=True)
                    End If
                    Directory.Move(folder, backup)
                    Directory.CreateDirectory(folder)
                    mainForm.Session.TargetNote = $"What was in the target folder before was kept in the folder `{backup}`."
                Case ExistingTargetAction.ZipBackup
                    Dim zip As String = NextBackupPath(folder, ".zip")
                    ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.Optimal, includeBaseDirectory:=False)
                    DeleteContents(folder)
                    mainForm.Session.TargetNote = $"What was in the target folder before was kept in the zip `{zip}`."
                Case ExistingTargetAction.Delete
                    If CurrentPrompts.Ask($"Delete what is in {folder} for good? It can't be brought back.", "Delete the old contents", PromptButtons.YesNo, PromptIcon.Error) <> PromptAnswer.Yes Then
                        Return False
                    End If
                    DeleteContents(folder)
                    mainForm.Session.TargetNote = "What was in the target folder before was deleted."
            End Select
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is InvalidDataException
            CurrentPrompts.Ask($"What is in {folder} could not be moved out of the way, so the conversion does not go on:{Environment.NewLine}{ex.Message}", "Target folder exists", PromptButtons.Ok, PromptIcon.Error)
            Return False
        End Try
        Return True
    End Function

    Private Function AskWhichAction(folder As String) As ExistingTargetAction
        Dim labels As New List(Of String) From {BackupFolderLabel, BackupReplaceLabel, ZipLabel}
        If OperatingSystem.IsWindows() Then
            labels.Add(RecycleLabel)
        End If
        labels.AddRange({OverwriteLabel, DeleteLabel, StopLabel})
        Dim chosen As String = CurrentPrompts.Choose($"{folder} already has files in it.", "Convert C# to Visual Basic", labels)
        Select Case chosen
            Case BackupFolderLabel
                Return ExistingTargetAction.BackupFolder
            Case BackupReplaceLabel
                Return ExistingTargetAction.BackupFolderReplace
            Case ZipLabel
                Return ExistingTargetAction.ZipBackup
            Case RecycleLabel
                Return ExistingTargetAction.RecycleBin
            Case OverwriteLabel
                Return ExistingTargetAction.Overwrite
            Case DeleteLabel
                Return ExistingTargetAction.Delete
            Case Else
                Return ExistingTargetAction.Default
        End Select
    End Function

    ''' <summary>Sends everything in a folder to the Recycle Bin, the folder itself stays.</summary>
    Private Sub SendContentsToRecycleBin(folder As String)
        For Each entry As String In Directory.EnumerateFileSystemEntries(folder).ToList()
            If Directory.Exists(entry) Then
                FileIO.FileSystem.DeleteDirectory(entry, FileIO.UIOption.OnlyErrorDialogs, FileIO.RecycleOption.SendToRecycleBin)
            Else
                FileIO.FileSystem.DeleteFile(entry, FileIO.UIOption.OnlyErrorDialogs, FileIO.RecycleOption.SendToRecycleBin)
            End If
        Next
    End Sub

    Private Sub DeleteContents(folder As String)
        For Each entry As String In Directory.EnumerateFileSystemEntries(folder).ToList()
            If Directory.Exists(entry) Then
                Directory.Delete(entry, recursive:=True)
            Else
                File.Delete(entry)
            End If
        Next
    End Sub

End Module
