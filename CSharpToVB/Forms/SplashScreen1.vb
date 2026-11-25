' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public NotInheritable Class SplashScreen1

    Private Sub SplashScreen1_Load(sender As Object, e As EventArgs) Handles Me.Load
        'Set up the dialog text at runtime according to the application's assembly information.

        Me.ApplicationTitle.Text = If(String.IsNullOrWhiteSpace(My.Application.Info.Title), IO.Path.GetFileNameWithoutExtension(My.Application.Info.AssemblyName), My.Application.Info.Title)

        ' Same format as the About box.
        Me.Version.Text = $"Version {My.Application.Info.Version}"

        ' The background art is a screenshot of the light UI; use the dark version in dark mode.
        If Application.IsDarkModeEnabled Then
            Me.MainLayoutPanel.BackgroundImage = My.Resources.Resources.SplashScreenDark
        End If
    End Sub

End Class
