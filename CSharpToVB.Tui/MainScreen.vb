' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' The window of the terminal front end: the same parts as the Windows Forms window (the C# on the left, the Visual Basic on the right, the list of
    ''' errors, the progress and the status line), with the look of the QuickBASIC editor of QuickVB.
    ''' </summary>
    Partial Friend NotInheritable Class MainScreen
        Inherits Screen
        Implements IConversionHost

        Private Const DefaultStatus As String = "<F10=Menu> <F5=Convert Snippet> <F6=Window> <Esc=Abort>"

        Private ReadOnly _sourceBuffer As New TextBuffer
        Private ReadOnly _convertedBuffer As New TextBuffer
        Private ReadOnly _errorBuffer As New TextBuffer
        Private ReadOnly _sourceView As TextBufferView
        Private ReadOnly _convertedView As TextBufferView
        Private ReadOnly _errorView As TextBufferView
        Private ReadOnly _sourcePane As Pane
        Private ReadOnly _convertedPane As Pane
        Private ReadOnly _errorPane As Pane
        Private _progressDialog As FormDialog
        Private _progressTitle As FormDialog.TextPart
        Private _progressLine As FormDialog.TextPart
        Private _progressBar As FormDialog.TextPart
        Private _progressDetail As FormDialog.TextPart
        Private ReadOnly _mainMenu As Menu
        Private ReadOnly _statusLabel As Label
        Private ReadOnly _versionLabel As Label
        Private ReadOnly _settings As PlainConversionSettings
        Private ReadOnly _state As TuiState
        Private ReadOnly _progress As TuiProgress
        Private ReadOnly _session As New ConversionSession
        Private ReadOnly _sourceGutter As LineNumberGutter
        Private ReadOnly _convertedGutter As LineNumberGutter
        Private _gutterWidths As (Source As Integer, Converted As Integer)
        Private _activeView As TextBufferView
        Private _statusText As String = ""
        Private _statusHint As String
        Private _jobRunning As Boolean
        Private _lastSolution As String
        Private _lastProject As String
        Private _fileMenuItems As New Dictionary(Of String, MenuItem)

        Friend Sub New(settings As PlainConversionSettings, state As TuiState)
            MyBase.New()
            Console.Title = "C# to Visual Basic"
            _settings = settings
            _state = state
            _progress = New TuiProgress(Me)
            Me.BackgroundColor = ConsoleColor.DarkBlue

            _sourceView = New TextBufferView With {.Buffer = _sourceBuffer, .BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.Gray}
            _convertedView = New TextBufferView With {.Buffer = _convertedBuffer, .BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.Gray, .IsReadOnly = True}
            _errorView = New TextBufferView With {.Buffer = _errorBuffer, .BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.Gray, .IsReadOnly = True, .ScrollBars = False}

            _sourcePane = New Pane With {.PaddingBottom = 2, .BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.Gray, .Title = "C#"}
            _sourcePane.Controls.Add(_sourceView)
            _sourceGutter = New LineNumberGutter(_sourceView) With {.BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.DarkCyan, .Visible = False}
            _sourcePane.Controls.Add(_sourceGutter)
            _convertedPane = New Pane With {.PaddingBottom = 2, .BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.Gray, .Title = "Visual Basic"}
            _convertedPane.Controls.Add(_convertedView)
            _convertedGutter = New LineNumberGutter(_convertedView) With {.BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.DarkCyan, .Visible = False}
            _convertedPane.Controls.Add(_convertedGutter)
            _errorPane = New Pane With {.PaddingBottom = 1, .BackgroundColor = ConsoleColor.DarkBlue, .ForegroundColor = ConsoleColor.Gray, .Title = "Errors", .TitleCenter = 0.25}
            _errorPane.Controls.Add(_errorView)
            AddHandler _sourceBuffer.BufferChanged, Sub() Me.ScheduleColorizing(_sourceBuffer, Microsoft.CodeAnalysis.LanguageNames.CSharp)
            AddHandler _convertedBuffer.BufferChanged, Sub() Me.ScheduleColorizing(_convertedBuffer, Microsoft.CodeAnalysis.LanguageNames.VisualBasic)

            _mainMenu = New Menu With {.Left = 0, .Top = 0, .Width = Me.Width, .Height = 1}
            Me.BuildMenus()

            _statusLabel = New Label With {.Left = 0, .PaddingLeft = 1, .PaddingRight = 1, .BackgroundColor = ConsoleColor.DarkCyan, .ForegroundColor = ConsoleColor.White, .Text = DefaultStatus}
            Dim version As Version = GetType(MainScreen).Assembly.GetName().Version
            _versionLabel = New Label With {.Width = 14, .PaddingRight = 1, .BackgroundColor = ConsoleColor.DarkCyan, .ForegroundColor = ConsoleColor.Black, .Text = $"│  v{version.Major}.{version.Minor}.{version.Build}"}

            Me.Controls.Add(_errorPane)
            Me.Controls.Add(_sourcePane)
            Me.Controls.Add(_convertedPane)
            Me.Controls.Add(_mainMenu)
            Me.Controls.Add(_statusLabel)
            Me.Controls.Add(_versionLabel)

            _activeView = _sourceView
            Me.ActiveControl = _sourceView
            Me.LayoutChrome()
        End Sub

        Friend ReadOnly Property Settings As PlainConversionSettings
            Get
                Return _settings
            End Get
        End Property

        Friend ReadOnly Property State As TuiState
            Get
                Return _state
            End Get
        End Property

        ''' <summary>Called once the screen is running, on its own thread: the screen becomes the thread of the window for the conversions.</summary>
        Friend Sub Start()
            SynchronizationContext.SetSynchronizationContext(New ScreenSynchronizationContext(Me))
            CSharpToVBApp.UiThread.Initialize()
            Me.SetStatus(Nothing)
            Me.Invalidate()
        End Sub

        Private Sub BuildMenus()
            Dim fileMenu As New Menu With {.DropDownMenu = True}
            Dim lastFolder As New MenuItem(Name:="Last &Folder", Action:=Sub() Me.Post(AddressOf Me.ConvertLastFolder))
            Dim lastProject As New MenuItem(Name:="Last P&roject", Action:=Sub() Me.Post(AddressOf Me.ConvertLastProject))
            Dim lastSolution As New MenuItem(Name:="Last &Solution", Action:=Sub() Me.Post(AddressOf Me.ConvertLastSolution))
            _fileMenuItems("LastFolder") = lastFolder
            _fileMenuItems("LastProject") = lastProject
            _fileMenuItems("LastSolution") = lastSolution
            fileMenu.SetMenuItems(New MenuItem() {New MenuItem(Name:="&Open Folder...", Action:=Sub() Me.Post(AddressOf Me.ShowOpenFolderDialog)),
                                                  New MenuItem(Name:="Convert &Project or Solution...", Action:=Sub() Me.Post(AddressOf Me.ShowOpenProjectDialog)),
                                                  New MenuItem(Name:="Open &Zip...", Action:=Sub() Me.Post(AddressOf Me.ShowOpenZipDialog)),
                                                  New MenuItem(Name:="Open C# &File...", Action:=Sub() Me.Post(AddressOf Me.ShowOpenSourceDialog)),
                                                  New MenuItem(Separator:=True),
                                                  lastFolder,
                                                  lastProject,
                                                  lastSolution,
                                                  New MenuItem(Separator:=True),
                                                  New MenuItem(Name:="&Preferences...", Action:=Sub() Me.Post(AddressOf Me.ShowPreferences)),
                                                  New MenuItem(Separator:=True),
                                                  New MenuItem(Name:="E&xit", Action:=Sub() Me.Post(AddressOf Me.RequestExit))})
            lastFolder.Dimmed = String.IsNullOrEmpty(_state.LastFolder)
            lastProject.Dimmed = True
            lastSolution.Dimmed = True

            Dim editMenu As New Menu With {.DropDownMenu = True}
            editMenu.SetMenuItems(New MenuItem() {New MenuItem(Name:="Convert &Snippet     F5, Ctrl+S", Action:=Sub() Me.Post(AddressOf Me.ConvertSnippet)),
                                                  New MenuItem(Name:="Convert &Top Level Statements  Ctrl+T", Action:=Sub() Me.Post(AddressOf Me.ConvertTopLevelStatements)),
                                                  New MenuItem(Separator:=True),
                                                  New MenuItem(Name:="Cu&t       Shift+Del", Action:=Sub() Me.Post(Sub() Me._activeView.Edit(AddressOf Me._activeView.CutSelectedText))),
                                                  New MenuItem(Name:="&Copy       Ctrl+Ins", Action:=Sub() Me.Post(Sub() Me._activeView.CopySelectedText())),
                                                  New MenuItem(Name:="&Paste     Shift+Ins", Action:=Sub() Me.Post(Sub() Me._activeView.Edit(AddressOf Me._activeView.PasteFromClipboard))),
                                                  New MenuItem(Separator:=True),
                                                  New MenuItem(Name:="C&opy Visual Basic", Action:=Sub() Me.Post(AddressOf Me.CopyConvertedCode)),
                                                  New MenuItem(Name:="C&lear All", Action:=Sub() Me.Post(AddressOf Me.ClearAll))})

            Dim helpMenu As New Menu With {.DropDownMenu = True}
            helpMenu.SetMenuItems(New MenuItem() {New MenuItem(Name:="&Report an Issue", Action:=Sub() Me.Post(AddressOf Me.ShowReportIssue)),
                                                  New MenuItem(Separator:=True),
                                                  New MenuItem(Name:="&About", Action:=Sub() Me.Post(AddressOf Me.ShowAbout))})

            _mainMenu.SetMenuItems(New MenuItem() {New MenuItem(Name:="&File", DropDownMenu:=fileMenu),
                                                   New MenuItem(Name:="&Edit", DropDownMenu:=editMenu),
                                                   New MenuItem(Name:="&Help", AnchorRight:=True, DropDownMenu:=helpMenu)})
        End Sub

        ''' <summary>Sizes the menu bar, the panes and the status line to the window. The panes share the border lines, as the windows of QuickBASIC do.</summary>
        Private Sub LayoutChrome()
            Dim w As Integer = Math.Max(20, Me.Width)
            Dim h As Integer = Math.Max(10, Me.Height)

            _mainMenu.Width = w
            _mainMenu.Layout()

            Dim errorRows As Integer = Math.Min(8, Math.Max(4, h \ 5))
            Dim errorTop As Integer = h - errorRows
            Dim editorRows As Integer = Math.Max(4, errorTop)

            ' the two windows share a border line, in the middle; the title of the window below is moved aside so that it is not where the joint is
            Dim split As Integer = Math.Max(10, w \ 2)
            Dim leftWidth As Integer = split + 1
            _sourcePane.Left = 0
            _sourcePane.Top = 1
            _sourcePane.Width = leftWidth
            _sourcePane.Height = editorRows
            _convertedPane.Left = split
            _convertedPane.Top = 1
            _convertedPane.Width = w - split
            _convertedPane.Height = editorRows

            _errorPane.Left = 0
            _errorPane.Top = errorTop
            _errorPane.Width = w
            _errorPane.Height = errorRows

            _sourcePane.LayoutChildren()
            _convertedPane.LayoutChildren()
            _errorPane.LayoutChildren()
            _gutterWidths = (Me.ApplyGutter(_sourceView, _sourceGutter, _settings.ShowSourceLineNumbers),
                             Me.ApplyGutter(_convertedView, _convertedGutter, _settings.ShowDestinationLineNumbers))

            _statusLabel.Top = h - 1
            _statusLabel.Width = w
            _versionLabel.Top = h - 1
            _versionLabel.Left = Math.Max(0, w - _versionLabel.Width)
        End Sub

        ''' <summary>Gives the numbers of the lines the columns at the left of the editor (none when they are off); how many columns they are.</summary>
        Private Function ApplyGutter(view As TextBufferView, gutter As LineNumberGutter, show As Boolean) As Integer
            gutter.Visible = show
            If Not show Then
                gutter.Width = 0
                Return 0
            End If
            Dim width As Integer = gutter.RequiredWidth()
            gutter.Left = view.Left
            gutter.Top = view.Top
            gutter.Width = width
            gutter.Height = view.Height
            view.Left += width
            view.Width = Math.Max(1, view.Width - width)
            Return width
        End Function

        ''' <summary>Called after the preferences changed what is shown.</summary>
        Friend Sub ApplyLineNumberPreferences()
            Me.LayoutChrome()
            Me.Invalidate()
        End Sub

        ''' <summary>Draws the screen, then the places where the border between the two editors meets the borders above and below.</summary>
        Public Overrides Sub Render(screen As Screen)
            ' the joints are drawn over the panes but under the dialogs, which are drawn after them (a joint drawn last would show through a dialog)
            Dim column As Integer = _convertedPane.Left
            Dim popups As New List(Of Control)
            For Each control As Control In Me.Controls
                If TypeOf control Is FormDialog OrElse TypeOf control Is Menu OrElse TypeOf control Is NoticeDialog OrElse TypeOf control Is DisplayDialog OrElse TypeOf control Is FileDialog Then
                    popups.Add(control)
                Else
                    control.Render(screen)
                End If
            Next
            screen.DrawString(column, _sourcePane.Top, ChrW(&H252C).ToString(), ConsoleColor.Gray, ConsoleColor.DarkBlue)
            screen.DrawString(column, _sourcePane.Top + _sourcePane.Height - 1, ChrW(&H2534).ToString(), ConsoleColor.Gray, ConsoleColor.DarkBlue)
            For Each control As Control In popups
                control.Render(screen)
            Next
        End Sub

        Private Sub MainScreen_Resize(sender As Object, e As BufferSizeEvent) Handles Me.Resize
            Me.LayoutChrome()
            Me.Invalidate()
        End Sub

        ''' <summary>How many characters wide the lines of the progress dialog are.</summary>
        Friend ReadOnly Property ProgressWidth As Integer
            Get
                Return Math.Max(20, Math.Min(64, Me.Width - 10))
            End Get
        End Property

        ''' <summary>The progress of a conversion is a dialog with a button that stops it, as in the Windows Forms app.</summary>
        Friend Sub SetProgressVisible(visible As Boolean)
            If Not visible Then
                _progressDialog?.Dismiss()
                _progressDialog = Nothing
                Me.Invalidate()
                Return
            End If
            If _progressDialog IsNot Nothing Then
                Return
            End If
            Dim dialog As New FormDialog With {.Title = "Converting", .Size = FormDialogSize.Content, .TopPadding = 1, .BottomPadding = 0, .MinimumWidth = ProgressWidth + 6}
            _progressTitle = dialog.AddText("", centered:=False)
            _progressLine = dialog.AddText("", centered:=False)
            _progressBar = dialog.AddText("", centered:=False)
            _progressDetail = dialog.AddText("", centered:=False)
            dialog.AddButton("< Abort >", "A"c, Sub() Me.AbortConversion(), closes:=False, isCancel:=True, isDefault:=True)
            _progressDialog = dialog
            dialog.Show(Me)
        End Sub

        ''' <summary>A question of the conversion is asked on its own, not on top of the progress: it is put away while the dialog of the question is open.</summary>
        Friend Sub PutAwayProgress()
            _progressDialog?.Dismiss()
        End Sub

        Friend Sub BringBackProgress()
            If _progressDialog IsNot Nothing AndAlso Not _progressDialog.IsOpen AndAlso _progress.IsBusy Then
                _progressDialog.Show(Me)
            End If
        End Sub

        Friend Sub ShowProgress(title As String, line As String, bar As String, detail As String)
            If _progressLine Is Nothing Then
                Return
            End If
            _progressTitle.Text = title
            _progressLine.Text = line
            _progressBar.Text = bar
            _progressDetail.Text = detail
            Me.Invalidate()
        End Sub

        ''' <summary>The status line: the message, or the keys that can be used.</summary>
        Friend Sub SetStatus(message As String)
            _statusText = If(message, "")
            _statusLabel.Text = If(_statusText.Length > 0, _statusText, DefaultStatus)
            Me.Invalidate()
        End Sub

        Private Sub MainScreen_BeforeRender(sender As Object, e As EventArgs) Handles Me.BeforeRender
            ' the numbers get a column when the lines come to another digit
            If (_settings.ShowSourceLineNumbers AndAlso _sourceGutter.RequiredWidth() <> _gutterWidths.Source) OrElse
               (_settings.ShowDestinationLineNumbers AndAlso _convertedGutter.RequiredWidth() <> _gutterWidths.Converted) Then
                Me.LayoutChrome()
            End If
            ' while a dialog is open the status line tells what its keys are
            Dim hint As String = Me.PopupControl?.StatusHint
            If Not String.Equals(hint, _statusHint) Then
                _statusHint = hint
                _versionLabel.Visible = hint Is Nothing
                _statusLabel.Text = If(hint, If(_statusText.Length > 0, _statusText, DefaultStatus))
                Me.Invalidate()
            End If
        End Sub

        Private Sub MainScreen_BeforeKeyDown(sender As Object, e As KeyEvent) Handles Me.BeforeKeyDown
            If Me.PopupControl IsNot Nothing Then
                Return
            End If
            If e.KeyDown AndAlso Me.HandleHotkey(e) Then
                e.Handled = True
                Return
            End If
            Select Case e.VirtualKey
                Case VirtualKey.VK_ESCAPE
                    If _progress.IsBusy Then
                        Me.AbortConversion()
                        e.Handled = True
                    End If
                Case VirtualKey.VK_F5
                    Me.ConvertSnippet()
                    e.Handled = True
                Case VirtualKey.VK_F6
                    Me.SwitchPane((e.ControlKeyState And ControlKeyState.SHIFT_PRESSED) <> 0)
                    e.Handled = True
                Case VirtualKey.VK_F10, VirtualKey.VK_MENU
                    Dim ctrl As Boolean = (e.ControlKeyState And (ControlKeyState.LEFT_CTRL_PRESSED Or ControlKeyState.RIGHT_CTRL_PRESSED)) <> 0
                    If Not ctrl AndAlso Not _mainMenu.IsActive() AndAlso _mainMenu IsNot Me.ActiveControl Then
                        _mainMenu.Activate(Me, Me.ActiveControl)
                    End If
                Case VirtualKey.VK_RETURN
                    If _activeView Is _errorView Then
                        Me.GoToErrorLine()
                        e.Handled = True
                    End If
            End Select
        End Sub

        ''' <summary>
        ''' The keys of the window: Ctrl+S converts the snippet, Ctrl+T the top level statements, Alt+A saves the result, Ctrl+O opens a C# file, Ctrl+Shift+O a project or
        ''' solution, Ctrl+Shift+F a folder, Ctrl+, the preferences and Alt+X ends the program, and the keys of an editor (Ctrl+Z, Ctrl+Y, Ctrl+X, Ctrl+C, Ctrl+V and
        ''' Ctrl+A) do what they do in any editor. The editors keep the other WordStar keys, and the Ctrl+K and Ctrl+Q commands.
        ''' </summary>
        Private Function HandleHotkey(e As KeyEvent) As Boolean
            If TypeOf Me.ActiveControl Is MenuItem OrElse TypeOf Me.ActiveControl Is Menu OrElse _progress.IsBusy OrElse _jobRunning Then
                Return False
            End If
            If _activeView IsNot Nothing AndAlso _activeView.IsChordPending Then
                Return False
            End If
            Dim ctrl As Boolean = (e.ControlKeyState And (ControlKeyState.LEFT_CTRL_PRESSED Or ControlKeyState.RIGHT_CTRL_PRESSED)) <> 0
            Dim alt As Boolean = (e.ControlKeyState And (ControlKeyState.LEFT_ALT_PRESSED Or ControlKeyState.RIGHT_ALT_PRESSED)) <> 0
            Dim shift As Boolean = (e.ControlKeyState And ControlKeyState.SHIFT_PRESSED) <> 0
            Dim view As TextBufferView = If(_activeView, _sourceView)
            If alt AndAlso Not ctrl Then
                Select Case e.VirtualKey
                    Case VirtualKey.VK_A
                        If _convertedBuffer.Text.Length > 0 Then
                            Me.Post(AddressOf Me.ShowSaveConverted)
                        End If
                        Return True
                    Case VirtualKey.VK_X
                        Me.Post(AddressOf Me.RequestExit)
                        Return True
                End Select
                Return False
            End If
            If Not ctrl Then
                Return False
            End If
            If shift Then
                Select Case e.VirtualKey
                    Case VirtualKey.VK_O
                        Me.Post(AddressOf Me.ShowOpenProjectDialog)
                        Return True
                    Case VirtualKey.VK_F
                        Me.Post(AddressOf Me.ShowOpenFolderDialog)
                        Return True
                End Select
                Return False
            End If
            Select Case CInt(e.VirtualKey)
                Case VirtualKey.VK_S
                    Me.Post(AddressOf Me.ConvertSnippet)
                Case VirtualKey.VK_T
                    Me.Post(AddressOf Me.ConvertTopLevelStatements)
                Case VirtualKey.VK_O
                    Me.Post(AddressOf Me.ShowOpenSourceDialog)
                Case &HBC ' the comma
                    Me.Post(AddressOf Me.ShowPreferences)
                Case VirtualKey.VK_Z
                    Me.Post(AddressOf view.Undo)
                Case VirtualKey.VK_Y
                    Me.Post(AddressOf view.Redo)
                Case VirtualKey.VK_X
                    Me.Post(Sub() view.Edit(AddressOf view.CutSelectedText))
                Case VirtualKey.VK_C
                    Me.Post(AddressOf view.CopySelectedText)
                Case VirtualKey.VK_V
                    Me.Post(Sub() view.Edit(AddressOf view.PasteFromClipboard))
                Case VirtualKey.VK_A
                    Me.Post(AddressOf view.SelectAll)
                Case Else
                    Return False
            End Select
            Return True
        End Function

        Private Sub SwitchPane(backwards As Boolean)
            Dim views As TextBufferView() = {_sourceView, _convertedView, _errorView}
            Dim index As Integer = Array.IndexOf(views, _activeView)
            _activeView = views((index + If(backwards, views.Length - 1, 1)) Mod views.Length)
            Me.ActiveControl = _activeView
            Me.Invalidate()
        End Sub

        ''' <summary>Enter on an error moves to the line of the Visual Basic that it is about.</summary>
        Private Sub GoToErrorLine()
            If _errorView.CursorRow >= _errorBuffer.Lines.Count Then
                Return
            End If
            Dim text As String = _errorBuffer.Lines(_errorView.CursorRow).Text
            Dim at As Integer = text.IndexOf("Line = ", StringComparison.Ordinal)
            If at < 0 Then
                Return
            End If
            Dim digits As String = New String(text.Substring(at + 7).TakeWhile(AddressOf Char.IsDigit).ToArray())
            Dim line As Integer
            If Integer.TryParse(digits, line) AndAlso line > 0 Then
                _convertedView.MoveCursor(Math.Min(line - 1, Math.Max(0, _convertedBuffer.Lines.Count - 1)), 0)
                _activeView = _convertedView
                Me.ActiveControl = _convertedView
                Me.Invalidate()
            End If
        End Sub

        Friend Sub RequestExit()
            If _progress.IsBusy Then
                Me.AbortConversion()
            End If
            TuiSettingsStore.SaveState(_state)
            TuiSettingsStore.SaveSettings(_settings)
            Me.Dispose()
            Environment.Exit(0)
        End Sub

        Private Sub AbortConversion()
            Try
                _session.CancellationTokenSource?.Cancel()
            Catch ex As ObjectDisposedException
                ' it is over already
            End Try
            _progress.MarkAborting()
            Me.SetStatus("Stopping the conversion...")
        End Sub

        Private _colorizeVersions As New Dictionary(Of TextBuffer, Integer)
        Private _convertedMarks As List(Of (Row As Integer, Column As Integer, Length As Integer))

        ''' <summary>Colours the code of a buffer once it has not changed for a moment, so that typing and loading do not wait for the classifying.</summary>
        Private Sub ScheduleColorizing(buffer As TextBuffer, language As String)
            Dim version As Integer
            SyncLock _colorizeVersions
                _colorizeVersions.TryGetValue(buffer, version)
                version += 1
                _colorizeVersions(buffer) = version
            End SyncLock
            Task.Delay(600).ContinueWith(Sub() Me.Post(Sub()
                                                           Dim current As Integer
                                                           SyncLock _colorizeVersions
                                                               _colorizeVersions.TryGetValue(buffer, current)
                                                           End SyncLock
                                                           If current = version Then
                                                               TuiColorizer.Apply(buffer, language, ConsoleColor.Gray, ConsoleColor.DarkBlue, Me, If(ReferenceEquals(buffer, _convertedBuffer), Function() _convertedMarks, Nothing))
                                                           End If
                                                       End Sub), TaskScheduler.Default)
        End Sub

        Private Sub ClearAll()
            If _progress.IsBusy Then
                Return
            End If
            _sourceBuffer.Text = ""
            _sourceView.MoveCursor(0, 0)
            _convertedBuffer.Text = ""
            _convertedView.MoveCursor(0, 0)
            _errorBuffer.Text = ""
            _errorView.MoveCursor(0, 0)
            _errorPane.Title = "Errors"
            Me.Invalidate()
        End Sub

        Private Sub CopyConvertedCode()
            If _convertedBuffer.Text.Length > 0 Then
                TextClipboard.SetText(_convertedBuffer.Text)
                Me.SetStatus("The Visual Basic was copied.")
            End If
        End Sub

        Private Sub ShowReportIssue()
            Me.ShowMessage("Report an Issue", "Tell what went wrong at", "https://github.com/paulcohen/CSharpToVB/issues")
        End Sub

        Private Sub ShowAbout()
            Dim version As Version = GetType(MainScreen).Assembly.GetName().Version
            Dim dialog As New FormDialog With {.MinimumWidth = 49}
            dialog.AddText("C# to Visual Basic converter")
            dialog.AddText($"Version {version.Major}.{version.Minor}.{version.Build} (terminal)")
            dialog.AddText("Copyright (c) .NET Foundation and Contributors")
            dialog.AddButton("<  OK  >", "O"c, isDefault:=True, isCancel:=True)
            dialog.Show(Me)
        End Sub

        ''' <summary>A message with an OK button, on the thread of the screen.</summary>
        Friend Sub ShowMessage(title As String, ParamArray lines As String())
            Dim dialog As New FormDialog With {.Title = title, .MinimumWidth = 49}
            For Each line As String In lines
                dialog.AddText(line)
            Next
            dialog.AddButton("<  OK  >", "O"c, isDefault:=True, isCancel:=True)
            dialog.Show(Me)
        End Sub

    End Class

End Namespace
