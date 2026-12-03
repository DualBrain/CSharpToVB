---
languages:
- vb
products:
- dotnet
page_type: Code Converter
name: "CSharpToVB (Visual Basic)"
description: "C# to VB Converter"
---

[![Build status badge](https://github.com/dualbrain/CSharpToVB/workflows/CI/badge.svg)](https://github.com/dualbrain/CSharpToVB/actions "Build status")

# C# to VB.Net Converter

Converts C# to Visual Basic while trying to preserve comments, formatting and as many directives as possible. It converts snippets, files, folders, zips, projects and solutions, and links to code on GitHub or GitLab. After conversion it tries to compile the code. If a file can't be compiled it can be added to an ignore list so you can continue to process other files.

There are three ways to use it, all with the same converter:

| | What it is | Runs on |
|---|---|---|
| `cs2vb` | the command line, and a terminal window (`cs2vb --tui`) in the style of the QuickBASIC editor | Windows, Linux and macOS |
| `csharptovb` | the Windows Forms application (`cs2vb --gui` starts it) | Windows |

## Install

```
dotnet tool install --global cs2vb
```

This needs the .NET 10 runtime. The tool carries the Windows application too, in a `gui` folder; it is started with `cs2vb --gui` and needs the .NET Desktop runtime.

Self-contained programs (no .NET needed) of `cs2vb` for Windows, Linux and macOS and of the Windows application are on the [Releases](https://github.com/DualBrain/CSharpToVB/releases) page.

## Use

```
cs2vb                                 open the Windows application (on Windows; the terminal window elsewhere)
cs2vb .                               convert the current folder into ..\<folder>_vb
cs2vb MyApp.sln                       convert a solution (or a .csproj)
cs2vb Program.cs                      print the Visual Basic of a file
cs2vb Program.cs -o Program.vb        write it to a file
cs2vb app.zip                         convert a zip of C# code
cs2vb https://github.com/owner/repo   download and convert code (also GitLab, gists and links to zip files)
echo "var x = 1;" | cs2vb -           convert what is on the standard input
cs2vb --tui [input]                   the terminal window
cs2vb --gui [input]                   the Windows application
cs2vb --help                          every option
```

Progress is shown on the standard error output and the report on the standard output (`-q` for just a line, `--report <file>` to keep the report as Markdown). When the folder for the converted files already has files in it, nothing is converted unless `--existing` says what to do with them (`overwrite`, `recycle`, `backup`, `backup-replace`, `zip` or `delete`). The exit code is 0 when converted, 1 when failed or stopped, 2 when the command line is wrong and 3 when converted with files left to fix by hand.

In the Windows application and the terminal window you can also type or paste C# into the left pane, or open a file, folder, project or solution from the menus, or drop one on the window.

## Requires

- .NET 10.0 to use the converter, and to build it
- Converted code needs .NET 10 or later to compile, because the converter uses the Visual Basic feature that allows a comment after a line continuation (`_ ' comment`) to keep most comments and formatting

## Technologies

- Windows Forms (the application)
- A character-cell user interface of its own (the terminal window)
- dotnet, Roslyn

## License

- MIT

## Topics

- Code Converter

## Acknowledgements

- [Paul M Cohen](https://github.com/paul1956/CSharpToVB) for creating and maintaining the project for many years.
