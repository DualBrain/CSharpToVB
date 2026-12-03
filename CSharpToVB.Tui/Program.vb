' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp

Namespace CSharpToVB.Tui

    ''' <summary>The terminal front end of the C# to Visual Basic converter.</summary>
    Public Module Program

        Public Function Main(args As String()) As Integer
            If args.Any(Function(a As String) a = "--help" OrElse a = "-h" OrElse a = "-?") Then
                Console.WriteLine("C# to Visual Basic converter (terminal and command line)")
                Console.WriteLine()
                Console.WriteLine(CliOptions.Usage)
                Return 0
            End If
            If args.Any(Function(a As String) a = "--version") Then
                Console.WriteLine(GetType(MainScreen).Assembly.GetName().Version.ToString(3))
                Return 0
            End If
            Dim options As CliOptions = CliOptions.Parse(args)
            If options.Error IsNot Nothing Then
                Console.Error.WriteLine(options.Error)
                Return CliRunner.BadCommandLine
            End If
            If options.Gui Then
                Return LaunchGui(options, args)
            End If
            ' started with nothing, from a terminal, on Windows: the window of the application is what is wanted (the terminal where it is not there, or elsewhere)
            If args.Length = 0 AndAlso OperatingSystem.IsWindows() AndAlso Not Console.IsInputRedirected AndAlso Not Console.IsOutputRedirected AndAlso FindGui() IsNot Nothing Then
                Return LaunchGui(options, args)
            End If
            ' with an input, or options, or when nothing is a terminal, the converter does what it is told and ends (--tui opens the windows instead)
            If Not options.Tui AndAlso (options.WantsCli OrElse options.Input IsNot Nothing OrElse Console.IsInputRedirected OrElse Console.IsOutputRedirected) Then
                Return New CliRunner(options).RunAsync().GetAwaiter().GetResult()
            End If

            Dim target As String = Nothing
            If options.Input IsNot Nothing Then
                target = Path.GetFullPath(options.Input)
                If Not File.Exists(target) AndAlso Not Directory.Exists(target) Then
                    Console.Error.WriteLine($"Not found: {target}")
                    Return 1
                End If
            End If

            Dim settings As PlainConversionSettings = TuiSettingsStore.LoadSettings()
            Dim state As TuiState = TuiSettingsStore.LoadState()
            ConversionResult.IndentationSize = Math.Min(8, Math.Max(1, settings.IndentationSize))
            Dim previousTitle As String = RememberTitle()
            Dim window As MainScreen = Nothing
            Try
                window = New MainScreen(settings, state)
                ConversionContext.DefaultSettings = settings
                ConversionContext.DefaultPrompts = New TuiPrompts(window)
                ' Ctrl+Break ends the program through the screen, which gives the terminal back as it was
                Dim exitWindow As MainScreen = window
                AddHandler Console.CancelKeyPress, Sub(sender As Object, e As ConsoleCancelEventArgs)
                                                       e.Cancel = True
                                                       exitWindow.Post(AddressOf exitWindow.RequestExit)
                                                   End Sub
                window.Post(AddressOf window.Start)
                If target IsNot Nothing Then
                    window.Post(Sub() window.Open(target))
                End If
                ConsoleGUI.Screen.NavigateTo(window)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is PlatformNotSupportedException
                window?.Dispose()
                window = Nothing
                Console.Error.WriteLine("The converter stopped: " & ex.Message)
                Return 1
            Finally
                window?.Dispose()
                If previousTitle IsNot Nothing Then
                    Console.Title = previousTitle
                End If
            End Try
            Return 0
        End Function

        ' the folder of the program itself: a single file program unpacks what it holds to a folder of its own, which is not where it was put
        Private Function GuiFolder() As String
            Return If(Path.GetDirectoryName(Environment.ProcessPath), AppContext.BaseDirectory)
        End Function

        ''' <summary>The Windows app, or Nothing when it is not with this program.</summary>
        Private Function FindGui() As String
            ' a dotnet tool is started through a small launcher in the tools folder, and the files of the tool (the window too) are in a folder of its own,
            ' which is where the program was loaded from; a single file program has them next to it
            Dim folders As String() = {GuiFolder(), AppContext.BaseDirectory}
            Return folders.SelectMany(Function(folder As String) {Path.Combine(folder, "csharptovb.exe"), Path.Combine(folder, "gui", "csharptovb.exe")}).FirstOrDefault(Function(path As String) File.Exists(path))
        End Function

        ''' <summary>Starts the Windows Forms app (csharptovb.exe), which is looked for next to this program (or in a folder named gui there), and leaves it running.</summary>
        Private Function LaunchGui(options As CliOptions, args As String()) As Integer
            If Not OperatingSystem.IsWindows() Then
                Console.Error.WriteLine("The window is for Windows only, --tui opens the converter in the terminal.")
                Return 1
            End If
            Dim exe As String = FindGui()
            If exe Is Nothing Then
                Console.Error.WriteLine($"The Windows app (csharptovb.exe) was not found in {GuiFolder()}. Use --tui for the terminal.")
                Return 1
            End If
            Dim start As New Diagnostics.ProcessStartInfo(exe) With {.UseShellExecute = True, .WorkingDirectory = Path.GetDirectoryName(exe)}
            ' what was given goes on to the window: its options, and the input (a path is made whole here, as the window starts somewhere else)
            Dim location As RemoteLocation = Nothing
            For Each arg As String In args
                If arg.Equals("--gui", StringComparison.OrdinalIgnoreCase) Then
                    Continue For
                End If
                If arg = options.Input AndAlso arg <> "-" AndAlso Not RemoteSources.TryParse(arg, location) Then
                    start.ArgumentList.Add(Path.GetFullPath(arg))
                Else
                    start.ArgumentList.Add(arg)
                End If
            Next
            Diagnostics.Process.Start(start)?.Dispose()
            Return 0
        End Function

        ' Windows can say what the title of the window was (so that it can be put back); other systems can't.
        Private Function RememberTitle() As String
            If Not OperatingSystem.IsWindows() Then
                Return Nothing
            End If
            Try
                Return Console.Title
            Catch ex As IOException
                Return Nothing
            End Try
        End Function

    End Module

End Namespace
