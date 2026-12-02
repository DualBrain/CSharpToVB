' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>
''' What the conversion of folders, zips, projects and solutions needs from the program that runs it: where to show progress, where the state of the
''' conversion is kept, how to cancel. The Windows Forms app implements it with its main form; another front end (a command line, a TUI) implements
''' it with what it has.
''' </summary>
Public Interface IConversionHost

    ''' <summary>What the conversion keeps while it runs.</summary>
    ReadOnly Property Session As ConversionSession

    ''' <summary>Where the progress is shown.</summary>
    ReadOnly Property Progress As IProgressDisplay

    ''' <summary>The line that says what the program is doing now (the status bar of the window).</summary>
    Property StatusText As String

    ''' <summary>Whether the program shows that it is busy (the wait cursor).</summary>
    Property BusyCursor As Boolean

    ''' <summary>Runs an action on the thread of the user interface (at once when it is that thread).</summary>
    Sub RunOnUi(action As Action)

    ''' <summary>Empties the lists of the files and the errors of the last conversion.</summary>
    Sub ClearFileLists()

    ''' <summary>Empties the C# and the Visual Basic that are shown.</summary>
    Sub ClearBuffers()

    ''' <summary>Makes the places where the C# and the Visual Basic are shown fit the window.</summary>
    Sub ResizeBuffers()

    ''' <summary>Lets the user work (True) or not (False) while a conversion runs: the menus, the editors and the find bar.</summary>
    Sub SetEditingEnabled(enabled As Boolean)

    ''' <summary>Remembers the last solution that was converted.</summary>
    Sub ShowLastSolution(solutionFile As String)

    ''' <summary>Remembers the last project that was converted.</summary>
    Sub ShowLastProject(projectFile As String)

    ''' <summary>Adds a file that was converted to the list of recent files.</summary>
    Sub NoteRecentFile(path As String)

    ''' <summary>Shows the converted Visual Basic (and the places in it that do not compile).</summary>
    Sub ShowConvertedCode(convertedCode As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)))

    ''' <summary>Shows what went wrong with the conversion of the file that is open, where the Visual Basic would be.</summary>
    Sub ShowConversionFailure(message As String)

    ''' <summary>Empties the place where the Visual Basic is shown.</summary>
    Sub ClearConvertedCode()

    ''' <summary>Tells the user how a conversion ended: what happened and what is left to do.</summary>
    Sub ShowResult(headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing)

    ''' <summary>Ends the program.</summary>
    Sub CloseHost()

End Interface
