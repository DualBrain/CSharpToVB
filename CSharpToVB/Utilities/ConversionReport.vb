' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text

''' <summary>
''' A file that was not converted, or whose conversion does not compile, with what is needed to understand why.
''' </summary>
Friend NotInheritable Class ConversionProblem

    Friend Sub New(path As String, summary As String, details As IReadOnlyList(Of String))
        Me.Path = path
        Me.Summary = summary
        Me.Details = details
    End Sub

    Friend ReadOnly Property Path As String
    Friend ReadOnly Property Summary As String
    Friend ReadOnly Property Details As IReadOnlyList(Of String)

End Class

''' <summary>
''' Shows the result of a conversion of many files, with a report of the problems that can be copied.
''' </summary>
Friend Module ConversionReport

    Private Const MaxErrorsPerFile As Integer = 8

    ''' <summary>
    ''' Describes the compile errors of a converted file: the error, and the Visual Basic line it is about.
    ''' </summary>
    Friend Function DescribeCompileErrors(failures As IReadOnlyList(Of Microsoft.CodeAnalysis.Diagnostic), convertedCode As String) As List(Of String)
        Dim lines As String() = convertedCode.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0))
        Dim details As New List(Of String)
        For Each failure As Microsoft.CodeAnalysis.Diagnostic In failures.Take(MaxErrorsPerFile)
            Dim lineIndex As Integer = failure.Location.GetLineSpan.StartLinePosition.Line
            details.Add($"{failure.Id} line {lineIndex + 1}: {failure.GetMessage()}")
            If lineIndex >= 0 AndAlso lineIndex < lines.Length Then
                details.Add($"    VB: {lines(lineIndex).Trim()}")
            End If
        Next
        If failures.Count > MaxErrorsPerFile Then
            details.Add($"(and {failures.Count - MaxErrorsPerFile} more)")
        End If
        Return details
    End Function

    Private Const UnconvertedBranchMarker As String = "inactive branch not converted"

    ''' <summary>
    ''' The places of converted code the converter marked with a TODO comment: what it could not do, or did not do
    ''' completely, so that it is left to be done by hand. Each is the line number and the comment.
    ''' </summary>
    Friend Function FindWorkItems(convertedCode As String) As List(Of String)
        Dim items As New List(Of String)
        If String.IsNullOrEmpty(convertedCode) OrElse convertedCode.IndexOf("TODO", StringComparison.Ordinal) < 0 Then
            Return items
        End If
        Dim lines As String() = convertedCode.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0))
        For index As Integer = 0 To lines.Length - 1
            Dim text As String = lines(index).Trim()
            Dim at As Integer = text.IndexOf("TODO", StringComparison.Ordinal)
            If at < 0 OrElse text.Contains("END TODO", StringComparison.Ordinal) Then
                Continue For
            End If
            Dim comment As String = text.Substring(at)
            items.Add($"line {index + 1}: {If(comment.Length > 170, comment.Substring(0, 170) & "...", comment)}")
        Next
        Return items
    End Function

    ''' <summary>
    ''' Tells the TODO comments the converter left from those that are in the C# itself, which were carried over as
    ''' comments: the text of one of the author's is a text of the C#.
    ''' </summary>
    Friend Function SplitWorkItems(items As IReadOnlyList(Of String), sourceText As String) As (Converter As List(Of String), Author As List(Of String))
        Dim converter As New List(Of String)
        Dim author As New List(Of String)
        Dim inSource As New HashSet(Of String)(StringComparer.Ordinal)
        If Not String.IsNullOrEmpty(sourceText) Then
            For Each line As String In sourceText.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0))
                Dim at As Integer = line.IndexOf("TODO", StringComparison.Ordinal)
                If at >= 0 Then
                    inSource.Add(TodoText(line.Substring(at + 4)))
                End If
            Next
        End If
        For Each item As String In items
            Dim text As String = item
            Dim colon As Integer = text.IndexOf(": ", StringComparison.Ordinal)
            If text.StartsWith("line ", StringComparison.Ordinal) AndAlso colon > 0 Then
                text = text.Substring(colon + 2)
            End If
            Dim at As Integer = text.IndexOf("TODO", StringComparison.Ordinal)
            If at >= 0 AndAlso inSource.Contains(TodoText(text.Substring(at + 4))) Then
                author.Add(item)
            Else
                converter.Add(item)
            End If
        Next
        Return (converter, author)
    End Function

    Private Function TodoText(text As String) As String
        Return text.Trim().TrimStart(":"c, " "c).TrimEnd()
    End Function

    ''' <summary>
    ''' The summary of the work items of a file.
    ''' </summary>
    Friend Function DescribeWorkItems(items As IReadOnlyList(Of String)) As String
        Dim branches As Integer = items.Where(Function(item As String) item.Contains(UnconvertedBranchMarker, StringComparison.Ordinal)).Count()
        Dim summary As String = $"{items.Count} {If(items.Count = 1, "issue", "issues")}"
        If branches > 0 Then
            summary &= $", {branches} of them {If(branches = 1, "an #if branch", "#if branches")} that was not converted"
        End If
        Return summary & ":"
    End Function

    ''' <summary>
    ''' The first lines of an exception: what it is, what it says and where it came from.
    ''' </summary>
    Friend Function DescribeException(ex As Exception) As List(Of String)
        Return ex.ToString().Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0)).Take(14).Select(Function(line As String) line.TrimEnd()).ToList()
    End Function

    ''' <summary>
    ''' A path as the progress panel shows it: relative to the folder of a zip's contents, otherwise as it is.
    ''' </summary>
    Friend Function ProgressPath(mainForm As IConversionHost, path As String) As String
        If Not String.IsNullOrEmpty(mainForm.Session.ProgressPathRoot) AndAlso path.StartsWith(mainForm.Session.ProgressPathRoot, StringComparison.OrdinalIgnoreCase) Then
            Return System.IO.Path.GetRelativePath(mainForm.Session.ProgressPathRoot, path)
        End If
        Return path
    End Function

    Private Function RelativePath(mainForm As IConversionHost, path As String) As String
        If Not String.IsNullOrEmpty(mainForm.Session.ReportRoot) AndAlso path.StartsWith(mainForm.Session.ReportRoot, StringComparison.OrdinalIgnoreCase) Then
            Return System.IO.Path.GetRelativePath(mainForm.Session.ReportRoot, path)
        End If
        Return path
    End Function

    ''' <summary>
    ''' The text of the report, in Markdown so that it can be pasted into an issue or a document: what to do next, what
    ''' was done, what was not converted, the errors and the work list by kind, then the details of each file.
    ''' </summary>
    Friend Function BuildReport(mainForm As IConversionHost, headline As String, Optional actions As ReportActions = Nothing) As String
        Dim builder As New StringBuilder
        builder.AppendLine("# C# to Visual Basic conversion")
        builder.AppendLine()
        If mainForm.Session.Summary.DownloadedFrom IsNot Nothing Then
            builder.AppendLine(mainForm.Session.Summary.DownloadedFrom)
            builder.AppendLine()
        End If
        builder.AppendLine(headline)
        builder.AppendLine()
        builder.AppendLine($"_Converter version {DisplayVersion(My.Application.Info.Version)}._")
        AppendNextSteps(builder, mainForm, headline, actions)
        AppendTotals(builder, mainForm, actions)
        AppendFrameworks(builder, mainForm)
        AppendNotConverted(builder, mainForm)
        AppendCompileErrorKinds(builder, mainForm)
        AppendWorkKinds(builder, mainForm)
        AppendProblemDetails(builder, mainForm)
        AppendWorkListDetails(builder, mainForm)
        AppendAuthorTodos(builder, mainForm)
        Return builder.ToString()
    End Function

    Private Function Plural(count As Integer, singular As String, plurals As String) As String
        Return If(count = 1, singular, plurals)
    End Function

    ''' <summary>A value in a cell of a Markdown table.</summary>
    Private Function Cell(text As String) As String
        If text Is Nothing Then
            Return ""
        End If
        Return text.Replace("|", "\|", StringComparison.Ordinal).Replace(vbCr, " ", StringComparison.Ordinal).Replace(vbLf, " ", StringComparison.Ordinal)
    End Function

    Private Function WorkPlaceCount(mainForm As IConversionHost) As Integer
        Return mainForm.Session.WorkList.Sum(Function(entry As ConversionProblem) entry.Details.Count)
    End Function

    Private Function BranchPlaceCount(mainForm As IConversionHost) As Integer
        Return mainForm.Session.WorkList.Sum(Function(entry As ConversionProblem) entry.Details.Where(Function(item As String) item.Contains(UnconvertedBranchMarker, StringComparison.Ordinal)).Count())
    End Function

    ''' <summary>
    ''' What a work item is about, without the line and the specifics, so that the same kind of thing can be counted.
    ''' </summary>
    Private Function WorkItemKind(item As String) As String
        Dim text As String = item
        Dim colon As Integer = text.IndexOf(": ", StringComparison.Ordinal)
        If text.StartsWith("line ", StringComparison.Ordinal) AndAlso colon > 0 Then
            text = text.Substring(colon + 2)
        End If
        Dim at As Integer = text.IndexOf("TODO", StringComparison.Ordinal)
        If at >= 0 Then
            text = text.Substring(at + 4)
        End If
        text = text.TrimStart(" "c, ":"c)
        If text.StartsWith("TASK", StringComparison.Ordinal) Then
            text = text.Substring(4).TrimStart(" "c, ":"c)
        End If
        Dim original As Integer = text.IndexOf(", original", StringComparison.OrdinalIgnoreCase)
        If original > 0 Then
            text = text.Substring(0, original)
        End If
        Dim inner As Integer = text.IndexOf(": ", StringComparison.Ordinal)
        If inner > 8 Then
            text = text.Substring(0, inner)
        End If
        text = System.Text.RegularExpressions.Regex.Replace(text.Trim().TrimEnd("."c, ":"c), "\d+$", "")
        If text.Length = 0 Then
            text = "(no description)"
        End If
        Return If(text.Length > 90, text.Substring(0, 90) & "...", text)
    End Function

    Private Sub AppendNextSteps(builder As StringBuilder, mainForm As IConversionHost, headline As String, actions As ReportActions)
        Dim steps As New List(Of String)
        Dim problems As List(Of ConversionProblem) = mainForm.Session.ConversionProblems
        Dim notConverted As Integer = problems.Where(Function(p As ConversionProblem) p.Summary.StartsWith("Not converted", StringComparison.Ordinal)).Count()
        Dim compileFiles As Integer = problems.Where(Function(p As ConversionProblem) p.Summary.StartsWith("Converted, but", StringComparison.Ordinal)).Count()
        Dim compileErrors As Integer = mainForm.Session.Summary.CompileErrors.Values.Sum(Function(kind As CompileErrorKind) kind.Count)
        Dim places As Integer = WorkPlaceCount(mainForm)
        Dim branches As Integer = BranchPlaceCount(mainForm)
        Dim severity As ReportSeverity = If(actions Is Nothing, ReportSeverity.Success, actions.Severity)

        If severity = ReportSeverity.Serious Then
            If actions IsNot Nothing AndAlso actions.CanExportAnyway Then
                steps.Add("**Decide about the result.** Some solutions or projects could not be converted, so nothing was copied to the target folder yet. Tick the copy option below to keep what could be converted, or fix the cause (see *Files with problems*) and convert again.")
            Else
                steps.Add("**The conversion did not finish.** See *Files with problems* for the cause, fix it and convert again.")
            End If
        ElseIf headline.StartsWith("Conversion canceled", StringComparison.OrdinalIgnoreCase) Then
            steps.Add("**The conversion was canceled,** so the result is partial. Convert again to finish it.")
        End If
        If notConverted > 0 Then
            steps.Add($"**{notConverted:N0} {Plural(notConverted, "file was", "files were")} not converted** and {Plural(notConverted, "has", "have")} no Visual Basic file. See *Files with problems*: convert {Plural(notConverted, "it", "them")} by hand, or again once the cause is fixed.")
        End If
        If compileFiles > 0 Then
            steps.Add($"**Build the converted code.** {compileFiles:N0} {Plural(compileFiles, "file", "files")} will not compile as {Plural(compileFiles, "it is", "they are")} ({compileErrors:N0} {Plural(compileErrors, "error", "errors")}). Start with the most common errors in *Compile errors by kind*.")
        ElseIf severity <> ReportSeverity.Serious Then
            If places = 0 AndAlso notConverted = 0 Then
                steps.Add("**Nothing is left to fix by hand.** Build the converted code to confirm that it compiles and does what the C# did.")
            Else
                steps.Add("**Build the converted code** to confirm that it compiles. No file had a compile error when it was checked on its own.")
            End If
        End If
        If places > 0 Then
            Dim branchText As String = If(branches > 0, $", {branches:N0} of them {If(branches = 1, "an #if branch that is", "#if branches that are")} still C#", "")
            steps.Add($"**Go through the work list:** {places:N0} {Plural(places, "place", "places")} where the converter left a TODO{branchText}.")
        End If
        If mainForm.Session.SkippedCount > 0 Then
            steps.Add($"**Check the skipped files:** {mainForm.Session.SkippedCount:N0} {Plural(mainForm.Session.SkippedCount, "file was", "files were")} left alone (on the ignore list, empty, or generated code). Convert {Plural(mainForm.Session.SkippedCount, "it", "them")} by hand if that matters.")
        End If
        builder.AppendLine()
        builder.AppendLine("## Next steps")
        builder.AppendLine()
        For index As Integer = 0 To steps.Count - 1
            builder.AppendLine($"{index + 1}. {steps(index)}")
        Next
    End Sub

    Private Sub AppendTotals(builder As StringBuilder, mainForm As IConversionHost, actions As ReportActions)
        Dim summary As ConversionSummary = mainForm.Session.Summary
        builder.AppendLine()
        builder.AppendLine("## Summary")
        builder.AppendLine()
        Dim inProjects As String = If(summary.Projects.Count > 0, $" in {summary.Projects.Count:N0} {Plural(summary.Projects.Count, "project", "projects")}", "")
        builder.AppendLine($"- **Converted:** {summary.FilesConverted:N0} C# {Plural(summary.FilesConverted, "file", "files")} written as Visual Basic{inProjects}")
        Dim sharedFiles As List(Of String) = summary.SharedFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        If sharedFiles.Count > 0 Then
            builder.AppendLine($"- **Shared by projects:** {sharedFiles.Count:N0} {Plural(sharedFiles.Count, "file is", "files are")} linked into more than one project. {Plural(sharedFiles.Count, "It is", "They are")} in the result once, converted as the first project that has {Plural(sharedFiles.Count, "it", "them")}:")
            For Each sharedFile As String In sharedFiles.Take(10)
                builder.AppendLine($"  - `{RelativePath(mainForm, sharedFile)}`")
            Next
            If sharedFiles.Count > 10 Then
                builder.AppendLine($"  - and {sharedFiles.Count - 10:N0} more")
            End If
        End If
        If summary.AuthorTodos.Count > 0 Then
            Dim todoCount As Integer = summary.AuthorTodos.Sum(Function(entry As ConversionProblem) entry.Details.Count)
            builder.AppendLine($"- **TODO comments from your own code:** {todoCount:N0} in {summary.AuthorTodos.Count:N0} {Plural(summary.AuthorTodos.Count, "file", "files")}, carried over as comments (listed at the end, they are not left by the conversion)")
        End If
        If summary.OutsideSkipped > 0 Then
            builder.AppendLine($"- **Left out:** {summary.OutsideSkipped:N0} {Plural(summary.OutsideSkipped, "file", "files")} that the {Plural(summary.OutsideSkipped, "project compiles but is", "projects compile but are")} not in the source folder (added by a package, for example)")
        End If
        If summary.BuildOutputSkipped > 0 Then
            builder.AppendLine($"- **Left out:** {summary.BuildOutputSkipped:N0} {Plural(summary.BuildOutputSkipped, "file", "files")} in `bin` and `obj` folders (build output) and in folders that start with a dot, such as `.git` and `.vscode` (settings of tools)")
        End If
        If mainForm.Session.SkippedCount > 0 Then
            builder.AppendLine($"- **Skipped:** {mainForm.Session.SkippedCount:N0} {Plural(mainForm.Session.SkippedCount, "file", "files")} (on the ignore list, empty, or generated code that is left alone)")
        End If
        If summary.MultiPassFiles > 0 Then
            builder.AppendLine($"- **Converted more than once:** {summary.MultiPassFiles:N0} {Plural(summary.MultiPassFiles, "file", "files")}, to cover every `#if` branch of the frameworks of the project")
        End If
        If summary.GeneratedByGenerator.Count > 0 Then
            builder.AppendLine($"- **Written by source generators:** {summary.GeneratedByGenerator.Values.Sum():N0} {Plural(summary.GeneratedByGenerator.Values.Sum(), "file", "files")} ({String.Join(", ", summary.GeneratedByGenerator.Select(Function(p As KeyValuePair(Of String, Integer)) $"{p.Key}: {p.Value:N0}"))}), run on the C# and converted to Visual Basic in `Generated` folders, because Visual Basic cannot run them")
        End If
        If summary.GeneratedProjects.Count > 0 Then
            builder.AppendLine($"- **Project made for you:** {String.Join(", ", summary.GeneratedProjects.Select(Function(p As String) $"`{p}`"))}, from the csc command of the script that built the C# files")
        End If
        builder.AppendLine($"- **Time:** {summary.Elapsed:hh\:mm\:ss}")
        If actions IsNot Nothing AndAlso Not String.IsNullOrEmpty(actions.TargetFolder) Then
            builder.AppendLine($"- **Result:** `{actions.TargetFolder}`")
        End If
        Dim clearedText As String = If(summary.TargetCleared, " What was in the target folder before was moved to the Recycle Bin.", "")
        builder.AppendLine($"- **Your C# files** were not changed.{clearedText}")
        If summary.Projects.Count = 0 Then
            builder.AppendLine($"- **Framework symbol** for the `#if` directives: `{CurrentSettings.Framework}`")
        End If
    End Sub

    Private Sub AppendFrameworks(builder As StringBuilder, mainForm As IConversionHost)
        If mainForm.Session.Summary.Projects.Count = 0 Then
            Return
        End If
        builder.AppendLine()
        builder.AppendLine("## Frameworks")
        builder.AppendLine()
        builder.AppendLine("The framework a project is converted as decides which branches of the `#if` directives are converted first; the other frameworks of a project are converted in extra passes.")
        builder.AppendLine()
        builder.AppendLine("| Project | Converted as | Chosen because | Other frameworks | Project file target |")
        builder.AppendLine("|---|---|---|---|---|")
        For Each project As ProjectNote In mainForm.Session.Summary.Projects
            builder.AppendLine($"| {Cell(project.Name)} | `{Cell(project.Framework)}` | {Cell(project.Choice)} | {Cell(If(project.Others.Count = 0, "none", String.Join(", ", project.Others)))} | {Cell(If(project.UpgradedTo, "as it was"))} |")
        Next
    End Sub

    Private Sub AppendNotConverted(builder As StringBuilder, mainForm As IConversionHost)
        Dim summary As ConversionSummary = mainForm.Session.Summary
        Dim branches As Integer = BranchPlaceCount(mainForm)
        Dim branchFiles As Integer = mainForm.Session.WorkList.Where(Function(entry As ConversionProblem) entry.Details.Any(Function(item As String) item.Contains(UnconvertedBranchMarker, StringComparison.Ordinal))).Count()
        Dim copiedTotal As Integer = summary.CopiedAsIs.Values.Sum()
        If branches = 0 AndAlso copiedTotal = 0 Then
            Return
        End If
        builder.AppendLine()
        builder.AppendLine("## What was not converted")
        builder.AppendLine()
        If branches > 0 Then
            builder.AppendLine($"- **`#if` branches still in C#:** {branches:N0} {Plural(branches, "place", "places")} in {branchFiles:N0} {Plural(branchFiles, "file", "files")}. The branch is in the Visual Basic file as a comment, with the C# in it.")
        End If
        If copiedTotal > 0 Then
            Dim kinds As String = String.Join(", ", summary.CopiedAsIs.Select(Function(pair As KeyValuePair(Of String, Integer)) $"{pair.Value:N0} `{pair.Key}`"))
            builder.AppendLine($"- **Not C#, copied as they are:** {copiedTotal:N0} {Plural(copiedTotal, "file", "files")}: {kinds}")
            Dim withCode As List(Of String) = summary.CopiedAsIs.Where(Function(pair As KeyValuePair(Of String, Integer)) ConversionSummary.ExtensionsWithCode.Contains(pair.Key)).
                Select(Function(pair As KeyValuePair(Of String, Integer)) $"{pair.Value:N0} `{pair.Key}`").ToList()
            If withCode.Count > 0 Then
                builder.AppendLine($"- **Copied, but they contain C#** that this converter does not touch: {String.Join(", ", withCode)}. These need to be converted another way.")
            End If
        End If
    End Sub

    Private Sub AppendCompileErrorKinds(builder As StringBuilder, mainForm As IConversionHost)
        Dim kinds As List(Of CompileErrorKind) = mainForm.Session.Summary.CompileErrors.Values.OrderByDescending(Function(kind As CompileErrorKind) kind.Count).ThenBy(Function(kind As CompileErrorKind) kind.Id, StringComparer.Ordinal).ToList()
        If kinds.Count = 0 Then
            Return
        End If
        builder.AppendLine()
        builder.AppendLine("## Compile errors by kind")
        builder.AppendLine()
        builder.AppendLine("Each file is compiled on its own when it is converted, so a type that is defined in another file of the project can show up here as an error that goes away when the whole project is built.")
        builder.AppendLine()
        builder.AppendLine("| Error | Times | Files | For example |")
        builder.AppendLine("|---|---:|---:|---|")
        For Each kind As CompileErrorKind In kinds.Take(10)
            builder.AppendLine($"| {kind.Id} | {kind.Count:N0} | {kind.Files.Count:N0} | {Cell(kind.Message)} |")
        Next
        If kinds.Count > 10 Then
            builder.AppendLine()
            builder.AppendLine($"_and {kinds.Count - 10:N0} more kinds of error._")
        End If
    End Sub

    Private Sub AppendWorkKinds(builder As StringBuilder, mainForm As IConversionHost)
        If mainForm.Session.WorkList.Count = 0 Then
            Return
        End If
        Dim counts As New Dictionary(Of String, Integer)
        Dim files As New Dictionary(Of String, HashSet(Of String))
        For Each entry As ConversionProblem In mainForm.Session.WorkList
            For Each item As String In entry.Details
                Dim kind As String = WorkItemKind(item)
                counts(kind) = If(counts.ContainsKey(kind), counts(kind), 0) + 1
                If Not files.ContainsKey(kind) Then
                    files(kind) = New HashSet(Of String)
                End If
                files(kind).Add(entry.Path)
            Next
        Next
        builder.AppendLine()
        builder.AppendLine("## Work list by kind")
        builder.AppendLine()
        builder.AppendLine("| What the converter left | Places | Files |")
        builder.AppendLine("|---|---:|---:|")
        For Each pair As KeyValuePair(Of String, Integer) In counts.OrderByDescending(Function(p As KeyValuePair(Of String, Integer)) p.Value).ThenBy(Function(p As KeyValuePair(Of String, Integer)) p.Key, StringComparer.Ordinal).Take(15)
            builder.AppendLine($"| {Cell(pair.Key)} | {pair.Value:N0} | {files(pair.Key).Count:N0} |")
        Next
        If counts.Count > 15 Then
            builder.AppendLine()
            builder.AppendLine($"_and {counts.Count - 15:N0} more kinds._")
        End If
    End Sub

    Private Sub AppendProblemDetails(builder As StringBuilder, mainForm As IConversionHost)
        If mainForm.Session.ConversionProblems.Count = 0 Then
            Return
        End If
        builder.AppendLine()
        builder.AppendLine("## Files with problems")
        builder.AppendLine()
        builder.AppendLine($"{mainForm.Session.ConversionProblems.Count:N0} {Plural(mainForm.Session.ConversionProblems.Count, "file has a problem", "files have problems")}.")
        For Each entry As IndexClass(Of ConversionProblem) In mainForm.Session.ConversionProblems.WithIndex
            AppendEntry(builder, mainForm, $"{entry.Index + 1}.", entry.Value)
        Next
    End Sub

    Private Sub AppendWorkListDetails(builder As StringBuilder, mainForm As IConversionHost)
        If mainForm.Session.WorkList.Count = 0 Then
            Return
        End If
        Dim places As Integer = WorkPlaceCount(mainForm)
        builder.AppendLine()
        builder.AppendLine("## Work list")
        builder.AppendLine()
        builder.AppendLine($"{places:N0} {Plural(places, "place", "places")} in {mainForm.Session.WorkList.Count:N0} {Plural(mainForm.Session.WorkList.Count, "file", "files")} where the converter left a TODO. The line numbers are those of the Visual Basic file.")
        For Each entry As IndexClass(Of ConversionProblem) In mainForm.Session.WorkList.WithIndex
            AppendEntry(builder, mainForm, $"W{entry.Index + 1}.", entry.Value)
        Next
    End Sub

    Private Sub AppendAuthorTodos(builder As StringBuilder, mainForm As IConversionHost)
        If mainForm.Session.Summary.AuthorTodos.Count = 0 Then
            Return
        End If
        builder.AppendLine()
        builder.AppendLine("## TODO comments from your code")
        builder.AppendLine()
        builder.AppendLine("These are in the C# and were carried over as comments. The line numbers are those of the Visual Basic file.")
        For Each entry As IndexClass(Of ConversionProblem) In mainForm.Session.Summary.AuthorTodos.WithIndex
            AppendEntry(builder, mainForm, $"T{entry.Index + 1}.", entry.Value)
        Next
    End Sub

    Private Sub AppendEntry(builder As StringBuilder, mainForm As IConversionHost, number As String, entry As ConversionProblem)
        builder.AppendLine()
        builder.AppendLine($"### {number} `{RelativePath(mainForm, entry.Path)}`")
        builder.AppendLine()
        builder.AppendLine(entry.Summary)
        If entry.Details.Count > 0 Then
            builder.AppendLine()
            builder.AppendLine("```")
            For Each detail As String In entry.Details
                builder.AppendLine(detail)
            Next
            builder.AppendLine("```")
        End If
    End Sub

    ''' <summary>
    ''' Tells how a conversion went: a message when all is well, otherwise a report that can be copied. With
    ''' <paramref name="actions"/> the report is always shown, with the choices that go with it.
    ''' </summary>
    Friend Sub ShowConversionResult(mainForm As Form1, headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing)
        ' the result of every conversion is told the same way: what happened and what is left to do
        Dim ownActions As Boolean = actions Is Nothing
        If ownActions Then
            Dim stopped As Boolean = headline.StartsWith("Conversion stopped", StringComparison.OrdinalIgnoreCase)
            Dim canceled As Boolean = headline.StartsWith("Conversion canceled", StringComparison.OrdinalIgnoreCase)
            actions = New ReportActions With {
                .Severity = If(failed OrElse stopped, ReportSeverity.Serious, If(canceled OrElse mainForm.Session.ConversionProblems.Count > 0, ReportSeverity.Warning, ReportSeverity.Success)),
                .TargetFolder = If(Not String.IsNullOrEmpty(targetFolder) AndAlso Directory.Exists(targetFolder) AndAlso Not stopped AndAlso Not canceled, targetFolder, Nothing)}
        End If
        Using dialog As New ReportDialog("Convert C# to Visual Basic", BuildReport(mainForm, headline, actions), actions)
            dialog.ShowDialog(mainForm)
        End Using
        If ownActions AndAlso actions.OpenFolder AndAlso Not String.IsNullOrEmpty(actions.TargetFolder) AndAlso Directory.Exists(actions.TargetFolder) Then
            OpenTargetFolder(actions.TargetFolder)
        End If
    End Sub

End Module

Friend Module TargetFolderLauncher

    ''' <summary>What the converted folder is opened with, as the preferences say: File Explorer, Visual Studio, Visual Studio Code or a terminal.</summary>
    Friend Function OpenTargetName() As String
        Select Case CurrentSettings.OpenTargetWith
            Case "VisualStudio"
                Return "Visual Studio"
            Case "VSCode"
                Return "Visual Studio Code"
            Case "Terminal"
                Return "a terminal"
            Case Else
                Return "File Explorer"
        End Select
    End Function

    ''' <summary>
    ''' Opens the converted folder with what the preferences say. When that can't be started the File Explorer is used,
    ''' and the user is told.
    ''' </summary>
    Friend Sub OpenTargetFolder(folder As String)
        Dim started As Boolean = True
        Select Case CurrentSettings.OpenTargetWith
            Case "VisualStudio"
                started = LaunchVisualStudio(folder)
            Case "VSCode"
                started = LaunchVsCode(folder)
            Case "Terminal"
                started = LaunchTerminal(folder)
        End Select
        If Not started Then
            ThemedMsgBox($"{OpenTargetName()} could not be started, the folder is shown in File Explorer instead. The choice is in the Preferences.", MsgBoxStyle.Information, "Open the converted folder")
        ElseIf CurrentSettings.OpenTargetWith = "VisualStudio" OrElse CurrentSettings.OpenTargetWith = "VSCode" OrElse CurrentSettings.OpenTargetWith = "Terminal" Then
            Return
        End If
        Process.Start("explorer.exe", $"/root,{folder}")
    End Sub

    Private ReadOnly s_visualStudioTargets As String() = {"*.slnx", "*.sln", "*.vbproj"}

    ''' <summary>
    ''' What Visual Studio is asked to open in a converted folder: a .slnx, else a .sln, else a .vbproj (the one nearest the top
    ''' of the folder when there are several). Nothing when there is none.
    ''' </summary>
    Friend Function FindVisualStudioTarget(folder As String) As String
        If String.IsNullOrEmpty(folder) OrElse Not Directory.Exists(folder) Then
            Return Nothing
        End If
        Try
            Dim buildFolders As String() = {Path.DirectorySeparatorChar & "bin" & Path.DirectorySeparatorChar, Path.DirectorySeparatorChar & "obj" & Path.DirectorySeparatorChar}
            For Each pattern As String In s_visualStudioTargets
                Dim found As String = Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories).
                    Where(Function(f As String) Not buildFolders.Any(Function(b As String) f.Contains(b, StringComparison.OrdinalIgnoreCase))).
                    OrderBy(Function(f As String) f.Count(Function(c As Char) c = Path.DirectorySeparatorChar)).
                    ThenBy(Function(f As String) f, StringComparer.OrdinalIgnoreCase).
                    FirstOrDefault()
                If found IsNot Nothing Then
                    Return found
                End If
            Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            ' a folder that can't be read has nothing to open
        End Try
        Return Nothing
    End Function

    ''' <summary>
    ''' Opens the solution or project of the converted folder in Visual Studio: the newest installed one when vswhere finds it,
    ''' otherwise whatever the file type is opened with.
    ''' </summary>
    Friend Function LaunchVisualStudio(folder As String) As Boolean
        Dim target As String = FindVisualStudioTarget(folder)
        If target Is Nothing Then
            Return False
        End If
        Try
            Dim q As String = ChrW(34)
            Dim devenv As String = FindDevenv()
            If devenv IsNot Nothing Then
                Process.Start(New ProcessStartInfo(devenv, $"{q}{target}{q}") With {.UseShellExecute = False})
            Else
                Process.Start(New ProcessStartInfo(target) With {.UseShellExecute = True})
            End If
            Return True
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            Return False
        End Try
    End Function

    Private Function FindDevenv() As String
        Try
            Dim vswhere As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe")
            If Not File.Exists(vswhere) Then
                Return Nothing
            End If
            Dim startInfo As New ProcessStartInfo(vswhere, "-latest -property productPath") With {.UseShellExecute = False, .RedirectStandardOutput = True, .CreateNoWindow = True}
            Using process1 As Process = Process.Start(startInfo)
                Dim output As String = process1.StandardOutput.ReadToEnd().Trim()
                process1.WaitForExit(5000)
                Return If(output.Length > 0 AndAlso File.Exists(output), output, Nothing)
            End Using
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is IOException
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' A terminal in the folder: Windows Terminal where there is one, otherwise a console window.
    ''' </summary>
    Friend Function LaunchTerminal(folder As String) As Boolean
        Try
            Dim q As String = ChrW(34)
            Try
                Process.Start(New ProcessStartInfo("wt.exe", $"-d {q}{folder}{q}") With {.UseShellExecute = True})
                Return True
            Catch ex As System.ComponentModel.Win32Exception
                ' no Windows Terminal
            End Try
            Process.Start(New ProcessStartInfo("cmd.exe") With {.UseShellExecute = True, .WorkingDirectory = folder})
            Return True
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            Return False
        End Try
    End Function

    ''' <summary>
    ''' Opens a folder in Visual Studio Code: the program itself where it is usually installed, otherwise the code command.
    ''' </summary>
    Friend Function LaunchVsCode(folder As String) As Boolean
        Try
            Dim q As String = ChrW(34)
            Dim candidates As String() = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft VS Code", "Code.exe")}
            Dim exe As String = candidates.FirstOrDefault(Function(c As String) File.Exists(c))
            If exe IsNot Nothing Then
                Process.Start(New ProcessStartInfo(exe, $"{q}{folder}{q}") With {.UseShellExecute = False})
                Return True
            End If
            Process.Start(New ProcessStartInfo("cmd.exe", $"/c code {q}{folder}{q}") With {.UseShellExecute = False, .CreateNoWindow = True})
            Return True
        Catch ex As Exception When TypeOf ex Is System.ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException
            Return False
        End Try
    End Function

End Module

''' <summary>
''' How serious the result of a conversion is, for the icon at the bottom of the report.
''' </summary>
Public Enum ReportSeverity
    ''' <summary>Everything was converted, what is left is the work list.</summary>
    Success
    ''' <summary>Something has a problem, the result was still copied.</summary>
    Warning
    ''' <summary>Something went wrong that stopped the result from being copied.</summary>
    Serious
End Enum

''' <summary>
''' The choices that come with a report: what it offers (set before it is shown) and what was chosen (set when it is closed).
''' </summary>
Public NotInheritable Class ReportActions

    ''' <summary>The icon of the report.</summary>
    Friend Property Severity As ReportSeverity

    ''' <summary>The folder to open once the report is closed (with what the preferences say); Nothing when there is none.</summary>
    Friend Property TargetFolder As String

    ''' <summary>The result waits, and can be copied to the target folder anyway.</summary>
    Friend Property CanExportAnyway As Boolean

    ''' <summary>Chosen: copy what could be converted anyway.</summary>
    Friend Property ExportAnyway As Boolean

    ''' <summary>Chosen: open the target folder.</summary>
    Friend Property OpenFolder As Boolean

End Class

''' <summary>
''' A dialog with text that can be selected, with a button that copies all of it, and the choices that go with the report.
''' </summary>
Friend NotInheritable Class ReportDialog
    Inherits Form

    Private ReadOnly _text As RichTextBox
    Private ReadOnly _markdown As String
    Private ReadOnly _actions As ReportActions
    Private ReadOnly _exportAnyway As CheckBox
    Private ReadOnly _openFolder As CheckBox
    Private ReadOnly _openUnavailable As Boolean
    Private ReadOnly _closeButton As Button

    Friend Sub New(title As String, report As String, Optional actions As ReportActions = Nothing)
        _actions = actions
        Me.AutoScaleMode = AutoScaleMode.None
        Me.Text = title
        Me.StartPosition = FormStartPosition.CenterParent
        Me.ShowInTaskbar = False
        Me.MinimizeBox = False
        ' the icon of the main window
        Me.Icon = Application.OpenForms.Cast(Of Form)().FirstOrDefault(Function(f As Form) TypeOf f Is Form1)?.Icon
        Me.Size = New Size(Me.LogicalToDeviceUnits(900), Me.LogicalToDeviceUnits(600))
        Me.MinimumSize = New Size(Me.LogicalToDeviceUnits(500), Me.LogicalToDeviceUnits(300))

        Dim gap As Integer = Me.LogicalToDeviceUnits(12)
        ' what is shown is the Markdown as rich text; what the Copy button copies is the Markdown itself
        _markdown = report
        _text = New RichTextBox With {
            .ReadOnly = True,
            .ScrollBars = RichTextBoxScrollBars.Both,
            .WordWrap = False,
            .DetectUrls = False,
            .BackColor = SystemColors.Window,
            .ForeColor = SystemColors.WindowText,
            .Dock = DockStyle.Fill}
        MarkdownRenderer.Render(_text, report)

        ' both buttons get the same margins, so that they line up
        Dim buttonMargin As New Padding(gap \ 3, 0, 0, 0)
        Dim copyButton As New Button With {.Text = "Copy", .AutoSize = True, .Margin = buttonMargin}
        AddHandler copyButton.Click, AddressOf Me.CopyReport
        _closeButton = New Button With {.Text = "Close", .AutoSize = True, .Margin = buttonMargin}
        AddHandler _closeButton.Click, AddressOf Me.CloseWithChoices
        Dim buttons As New FlowLayoutPanel With {
            .FlowDirection = FlowDirection.RightToLeft,
            .AutoSize = True,
            .WrapContents = False,
            .Anchor = AnchorStyles.Right Or AnchorStyles.Bottom,
            .Margin = New Padding(0)}
        buttons.Controls.Add(_closeButton)
        buttons.Controls.Add(copyButton)

        ' at the left: the icon that tells how it went, and the choices, one above the other
        Dim bar As New TableLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .AutoSize = True,
            .ColumnCount = 3,
            .RowCount = 1,
            .Padding = New Padding(gap)}
        bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        bar.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100.0!))
        bar.ColumnStyles.Add(New ColumnStyle(SizeType.AutoSize))
        bar.RowStyles.Add(New RowStyle(SizeType.AutoSize))

        If actions IsNot Nothing Then
            Dim pixels As Integer = Me.LogicalToDeviceUnits(28)
            Dim image As Bitmap
            Select Case actions.Severity
                Case ReportSeverity.Success
                    image = MessageDialog.CreateSuccessImage(pixels)
                Case ReportSeverity.Warning
                    image = MessageDialog.CreateTroubleImage(pixels, serious:=False)
                Case Else
                    image = MessageDialog.CreateTroubleImage(pixels, serious:=True)
            End Select
            bar.Controls.Add(New PictureBox With {
                .Image = image,
                .SizeMode = PictureBoxSizeMode.CenterImage,
                .Size = New Size(pixels, pixels),
                .Margin = New Padding(0, 0, gap, 0),
                .Anchor = AnchorStyles.Left Or AnchorStyles.Top}, 0, 0)

            Dim choices As New FlowLayoutPanel With {
                .FlowDirection = FlowDirection.TopDown,
                .AutoSize = True,
                .WrapContents = False,
                .Anchor = AnchorStyles.Left Or AnchorStyles.Top,
                .Margin = New Padding(0)}
            If actions.CanExportAnyway Then
                _exportAnyway = New CheckBox With {.Text = "Copy what could be converted to the target folder anyway", .AutoSize = True, .Margin = New Padding(0, 0, 0, gap \ 4)}
                AddHandler _exportAnyway.CheckedChanged, AddressOf Me.ChoicesChanged
                choices.Controls.Add(_exportAnyway)
            End If
            If Not String.IsNullOrEmpty(actions.TargetFolder) Then
                _openFolder = New CheckBox With {.Text = $"Open the target folder in {OpenTargetName()}", .AutoSize = True, .Margin = New Padding(0)}
                If CurrentSettings.OpenTargetWith = "VisualStudio" Then
                    ' Visual Studio opens a solution or a project, so it is only offered when the result has one (what is still to be copied is not there yet)
                    _openFolder.Text = "Open the converted project in Visual Studio"
                    _openUnavailable = Not actions.CanExportAnyway AndAlso FindVisualStudioTarget(actions.TargetFolder) Is Nothing
                    If _openUnavailable Then
                        _openFolder.Text = "Open in Visual Studio (there is no .slnx, .sln or .vbproj in the target)"
                        _openFolder.Enabled = False
                    End If
                End If
                ' it is the choice of the user: the result is what is looked at first, the folder is for later
                _openFolder.Checked = False
                AddHandler _openFolder.CheckedChanged, AddressOf Me.ChoicesChanged
                choices.Controls.Add(_openFolder)
            End If
            bar.Controls.Add(choices, 1, 0)
        End If
        bar.Controls.Add(buttons, 2, 0)

        Dim holder As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(gap, gap, gap, 0)}
        holder.Controls.Add(_text)
        Me.Controls.Add(holder)
        Me.Controls.Add(bar)
        Me.AcceptButton = _closeButton
        Me.ChoicesChanged(Me, EventArgs.Empty)
    End Sub

    ''' <summary>
    ''' The file explorer is only offered once the copy is chosen, when there is something to be copied; the button says
    ''' what it will do.
    ''' </summary>
    Private Sub ChoicesChanged(sender As Object, e As EventArgs)
        If _openFolder IsNot Nothing AndAlso _exportAnyway IsNot Nothing Then
            _openFolder.Enabled = _exportAnyway.Checked AndAlso Not _openUnavailable
            If Not _exportAnyway.Checked Then
                _openFolder.Checked = False
            End If
        End If
        Dim export As Boolean = _exportAnyway IsNot Nothing AndAlso _exportAnyway.Checked
        Dim open As Boolean = _openFolder IsNot Nothing AndAlso _openFolder.Checked
        _closeButton.Text = If(export, If(open, "Copy and open", "Copy"), If(open, "Open", "Close"))
    End Sub

    Private Sub CloseWithChoices(sender As Object, e As EventArgs)
        If _actions IsNot Nothing Then
            _actions.ExportAnyway = _exportAnyway IsNot Nothing AndAlso _exportAnyway.Checked
            _actions.OpenFolder = _openFolder IsNot Nothing AndAlso _openFolder.Checked
        End If
        Me.DialogResult = DialogResult.OK
    End Sub

    ' closing the window without the button makes no choice
    Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
        If keyData = Keys.Escape Then
            Me.DialogResult = DialogResult.Cancel
            Return True
        End If
        Return MyBase.ProcessCmdKey(msg, keyData)
    End Function

    Protected Overrides Sub OnShown(e As EventArgs)
        MyBase.OnShown(e)
        _text.Select(0, 0)
    End Sub

    Private Sub CopyReport(sender As Object, e As EventArgs)
        Try
            Clipboard.SetText(_markdown)
            Me.Text = "Convert C# to Visual Basic - copied to the clipboard as Markdown"
        Catch ex As System.Runtime.InteropServices.ExternalException
            Me.Text = "Convert C# to Visual Basic - the clipboard is in use by another program"
        End Try
    End Sub

