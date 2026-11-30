' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax

''' <summary>
''' C# allows an #if between the items of an initializer or the arguments of a call, Visual Basic does not
''' (<c>BC30201: Expression expected</c>). The statement is written once for each branch of the #if, with the
''' #if around the statements, which Visual Basic does accept. It is longer, and it is the same code once compiled.
''' </summary>
Friend Module DirectiveExpansion

    Private Const MaxCopies As Integer = 8

    Private NotInheritable Class DirectiveChain
        Friend ReadOnly Directives As New List(Of CSS.DirectiveTriviaSyntax)

        Friend ReadOnly Property HasElse As Boolean
            Get
                Return Directives.Any(Function(d As CSS.DirectiveTriviaSyntax) d.IsKind(CS.SyntaxKind.ElseDirectiveTrivia))
            End Get
        End Property

        ''' <summary>
        ''' The branches there are, with the one that is not written when there is no #else.
        ''' </summary>
        Friend ReadOnly Property BranchCount As Integer
            Get
                Return Directives.Count - 1 + If(HasElse, 0, 1)
            End Get
        End Property
    End Class

    Friend Function ExpandDirectivesInExpressions(source As String, symbols As IEnumerable(Of String)) As String
        If source Is Nothing OrElse source.IndexOf("#if", StringComparison.OrdinalIgnoreCase) < 0 Then
            Return source
        End If
        Try
            Return Expand(source, symbols)
        Catch ex As Exception When Not TypeOf ex Is OperationCanceledException
            Return source
        End Try
    End Function

    Private Function Expand(source As String, symbols As IEnumerable(Of String)) As String
        Dim tree As SyntaxTree = CS.CSharpSyntaxTree.ParseText(source, CS.CSharpParseOptions.Default.WithPreprocessorSymbols(symbols))
        Dim owners As New Dictionary(Of SyntaxNode, List(Of CSS.IfDirectiveTriviaSyntax))
        Dim headerSpans As New Dictionary(Of SyntaxNode, Text.TextSpan)
        For Each trivia As SyntaxTrivia In tree.GetRoot().DescendantTrivia()
            If Not trivia.IsKind(CS.SyntaxKind.IfDirectiveTrivia) Then
                Continue For
            End If
            Dim owner As SyntaxNode = Nothing
            Dim headerSpan As Text.TextSpan
            If TryFindHeader(source, trivia, owner, headerSpan) OrElse TryFindAttributeGroup(trivia, owner, headerSpan) Then
                Dim known As Text.TextSpan
                If headerSpans.TryGetValue(owner, known) Then
                    headerSpan = Text.TextSpan.FromBounds(Math.Min(known.Start, headerSpan.Start), Math.Max(known.End, headerSpan.End))
                End If
                headerSpans(owner) = headerSpan
            Else
                owner = FindOwner(trivia)
            End If
            If owner Is Nothing Then
                Continue For
            End If
            Dim list As List(Of CSS.IfDirectiveTriviaSyntax) = Nothing
            If Not owners.TryGetValue(owner, list) Then
                list = New List(Of CSS.IfDirectiveTriviaSyntax)
                owners(owner) = list
            End If
            list.Add(DirectCast(trivia.GetStructure(), CSS.IfDirectiveTriviaSyntax))
        Next
        If owners.Count = 0 Then
            Return source
        End If
        Dim newLine As String = If(source.Contains(vbCrLf, StringComparison.Ordinal), vbCrLf, vbLf)
        Dim edits As New List(Of (Start As Integer, [End] As Integer, Text As String))
        For Each pair As KeyValuePair(Of SyntaxNode, List(Of CSS.IfDirectiveTriviaSyntax)) In owners.OrderBy(Function(p As KeyValuePair(Of SyntaxNode, List(Of CSS.IfDirectiveTriviaSyntax))) p.Key.SpanStart)
            Dim span As Text.TextSpan = pair.Key.Span
            Dim headerSpan As Text.TextSpan
            If headerSpans.TryGetValue(pair.Key, headerSpan) Then
                span = headerSpan
            End If
            Dim replaceEnd As Integer = span.End
            Dim text As String = ExpandStatement(source, span, pair.Value, newLine, replaceEnd)
            If text Is Nothing Then
                Continue For
            End If
            If edits.Count > 0 AndAlso span.Start < edits(edits.Count - 1).End Then
                Continue For
            End If
            edits.Add((span.Start, replaceEnd, text))
        Next
        If edits.Count = 0 Then
            Return source
        End If
        Dim result As New System.Text.StringBuilder(source)
        For index As Integer = edits.Count - 1 To 0 Step -1
            result.Remove(edits(index).Start, edits(index).End - edits(index).Start)
            result.Insert(edits(index).Start, edits(index).Text)
        Next
        Return result.ToString()
    End Function

    ''' <summary>
    ''' An #if in the header of a type (its modifiers, base list or constraints) is the header written once for each branch, which is the
    ''' #if around the whole header that Visual Basic accepts. The span is from the start of the declaration, or of the #if when
    ''' that is before it (the modifiers of the declaration are what is in the branches), to the end of the header.
    ''' </summary>
    Private Function TryFindHeader(source As String, trivia As SyntaxTrivia, ByRef owner As SyntaxNode, ByRef span As Text.TextSpan) As Boolean
        Dim declaration As CSS.BaseTypeDeclarationSyntax = trivia.Token.Parent?.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault
        If declaration Is Nothing OrElse declaration.OpenBraceToken.IsMissing OrElse declaration.OpenBraceToken.RawKind = 0 Then
            Return False
        End If
        Dim openBrace As SyntaxToken = declaration.OpenBraceToken
        Dim related As List(Of CSS.DirectiveTriviaSyntax) = DirectCast(trivia.GetStructure(), CSS.IfDirectiveTriviaSyntax).GetRelatedDirectives().ToList()
        If related.Count < 2 OrElse Not related(related.Count - 1).IsKind(CS.SyntaxKind.EndIfDirectiveTrivia) OrElse trivia.SpanStart >= openBrace.SpanStart Then
            Return False
        End If
        Dim endDirective1 As CSS.DirectiveTriviaSyntax = related(related.Count - 1)
        If endDirective1.SpanStart >= openBrace.SpanStart Then
            Return False
        End If
        Dim headerEnd As Integer = Math.Max(openBrace.GetPreviousToken().Span.End, endDirective1.Span.End)
        If trivia.SpanStart > declaration.SpanStart Then
            span = Text.TextSpan.FromBounds(declaration.SpanStart, headerEnd)
        ElseIf endDirective1.SpanStart < declaration.SpanStart AndAlso Not s_typeKeyword.IsMatch(source.Substring(trivia.SpanStart, endDirective1.SpanStart - trivia.SpanStart)) Then
            ' modifiers that are only in some of the branches: the group is before the keyword that makes the declaration
            span = Text.TextSpan.FromBounds(LineStart(source, trivia.SpanStart), headerEnd)
        Else
            Return False
        End If
        owner = declaration
        Return True
    End Function

    ''' <summary>
    ''' An #if around some of the attribute lists of a member: Visual Basic has no directive between the attributes and the
    ''' declaration, so the member is written once for each branch, with the #if around the member.
    ''' </summary>
    Private Function TryFindAttributeGroup(trivia As SyntaxTrivia, ByRef owner As SyntaxNode, ByRef span As Text.TextSpan) As Boolean
        Dim member As CSS.MemberDeclarationSyntax = trivia.Token.Parent?.AncestorsAndSelf().OfType(Of CSS.MemberDeclarationSyntax).FirstOrDefault
        If member Is Nothing OrElse TypeOf member Is CSS.BaseTypeDeclarationSyntax OrElse TypeOf member Is CSS.BaseNamespaceDeclarationSyntax OrElse Not member.AttributeLists.Any Then
            Return False
        End If
        Dim lastAttributeToken As SyntaxToken = member.AttributeLists.Last().GetLastToken()
        Dim afterAttributes As SyntaxToken = lastAttributeToken.GetNextToken()
        Dim related As List(Of CSS.DirectiveTriviaSyntax) = DirectCast(trivia.GetStructure(), CSS.IfDirectiveTriviaSyntax).GetRelatedDirectives().ToList()
        If related.Count < 2 OrElse Not related(related.Count - 1).IsKind(CS.SyntaxKind.EndIfDirectiveTrivia) OrElse
           trivia.SpanStart < member.FullSpan.Start OrElse related(related.Count - 1).SpanStart >= afterAttributes.SpanStart Then
            Return False
        End If
        span = Text.TextSpan.FromBounds(LineStart(trivia.SyntaxTree.GetText().ToString(), trivia.SpanStart), member.Span.End)
        owner = member
        Return True
    End Function

    Private ReadOnly s_typeKeyword As New System.Text.RegularExpressions.Regex("\b(class|struct|interface|enum|record|delegate)\b", System.Text.RegularExpressions.RegexOptions.CultureInvariant)

    ''' <summary>
    ''' The statement (or member) that has the #if inside an expression, Nothing when the #if is between statements.
    ''' </summary>
    Private Function FindOwner(trivia As SyntaxTrivia) As SyntaxNode
        Dim sawExpression As Boolean = False
        Dim node As SyntaxNode = trivia.Token.Parent
        While node IsNot Nothing
            If TypeOf node Is CSS.StatementSyntax OrElse TypeOf node Is CSS.MemberDeclarationSyntax Then
                If sawExpression AndAlso trivia.SpanStart > node.SpanStart AndAlso Not TypeOf node Is CSS.BlockSyntax AndAlso Not TypeOf node Is CSS.BaseTypeDeclarationSyntax Then
                    Return node
                End If
                Return Nothing
            End If
            If TypeOf node Is CSS.ExpressionSyntax OrElse TypeOf node Is CSS.BaseArgumentListSyntax Then
                sawExpression = True
            End If
            node = node.Parent
        End While
        Return Nothing
    End Function

    Private Function ExpandStatement(source As String, span As Text.TextSpan, ifs As List(Of CSS.IfDirectiveTriviaSyntax), newLine As String, ByRef replaceEnd As Integer) As String
        ' it has to be alone on its lines, the #if lines go before and after it
        Dim lineStart As Integer = span.Start
        While lineStart > 0 AndAlso source(lineStart - 1) <> ControlChars.Lf
            lineStart -= 1
            If Not Char.IsWhiteSpace(source(lineStart)) Then
                Return Nothing
            End If
        End While
        Dim position As Integer = span.End
        While position < source.Length AndAlso source(position) <> ControlChars.Lf
            If Not Char.IsWhiteSpace(source(position)) Then
                If source.AsSpan(position).StartsWith("//", StringComparison.Ordinal) Then
                    Exit While
                End If
                Return Nothing
            End If
            position += 1
        End While

        Dim chains As New List(Of DirectiveChain)
        For Each ifDirective As CSS.IfDirectiveTriviaSyntax In ifs
            Dim related As List(Of CSS.DirectiveTriviaSyntax) = ifDirective.GetRelatedDirectives().ToList()
            If related.Count < 2 OrElse Not related(related.Count - 1).IsKind(CS.SyntaxKind.EndIfDirectiveTrivia) OrElse related(0).SpanStart < span.Start Then
                Return Nothing
            End If
            ' the #endif is inside the statement, or just after it (return a && #if X b; #else c; #endif ends with the last branch)
            Dim endDirective As CSS.DirectiveTriviaSyntax = related(related.Count - 1)
            If endDirective.Span.End > span.End Then
                If endDirective.SpanStart < span.End OrElse Not String.IsNullOrWhiteSpace(source.Substring(span.End, endDirective.SpanStart - span.End)) Then
                    Return Nothing
                End If
                replaceEnd = Math.Max(replaceEnd, endDirective.Span.End)
            End If
            Dim chain As New DirectiveChain
            chain.Directives.AddRange(related)
            chains.Add(chain)
        Next
        ' an #if inside the branch of another one is left as it is
        For Each chain As DirectiveChain In chains
            For Each other As DirectiveChain In chains
                If Not other Is chain AndAlso other.Directives(0).SpanStart > chain.Directives(0).SpanStart AndAlso other.Directives(0).SpanStart < chain.Directives.Last().SpanStart Then
                    Return Nothing
                End If
            Next
        Next
        Dim copies As Long = 1
        For Each chain As DirectiveChain In chains
            copies *= chain.BranchCount
        Next
        If copies > MaxCopies Then
            Return Nothing
        End If
        Return Emit(source, span, chains, 0, New Integer(chains.Count - 1) {}, newLine)
    End Function

    Private Function Emit(source As String, span As Text.TextSpan, chains As List(Of DirectiveChain), level As Integer, chosen() As Integer, newLine As String) As String
        If level = chains.Count Then
            Return CopyWithBranches(source, span, chains, chosen)
        End If
        Dim chain As DirectiveChain = chains(level)
        Dim pieces As New List(Of String)
        For branch As Integer = 0 To chain.BranchCount - 1
            chosen(level) = branch
            Dim directive As CSS.DirectiveTriviaSyntax = If(branch < chain.Directives.Count - 1, chain.Directives(branch), Nothing)
            Dim header As String
            If directive Is Nothing OrElse directive.IsKind(CS.SyntaxKind.ElseDirectiveTrivia) Then
                header = "#else"
            ElseIf directive.IsKind(CS.SyntaxKind.IfDirectiveTrivia) Then
                header = "#if " & DirectCast(directive, CSS.IfDirectiveTriviaSyntax).Condition.ToString().Trim()
            Else
                header = "#elif " & DirectCast(directive, CSS.ElifDirectiveTriviaSyntax).Condition.ToString().Trim()
            End If
            pieces.Add(header)
            pieces.Add(Emit(source, span, chains, level + 1, chosen, newLine))
        Next
        pieces.Add("#endif")
        Return String.Join(newLine, pieces)
    End Function

    ''' <summary>
    ''' The text of the statement with the chosen branch of each #if, and no #if lines.
    ''' </summary>
    Private Function CopyWithBranches(source As String, span As Text.TextSpan, chains As List(Of DirectiveChain), chosen() As Integer) As String
        Dim cuts As New List(Of (Start As Integer, [End] As Integer))
        For level As Integer = 0 To chains.Count - 1
            Dim directives As List(Of CSS.DirectiveTriviaSyntax) = chains(level).Directives
            For index As Integer = 0 To directives.Count - 2
                If index = chosen(level) Then
                    cuts.Add((LineStart(source, directives(index).SpanStart), directives(index).FullSpan.End))
                Else
                    cuts.Add((LineStart(source, directives(index).SpanStart), LineStart(source, directives(index + 1).SpanStart)))
                End If
            Next
            Dim last As CSS.DirectiveTriviaSyntax = directives(directives.Count - 1)
            cuts.Add((LineStart(source, last.SpanStart), last.FullSpan.End))
        Next
        Dim builder As New System.Text.StringBuilder(source.Substring(span.Start, span.Length))
        For Each cut As (Start As Integer, [End] As Integer) In cuts.OrderByDescending(Function(c As (Start As Integer, [End] As Integer)) c.Start)
            Dim start As Integer = Math.Max(cut.Start, span.Start) - span.Start
            Dim [end] As Integer = Math.Min(cut.End, span.End) - span.Start
            If [end] > start Then
                builder.Remove(start, [end] - start)
            End If
        Next
        Return builder.ToString()
    End Function

    Private Function LineStart(source As String, position As Integer) As Integer
        While position > 0 AndAlso (source(position - 1) = " "c OrElse source(position - 1) = ControlChars.Tab)
            position -= 1
        End While
        Return position
    End Function

End Module
