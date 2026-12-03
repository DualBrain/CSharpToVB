' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp
Imports Microsoft.CodeAnalysis

Namespace CSharpToVB.Tui

    ''' <summary>What the conversion needs from the program that runs it, done with the parts of the screen.</summary>
    Partial Friend NotInheritable Class MainScreen

        Private Property IConversionHost_BusyCursor As Boolean Implements IConversionHost.BusyCursor

        Private ReadOnly Property IConversionHost_Session As ConversionSession Implements IConversionHost.Session
            Get
                Return _session
            End Get
        End Property

        Private ReadOnly Property IConversionHost_Progress As IProgressDisplay Implements IConversionHost.Progress
            Get
                Return _progress
            End Get
        End Property

        Private Property IConversionHost_StatusText As String Implements IConversionHost.StatusText
            Get
                Return _statusText
            End Get
            Set(value As String)
                _statusText = If(value, "")
                CSharpToVBApp.UiThread.Post(Sub() Me.SetStatus(value))
            End Set
        End Property

        Private Sub IConversionHost_RunOnUi(action As Action) Implements IConversionHost.RunOnUi
            CSharpToVBApp.UiThread.Run(action)
        End Sub

        Private Sub IConversionHost_ClearFileLists() Implements IConversionHost.ClearFileLists
            CSharpToVBApp.UiThread.Run(Sub()
                             _errorBuffer.Text = ""
                             _errorView.MoveCursor(0, 0)
                             _errorPane.Title = "Errors"
                             Me.Invalidate()
                         End Sub)
        End Sub

        Private Sub IConversionHost_ClearBuffers() Implements IConversionHost.ClearBuffers
            CSharpToVBApp.UiThread.Run(Sub()
                             _sourceBuffer.Text = ""
                             _sourceView.MoveCursor(0, 0)
                             _convertedBuffer.Text = ""
                             _convertedView.MoveCursor(0, 0)
                             Me.Invalidate()
                         End Sub)
        End Sub

        Private Sub IConversionHost_ResizeBuffers() Implements IConversionHost.ResizeBuffers
            CSharpToVBApp.UiThread.Run(Sub()
                             Me.LayoutChrome()
                             Me.Invalidate()
                         End Sub)
        End Sub

        Private Sub IConversionHost_SetEditingEnabled(enabled As Boolean) Implements IConversionHost.SetEditingEnabled
            CSharpToVBApp.UiThread.Run(Sub()
                             ' the editors only stop taking input, the menus wait: only the abort stays usable
                             _sourceView.IsReadOnly = Not enabled
                             For Each topItem As MenuItem In _mainMenu.MenuItems
                                 If topItem.DropDownMenu Is Nothing Then
                                     Continue For
                                 End If
                                 For Each item As MenuItem In topItem.DropDownMenu.MenuItems
                                     If Not item.Separator AndAlso item.Name IsNot Nothing AndAlso Not item.Name.StartsWith("&Help", StringComparison.Ordinal) Then
                                         item.Dimmed = Not enabled OrElse Me.IsLastItemEmpty(item)
                                     End If
                                 Next
                             Next
                             Me.Invalidate()
                         End Sub)
        End Sub

        Private Function IsLastItemEmpty(item As MenuItem) As Boolean
            If item Is _fileMenuItems("LastFolder") Then
                Return String.IsNullOrEmpty(_state.LastFolder)
            End If
            If item Is _fileMenuItems("LastProject") Then
                Return String.IsNullOrEmpty(_lastProject)
            End If
            If item Is _fileMenuItems("LastSolution") Then
                Return String.IsNullOrEmpty(_lastSolution)
            End If
            Return False
        End Function

        Private Sub IConversionHost_ShowLastSolution(solutionFile As String) Implements IConversionHost.ShowLastSolution
            CSharpToVBApp.UiThread.Run(Sub()
                             _lastSolution = solutionFile
                             _fileMenuItems("LastSolution").Name = $"Last &Solution - {Path.GetFileName(solutionFile)}"
                             _fileMenuItems("LastSolution").Dimmed = False
                         End Sub)
        End Sub

        Private Sub IConversionHost_ShowLastProject(projectFile As String) Implements IConversionHost.ShowLastProject
            CSharpToVBApp.UiThread.Run(Sub()
                             _lastProject = projectFile
                             _fileMenuItems("LastProject").Name = $"Last P&roject - {Path.GetFileName(projectFile)}"
                             _fileMenuItems("LastProject").Dimmed = False
                         End Sub)
        End Sub

        Private Sub IConversionHost_NoteRecentFile(path As String) Implements IConversionHost.NoteRecentFile
            CSharpToVBApp.UiThread.Run(Sub() _state.NoteRecent(path))
        End Sub

        Private Sub IConversionHost_ShowConvertedCode(convertedCode As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object))) Implements IConversionHost.ShowConvertedCode
            ' the converted code is compiled on the thread that reports it, so that the window is not held up
            Dim lines As New List(Of String)
            Dim marks As New List(Of (Row As Integer, Column As Integer, Length As Integer))
            Dim result As ConversionResult = _session.ResultOfConversion
            If result IsNot Nothing Then
                Try
                    CompileVisualBasicString(convertedCode, vbPreprocessorSymbols, DiagnosticSeverity.Error, result)
                    For Each diagnostic As Diagnostic In result.GetFilteredListOfFailures()
                        lines.Add($"{diagnostic.Id} Line = {diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1} {diagnostic.GetMessage()}")
                        marks.Add(ErrorMark(diagnostic))
                    Next
                Catch ex As Exception When TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is ArgumentException OrElse TypeOf ex Is OperationCanceledException
                    lines.Add($"The converted code could not be checked: {ex.Message}")
                End Try
            End If
            CSharpToVBApp.UiThread.Run(Sub()
                             _convertedMarks = marks
                             _convertedBuffer.Text = convertedCode
                             _convertedView.MoveCursor(0, 0)
                             _errorBuffer.Text = String.Join(vbLf, lines)
                             _errorPane.Title = If(lines.Count > 0, $"Errors ({lines.Count})", "Errors")
                             Me.Invalidate()
                         End Sub)
        End Sub

        ''' <summary>Where the compiler objects to the code: the line and the column it starts at, and how much of that line it covers.</summary>
        Private Shared Function ErrorMark(diagnostic As Diagnostic) As (Row As Integer, Column As Integer, Length As Integer)
            Dim span As FileLinePositionSpan = diagnostic.Location.GetLineSpan()
            Dim length As Integer = If(span.EndLinePosition.Line = span.StartLinePosition.Line, span.EndLinePosition.Character - span.StartLinePosition.Character, 1000)
            Return (span.StartLinePosition.Line, span.StartLinePosition.Character, Math.Max(1, length))
        End Function

        Private Sub IConversionHost_ShowConversionFailure(message As String) Implements IConversionHost.ShowConversionFailure
            CSharpToVBApp.UiThread.Run(Sub()
                             _convertedBuffer.Text = message
                             _convertedView.MoveCursor(0, 0)
                             Me.Invalidate()
                         End Sub)
        End Sub

        Private Sub IConversionHost_ClearConvertedCode() Implements IConversionHost.ClearConvertedCode
            CSharpToVBApp.UiThread.Run(Sub()
                             _convertedBuffer.Text = ""
                             _convertedView.MoveCursor(0, 0)
                             Me.Invalidate()
                         End Sub)
        End Sub

        Private Sub IConversionHost_ShowResult(headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing) Implements IConversionHost.ShowResult
            CSharpToVBApp.UiThread.Run(Sub()
                             ' the result of every conversion is told the same way: what happened and what is left to do
                             If actions Is Nothing Then
                                 Dim stopped As Boolean = headline.StartsWith("Conversion stopped", StringComparison.OrdinalIgnoreCase)
                                 Dim canceled As Boolean = headline.StartsWith("Conversion canceled", StringComparison.OrdinalIgnoreCase)
                                 actions = New ReportActions With {
                                     .Severity = If(failed OrElse stopped, ReportSeverity.Serious, If(canceled OrElse _session.ConversionProblems.Count > 0, ReportSeverity.Warning, ReportSeverity.Success)),
                                     .TargetFolder = If(Not String.IsNullOrEmpty(targetFolder) AndAlso Directory.Exists(targetFolder) AndAlso Not stopped AndAlso Not canceled, targetFolder, Nothing)}
                             End If
                             Me.ShowReport(headline, BuildReport(Me, headline, actions))
                         End Sub)
        End Sub

        ''' <summary>The report of a conversion in a window of its own: a list of lines to read and scroll.</summary>
        Private Sub ShowReport(headline As String, report As String)
            Dim width As Integer = Math.Max(30, Me.Width - 16)
            Dim lines As New List(Of String)
            For Each line As String In report.Replace(vbCrLf, vbLf).Split(ControlChars.Lf)
                lines.AddRange(TuiPrompts.Wrap(line.Replace("**", "").Replace("`", ""), width))
            Next
            Dim dialog As New FormDialog With {.Title = "Conversion result", .Size = FormDialogSize.Wide, .TopPadding = 0, .BottomPadding = 0}
            dialog.AddList(lines).FullWidth = True
            dialog.AddButton("< Copy >", "C"c, Sub() TextClipboard.SetText(report), closes:=False)
            dialog.AddButton("<  OK  >", "O"c, isDefault:=True, isCancel:=True)
            dialog.Show(Me)
            Me.SetStatus(headline)
        End Sub

    End Class

End Namespace
