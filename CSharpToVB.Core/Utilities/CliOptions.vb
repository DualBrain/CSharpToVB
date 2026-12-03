' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp

    ''' <summary>What the command line asks for when the converter runs without its windows.</summary>
    Friend NotInheritable Class CliOptions

        Friend Property Input As String
        Friend Property Output As String
        Friend Property Existing As ExistingTargetAction?
        Friend Property Quiet As Boolean
        Friend Property Verbose As Boolean
        Friend Property AssumeYes As Boolean
        Friend Property ReportPath As String
        Friend Property TopLevel As Boolean?
        Friend Property Framework As String
        Friend Property OptionExplicit As String
        Friend Property OptionInfer As String
        Friend Property OptionStrict As String
        Friend Property OptionCompare As String
        Friend Property OptionsInCode As Boolean
        Friend Property WrapOverflow As Boolean
        Friend Property IndentationSize As Integer?
        Friend ReadOnly Property DisabledRewriters As New List(Of String)
        Friend Property IncludeGenerated As Boolean
        Friend Property IncludeBinAndObj As Boolean
        Friend Property IncludeTestResources As Boolean
        Friend Property Preferences As Boolean
        Friend Property Tui As Boolean
        Friend Property Gui As Boolean

    ' <summary>What the Windows app was started with: the options that apply to it (the settings of a conversion), read once at startup.</summary>
    Friend Shared Property Startup As CliOptions

        ''' <summary>True when something other than a path was given: the converter then does its work and ends, with no windows.</summary>
        Friend Property WantsCli As Boolean

        Friend Property [Error] As String

        Friend Const Usage As String = "Usage:
  cs2vb                                opens the Windows window on Windows (the terminal where it is not there, and elsewhere)
  cs2vb <input> [options]              converts the input and ends, with no windows
  cs2vb --tui [input]                  opens the converter in the terminal (and converts the input there)
  cs2vb --gui [input] [options]         opens the converter in its Windows window (Windows only), with the input opened

<input> is a folder (cs2vb . converts the current folder), a .csproj, .sln or .slnx file, a .zip file, a .cs file,
a link to code on GitHub, GitLab or a gist or to a zip file, or - for C# on the standard input.
Without -o the converted files are put next to the input in a folder named like it with _vb added: cs2vb . in
C:\src\App puts them in C:\src\App_vb. With - or a .cs file and no -o, the Visual Basic is written to the standard output.

Options:
  -o, --output <path>      the folder of the converted files (a .vb file or folder for a .cs file)
      --existing <what>    what to do when the output folder has files in it: abort (the default),
                           overwrite, recycle, backup, backup-replace, zip or delete
  -y, --yes                answer yes to the questions that are asked; without it a question is answered
                           with its safe answer when there is no one to ask
      --top-level          convert a .cs file as a top level program (without it, a file of statements is one)
      --report <file>      write the report of the conversion to a file
  -q, --quiet              say nothing but errors
  -v, --verbose            say which file is converted
      --framework <name>   the framework the code is for (NETCOREAPP, NETFRAMEWORK, ...)
      --option-explicit <on|off>, --option-infer <on|off>, --option-strict <on|off>, --option-compare <binary|text>
      --options-in-code    write the Option statements into the converted files
      --wrap-overflow      wrap long lines
      --indent <1-8>       spaces of one level of indentation
      --disable-rewriter <name>   leave one rewriter off (can be given more than once)
      --include-generated, --include-bin-obj, --include-test-resources   convert what is left out by default
      --preferences        start from the preferences saved by the terminal window
      --tui                open the converter in the terminal, and convert the input there
      --gui                open the Windows window (csharptovb.exe, which has to be next to cs2vb)
  -h, --help               this text
      --version            the version

