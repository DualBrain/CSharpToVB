' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO

Imports Microsoft.VisualBasic.ApplicationServices

Imports Microsoft.VisualBasic.Devices

' ReSharper disable once CheckNamespace
Namespace My

    ' The following events are available for MyApplication:
    ' Startup: Raised when the application starts, before the startup form is created.
    ' Shutdown: Raised after all application forms are closed.  This event is not raised if the application terminates abnormally.
    ' UnhandledException: Raised if the application encounters an unhandled exception.
    ' StartupNextInstance: Raised when launching a single-instance application and the application is already active.
    ' NetworkAvailabilityChanged: Raised when the network connection is connected or disconnected.

    Partial Friend Class MyApplication

        Private Sub MyApplication_Startup(sender As Object, e As StartupEventArgs) Handles Me.Startup
            ' the conversion of folders, zips, projects and solutions takes its settings and its questions from the app
            ' the command line: the options that are the settings of a conversion apply to this run only, and an input is opened once the window is up
            Dim options As CliOptions = CliOptions.Parse(e.CommandLine.ToArray())
            If options.Error IsNot Nothing Then
                MessageBox.Show(options.Error, "Convert C# to Visual Basic", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                e.Cancel = True
                Return
            End If
            CliOptions.Startup = options
            ConversionContext.DefaultSettings = New AppConversionSettings
            ConversionContext.DefaultPrompts = New AppConversionPrompts
        End Sub

        Private Sub MyApplication_NetworkAvailabilityChanged(sender As Object, e As NetworkAvailableEventArgs) Handles Me.NetworkAvailabilityChanged
            ' My.Forms.Form1.SetConnectionStatus(e.IsNetworkAvailable)
        End Sub

        Private Sub MyApplication_Shutdown(sender As Object, e As EventArgs) Handles Me.Shutdown
            ' My.Application.Log.WriteEntry("Application Shut Down.")
        End Sub

        Private Sub MyApplication_StartupNextInstance(sender As Object, e As StartupNextInstanceEventArgs) Handles Me.StartupNextInstance
            ' a second start brings the window forward, and opens the input it was given
            Dim options As CliOptions = CliOptions.Parse(e.CommandLine.ToArray())
            If options.Error IsNot Nothing Then
                MessageBox.Show(options.Error, "Convert C# to Visual Basic", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)
                Return
            End If
            If TypeOf Me.MainForm Is Form1 Then
                DirectCast(Me.MainForm, Form1).TakeInput(options)
            End If
        End Sub

        Private Sub MyApplication_UnhandledException(sender As Object, e As UnhandledExceptionEventArgs) Handles Me.UnhandledException
            ' Without this the app just disappears; record what happened and tell the user.
            Dim details As String = e.Exception.ToString()
            Try
                Dim logPath As String = Path.Combine(Path.GetTempPath(), "CSharpToVB-crash.log")
                File.AppendAllText(logPath, $"{Date.Now:u}{vbCrLf}{details}{vbCrLf}{vbCrLf}")
                details &= $"{vbCrLf}{vbCrLf}Logged to {logPath}"
            Catch ex As Exception
                ' Nothing more can be done if the log can't be written.
            End Try
            ThemedMsgBox(details, MsgBoxStyle.OkOnly Or MsgBoxStyle.Critical, "Unhandled error")
        End Sub

        ''' <summary>
        ''' Opt in to WinForms' built-in dark mode (experimental API, WFO5001): follow the Windows app color setting.
        ''' </summary>
        Private Sub MyApplication_ApplyApplicationDefaults(sender As Object, e As ApplyApplicationDefaultsEventArgs) Handles Me.ApplyApplicationDefaults
            e.ColorMode = SystemColorMode.System
        End Sub

#If NET5_0 And Not NET6_0 Then

        Private Sub MyApplication_ApplyHighDpiMode(sender As Object, e As ApplyHighDpiModeEventArgs) Handles Me.ApplyHighDpiMode
            e.HighDpiMode = HighDpiMode.PerMonitorV2
        End Sub

#End If
    End Class

End Namespace
