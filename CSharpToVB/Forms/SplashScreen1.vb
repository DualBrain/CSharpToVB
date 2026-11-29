' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public NotInheritable Class SplashScreen1

    Private Sub SplashScreen1_Load(sender As Object, e As EventArgs) Handles Me.Load
        'Set up the dialog text at runtime according to the application's assembly information.

        Me.ApplicationTitle.Text = If(String.IsNullOrWhiteSpace(My.Application.Info.Title), IO.Path.GetFileNameWithoutExtension(My.Application.Info.AssemblyName), My.Application.Info.Title)

        ' Same format as the About box.
        Me.Version.Text = $"Version {DisplayVersion(My.Application.Info.Version)}"

        Me.LogoPictureBox.Image = My.Resources.Resources.AppIcon
        Me.ApplicationTitle.ForeColor = SystemColors.ControlText
        Me.Version.ForeColor = SystemColors.GrayText

        ' the name and the version, as a block, level with the middle of the icon
        Dim gap As Integer = Me.LogicalToDeviceUnits(4)
        Dim blockHeight As Integer = Me.ApplicationTitle.Height + gap + Me.Version.Height
        Dim top As Integer = Me.LogoPictureBox.Top + (Me.LogoPictureBox.Height - blockHeight) \ 2
        Me.ApplicationTitle.Top = top
        Me.Version.Top = Me.ApplicationTitle.Bottom + gap
        Me.Version.Left = Me.ApplicationTitle.Left + Me.LogicalToDeviceUnits(2)

        ' shown by the menu for testing: it stays until it is clicked or Escape is pressed
        If Me.Modal Then
            Me.KeyPreview = True
            AddHandler Me.Click, AddressOf Me.CloseSplash
            For Each child As Control In Me.Controls
                AddHandler child.Click, AddressOf Me.CloseSplash
            Next
        End If
    End Sub

    Private Sub CloseSplash(sender As Object, e As EventArgs)
        Me.Close()
    End Sub

    Private Sub SplashScreen1_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If Me.Modal AndAlso e.KeyCode = Keys.Escape Then
            Me.Close()
        End If
    End Sub

End Class