Exit codes: 0 converted, 1 failed or stopped, 2 the command line is wrong, 3 converted, with files left to fix by hand."

        ''' <summary>Reads the arguments; <see cref="[Error]"/> says what is wrong with them.</summary>
        Friend Shared Function Parse(args As String()) As CliOptions
            Dim options As New CliOptions
            Dim i As Integer = 0
            Dim value As Func(Of String, String) = Function(name As String) As String
                                                       i += 1
                                                       If i >= args.Length Then
                                                           options.Error = $"{name} needs a value."
                                                           Return Nothing
                                                       End If
                                                       Return args(i)
                                                   End Function
            While i < args.Length AndAlso options.Error Is Nothing
                Dim arg As String = args(i)
                Dim name As String = arg
                Dim inline As String = Nothing
                Dim equals As Integer = arg.IndexOf("="c)
                If arg.StartsWith("--", StringComparison.Ordinal) AndAlso equals > 0 Then
                    name = arg.Substring(0, equals)
                    inline = arg.Substring(equals + 1)
                End If
                Dim take As Func(Of String) = Function() If(inline, value(name))
                Select Case name.ToLowerInvariant()
                    Case "-o", "--output"
                        options.Output = take()
                        options.WantsCli = True
                    Case "--existing"
                        options.Existing = ParseExisting(take(), options)
                        options.WantsCli = True
                    Case "-y", "--yes"
                        options.AssumeYes = True
                        options.WantsCli = True
                    Case "-q", "--quiet"
                        options.Quiet = True
                        options.WantsCli = True
                    Case "-v", "--verbose"
                        options.Verbose = True
                        options.WantsCli = True
                    Case "--report"
                        options.ReportPath = take()
                        options.WantsCli = True
                    Case "--top-level"
                        options.TopLevel = True
                        options.WantsCli = True
                    Case "--framework"
                        options.Framework = take()
                        options.WantsCli = True
                    Case "--option-explicit"
                        options.OptionExplicit = OnOff(take(), name, options)
                        options.WantsCli = True
                    Case "--option-infer"
                        options.OptionInfer = OnOff(take(), name, options)
                        options.WantsCli = True
                    Case "--option-strict"
                        options.OptionStrict = OnOff(take(), name, options)
                        options.WantsCli = True
                    Case "--option-compare"
                        Dim text As String = take()
                        If text IsNot Nothing Then
                            If text.Equals("binary", StringComparison.OrdinalIgnoreCase) Then
                                options.OptionCompare = "Binary"
                            ElseIf text.Equals("text", StringComparison.OrdinalIgnoreCase) Then
                                options.OptionCompare = "Text"
                            Else
                                options.Error = $"{name} is binary or text."
                            End If
                        End If
                        options.WantsCli = True
                    Case "--options-in-code"
                        options.OptionsInCode = True
                        options.WantsCli = True
                    Case "--wrap-overflow"
                        options.WrapOverflow = True
                        options.WantsCli = True
                    Case "--indent"
                        Dim text As String = take()
                        Dim size As Integer
                        If text IsNot Nothing Then
                            If Integer.TryParse(text, size) AndAlso size >= 1 AndAlso size <= 8 Then
                                options.IndentationSize = size
                            Else
                                options.Error = $"{name} is a number from 1 to 8."
                            End If
                        End If
                        options.WantsCli = True
                    Case "--disable-rewriter"
                        Dim text As String = take()
                        If text IsNot Nothing Then
                            options.DisabledRewriters.Add(text)
                        End If
                        options.WantsCli = True
                    Case "--include-generated"
                        options.IncludeGenerated = True
                        options.WantsCli = True
                    Case "--include-bin-obj"
                        options.IncludeBinAndObj = True
                        options.WantsCli = True
                    Case "--include-test-resources"
                        options.IncludeTestResources = True
                        options.WantsCli = True
                    Case "--preferences"
                        options.Preferences = True
                        options.WantsCli = True
                    Case "--cli"
                        options.WantsCli = True
                    Case "--tui"
                        options.Tui = True
                    Case "--gui"
                        options.Gui = True
                    Case Else
                        If arg.Length > 1 AndAlso arg(0) = "-"c Then
                            options.Error = $"Unknown option {arg}. cs2vb --help lists the options."
                        ElseIf options.Input IsNot Nothing Then
                            options.Error = $"Only one input can be converted at a time, {arg} is a second one."
                        Else
                            options.Input = arg
                        End If
                End Select
                i += 1
            End While
            If options.Error Is Nothing AndAlso options.Tui AndAlso options.Gui Then
                options.Error = "--tui and --gui can't be given together."
            End If
            Return options
        End Function

        Private Shared Function OnOff(text As String, name As String, options As CliOptions) As String
            If text Is Nothing Then
                Return Nothing
            End If
            If text.Equals("on", StringComparison.OrdinalIgnoreCase) Then
                Return "On"
            End If
            If text.Equals("off", StringComparison.OrdinalIgnoreCase) Then
                Return "Off"
            End If
            options.Error = $"{name} is on or off."
            Return Nothing
        End Function

        Private Shared Function ParseExisting(text As String, options As CliOptions) As ExistingTargetAction?
            If text Is Nothing Then
                Return Nothing
            End If
            Select Case text.ToLowerInvariant()
                Case "abort", "stop"
                    Return ExistingTargetAction.Abort
                Case "overwrite"
                    Return ExistingTargetAction.Overwrite
                Case "recycle"
                    Return ExistingTargetAction.RecycleBin
                Case "backup"
                    Return ExistingTargetAction.BackupFolder
                Case "backup-replace"
                    Return ExistingTargetAction.BackupFolderReplace
                Case "zip"
                    Return ExistingTargetAction.ZipBackup
                Case "delete"
                    Return ExistingTargetAction.Delete
            End Select
            options.Error = "--existing is abort, overwrite, recycle, backup, backup-replace, zip or delete."
            Return Nothing
        End Function

    End Class