End Class

''' <summary>One kind of compile error: how often it happened, and where.</summary>
Friend NotInheritable Class CompileErrorKind

    Friend Sub New(id As String, message As String)
        Me.Id = id
        Me.Message = message
    End Sub

    Friend ReadOnly Property Id As String
    Friend ReadOnly Property Message As String
    Friend Property Count As Integer
    Friend ReadOnly Property Files As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

End Class

''' <summary>How a project was converted: which framework, and why.</summary>
Friend NotInheritable Class ProjectNote
    Friend Property Name As String
    Friend Property Framework As String
    Friend Property Choice As String
    Friend Property Others As List(Of String)

    ''' <summary>The target frameworks the project file has now, when they were upgraded; otherwise Nothing.</summary>
    Friend Property UpgradedTo As String
End Class

''' <summary>
''' What the conversion of many files did, collected while it ran, for the summary of the report.
''' </summary>
Friend NotInheritable Class ConversionSummary

    ''' <summary>Files whose content is C# (or has C# in it) that is not converted when it is copied.</summary>
    Friend Shared ReadOnly ExtensionsWithCode As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {".cshtml", ".razor", ".csx", ".tt", ".ttinclude", ".pp"}

    Private _clock As Stopwatch = Stopwatch.StartNew()

    Friend FilesConverted As Integer

    ''' <summary>The link the files were downloaded from, Nothing when they came from the computer.</summary>
    Friend DownloadedFrom As String

    ''' <summary>The number of files that were downloaded from <see cref="DownloadedFrom"/>.</summary>
    Friend DownloadedFileCount As Integer

    ''' <summary>The Visual Basic files written, so that a file is counted once however often it is written.</summary>
    Friend ReadOnly WrittenFiles As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>The C# files converted so far: a file that several projects link is converted once.</summary>
    Friend ReadOnly ConvertedFiles As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>The files that were met again, for another project, after they were converted.</summary>
    Friend ReadOnly SharedFiles As New List(Of String)

    ''' <summary>The files that were left alone (empty, generated code), which are not converted and not expected in the result.</summary>
    Friend ReadOnly SkippedFiles As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>The project files that were made for C# files that a script compiles with csc, relative to the result.</summary>
    Friend ReadOnly GeneratedProjects As New List(Of String)

    ''' <summary>Files in bin and obj folders, which are build output and are not copied.</summary>
    Friend BuildOutputSkipped As Integer

    ''' <summary>Files the project compiles that are not in the source folder (a package adds them), which are not converted.</summary>
    Friend OutsideSkipped As Integer

    ''' <summary>The TODO comments of the C# itself, carried over, which are not something the conversion left.</summary>
    Friend ReadOnly AuthorTodos As New List(Of ConversionProblem)
    Friend MultiPassFiles As Integer

    ''' <summary>The files that source generators wrote for the C#, by the name of the generator, which are converted too.</summary>
    Friend ReadOnly GeneratedByGenerator As New SortedDictionary(Of String, Integer)(StringComparer.Ordinal)
    Friend TargetCleared As Boolean
    Friend ReadOnly CompileErrors As New Dictionary(Of String, CompileErrorKind)(StringComparer.Ordinal)
    Friend ReadOnly Projects As New List(Of ProjectNote)
    Friend ReadOnly CopiedAsIs As New SortedDictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>The event hookups of the designer files found in a project folder, so that the folder is read once for all its files.</summary>
    Friend ReadOnly DesignerWiringsByFolder As New Dictionary(Of String, DesignerWirings)(StringComparer.OrdinalIgnoreCase)

    Friend Sub Reset()
        _clock = Stopwatch.StartNew()
        Me.FilesConverted = 0
        Me.DownloadedFrom = Nothing
        Me.DownloadedFileCount = 0
        Me.WrittenFiles.Clear()
        Me.ConvertedFiles.Clear()
        Me.SharedFiles.Clear()
        Me.SkippedFiles.Clear()
        Me.BuildOutputSkipped = 0
        Me.OutsideSkipped = 0
        Me.AuthorTodos.Clear()
        Me.MultiPassFiles = 0
        Me.GeneratedByGenerator.Clear()
        Me.TargetCleared = False
        Me.CompileErrors.Clear()
        Me.Projects.Clear()
        Me.CopiedAsIs.Clear()
        Me.DesignerWiringsByFolder.Clear()
    End Sub

    ''' <summary>The time is counted from when the conversion really starts, not from when it was asked for.</summary>
    Friend Sub RestartClock()
        _clock = Stopwatch.StartNew()
    End Sub

    Friend ReadOnly Property Elapsed As TimeSpan
        Get
            Return _clock.Elapsed
        End Get
    End Property

    Friend Sub AddCompileErrors(failures As IEnumerable(Of Microsoft.CodeAnalysis.Diagnostic), file As String)
        If failures Is Nothing Then
            Return
        End If
        For Each failure As Microsoft.CodeAnalysis.Diagnostic In failures
            Dim kind As CompileErrorKind = Nothing
            If Not Me.CompileErrors.TryGetValue(failure.Id, kind) Then
                kind = New CompileErrorKind(failure.Id, failure.GetMessage())
                Me.CompileErrors(failure.Id) = kind
            End If
            kind.Count += 1
            kind.Files.Add(file)
        Next
    End Sub

    ''' <summary>Notes the framework a project is converted as, why that one, and whether its framework is upgraded.</summary>
    Friend Sub AddProject(name As String, framework As String, allFrameworks As IReadOnlyList(Of String), Optional legacyTarget As String = Nothing, Optional projectFile As String = Nothing)
        Dim all As List(Of String) = allFrameworks.Where(Function(f As String) Not String.IsNullOrWhiteSpace(f)).ToList()
        Dim others As List(Of String) = all.Where(Function(f As String) Not f.Equals(framework, StringComparison.OrdinalIgnoreCase)).ToList()
        Dim choice As String = "the only framework"
        If others.Count > 0 Then
            If CurrentSettings.FrameworkSelection.Equals("Manual", StringComparison.OrdinalIgnoreCase) Then
                choice = "chosen by you"
            ElseIf framework.Equals(PreferredFramework(all), StringComparison.OrdinalIgnoreCase) AndAlso framework.StartsWith("net", StringComparison.OrdinalIgnoreCase) AndAlso Not framework.StartsWith("netstandard", StringComparison.OrdinalIgnoreCase) AndAlso Not framework.StartsWith("netcoreapp", StringComparison.OrdinalIgnoreCase) AndAlso framework.Contains("."c) Then
                choice = "the newest .NET it targets"
            Else
                choice = "first listed in the project"
            End If
        End If
        Dim upgraded As String = Nothing
        If CurrentSettings.FrameworkUpgrade.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) OrElse CurrentSettings.NetFrameworkUpgrade.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) Then
            Dim before As String = String.Join(";", all)
            Dim after As String = UpgradeFrameworksPerSettings(before)
            If Not String.IsNullOrWhiteSpace(projectFile) AndAlso IO.File.Exists(projectFile) Then
                Try
                    Dim document As New System.Xml.XmlDocument
                    document.Load(projectFile)
                    after = UpgradeFrameworksForProject(document, before)
                Catch ex As Exception When TypeOf ex Is System.Xml.XmlException OrElse TypeOf ex Is IO.IOException
                    ' the report names the target without the -windows then
                End Try
            End If
            If Not after.Equals(before, StringComparison.OrdinalIgnoreCase) Then
                upgraded = after
            End If
        End If
        If legacyTarget IsNot Nothing Then
            ' an old style project is written for the newest .NET, whatever the setting
            upgraded = legacyTarget
        End If
        Me.Projects.Add(New ProjectNote With {.Name = name, .Framework = framework, .Choice = choice, .Others = others, .UpgradedTo = upgraded})
    End Sub

End Class
