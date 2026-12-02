' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ProgressReportLibrary

''' <summary>
''' A panel that is shown in the center of the main window while a conversion is running.
''' It shows what the conversion is doing, how far along it is overall, how long it has taken,
''' and has a button to abort it.
''' </summary>
Public Class ProgressPanel
    Inherits Panel
    Implements IProgressDisplay

    ' The panel is only shown when the work lasts longer than this, so that quick work does not make it flash.
    Private Const ShowDelayMilliseconds As Integer = 400

    Private ReadOnly _titleLabel As New Label
    Private ReadOnly _statusLabel As New Label
    Private ReadOnly _passLabel As New Label
    Private _passText As String = ""
    Private ReadOnly _progressBar As New ProgressBar
    Private ReadOnly _detailLabel As New Label
    Private ReadOnly _elapsedLabel As New Label
    Private ReadOnly _abortButton As New Button
    Private ReadOnly _showTimer As New System.Windows.Forms.Timer
    Private ReadOnly _tickTimer As New System.Windows.Forms.Timer
    Private ReadOnly _stopwatch As New Stopwatch
    Private _fullStatus As String = ""
    Private _progressText As String = ""
    Private _hasOverallProgress As Boolean

    ''' <summary>
    ''' Raised when the user presses Abort.
    ''' </summary>
    Public Event AbortRequested As EventHandler

    ''' <summary>
    ''' Raised when the mouse enters the Abort button, so that the window can show the normal cursor over it.
    ''' </summary>
    Public Event AbortButtonEntered As EventHandler

    ''' <summary>
    ''' Raised when the mouse leaves the Abort button.
    ''' </summary>
    Public Event AbortButtonLeft As EventHandler

    Public Sub New()
        Me.Visible = False
        Me.BorderStyle = BorderStyle.FixedSingle
        Me.BackColor = SystemColors.Control
        Me.ForeColor = SystemColors.ControlText
        Me.Size = New Size(560, 190)
        Me.TabStop = False

        _titleLabel.Font = New Font("Segoe UI", 11.0!, FontStyle.Bold)
        _titleLabel.SetBounds(16, 14, 526, 24)
        _titleLabel.Text = "Working..."
        _titleLabel.UseMnemonic = False

        _statusLabel.SetBounds(16, 46, 526, 22)
        _statusLabel.UseMnemonic = False

        ' the pass of a file that is converted more than once, after the name of the file
        _passLabel.AutoSize = True
        _passLabel.ForeColor = SystemColors.HotTrack
        _passLabel.UseMnemonic = False
        _passLabel.Visible = False

        _progressBar.SetBounds(16, 76, 526, 22)
        _progressBar.Style = ProgressBarStyle.Marquee

        _detailLabel.SetBounds(16, 106, 300, 20)
        _detailLabel.UseMnemonic = False
        ' the elapsed time is at the right end, level with the right edge of the progress bar
        _elapsedLabel.SetBounds(326, 106, 216, 20)
        _elapsedLabel.TextAlign = ContentAlignment.TopRight
        _elapsedLabel.UseMnemonic = False

        _abortButton.SetBounds(442, 140, 100, 30)
        _abortButton.Text = "Abort"
        _abortButton.UseVisualStyleBackColor = True

        Me.Controls.AddRange({_titleLabel, _statusLabel, _passLabel, _progressBar, _detailLabel, _elapsedLabel, _abortButton})

        _showTimer.Interval = ShowDelayMilliseconds
        _tickTimer.Interval = 500
        AddHandler _showTimer.Tick, AddressOf Me.ShowTimer_Tick
        AddHandler _tickTimer.Tick, AddressOf Me.TickTimer_Tick
        AddHandler _abortButton.Click, AddressOf Me.AbortButton_Click
        AddHandler _abortButton.MouseEnter, Sub(sender As Object, e As EventArgs) RaiseEvent AbortButtonEntered(Me, e)
        AddHandler _abortButton.MouseLeave, Sub(sender As Object, e As EventArgs) RaiseEvent AbortButtonLeft(Me, e)
    End Sub

    ''' <summary>
    ''' True from <see cref="Begin"/> until <see cref="Finish"/>, whether or not the panel is showing yet.
    ''' </summary>
    <System.ComponentModel.Browsable(False)>
    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Public ReadOnly Property IsBusy As Boolean Implements IProgressDisplay.IsBusy

    ''' <summary>
    ''' The description of the last overall progress, for example "Processed 12 of 333 Files". It stays until the next <see cref="Begin"/>.
    ''' </summary>
    <System.ComponentModel.Browsable(False)>
    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Public ReadOnly Property ProgressText As String Implements IProgressDisplay.ProgressText
        Get
            Return _progressText
        End Get
    End Property

    ''' <summary>
    ''' What is being done, for example "Converting folder". Goes back to "Working..." when the work finishes.
    ''' </summary>
    <System.ComponentModel.Browsable(False)>
    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Public Property Title As String Implements IProgressDisplay.Title
        Get
            Return _titleLabel.Text
        End Get
        Set
            _titleLabel.Text = If(String.IsNullOrWhiteSpace(Value), "Working...", Value)
        End Set
    End Property

    ''' <summary>
    ''' Starts showing progress. The panel itself appears if the work is still going after a short delay.
    ''' </summary>
    Public Sub Begin() Implements IProgressDisplay.Begin
        _IsBusy = True
        _fullStatus = ""
        _passText = ""
        _progressText = ""
        _hasOverallProgress = False
        _statusLabel.Text = ""
        _detailLabel.Text = ""
        _elapsedLabel.Text = ""
        _abortButton.Text = "Abort"
        _abortButton.Enabled = True
        Me.SetIndeterminate()
        _stopwatch.Restart()
        _tickTimer.Start()
        _showTimer.Stop()
        _showTimer.Start()
    End Sub

    ''' <summary>
    ''' Stops showing progress and hides the panel.
    ''' </summary>
    Public Sub Finish() Implements IProgressDisplay.Finish
        _IsBusy = False
        _showTimer.Stop()
        _tickTimer.Stop()
        _stopwatch.Stop()
        Me.Visible = False
        Me.Title = ""
    End Sub

    ''' <summary>
    ''' Says what is being done right now, such as the file that is being converted.
    ''' </summary>
    ''' <summary>
    ''' Tells that the file is converted more than once, for example for each framework of a project: shows (pass 2 of 3)
    ''' after the name of the file. It goes away when the next file is shown.
    ''' </summary>
    Public Sub SetPass(current As Integer, total As Integer) Implements IProgressDisplay.SetPass
        _passText = If(total > 1, $"(pass {current} of {total})", "")
        Me.FitStatus()
    End Sub

    Public Sub SetStatus(text As String) Implements IProgressDisplay.SetStatus
        _passText = ""
        _fullStatus = If(text, "")
        Me.FitStatus()
    End Sub

    ''' <summary>
    ''' Sets the overall progress, for example 12 of 333 files.
    ''' </summary>
    ''' <param name="current">How much has been done.</param>
    ''' <param name="maximum">How much there is to do. When it is not more than zero, the progress is shown as indeterminate.</param>
    ''' <param name="description">Describes the amounts, for example "Processed 12 of 333 Files".</param>
    Public Sub SetOverall(current As Long, maximum As Long, description As String) Implements IProgressDisplay.SetOverall
        _hasOverallProgress = True
        Me.ShowAmount(current, maximum, description)
    End Sub

    ''' <summary>
    ''' Takes the progress of the conversion of one file. It only shows when there is no overall progress,
    ''' as with a snippet, because otherwise the overall progress is what matters.
    ''' </summary>
    Public Sub ReportStep(report As ProgressReport) Implements IProgressDisplay.ReportStep
        If Not _hasOverallProgress Then
            Me.ShowAmount(report.Current, report.Maximum, "")
        End If
    End Sub

    Private Sub ShowAmount(current As Long, maximum As Long, description As String)
        _progressText = If(description, "")
        If maximum <= 0 Then
            Me.SetIndeterminate()
        Else
            If _progressBar.Style <> ProgressBarStyle.Continuous Then
                _progressBar.Style = ProgressBarStyle.Continuous
            End If
            _progressBar.Maximum = CInt(Math.Min(maximum, Integer.MaxValue))
            _progressBar.Value = CInt(Math.Max(0L, Math.Min(current, maximum)))
        End If
        Me.UpdateDetail()
    End Sub

    ''' <summary>
    ''' Shows progress as an animation, for work that has no known amount.
    ''' </summary>
    Public Sub SetIndeterminate() Implements IProgressDisplay.SetIndeterminate
        If _progressBar.Style <> ProgressBarStyle.Marquee Then
            _progressBar.Style = ProgressBarStyle.Marquee
        End If
    End Sub

    Private Sub UpdateDetail()
        Dim elapsed As TimeSpan = _stopwatch.Elapsed
        Dim elapsedText As String = $"Elapsed {CInt(Math.Floor(elapsed.TotalHours)):00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"
        _detailLabel.Text = _progressText
        _elapsedLabel.Text = elapsedText
    End Sub

    ''' <summary>
    ''' Shortens the status from the left, so that the end of a path, which is the file name, stays visible.
    ''' </summary>
    Private Sub FitStatus()
        Dim text As String = _fullStatus
        Dim width As Integer = _statusLabel.Width
        Dim gap As Integer = TextRenderer.MeasureText(" ", _statusLabel.Font).Width
        If _passText.Length > 0 Then
            width -= TextRenderer.MeasureText(_passText, _statusLabel.Font).Width + gap
        End If
        If text.Length > 0 AndAlso TextRenderer.MeasureText(text, _statusLabel.Font).Width > width Then
            Dim start As Integer = 1
            Do While start < text.Length AndAlso TextRenderer.MeasureText("..." & text.Substring(start), _statusLabel.Font).Width > width
                start += 1
            Loop
            text = "..." & text.Substring(Math.Min(start, text.Length - 1))
        End If
        _statusLabel.Text = text
        _passLabel.Visible = _passText.Length > 0
        If _passText.Length > 0 Then
            _passLabel.Text = _passText
            _passLabel.Font = _statusLabel.Font
            _passLabel.Location = New Point(_statusLabel.Left + TextRenderer.MeasureText(text, _statusLabel.Font).Width + gap, _statusLabel.Top)
        End If
    End Sub

    Private Sub CenterInParent()
        If Me.Parent Is Nothing Then
            Exit Sub
        End If
        Me.Location = New Point(Math.Max((Me.Parent.ClientSize.Width - Me.Width) \ 2, 0),
                                Math.Max((Me.Parent.ClientSize.Height - Me.Height) \ 2, 0))
    End Sub

    Private Sub ShowTimer_Tick(sender As Object, e As EventArgs)
        _showTimer.Stop()
        If Not _IsBusy Then
            Exit Sub
        End If
        Me.CenterInParent()
        Me.UpdateDetail()
        Me.Visible = True
        Me.BringToFront()
    End Sub

    Private Sub TickTimer_Tick(sender As Object, e As EventArgs)
        If Me.Visible Then
            Me.UpdateDetail()
        End If
    End Sub

    Private Sub AbortButton_Click(sender As Object, e As EventArgs)
        _abortButton.Enabled = False
        _abortButton.Text = "Aborting..."
        RaiseEvent AbortRequested(Me, e)
    End Sub

    Protected Overrides Sub OnParentChanged(e As EventArgs)
        MyBase.OnParentChanged(e)
        If Me.Parent IsNot Nothing Then
            AddHandler Me.Parent.Resize, AddressOf Me.Parent_Resize
        End If
    End Sub

    Private Sub Parent_Resize(sender As Object, e As EventArgs)
        If Me.Visible Then
            Me.CenterInParent()
        End If
    End Sub

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing Then
            _showTimer.Dispose()
            _tickTimer.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

End Class
