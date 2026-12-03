' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp
Imports ProgressReportLibrary

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' The progress of a conversion in the dialog of the screen, with what the progress panel of the window shows: what is being done, the file that is
    ''' converted (cut from the left, so that its name stays, and with its pass when it is converted more than once), a bar for how far it is overall, how
    ''' much that is in words and how long it has taken. It is reported from the conversion thread, what is shown is changed on the thread of the screen.
    ''' </summary>
    Friend NotInheritable Class TuiProgress
        Implements IProgressDisplay

        Private ReadOnly _screen As MainScreen
        Private ReadOnly _stopwatch As New Stopwatch
        Private _tickTimer As Timer
        Private _busy As Boolean
        Private _aborting As Boolean
        Private _hasOverall As Boolean
        Private _title As String = ""
        Private _context As String = ""
        Private _status As String = ""
        Private _pass As String = ""
        Private _progressText As String = ""
        Private _current As Long
        Private _maximum As Long
        Private _indeterminate As Boolean = True
        Private _tick As Integer

        Friend Sub New(screen As MainScreen)
            _screen = screen
        End Sub

        Public ReadOnly Property IsBusy As Boolean Implements IProgressDisplay.IsBusy
            Get
                Return Volatile.Read(_busy)
            End Get
        End Property

        ''' <summary>The description of the last overall progress, for example "Processed 12 of 333 Files". It stays until the next <see cref="Begin"/>.</summary>
        Public ReadOnly Property ProgressText As String Implements IProgressDisplay.ProgressText
            Get
                Return Volatile.Read(_progressText)
            End Get
        End Property

        Public Property Title As String Implements IProgressDisplay.Title
            Get
                Return _title
            End Get
            Set(value As String)
                _title = If(value, "")
                Post()
            End Set
        End Property

        Public Sub Begin() Implements IProgressDisplay.Begin
            _current = 0
            _maximum = 0
            _indeterminate = True
            _hasOverall = False
            _aborting = False
            _status = ""
            _pass = ""
            _context = ""
            _progressText = ""
            _stopwatch.Restart()
            Volatile.Write(_busy, True)
            _tickTimer?.Dispose()
            _tickTimer = New Timer(Sub() Post(), Nothing, 500, 500)
            UiThread.Run(Sub()
                             _screen.SetProgressVisible(True)
                             Refresh()
                         End Sub)
        End Sub

        Public Sub Finish() Implements IProgressDisplay.Finish
            Volatile.Write(_busy, False)
            _stopwatch.Stop()
            _tickTimer?.Dispose()
            _tickTimer = Nothing
            _title = ""
            UiThread.Run(Sub() _screen.SetProgressVisible(False))
        End Sub

        ''' <summary>
        ''' What the window shows in its status line while it works, for example "3 of 163 projects, net8.0": the dialog hides that line, so it is
        ''' shown after the title.
        ''' </summary>
        Friend Sub SetContext(text As String)
            _context = If(text, "")
            Post()
        End Sub

        ''' <summary>Shows that the abort was asked for, as the button of the window does.</summary>
        Friend Sub MarkAborting()
            _aborting = True
            Post()
        End Sub

        ''' <summary>Tells that the file is converted more than once, for example for each framework of a project.</summary>
        Public Sub SetPass(current As Integer, total As Integer) Implements IProgressDisplay.SetPass
            _pass = If(total > 1, $"(pass {current} of {total})", "")
            Post()
        End Sub

        Public Sub SetStatus(text As String) Implements IProgressDisplay.SetStatus
            _pass = ""
            _status = If(text, "")
            Post()
        End Sub

        Public Sub SetOverall(current As Long, maximum As Long, description As String) Implements IProgressDisplay.SetOverall
            _hasOverall = True
            ShowAmount(current, maximum, description)
        End Sub

        ''' <summary>The progress of one file only shows when there is no overall progress, as with a snippet.</summary>
        Public Sub ReportStep(report As ProgressReport) Implements IProgressDisplay.ReportStep
            If Not _hasOverall Then
                ShowAmount(report.Current, report.Maximum, "")
            End If
        End Sub

        Public Sub SetIndeterminate() Implements IProgressDisplay.SetIndeterminate
            _indeterminate = True
            Post()
        End Sub

        Private Sub ShowAmount(current As Long, maximum As Long, description As String)
            _progressText = If(description, "")
            _current = current
            _maximum = maximum
            _indeterminate = maximum <= 0
            Post()
        End Sub

        Private Sub Post()
            If Volatile.Read(_busy) Then
                UiThread.Post(AddressOf Refresh)
            End If
        End Sub

        Private Sub Refresh()
            If Not Volatile.Read(_busy) Then
                Return
            End If
            Dim width As Integer = _screen.ProgressWidth

            ' the file, cut from the left so that its name is what stays, and the pass after it
            Dim passText As String = If(_pass.Length > 0, " " & _pass, "")
            Dim status As String = _status
            Dim room As Integer = Math.Max(8, width - passText.Length)
            If status.Length > room Then
                status = "..." & status.Substring(status.Length - (room - 3))
            End If
            status &= passText

            Dim barWidth As Integer = Math.Max(8, width - 6)
            Dim bar As String
            If _indeterminate Then
                _tick += 1
                Dim span As Integer = Math.Max(3, barWidth \ 6)
                Dim start As Integer = _tick Mod (barWidth - span + 1)
                bar = New String(ChrW(&H2591), start) & New String(ChrW(&H2588), span) & New String(ChrW(&H2591), barWidth - start - span) & "  ..."
            Else
                Dim fraction As Double = Math.Min(1.0R, Math.Max(0.0R, _current / CDbl(_maximum)))
                Dim filled As Integer = CInt(Math.Floor(fraction * barWidth))
                bar = New String(ChrW(&H2588), filled) & New String(ChrW(&H2591), barWidth - filled) & $" {fraction,4:P0}"
            End If

            ' how much is done, in words, and the time the work has taken at the right end
            Dim elapsed As TimeSpan = _stopwatch.Elapsed
            Dim elapsedText As String = $"Elapsed {CInt(Math.Floor(elapsed.TotalHours)):00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"
            Dim left As String = If(_aborting, "Aborting...", _progressText)
            If left.Length + elapsedText.Length + 1 > width Then
                left = left.Substring(0, Math.Max(0, width - elapsedText.Length - 1))
            End If
            Dim detail As String = left & New String(" "c, Math.Max(1, width - left.Length - elapsedText.Length)) & elapsedText

            Dim title As String = If(String.IsNullOrWhiteSpace(_title), "Working...", _title)
            If _context.Length > 0 Then
                title &= ": " & _context
            End If
            If title.Length > width Then
                title = title.Substring(0, width)
            End If
            _screen.ShowProgress(title, status, bar, detail)
        End Sub

    End Class

End Namespace
