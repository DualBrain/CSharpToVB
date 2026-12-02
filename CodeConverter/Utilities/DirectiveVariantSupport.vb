' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports ProgressReportLibrary
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax

''' <summary>
''' Converting a file once only converts the branches of the #if directives that are active for one set of symbols, the
''' others are left as comments. This converts it again for other sets of symbols (the other target frameworks of the
''' project, conditions of the code that are not met by the first set) and puts the converted branches into the
''' result of the first conversion, so that every branch is Visual Basic.
''' </summary>
Public Module DirectiveVariantSupport

    Private Const UnconvertedMarker As String = "TODO: inactive branch not converted"

    ''' <summary>
    ''' A #If ... #End If of Visual Basic, with the lines of the directives that begin and end each of its branches.
    ''' </summary>
    Private NotInheritable Class DirectiveGroup
        Friend ReadOnly Directives As New List(Of Integer)
    End Class

    ''' <summary>
    ''' The same as <see cref="ConvertInputRequest"/>, and the branches of the #if directives that the symbols of the
    ''' conversion leave inactive are converted with the other sets of symbols.
    ''' </summary>
    ''' <param name="alternateSymbolSets">The other sets of symbols to try, for example those of the other target frameworks.</param>
    Public Function ConvertInputRequestWithVariants(requestToConvert As ConvertRequest,
                                                    defaultVbOptions As DefaultVbOptions,
                                                    csPreprocessorSymbols As List(Of String),
                                                    vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)),
                                                    optionalReferences() As MetadataReference,
                                                    reportException As Action(Of Exception),
                                                    mProgress As IProgress(Of ProgressReport),
                                                    alternateSymbolSets As IReadOnlyList(Of List(Of String)),
                                                    Optional onPass As Action(Of Integer, Integer) = Nothing) As ConversionResult
        ' the passes that are expected: the first conversion, and one for each set of symbols that shows branches the others do not
        ' The #if directives inside an expression or around the attributes of a member are written around whole statements or members once, with the
        ' symbols of the first conversion: with other symbols the code of the branch that is not taken is only text, and the passes must have the same text to be matched.
        Dim originalSource As String = requestToConvert.SourceCode
        Dim expandedSource As String = ExpandDirectivesInExpressions(originalSource, csPreprocessorSymbols, alternateSymbolSets)
        Dim plan As List(Of List(Of String)) = PlanPasses(expandedSource, csPreprocessorSymbols, alternateSymbolSets)
        If plan.Count = 0 Then
            Return ConvertInputRequestWithPlan(requestToConvert, defaultVbOptions, csPreprocessorSymbols, vbPreprocessorSymbols, optionalReferences, reportException, mProgress, plan, onPass)
        End If
        ' Each #if of the C# gets a name for the length of the conversions, so that the groups of the conversions are matched by it:
        ' a conversion leaves out the groups that have no branch to show, and counting the groups that are alike would be off by those.
        requestToConvert.SourceCode = TagIfDirectives(expandedSource)
        Dim result As ConversionResult
        Try
            result = ConvertInputRequestWithPlan(requestToConvert, defaultVbOptions, csPreprocessorSymbols, vbPreprocessorSymbols, optionalReferences, reportException, mProgress, plan, onPass)
        Finally
            requestToConvert.SourceCode = originalSource
        End Try
        If result IsNot Nothing AndAlso result.ConvertedCode IsNot Nothing Then
            result.ConvertedCode = UntagIfDirectives(result.ConvertedCode)
        End If
        Return result
    End Function

    Private Function ConvertInputRequestWithPlan(requestToConvert As ConvertRequest,
                                                 defaultVbOptions As DefaultVbOptions,
                                                 csPreprocessorSymbols As List(Of String),
                                                 vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)),
                                                 optionalReferences() As MetadataReference,
                                                 reportException As Action(Of Exception),
                                                 mProgress As IProgress(Of ProgressReport),
                                                 plan As List(Of List(Of String)),
                                                 onPass As Action(Of Integer, Integer)) As ConversionResult
        If plan.Count > 0 Then
            onPass?.Invoke(1, plan.Count + 1)
        End If
        Dim result As ConversionResult = ConvertInputRequest(requestToConvert, defaultVbOptions, csPreprocessorSymbols, vbPreprocessorSymbols, optionalReferences, reportException, mProgress)
        Try
            If result Is Nothing OrElse result.ResultStatus <> ConversionResult.ResultTriState.Success OrElse
               requestToConvert.SourceCode.IndexOf("#if", StringComparison.OrdinalIgnoreCase) < 0 Then
                Return result
            End If
            Dim primaryLines As List(Of String) = SplitLines(result.ConvertedCode)
            Dim primaryGroups As List(Of DirectiveGroup) = FindGroups(primaryLines)
            If Not primaryGroups.Any(Function(g As DirectiveGroup) HasUnconvertedBranch(primaryLines, g)) Then
                Return result
            End If

            Dim primaryKeys As List(Of String) = GroupKeys(primaryLines, primaryGroups)

            Dim replacements As New List(Of (Start As Integer, [End] As Integer, Lines As List(Of String)))
            ' the Imports of the pass that a branch comes from, the branch can use a type that only that pass imported
            Dim importsOfBranch As New Dictionary(Of List(Of String), List(Of String))
            For passIndex As Integer = 0 To plan.Count - 1
                If requestToConvert.CancelToken.IsCancellationRequested Then
                    Exit For
                End If
                If Not primaryGroups.Any(Function(g As DirectiveGroup) HasUnconvertedBranch(primaryLines, g, replacements)) Then
                    Exit For
                End If
                onPass?.Invoke(passIndex + 2, plan.Count + 1)
                Dim best As List(Of String) = plan(passIndex)
                Dim other As ConversionResult = ConvertVariant(requestToConvert, defaultVbOptions, best, optionalReferences)
                If other Is Nothing OrElse other.ResultStatus <> ConversionResult.ResultTriState.Success Then
                    Continue For
                End If
                Dim otherLines As List(Of String) = SplitLines(other.ConvertedCode)
                Dim otherImports As List(Of String) = otherLines.Where(Function(l As String) l.StartsWith("Imports ", StringComparison.Ordinal)).ToList()
                Dim otherGroups As List(Of DirectiveGroup) = FindGroups(otherLines)
                Dim otherKeys As List(Of String) = GroupKeys(otherLines, otherGroups)
                ' groups are matched by their #If line (and which time it is met): a group that is inactive as a whole may not be there
                For index As Integer = 0 To primaryGroups.Count - 1
                    Dim otherIndex As Integer = otherKeys.IndexOf(primaryKeys(index))
                    If otherIndex < 0 Then
                        Continue For
                    End If
                    Dim primaryGroup As DirectiveGroup = primaryGroups(index)
                    Dim otherGroup As DirectiveGroup = otherGroups(otherIndex)
                    If primaryGroup.Directives.Count <> otherGroup.Directives.Count Then
                        Continue For
                    End If
                    For branch As Integer = 0 To primaryGroup.Directives.Count - 2
                        Dim start As Integer = primaryGroup.Directives(branch) + 1
                        Dim [end] As Integer = primaryGroup.Directives(branch + 1)
                        If Not IsUnconverted(primaryLines, start, [end]) OrElse replacements.Any(Function(r As (Start As Integer, [End] As Integer, Lines As List(Of String))) r.Start = start) Then
                            Continue For
                        End If
                        Dim otherStart As Integer = otherGroup.Directives(branch) + 1
                        Dim otherEnd As Integer = otherGroup.Directives(branch + 1)
                        If IsUnconverted(otherLines, otherStart, otherEnd) Then
                            Continue For
                        End If
                        Dim branchLines As List(Of String) = otherLines.GetRange(otherStart, otherEnd - otherStart)
                        importsOfBranch(branchLines) = otherImports
                        replacements.Add((start, [end], branchLines))
                    Next
                Next
            Next

            If replacements.Count = 0 Then
                Return result
            End If
            ' a branch inside a branch that is replaced comes with the replacement
            Dim accepted As New List(Of (Start As Integer, [End] As Integer, Lines As List(Of String)))
            For Each replacement As (Start As Integer, [End] As Integer, Lines As List(Of String)) In replacements.OrderBy(Function(r As (Start As Integer, [End] As Integer, Lines As List(Of String))) r.Start)
                If Not accepted.Any(Function(a As (Start As Integer, [End] As Integer, Lines As List(Of String))) replacement.Start >= a.Start AndAlso replacement.End <= a.End) Then
                    accepted.Add(replacement)
                End If
            Next
            Dim merged As New List(Of String)(primaryLines)
            ' an Import that a branch needs is only needed where the branch is compiled: the Import is put in an #If of the condition of the branch, as
            ' the other branch may import a namespace with the same type names (System.Drawing and Eto.Drawing both have Color)
            Dim missingImports As New List(Of (Condition As String, Line As String))
            For Each replacement As (Start As Integer, [End] As Integer, Lines As List(Of String)) In accepted
                Dim branchImports As List(Of String) = Nothing
                If importsOfBranch.TryGetValue(replacement.Lines, branchImports) Then
                    Dim condition As String = ConditionOfBranch(primaryLines, primaryGroups, replacement.Start)
                    For Each branchImport As String In branchImports
                        If Not primaryLines.Contains(branchImport) AndAlso Not missingImports.Any(Function(m As (Condition As String, Line As String)) m.Line = branchImport AndAlso m.Condition = condition) Then
                            missingImports.Add((condition, branchImport))
                        End If
                    Next
                End If
            Next
            For Each replacement As (Start As Integer, [End] As Integer, Lines As List(Of String)) In accepted.OrderByDescending(Function(r As (Start As Integer, [End] As Integer, Lines As List(Of String))) r.Start)
                merged.RemoveRange(replacement.Start, replacement.End - replacement.Start)
                merged.InsertRange(replacement.Start, replacement.Lines)
            Next
            ' an Import that the branch has itself (inside its #If) is not added again
            missingImports.RemoveAll(Function(m As (Condition As String, Line As String)) merged.Contains(m.Line))
            If missingImports.Count > 0 Then
                ' after the last Option or Imports line at the top
                Dim insertAt As Integer = 0
                For index As Integer = 0 To merged.Count - 1
                    If merged(index).StartsWith("Imports ", StringComparison.Ordinal) OrElse merged(index).StartsWith("Option ", StringComparison.Ordinal) Then
                        insertAt = index + 1
                    ElseIf merged(index).Trim().Length > 0 AndAlso Not merged(index).TrimStart().StartsWith("'", StringComparison.Ordinal) Then
                        Exit For
                    End If
                Next
                Dim importLines As New List(Of String)
                For Each group In missingImports.GroupBy(Function(m As (Condition As String, Line As String)) m.Condition)
                    If group.Key IsNot Nothing Then
                        importLines.Add("#If " & group.Key & " Then")
                    End If
                    importLines.AddRange(group.Select(Function(m As (Condition As String, Line As String)) m.Line))
                    If group.Key IsNot Nothing Then
                        importLines.Add("#End If")
                    End If
                Next
                merged.InsertRange(insertAt, importLines)
            End If
            result.ConvertedCode = String.Join(vbCrLf, merged)
        Catch ex As Exception When Not TypeOf ex Is OperationCanceledException
            ' the first conversion stands as it is
        End Try
        Return result
    End Function

    ''' <summary>
    ''' The sets of symbols to convert the code again for, in order: each one shows branches of the #if directives that
    ''' the conversion with the given symbols and the sets before it do not.
    ''' </summary>
    Private Function PlanPasses(source As String, csSymbols As List(Of String), alternateSymbolSets As IReadOnlyList(Of List(Of String))) As List(Of List(Of String))
        Dim plan As New List(Of List(Of String))
        Try
            If source Is Nothing OrElse source.IndexOf("#if", StringComparison.OrdinalIgnoreCase) < 0 Then
                Return plan
            End If
            Dim candidates As New List(Of List(Of String))
            If alternateSymbolSets IsNot Nothing Then
                candidates.AddRange(alternateSymbolSets)
            End If
            Dim conditionSymbols As List(Of String) = ConditionIdentifiers(source)
            candidates.Add(csSymbols.Union(conditionSymbols, StringComparer.Ordinal).ToList())
            candidates.Add(csSymbols.Except(conditionSymbols, StringComparer.Ordinal).ToList())
            ' one symbol at a time too: a file that is all inside #if !NET has nothing left when NET and the others are all set
            For Each symbol As String In conditionSymbols.Take(12)
                candidates.Add(csSymbols.Union({symbol}, StringComparer.Ordinal).ToList())
                candidates.Add(csSymbols.Except({symbol}, StringComparer.Ordinal).ToList())
            Next
            Dim covered As New HashSet(Of (Group As Integer, Branch As Integer))
            AddCovered(covered, ActiveBranches(source, csSymbols))
            Do While candidates.Count > 0
                Dim best As List(Of String) = Nothing
                Dim bestBranches As List(Of Integer) = Nothing
                Dim bestGain As Integer = 0
                For Each candidate As List(Of String) In candidates
                    Dim branches As List(Of Integer) = ActiveBranches(source, candidate)
                    Dim gain As Integer = 0
                    For group As Integer = 0 To branches.Count - 1
                        If branches(group) >= 0 AndAlso Not covered.Contains((group, branches(group))) Then
                            gain += 1
                        End If
                    Next
                    If gain > bestGain Then
                        best = candidate
                        bestBranches = branches
                        bestGain = gain
                    End If
                Next
                If best Is Nothing Then
                    Exit Do
                End If
                candidates.Remove(best)
                AddCovered(covered, bestBranches)
                plan.Add(best)
            Loop
        Catch ex As Exception When Not TypeOf ex Is OperationCanceledException
            plan.Clear()
        End Try
        Return plan
    End Function

    Private Sub AddCovered(covered As HashSet(Of (Group As Integer, Branch As Integer)), branches As List(Of Integer))
        For group As Integer = 0 To branches.Count - 1
            If branches(group) >= 0 Then
                covered.Add((group, branches(group)))
            End If
        Next
    End Sub

    Private Function ConvertVariant(requestToConvert As ConvertRequest, defaultVbOptions As DefaultVbOptions, csSymbols As List(Of String), optionalReferences() As MetadataReference) As ConversionResult
        Dim request As New ConvertRequest(requestToConvert.SkipAutoGenerated, requestToConvert.IsProjectConversion, Nothing, requestToConvert.CancelToken) With {
            .SourceCode = requestToConvert.SourceCode,
            .SourcePath = requestToConvert.SourcePath,
            .WrapTopLevelStatements = requestToConvert.WrapTopLevelStatements,
            .DesignerWirings = requestToConvert.DesignerWirings,
            .PeerTrees = requestToConvert.PeerTrees}
        Dim vbSymbols As New List(Of KeyValuePair(Of String, Object))(
            csSymbols.Where(Function(s As String) s.Length > 0 AndAlso (Char.IsLetter(s(0)) OrElse s(0) = "_"c) AndAlso s.All(Function(c As Char) Char.IsLetterOrDigit(c) OrElse c = "_"c)).
                      Distinct(StringComparer.OrdinalIgnoreCase).Select(Function(s As String) KeyValuePair.Create(Of String, Object)(s, True)))
        Return ConvertInputRequest(request, defaultVbOptions, csSymbols, vbSymbols, optionalReferences, Nothing, Nothing)
    End Function

    Private ReadOnly s_tagPattern As New System.Text.RegularExpressions.Regex("@dvg\d+@", System.Text.RegularExpressions.RegexOptions.CultureInvariant)
    Private ReadOnly s_ifLinePattern As New System.Text.RegularExpressions.Regex("^([ \t]*#[ \t]*if\b[^\r\n]*?)([ \t]*)(\r?)$", System.Text.RegularExpressions.RegexOptions.Multiline Or System.Text.RegularExpressions.RegexOptions.CultureInvariant)
    Private ReadOnly s_untagPattern As New System.Text.RegularExpressions.Regex("(?:[ \t]*(?:'|//)[ \t]*)?@dvg\d+@", System.Text.RegularExpressions.RegexOptions.CultureInvariant)

    ''' <summary>
    ''' The source with a comment at the end of each #if line that names it, @dvg1@, @dvg2@...
    ''' </summary>
    Private Function TagIfDirectives(source As String) As String
        Dim count As Integer = 0
        Return s_ifLinePattern.Replace(source, Function(m As System.Text.RegularExpressions.Match)
                                                   count += 1
                                                   Return $"{m.Groups(1).Value} // @dvg{count}@{m.Groups(3).Value}"
                                               End Function)
    End Function

    Private Function UntagIfDirectives(code As String) As String
        Return s_untagPattern.Replace(code, "")
    End Function

    Private Function SplitLines(code As String) As List(Of String)
        Return code.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0)).ToList()
    End Function

    ''' <summary>
    ''' The condition under which the branch that starts at a line is compiled, Nothing when it can't be written (an #ElseIf, or a group with more
    ''' than two branches): the #If of the group as it is, or its negation for the #Else.
    ''' </summary>
    Private Function ConditionOfBranch(lines As List(Of String), groups As List(Of DirectiveGroup), branchStart As Integer) As String
        Dim group As DirectiveGroup = groups.FirstOrDefault(Function(g As DirectiveGroup) g.Directives.Contains(branchStart - 1))
        If group Is Nothing Then
            Return Nothing
        End If
        Dim ifCondition As String = ConditionText(lines(group.Directives(0)), "#If")
        If ifCondition Is Nothing Then
            Return Nothing
        End If
        Dim directive As String = lines(branchStart - 1).TrimStart()
        If directive.StartsWith("#If", StringComparison.OrdinalIgnoreCase) Then
            Return ifCondition
        End If
        If directive.StartsWith("#Else", StringComparison.OrdinalIgnoreCase) AndAlso Not directive.StartsWith("#ElseIf", StringComparison.OrdinalIgnoreCase) AndAlso group.Directives.Count = 3 Then
            Return "Not (" & ifCondition & ")"
        End If
        Return Nothing
    End Function

    Private Function ConditionText(directiveLine As String, keyword As String) As String
        Dim text As String = directiveLine.Trim()
        If Not text.StartsWith(keyword, StringComparison.OrdinalIgnoreCase) Then
            Return Nothing
        End If
        text = text.Substring(keyword.Length)
        Dim comment As Integer = text.IndexOf("'"c)
        If comment >= 0 Then
            text = text.Substring(0, comment)
        End If
        text = text.Trim()
        If text.EndsWith(" Then", StringComparison.OrdinalIgnoreCase) Then
            text = text.Substring(0, text.Length - 5).Trim()
        End If
        Return If(text.Length = 0, Nothing, text)
    End Function

    ''' <summary>
    ''' Whether the lines of a branch are the C# of a branch that was not converted.
    ''' </summary>
    Private Function IsUnconverted(lines As List(Of String), start As Integer, [end] As Integer) As Boolean
        For index As Integer = start To [end] - 1
            If lines(index).Contains(UnconvertedMarker, StringComparison.Ordinal) Then
                Return True
            End If
        Next
        Return False
    End Function

    Private Function HasUnconvertedBranch(lines As List(Of String), group As DirectiveGroup, Optional replacements As List(Of (Start As Integer, [End] As Integer, Lines As List(Of String))) = Nothing) As Boolean
        For branch As Integer = 0 To group.Directives.Count - 2
            Dim start As Integer = group.Directives(branch) + 1
            If replacements IsNot Nothing AndAlso replacements.Any(Function(r As (Start As Integer, [End] As Integer, Lines As List(Of String))) r.Start = start) Then
                Continue For
            End If
            If IsUnconverted(lines, group.Directives(branch) + 1, group.Directives(branch + 1)) Then
                Return True
            End If
        Next
        Return False
    End Function

    ''' <summary>
    ''' A name for each group: its #If line, and which time that line is met, so that the groups of two conversions of
    ''' the same code can be matched even when one of them has fewer.
    ''' </summary>
    Private Function GroupKeys(lines As List(Of String), groups As List(Of DirectiveGroup)) As List(Of String)
        Dim seen As New Dictionary(Of String, Integer)(StringComparer.OrdinalIgnoreCase)
        Dim keys As New List(Of String)
        For Each group As DirectiveGroup In groups
            Dim text As String = lines(group.Directives(0)).Trim()
            Dim tag As System.Text.RegularExpressions.Match = s_tagPattern.Match(text)
            If tag.Success Then
                ' the #If of the same #if of the C#, whatever else the conversions have left out
                text = tag.Value
            End If
            Dim count As Integer = 0
            seen.TryGetValue(text, count)
            seen(text) = count + 1
            keys.Add($"{text}#{count}")
        Next
        Return keys
    End Function

    ''' <summary>
    ''' The #If groups of Visual Basic code in the order they begin, with the lines of their #If, #ElseIf, #Else and #End If.
    ''' </summary>
    Private Function FindGroups(lines As List(Of String)) As List(Of DirectiveGroup)
        Dim groups As New List(Of DirectiveGroup)
        Dim open As New Stack(Of DirectiveGroup)
        For index As Integer = 0 To lines.Count - 1
            Dim text As String = lines(index).TrimStart()
            If Not text.StartsWith("#", StringComparison.Ordinal) Then
                Continue For
            End If
            If text.StartsWith("#If ", StringComparison.OrdinalIgnoreCase) Then
                Dim group As New DirectiveGroup
                group.Directives.Add(index)
                groups.Add(group)
                open.Push(group)
            ElseIf text.StartsWith("#ElseIf ", StringComparison.OrdinalIgnoreCase) OrElse
                   text.Equals("#Else", StringComparison.OrdinalIgnoreCase) OrElse
                   text.StartsWith("#Else ", StringComparison.OrdinalIgnoreCase) OrElse
                   text.StartsWith("#Else'", StringComparison.OrdinalIgnoreCase) Then
                If open.Count > 0 Then
                    open.Peek().Directives.Add(index)
                End If
            ElseIf text.StartsWith("#End If", StringComparison.OrdinalIgnoreCase) Then
                If open.Count > 0 Then
                    open.Pop().Directives.Add(index)
                End If
            End If
        Next
        Return groups
    End Function

    ''' <summary>
    ''' The branch each #if of the C# takes with the symbols, in the order the #if directives are: -1 when none is taken.
    ''' </summary>
    Private Function ActiveBranches(source As String, symbols As IEnumerable(Of String)) As List(Of Integer)
        Dim tree As SyntaxTree = CS.CSharpSyntaxTree.ParseText(source, CS.CSharpParseOptions.Default.WithPreprocessorSymbols(symbols))
        Dim result As New List(Of Integer)
        For Each trivia As SyntaxTrivia In tree.GetRoot().DescendantTrivia(descendIntoTrivia:=True)
            Dim ifDirective As CSS.IfDirectiveTriviaSyntax = TryCast(trivia.GetStructure(), CSS.IfDirectiveTriviaSyntax)
            If ifDirective Is Nothing Then
                Continue For
            End If
            Dim taken As Integer = -1
            Dim branch As Integer = 0
            For Each directive As CSS.DirectiveTriviaSyntax In ifDirective.GetRelatedDirectives()
                Dim isTaken As Boolean = False
                If TypeOf directive Is CSS.IfDirectiveTriviaSyntax Then
                    isTaken = DirectCast(directive, CSS.IfDirectiveTriviaSyntax).BranchTaken
                ElseIf TypeOf directive Is CSS.ElifDirectiveTriviaSyntax Then
                    isTaken = DirectCast(directive, CSS.ElifDirectiveTriviaSyntax).BranchTaken
                ElseIf TypeOf directive Is CSS.ElseDirectiveTriviaSyntax Then
                    isTaken = DirectCast(directive, CSS.ElseDirectiveTriviaSyntax).BranchTaken
                Else
                    Continue For
                End If
                If isTaken Then
                    taken = branch
                End If
                branch += 1
            Next
            result.Add(taken)
        Next
        Return result
    End Function

    ''' <summary>
    ''' The names that the conditions of the #if and #elif directives use.
    ''' </summary>
    Private Function ConditionIdentifiers(source As String) As List(Of String)
        Dim tree As SyntaxTree = CS.CSharpSyntaxTree.ParseText(source)
        Dim names As New List(Of String)
        For Each trivia As SyntaxTrivia In tree.GetRoot().DescendantTrivia(descendIntoTrivia:=True)
            Dim structure1 As SyntaxNode = trivia.GetStructure()
            Dim condition As SyntaxNode = Nothing
            If TypeOf structure1 Is CSS.IfDirectiveTriviaSyntax Then
                condition = DirectCast(structure1, CSS.IfDirectiveTriviaSyntax).Condition
            ElseIf TypeOf structure1 Is CSS.ElifDirectiveTriviaSyntax Then
                condition = DirectCast(structure1, CSS.ElifDirectiveTriviaSyntax).Condition
            End If
            If condition IsNot Nothing Then
                names.AddRange(condition.DescendantNodesAndSelf().OfType(Of CSS.IdentifierNameSyntax)().Select(Function(i As CSS.IdentifierNameSyntax) i.Identifier.ValueText))
            End If
        Next
        Return names.Distinct(StringComparer.Ordinal).ToList()
    End Function

End Module
