' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.VisualBasic.ApplicationServices

Public NotInheritable Class AboutBox1

    Private Const OriginalAuthor As String = "Paul M. Cohen"
    Private Const CurrentMaintainer As String = "Cory Smith"
    Private Const ProjectUrl As String = "https://github.com/DualBrain/CSharpToVB"
    Private Shared ReadOnly s_additionalContributors As String() = {"Joseph Musser"}

    Private Sub AboutBox1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        ' Set the title of the form.
        Dim applicationTitle As String = If(My.Application.Info.Title, IO.Path.GetFileNameWithoutExtension(My.Application.Info.AssemblyName))
        Me.Text = $"About {applicationTitle}"
        ' Initialize all of the text displayed on the About Box.

        Me.LabelProductName.Text = $"{My.Application.Info.ProductName}"
        Me.LabelVersion.Text = $"Version {My.Application.Info.Version}"

        Me.LabelCompanyName.Text = $"Initially created by {OriginalAuthor}"
        Me.LabelMaintainer.Text = $"Current maintainer: {CurrentMaintainer}"
        Me.LabelContributors.Text = $"Additional contributors: {String.Join(", ", s_additionalContributors)}"
        Me.LinkLabelProjectUrl.Text = ProjectUrl
        If Application.IsDarkModeEnabled Then
            ' The picture is a screenshot of the light UI; use the dark version (the same screenshot the splash screen uses).
            Me.LogoPictureBox.Image = My.Resources.Resources.SplashScreenDark
            ' The default link blue is hard to read on a dark background.
            Dim linkColor As Color = Color.FromArgb(&H6C, &HB6, &HFF)
            Me.LinkLabelProjectUrl.LinkColor = linkColor
            Me.LinkLabelProjectUrl.ActiveLinkColor = Color.FromArgb(&HA8, &HD4, &HFF)
            Me.LinkLabelProjectUrl.VisitedLinkColor = linkColor
        End If
        Dim codeConverterInfo As New AssemblyInfo(GetType(CodeWithOptions).Assembly)
        Dim objectPoolLibrary As New AssemblyInfo(GetType(ObjectPoolLibrary.ObjectPool(Of String)).Assembly)
        Dim progressReportLibrary As New AssemblyInfo(GetType(ProgressReportLibrary.ProgressReport).Assembly)
        Me.TextBoxDescription.Text = $"{My.Application.Info.Description}

{codeConverterInfo.ProductName} {codeConverterInfo.Version}
{objectPoolLibrary.ProductName} {objectPoolLibrary.Version}
{progressReportLibrary.ProductName} {progressReportLibrary.Version}"
    End Sub

    Private Sub LinkLabelProjectUrl_LinkClicked(sender As Object, e As LinkLabelLinkClickedEventArgs) Handles LinkLabelProjectUrl.LinkClicked
        Try
            Process.Start(New ProcessStartInfo(ProjectUrl) With {.UseShellExecute = True})
        Catch ex As Exception When TypeOf ex Is ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            ' No handler for the link; the address is still visible to copy.
        End Try
    End Sub

    Private Sub OKButton_Click(sender As Object, e As EventArgs) Handles OKButton.Click
        Me.Close()
    End Sub

End Class
