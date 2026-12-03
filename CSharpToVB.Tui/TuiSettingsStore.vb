' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' What the terminal front end keeps between runs: the conversion settings (the same ones the window has in its user settings) and the folders it
    ''' was last used with. They are JSON files in the application data folder of the user.
    ''' </summary>
    Friend NotInheritable Class TuiSettingsStore

        Private Shared ReadOnly s_options As New JsonSerializerOptions With {
            .WriteIndented = True,
            .PreferredObjectCreationHandling = System.Text.Json.Serialization.JsonObjectCreationHandling.Populate}

        Friend Shared ReadOnly Property Folder As String
            Get
                Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CSharpToVB")
            End Get
        End Property

        Private Shared ReadOnly Property SettingsPath As String
            Get
                Return Path.Combine(Folder, "tui-settings.json")
            End Get
        End Property

        Private Shared ReadOnly Property StatePath As String
            Get
                Return Path.Combine(Folder, "tui-state.json")
            End Get
        End Property

        ''' <summary>The settings as they were saved, or the ones the converter starts with.</summary>
        Friend Shared Function LoadSettings() As PlainConversionSettings
            Try
                If File.Exists(SettingsPath) Then
                    Dim loaded As PlainConversionSettings = JsonSerializer.Deserialize(Of PlainConversionSettings)(File.ReadAllText(SettingsPath), s_options)
                    If loaded IsNot Nothing Then
                        Return loaded
                    End If
                End If
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is JsonException OrElse TypeOf ex Is UnauthorizedAccessException
                ' a damaged file: the converter starts with its own choices
            End Try
            Return New PlainConversionSettings
        End Function

        Friend Shared Sub SaveSettings(settings As PlainConversionSettings)
            Write(SettingsPath, JsonSerializer.Serialize(settings, s_options))
        End Sub

        Friend Shared Function LoadState() As TuiState
            Try
                If File.Exists(StatePath) Then
                    Dim loaded As TuiState = JsonSerializer.Deserialize(Of TuiState)(File.ReadAllText(StatePath), s_options)
                    If loaded IsNot Nothing Then
                        Return loaded
                    End If
                End If
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is JsonException OrElse TypeOf ex Is UnauthorizedAccessException
                ' a damaged file
            End Try
            Return New TuiState
        End Function

        Friend Shared Sub SaveState(state As TuiState)
            Write(StatePath, JsonSerializer.Serialize(state, s_options))
        End Sub

        Private Shared Sub Write(path As String, json As String)
            Try
                Directory.CreateDirectory(Folder)
                File.WriteAllText(path, json)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                ' the choices are only not kept
            End Try
        End Sub

    End Class

    ''' <summary>Where the front end was last used.</summary>
    Friend NotInheritable Class TuiState

        Public Property LastFolder As String

        Public Property LastTargetFolder As String

        Public Property LastFile As String

        Public Property Recent As New List(Of String)

        Friend Sub NoteRecent(path As String)
            Me.Recent.RemoveAll(Function(p As String) String.Equals(p, path, StringComparison.OrdinalIgnoreCase))
            Me.Recent.Insert(0, path)
            If Me.Recent.Count > 9 Then
                Me.Recent.RemoveRange(9, Me.Recent.Count - 9)
            End If
        End Sub

    End Class

End Namespace
