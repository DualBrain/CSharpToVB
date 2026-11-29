' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

''' <summary>
''' C# does not need a line for each statement, Visual Basic does. When the C# has a body on the line of its
''' declaration (<c>~Shape() { Dispose(false); }</c>) or a block on one line, the converted statements can end
''' up on one line (<c>Sub Finalize() Dispose(False)</c>), which is not Visual Basic. This puts a line break
''' between statements, and the parts of a block, that follow each other on one line.
''' </summary>
Friend Module StatementLineBreaks

    Friend Function EnsureStatementsOnOwnLines(root As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
        If root Is Nothing Then
            Return root
        End If
        Dim needBreak As New HashSet(Of SyntaxToken)
        For Each node As SyntaxNode In root.DescendantNodes()
            If Not IsPartOfBlock(node) Then
                Continue For
            End If
            Dim parent As SyntaxNode = node.Parent
            If parent Is Nothing OrElse IsSingleLine(parent) Then
                Continue For
            End If
            Dim last As SyntaxToken = node.GetLastToken()
            Dim [next] As SyntaxToken = last.GetNextToken()
            If [next].IsKind(VB.SyntaxKind.None) OrElse [next].IsKind(VB.SyntaxKind.EndOfFileToken) Then
                Continue For
            End If
            ' it has to be the node that follows in the same block: the next token is the first of the next sibling
            Dim sibling As SyntaxNode = [next].Parent
            While sibling IsNot Nothing AndAlso sibling.Parent IsNot parent
                sibling = sibling.Parent
            End While
            If sibling Is Nothing OrElse sibling Is node OrElse sibling.GetFirstToken() <> [next] OrElse Not IsPartOfBlock(sibling) Then
                Continue For
            End If
            If last.IsKind(VB.SyntaxKind.ColonToken) OrElse
               last.TrailingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia) OrElse t.IsKind(VB.SyntaxKind.ColonTrivia)) OrElse
               [next].LeadingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)) Then
                Continue For
            End If
            needBreak.Add(last)
        Next
        If needBreak.Count > 0 Then
            root = root.ReplaceTokens(needBreak, Function(old As SyntaxToken, rewritten As SyntaxToken) rewritten.WithTrailingTrivia(rewritten.TrailingTrivia.Add(VB.SyntaxFactory.CarriageReturnLineFeed)))
        End If
        root = RemoveBlankLinesInsideExpressions(root)
        Return StartParenthesizedStatementsWithCall(root)
    End Function

    ''' <summary>
    ''' A line that continues an expression (after a comma, an operator, an opening parenthesis) can't be followed by a
    ''' blank line, the expression would end there.
    ''' </summary>
    Private Function RemoveBlankLinesInsideExpressions(root As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
        Dim blankBefore As New HashSet(Of SyntaxToken)
        Dim blankAfter As New HashSet(Of SyntaxToken)
        For Each token As SyntaxToken In root.DescendantTokens()
            If Not token.TrailingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)) Then
                Continue For
            End If
            Dim [next] As SyntaxToken = token.GetNextToken()
            If [next].IsKind(VB.SyntaxKind.None) Then
                Continue For
            End If
            ' the blank line is either more line breaks after the first one, or line breaks that begin the next token
            Dim moreBreaks As Boolean = token.TrailingTrivia.Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)).Count() > 1
            Dim leadingBreak As Boolean = [next].LeadingTrivia.Any() AndAlso [next].LeadingTrivia.First().IsKind(VB.SyntaxKind.EndOfLineTrivia)
            If Not moreBreaks AndAlso Not leadingBreak Then
                Continue For
            End If
            Dim statementOfToken As SyntaxNode = token.Parent?.AncestorsAndSelf().FirstOrDefault(Function(n As SyntaxNode) TypeOf n Is VBS.StatementSyntax)
            Dim statementOfNext As SyntaxNode = [next].Parent?.AncestorsAndSelf().FirstOrDefault(Function(n As SyntaxNode) TypeOf n Is VBS.StatementSyntax)
            If statementOfToken IsNot Nothing AndAlso statementOfToken Is statementOfNext AndAlso
               TypeOf statementOfToken IsNot VBS.TypeBlockSyntax AndAlso token.Parent.AncestorsAndSelf().TakeWhile(Function(n As SyntaxNode) n IsNot statementOfToken).Any(Function(n As SyntaxNode) TypeOf n Is VBS.ExpressionSyntax) Then
                If moreBreaks Then
                    blankAfter.Add(token)
                End If
                If leadingBreak Then
                    blankBefore.Add([next])
                End If
            End If
        Next
        If blankBefore.Count = 0 AndAlso blankAfter.Count = 0 Then
            Return root
        End If
        Dim both As New HashSet(Of SyntaxToken)(blankBefore)
        both.UnionWith(blankAfter)
        Return root.ReplaceTokens(both, Function(old As SyntaxToken, rewritten As SyntaxToken)
                                            If blankBefore.Contains(old) Then
                                                Dim leading As SyntaxTriviaList = rewritten.LeadingTrivia
                                                Dim skip As Integer = 0
                                                While skip < leading.Count AndAlso leading(skip).IsKind(VB.SyntaxKind.EndOfLineTrivia)
                                                    skip += 1
                                                End While
                                                rewritten = rewritten.WithLeadingTrivia(VB.SyntaxFactory.TriviaList(leading.Skip(skip)))
                                            End If
                                            If blankAfter.Contains(old) Then
                                                ' keep everything up to the first line break
                                                Dim kept As New List(Of SyntaxTrivia)
                                                For Each trivia As SyntaxTrivia In rewritten.TrailingTrivia
                                                    kept.Add(trivia)
                                                    If trivia.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                                        Exit For
                                                    End If
                                                Next
                                                rewritten = rewritten.WithTrailingTrivia(VB.SyntaxFactory.TriviaList(kept))
                                            End If
                                            Return rewritten
                                        End Function)
    End Function

    ''' <summary>
    ''' A Visual Basic statement can't begin with a parenthesis, (5).Times(...) is written Call (5).Times(...).
    ''' </summary>
    Private Function StartParenthesizedStatementsWithCall(root As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
        Dim statements As List(Of VBS.ExpressionStatementSyntax) = root.DescendantNodes().OfType(Of VBS.ExpressionStatementSyntax)().
            Where(Function(s As VBS.ExpressionStatementSyntax) s.GetFirstToken().IsKind(VB.SyntaxKind.OpenParenToken)).ToList()
        If statements.Count = 0 Then
            Return root
        End If
        Return root.ReplaceNodes(statements, Function(old As VBS.ExpressionStatementSyntax, rewritten As VBS.ExpressionStatementSyntax)
                                                 Dim leading As SyntaxTriviaList = rewritten.GetLeadingTrivia()
                                                 Dim expression As VBS.ExpressionSyntax = rewritten.Expression.WithLeadingTrivia(VB.SyntaxFactory.TriviaList())
                                                 Return VB.SyntaxFactory.CallStatement(VB.SyntaxFactory.Token(VB.SyntaxKind.CallKeyword).WithLeadingTrivia(leading).WithTrailingTrivia(VB.SyntaxFactory.Space), expression).WithTrailingTrivia(rewritten.GetTrailingTrivia())
                                             End Function)
    End Function

    ''' <summary>
    ''' Statements, and the parts of a block that have a line of their own.
    ''' </summary>
    Private Function IsPartOfBlock(node As SyntaxNode) As Boolean
        Return TypeOf node Is VBS.StatementSyntax OrElse
               TypeOf node Is VBS.CaseBlockSyntax OrElse
               TypeOf node Is VBS.CatchBlockSyntax OrElse
               TypeOf node Is VBS.FinallyBlockSyntax OrElse
               TypeOf node Is VBS.ElseBlockSyntax OrElse
               TypeOf node Is VBS.ElseIfBlockSyntax
    End Function

    ''' <summary>
    ''' A construct whose parts are meant to be on one line.
    ''' </summary>
    Private Function IsSingleLine(node As SyntaxNode) As Boolean
        Return TypeOf node Is VBS.SingleLineIfStatementSyntax OrElse
               TypeOf node Is VBS.SingleLineElseClauseSyntax OrElse
               TypeOf node Is VBS.SingleLineLambdaExpressionSyntax
    End Function

End Module
