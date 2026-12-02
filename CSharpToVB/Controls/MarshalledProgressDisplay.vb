' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ProgressReportLibrary

''' <summary>
''' The progress display of the window as the conversion thread uses it: what changes is done on the thread of the window, in the order it was
''' reported; Begin and Finish wait, so that <see cref="IsBusy"/> is right when they return.
''' </summary>
Friend NotInheritable Class MarshalledProgressDisplay
    Implements IProgressDisplay

    Private ReadOnly _panel As IProgressDisplay

    Friend Sub New(panel As IProgressDisplay)
        _panel = panel
    End Sub

    Public ReadOnly Property IsBusy As Boolean Implements IProgressDisplay.IsBusy
        Get
            Return UiThread.Run(Function() _panel.IsBusy)
        End Get
    End Property

    Public ReadOnly Property ProgressText As String Implements IProgressDisplay.ProgressText
        Get
            Return UiThread.Run(Function() _panel.ProgressText)
        End Get
    End Property

    Public Property Title As String Implements IProgressDisplay.Title
        Get
            Return UiThread.Run(Function() _panel.Title)
        End Get
        Set(value As String)
            UiThread.Post(Sub() _panel.Title = value)
        End Set
    End Property

    Public Sub Begin() Implements IProgressDisplay.Begin
        UiThread.Run(Sub() _panel.Begin())
    End Sub

    Public Sub Finish() Implements IProgressDisplay.Finish
        UiThread.Run(Sub() _panel.Finish())
    End Sub

    Public Sub SetPass(current As Integer, total As Integer) Implements IProgressDisplay.SetPass
        UiThread.Post(Sub() _panel.SetPass(current, total))
    End Sub

    Public Sub SetStatus(text As String) Implements IProgressDisplay.SetStatus
        UiThread.Post(Sub() _panel.SetStatus(text))
    End Sub

    Public Sub SetOverall(current As Long, maximum As Long, description As String) Implements IProgressDisplay.SetOverall
        UiThread.Post(Sub() _panel.SetOverall(current, maximum, description))
    End Sub

    Public Sub ReportStep(report As ProgressReport) Implements IProgressDisplay.ReportStep
        UiThread.Post(Sub() _panel.ReportStep(report))
    End Sub

    Public Sub SetIndeterminate() Implements IProgressDisplay.SetIndeterminate
        UiThread.Post(Sub() _panel.SetIndeterminate())
    End Sub

End Class
