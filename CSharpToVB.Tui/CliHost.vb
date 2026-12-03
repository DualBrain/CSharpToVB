' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp
Imports ProgressReportLibrary

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' What the conversion talks to when the converter runs without its windows: the progress goes to the standard error output, the report to the standard
    ''' output, and the questions are answered with the safe answer (or yes, when asked to) unless there is someone to ask.
    ''' </summary>
    Friend NotInheritable Class CliHost
        Implements IConversionHost
        Implements IProgressDisplay
        Implements IConversionPrompts

        Private ReadOnly _options As CliOptions
        Private ReadOnly _session As New ConversionSession
        Private ReadOnly _terminal As Boolean = Not Console.IsErrorRedirected
        Private ReadOnly _vt As Boolean
        Private ReadOnly _interactive As Boolean
        Private _barOn As Boolean
        Private _barHeight As Integer
        Private _percent As Integer
        Private _lastBar As DateTime = DateTime.MinValue
        Private _lastStatus As String = ""
        Private ReadOnly _canAsk As Boolean = Not Console.IsInputRedirected AndAlso Not Console.IsErrorRedirected
        Private _busy As Boolean
        Private _title As String = ""
        Private _status As String = ""
        Private _lastLine As String = ""
        Private _lastWrite As DateTime = DateTime.MinValue
        Private _lineOpen As Boolean
        Private _progressText As String = ""

        Friend Sub New(options As CliOptions)
            _options = options
            ' on a terminal that understands escape sequences the progress is a line that stays at the bottom, as apt shows it, and what is done scrolls above it
            _vt = _terminal AndAlso Not options.Quiet AndAlso TryEnableVirtualTerminal()
            _interactive = _terminal AndAlso Not _vt
        End Sub

        ' ---- the progress line at the bottom of the terminal

        Private Const Esc As String = ChrW(27)

        <System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError:=True)>
        Private Shared Function GetStdHandle(nStdHandle As Integer) As IntPtr
        End Function

        <System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError:=True)>
        Private Shared Function GetConsoleMode(handle As IntPtr, ByRef mode As UInteger) As Boolean
        End Function

        <System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError:=True)>
        Private Shared Function SetConsoleMode(handle As IntPtr, mode As UInteger) As Boolean
        End Function

        Private Shared Function TryEnableVirtualTerminal() As Boolean
            If Not OperatingSystem.IsWindows() Then
                Return Environment.GetEnvironmentVariable("TERM") <> "dumb"
            End If
            Dim handle As IntPtr = GetStdHandle(-12)
            Dim mode As UInteger
            If handle = IntPtr.Zero OrElse handle = New IntPtr(-1) OrElse Not GetConsoleMode(handle, mode) Then
                Return False
            End If
            Return SetConsoleMode(handle, mode Or &H1UI Or &H4UI)
        End Function

        Private Sub StartBar()
            If Not _vt OrElse _barOn Then
                Return
            End If
            Dim height As Integer = Console.WindowHeight
            If height < 5 Then
                Return
            End If
            _barHeight = height
            _percent = 0
            ' a line is made free at the bottom, and the text scrolls above it
            Console.Error.Write(vbLf & Esc & "7" & Esc & "[1;" & (height - 1) & "r" & Esc & "8" & Esc & "[1A")
            _barOn = True
            DrawBar(force:=True)
        End Sub

        Private Sub DrawBar(force As Boolean)
            If Not _barOn Then
                Return
            End If
            Dim now As DateTime = DateTime.UtcNow
            If Not force AndAlso (now - _lastBar).TotalMilliseconds < 80 Then
                Return
            End If
            _lastBar = now
            Dim width As Integer = Math.Max(20, Console.WindowWidth - 1)
            Dim height As Integer = Console.WindowHeight
            If height <> _barHeight Then
                ' the window was resized: the region follows it
                Console.Error.Write(Esc & "7" & Esc & "[1;" & (height - 1) & "r" & Esc & "8")
                _barHeight = height
            End If
            Dim head As String = $"Progress: [{_percent,3}%] "
            Dim room As Integer = Math.Max(4, width - head.Length - 2)
            Dim filled As Integer = Math.Min(room, room * _percent \ 100)
            Dim line As String = head & "[" & New String("#"c, filled) & New String("."c, room - filled) & "]"
            Console.Error.Write(Esc & "7" & Esc & "[" & height & ";1H" & Esc & "[42m" & Esc & "[30m" & line.PadRight(width) & Esc & "[0m" & Esc & "8")
        End Sub

        ''' <summary>Gives the line at the bottom back to the terminal. It is safe to call more than once.</summary>
        Friend Sub StopBar()
            If Not _barOn Then
                Return
            End If
            _barOn = False
            Dim height As Integer = Console.WindowHeight
            Console.Error.Write(Esc & "7" & Esc & "[1;" & height & "r" & Esc & "[" & height & ";1H" & Esc & "[2K" & Esc & "8")
        End Sub

        ''' <summary>The Visual Basic of the last snippet that was converted.</summary>
        Friend Property ConvertedCode As String

        ''' <summary>What went wrong with the conversion of the snippet, when it did.</summary>
        Friend Property Failure As String

        Friend Property Headline As String

        Friend Property ResultFailed As Boolean

        Friend Property Report As String

        Friend Property ResultTargetFolder As String

        Friend ReadOnly Property Session As ConversionSession Implements IConversionHost.Session
            Get
                Return _session
            End Get
        End Property

        Friend ReadOnly Property SessionOfConversion As ConversionSession
            Get
                Return _session
            End Get
        End Property

        Private ReadOnly Property IConversionHost_Progress As IProgressDisplay Implements IConversionHost.Progress
            Get
                Return Me
            End Get
        End Property

        Public Property StatusText As String Implements IConversionHost.StatusText

        Public Property BusyCursor As Boolean Implements IConversionHost.BusyCursor

        ' ---- what is said to the user

        Private Sub Say(text As String)
            If _options.Quiet Then
                Return
            End If
            EndLine()
            Console.Error.WriteLine(text)
        End Sub

        Private Sub EndLine()
            If _lineOpen Then
                Console.Error.WriteLine()
                _lineOpen = False
            End If
        End Sub

        ''' <summary>Writes a line of progress: it replaces the one before it on a terminal, and is a line of its own in a file or a pipe.</summary>
        Private Sub Show(line As String, force As Boolean)
            If _options.Quiet Then
                Return
            End If
            Dim now As DateTime = DateTime.UtcNow
            If Not force AndAlso (now - _lastWrite).TotalMilliseconds < If(_interactive, 150, 2000) Then
                Return
            End If
            If line = _lastLine Then
                Return
            End If
            _lastWrite = now
            _lastLine = line
            If _interactive Then
                Dim width As Integer = Math.Max(20, Console.WindowWidth - 1)
                Dim text As String = If(line.Length > width, line.Substring(0, width), line.PadRight(width))
                Console.Error.Write(vbCr & text)
                _lineOpen = True
            Else
                Console.Error.WriteLine(line)
            End If
        End Sub

        ' ---- IProgressDisplay

        Public ReadOnly Property IsBusy As Boolean Implements IProgressDisplay.IsBusy
            Get
                Return _busy
            End Get
        End Property

        Public ReadOnly Property ProgressText As String Implements IProgressDisplay.ProgressText
            Get
                Return _progressText
            End Get
        End Property

        Public Property Title As String Implements IProgressDisplay.Title
            Get
                Return _title
            End Get
            Set(value As String)
                _title = If(value, "")
                If _title.Length > 0 Then
                    Say(_title & "...")
                End If
            End Set
        End Property

        Public Sub Begin() Implements IProgressDisplay.Begin
            _busy = True
            _progressText = ""
            Me.StartBar()
        End Sub

        Public Sub Finish() Implements IProgressDisplay.Finish
            _busy = False
            Me.StopBar()
            EndLine()
        End Sub

        Public Sub SetPass(current As Integer, total As Integer) Implements IProgressDisplay.SetPass
        End Sub

        Public Sub SetStatus(text As String) Implements IProgressDisplay.SetStatus
            _status = If(text, "")
            ' what is being done is a line of its own, as apt tells what it gets
            If _status.Length > 0 AndAlso Not String.Equals(_status, _lastStatus, StringComparison.Ordinal) Then
                _lastStatus = _status
                If Not _options.Quiet Then
                    EndLine()
                    Dim here As String = Environment.CurrentDirectory.TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
                    Console.Error.WriteLine("Conv: " & If(_status.StartsWith(here, StringComparison.OrdinalIgnoreCase), _status.Substring(here.Length), _status))
                End If
            End If
        End Sub

        Public Sub SetOverall(current As Long, maximum As Long, description As String) Implements IProgressDisplay.SetOverall
            _progressText = If(description, "")
            If maximum > 0 Then
                _percent = CInt(Math.Min(100L, current * 100 \ maximum))
                If _barOn Then
                    DrawBar(force:=current >= maximum)
                Else
                    Show($"{If(description, "")} {_percent}%".Trim(), force:=current >= maximum)
                End If
            End If
        End Sub

        Public Sub ReportStep(report As ProgressReport) Implements IProgressDisplay.ReportStep
        End Sub

        Public Sub SetIndeterminate() Implements IProgressDisplay.SetIndeterminate
        End Sub

        ' ---- IConversionPrompts

        Public Function Ask(message As String, title As String, buttons As PromptButtons, icon As PromptIcon) As PromptAnswer Implements IConversionPrompts.Ask
            EndLine()
            Console.Error.WriteLine(If(icon = PromptIcon.Error, "Error: ", "") & message)
            If buttons = PromptButtons.Ok Then
                Return PromptAnswer.Ok
            End If
            If _options.AssumeYes Then
                Console.Error.WriteLine("(yes)")
                Return PromptAnswer.Yes
            End If
            If Not _canAsk Then
                Console.Error.WriteLine("(no one to ask: answered no, -y answers yes)")
                Return If(buttons = PromptButtons.YesNoCancel, PromptAnswer.Cancel, PromptAnswer.No)
            End If
            Console.Error.Write(If(buttons = PromptButtons.YesNoCancel, "[y]es, [n]o or [c]ancel? ", "[y]es or [n]o? "))
            Dim reply As String = Console.ReadLine()?.Trim().ToLowerInvariant()
            If reply = "y" OrElse reply = "yes" Then
                Return PromptAnswer.Yes
            End If
            If reply = "c" OrElse reply = "cancel" Then
                Return PromptAnswer.Cancel
            End If
            Return PromptAnswer.No
        End Function

        Public Function Choose(prompt As String, title As String, options As IReadOnlyList(Of String)) As String Implements IConversionPrompts.Choose
            EndLine()
            Console.Error.WriteLine(prompt)
            For i As Integer = 0 To options.Count - 1
                Console.Error.WriteLine($"  {i + 1}. {options(i)}")
            Next
            If Not _canAsk Then
                Console.Error.WriteLine("(no one to ask: name the one to convert)")
                Return Nothing
            End If
            Console.Error.Write("Number: ")
            Dim number As Integer
            If Integer.TryParse(Console.ReadLine()?.Trim(), number) AndAlso number >= 1 AndAlso number <= options.Count Then
                Return options(number - 1)
            End If
            Return Nothing
        End Function

        ' ---- IConversionHost

        Public Sub RunOnUi(action As Action) Implements IConversionHost.RunOnUi
            action()
        End Sub

        Public Sub ClearFileLists() Implements IConversionHost.ClearFileLists
        End Sub

        Public Sub ClearBuffers() Implements IConversionHost.ClearBuffers
        End Sub

        Public Sub ResizeBuffers() Implements IConversionHost.ResizeBuffers
        End Sub

        Public Sub SetEditingEnabled(enabled As Boolean) Implements IConversionHost.SetEditingEnabled
        End Sub

        Public Sub ShowLastSolution(solutionFile As String) Implements IConversionHost.ShowLastSolution
        End Sub

        Public Sub ShowLastProject(projectFile As String) Implements IConversionHost.ShowLastProject
        End Sub

        Public Sub NoteRecentFile(path As String) Implements IConversionHost.NoteRecentFile
        End Sub

        Public Sub ShowConvertedCode(convertedCode As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object))) Implements IConversionHost.ShowConvertedCode
            Me.ConvertedCode = convertedCode
            Me.Failure = Nothing
            Dim result As ConversionResult = _session.ResultOfConversion
            If result IsNot Nothing Then
                Try
                    CompileVisualBasicString(convertedCode, vbPreprocessorSymbols, Microsoft.CodeAnalysis.DiagnosticSeverity.Error, result)
                Catch ex As Exception When TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is OperationCanceledException
                    Say($"The converted code could not be checked: {ex.Message}")
                End Try
            End If
        End Sub

        Public Sub ShowConversionFailure(message As String) Implements IConversionHost.ShowConversionFailure
            Me.Failure = message
        End Sub

        Public Sub ClearConvertedCode() Implements IConversionHost.ClearConvertedCode
            Me.ConvertedCode = Nothing
        End Sub

        Public Sub ShowResult(headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing) Implements IConversionHost.ShowResult
            Dim stopped As Boolean = headline.StartsWith("Conversion stopped", StringComparison.OrdinalIgnoreCase)
            Dim canceled As Boolean = headline.StartsWith("Conversion canceled", StringComparison.OrdinalIgnoreCase)
            If actions Is Nothing Then
                actions = New ReportActions With {
                    .Severity = If(failed OrElse stopped, ReportSeverity.Serious, If(canceled OrElse _session.ConversionProblems.Count > 0, ReportSeverity.Warning, ReportSeverity.Success)),
                    .TargetFolder = If(Not String.IsNullOrEmpty(targetFolder) AndAlso Directory.Exists(targetFolder) AndAlso Not stopped AndAlso Not canceled, targetFolder, Nothing)}
            End If
            Me.Headline = headline
            Me.ResultFailed = failed OrElse stopped OrElse canceled OrElse actions.Severity = ReportSeverity.Serious
            Me.ResultTargetFolder = If(actions.TargetFolder, targetFolder)
            Me.Report = BuildReport(Me, headline, actions)
        End Sub

    End Class

End Namespace
