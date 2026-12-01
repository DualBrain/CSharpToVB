' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices
Imports System.Text
Imports CSharpToVBConverter.CSharpToVBVisitors
Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Friend Module SyntaxTriviaListExtensions

    ''' <summary>
    ''' Whether inactive text is a continuation of the base list of a type declaration, such as ", IAsyncDisposable".
    ''' </summary>
    Private Function IsInterfacesOfBaseList(trivia As SyntaxTrivia) As Boolean
        Dim td As CSS.TypeDeclarationSyntax = TryCast(trivia.Token.Parent, CSS.TypeDeclarationSyntax)
        If td Is Nothing OrElse td.BaseList Is Nothing OrElse Not trivia.Token.IsKind(CS.SyntaxKind.OpenBraceToken) Then
            Return False
        End If
        Dim text As String = trivia.ToString().Trim()
        Return text.StartsWith(","c) AndAlso text.All(Function(c As Char) Char.IsLetterOrDigit(c) OrElse " ,._<>".IndexOf(c) >= 0)
    End Function

    ''' <summary>
    ''' Whether inactive text holds nothing but semicolons and comments.
    ''' </summary>
    Private Function IsOnlyEmptyStatements(text As String) As Boolean
        Dim any As Boolean = False
        For Each line As String In text.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0))
            Dim code As String = line
            Dim comment As Integer = code.IndexOf("//", StringComparison.Ordinal)
            If comment >= 0 Then
                code = code.Substring(0, comment)
            End If
            code = code.Trim()
            If code.Length = 0 Then
                Continue For
            End If
            If code <> ";" Then
                Return False
            End If
            any = True
        Next
        Return any
    End Function

    Private Function RemoveLeadingSpacesAndStar(line As String) As String
        Dim newStringBuilder As New StringBuilder
        Dim skipSpace As Boolean = True
        Dim skipStar As Boolean = True
        For Each c As String In line
            Select Case c
                Case " "
                    If skipSpace Then
                        Continue For
                    End If
                    newStringBuilder.Append(c)
                Case "*"
                    If skipStar Then
                        skipSpace = False
                        skipStar = False
                        Continue For
                    End If
                    newStringBuilder.Append(c)
                Case Else
                    skipSpace = False
                    skipStar = False
                    newStringBuilder.Append(c)
            End Select
        Next
        Return newStringBuilder.ToString
    End Function

    Private Function ReplaceLeadingSlashes(commentTriviaBody As String) As String
        For charIndex As Integer = 0 To commentTriviaBody.Length - 1
            If commentTriviaBody.Chars(charIndex) = "/"c Then
                commentTriviaBody = commentTriviaBody.Remove(charIndex, count:=1).Insert(charIndex, "'")
            Else
                Exit For
            End If
        Next
        Return commentTriviaBody
    End Function

    ''' <summary>
    ''' Syntax trivia in any Language
    ''' </summary>
    ''' <param name="triviaList"></param>
    ''' <returns>True if any trivia is a Comment or a Directive</returns>
    <Extension>
    Friend Function ContainsCommentOrDirectiveTrivia(triviaList As SyntaxTriviaList) As Boolean
        If Not triviaList.Any Then
            Return False
        End If
        For Each t As SyntaxTrivia In triviaList
            If t.IsWhitespaceOrEndOfLine Then
                Continue For
            End If
            If t.IsNone Then
                Continue For
            End If
            If t.IsCommentOrDirectiveTrivia Then
                Return True
            End If
            If t.RawKind = VB.SyntaxKind.LineContinuationTrivia Then
                Continue For
            End If
            If t.RawKind = VB.SyntaxKind.SkippedTokensTrivia Then
                Continue For
            End If
            If t.RawKind = CS.SyntaxKind.SkippedTokensTrivia Then
                Continue For
            End If
            If t.RawKind = VB.SyntaxKind.DisabledTextTrivia Then
                Continue For
            End If
            If t.IsKind(VB.SyntaxKind.DocumentationCommentTrivia) Then
                Return True
            End If
            Stop
        Next
        Return False
    End Function

    <Extension>
    Friend Function ContainsCommentTrivia(triviaList As SyntaxTriviaList) As Boolean
        If triviaList.Count = 0 Then
            Return False
        End If
        For Each t As SyntaxTrivia In triviaList
            If t.IsWhitespaceOrEndOfLine Then
                Continue For
            ElseIf t.IsNone Then
                Continue For
            ElseIf t.IsDirective Then
                Continue For
            ElseIf t.IsComment Then
                Return True
            ElseIf t.IsKind(VB.SyntaxKind.LineContinuationTrivia) Then
                Continue For
            ElseIf t.IsSkippedOrDisabledTrivia Then
                Continue For
            End If
            Stop
        Next
        Return False
    End Function

    ''' <summary>
    ''' Syntax trivia in any Language
    ''' </summary>
    ''' <param name="triviaList"></param>
    ''' <returns>True if any trivia is a Comment or a Directive</returns>
    <Extension>
    Friend Function ContainsDirectiveTrivia(triviaList As SyntaxTriviaList, ParamArray kinds() As VB.SyntaxKind) As Boolean
        If triviaList.Count = 0 Then Return False
        For Each t As SyntaxTrivia In triviaList
            If t.IsDirective Then
                If kinds.Length = 0 Then
                    Return True
                End If
                For Each k As VB.SyntaxKind In kinds
                    If t.RawKind = k Then
                        Return True
                    End If
                Next
                Return False
            End If
        Next
        Return False
    End Function

    ''' <summary>
    ''' Syntax trivia in any Language
    ''' </summary>
    ''' <param name="triviaList"></param>
    ''' <returns>True if any trivia is EndIf Directive</returns>
    <Extension>
    Friend Function ContainsEndIfTrivia(triviaList As SyntaxTriviaList) As Boolean
        If triviaList.Count = 0 Then Return False
        For Each t As SyntaxTrivia In triviaList
            If t.IsKind(VB.SyntaxKind.EndIfDirectiveTrivia) Then
                Return True
            End If
        Next
        Return False
    End Function

    <Extension>
    Friend Function ContainsEolTrivia(triviaList As SyntaxTriviaList) As Boolean
        For Each t As SyntaxTrivia In triviaList
            If t.IsEndOfLine Then
                Return True
            End If
        Next
        Return False
    End Function

    <Extension>
    Friend Function ConvertDirectiveCondition(condition As CSS.ExpressionSyntax) As String
        Return condition.ToString.ConvertCondition
    End Function

    Private ReadOnly s_modifierKinds As New HashSet(Of CS.SyntaxKind) From {
        CS.SyntaxKind.PublicKeyword, CS.SyntaxKind.PrivateKeyword, CS.SyntaxKind.ProtectedKeyword, CS.SyntaxKind.InternalKeyword, CS.SyntaxKind.StaticKeyword,
        CS.SyntaxKind.ReadOnlyKeyword, CS.SyntaxKind.VirtualKeyword, CS.SyntaxKind.OverrideKeyword, CS.SyntaxKind.AbstractKeyword, CS.SyntaxKind.SealedKeyword,
        CS.SyntaxKind.UnsafeKeyword, CS.SyntaxKind.ExternKeyword, CS.SyntaxKind.NewKeyword, CS.SyntaxKind.PartialKeyword, CS.SyntaxKind.AsyncKeyword,
        CS.SyntaxKind.VolatileKeyword, CS.SyntaxKind.ConstKeyword}

    Private Function StatementOf(token As SyntaxToken) As SyntaxNode
        Return token.Parent?.AncestorsAndSelf().FirstOrDefault(Function(n As SyntaxNode) TypeOf n Is CSS.StatementSyntax)
    End Function

    Private Function MemberOf(token As SyntaxToken) As SyntaxNode
        Return token.Parent?.AncestorsAndSelf().FirstOrDefault(Function(n As SyntaxNode) TypeOf n Is CSS.MemberDeclarationSyntax)
    End Function

    ''' <summary>
    ''' A modifier of a member, or the first token of the type it returns.
    ''' </summary>
    Private Function IsModifierOrTypeOfMember(token As SyntaxToken) As Boolean
        If s_modifierKinds.Contains(CS.CSharpExtensions.Kind(token)) Then
            Return True
        End If
        Dim member As CSS.MemberDeclarationSyntax = TryCast(token.Parent?.AncestorsAndSelf().FirstOrDefault(Function(n As SyntaxNode) TypeOf n Is CSS.MemberDeclarationSyntax OrElse TypeOf n Is CSS.StatementSyntax OrElse TypeOf n Is CSS.ParameterSyntax), CSS.MemberDeclarationSyntax)
        If member Is Nothing Then
            Return False
        End If
        Dim memberType As CSS.TypeSyntax = Nothing
        If TypeOf member Is CSS.MethodDeclarationSyntax Then
            memberType = DirectCast(member, CSS.MethodDeclarationSyntax).ReturnType
        ElseIf TypeOf member Is CSS.PropertyDeclarationSyntax Then
            memberType = DirectCast(member, CSS.PropertyDeclarationSyntax).Type
        ElseIf TypeOf member Is CSS.FieldDeclarationSyntax Then
            memberType = DirectCast(member, CSS.FieldDeclarationSyntax).Declaration.Type
        End If
        Return memberType IsNot Nothing AndAlso memberType.GetFirstToken() = token
    End Function

    Private Function IsConditionalDirectiveKind(kind As CS.SyntaxKind) As Boolean
        Return kind = CS.SyntaxKind.IfDirectiveTrivia OrElse kind = CS.SyntaxKind.ElifDirectiveTrivia OrElse kind = CS.SyntaxKind.ElseDirectiveTrivia OrElse kind = CS.SyntaxKind.EndIfDirectiveTrivia
    End Function

    ''' <summary>
    ''' True for #if, #else, #endif and the text of a branch that is not in use, when all of them are on modifiers (#if NET public #else internal #endif readonly ...).
    ''' </summary>
    Private Function IsConditionalCompilationAmongModifiers(trivia As SyntaxTrivia) As Boolean
        If s_keepModifierDirectives Then
            Return False
        End If
        Dim kind As CS.SyntaxKind = CS.CSharpExtensions.Kind(trivia)
        If Not (IsConditionalDirectiveKind(kind) OrElse kind = CS.SyntaxKind.DisabledTextTrivia) Then
            Return False
        End If
        Dim token As SyntaxToken = trivia.Token
        ' the braces of a block are between its statements: a directive before the closing brace of a method is not in the middle of a statement
        Dim insideStatement As Boolean = StatementOf(token) IsNot Nothing AndAlso Not (TypeOf token.Parent Is CSS.BlockSyntax AndAlso (token.IsKind(CS.SyntaxKind.CloseBraceToken) OrElse token.IsKind(CS.SyntaxKind.OpenBraceToken)))
        If Not insideStatement AndAlso Not IsModifierOrTypeOfMember(token) Then
            Return False
        End If
        Dim anyDirective As Boolean = False
        For Each candidate As SyntaxTrivia In token.LeadingTrivia.Concat(token.TrailingTrivia)
            Dim directive As CSS.DirectiveTriviaSyntax = TryCast(candidate.GetStructure, CSS.DirectiveTriviaSyntax)
            If directive Is Nothing OrElse Not IsConditionalDirectiveKind(CS.CSharpExtensions.Kind(directive)) Then
                Continue For
            End If
            If insideStatement AndAlso directive.GetRelatedDirectives().All(Function(d As CSS.DirectiveTriviaSyntax) d.SpanStart < StatementOf(token).SpanStart) Then
                ' the whole #if is before the statement, between statements, nothing is in the middle of it
                Return False
            End If
            anyDirective = True
            For Each related As CSS.DirectiveTriviaSyntax In directive.GetRelatedDirectives()
                If insideStatement Then
                    ' the whole group is in one statement, VB has no directives in the middle of a statement
                    If StatementOf(related.ParentTrivia.Token) Is Nothing OrElse Not StatementOf(related.ParentTrivia.Token).Equals(StatementOf(token)) Then
                        Return False
                    End If
                ElseIf Not IsModifierOrTypeOfMember(related.ParentTrivia.Token) OrElse MemberOf(related.ParentTrivia.Token) IsNot MemberOf(token) Then
                    Return False
                End If
            Next
        Next
        Return anyDirective
    End Function

    <ThreadStatic>
    Private s_keepModifierDirectives As Boolean

    ''' <summary>
    ''' The same as ConvertTriviaList, and the #if directives that are among the modifiers of a declaration are converted too, not left out:
    ''' the caller puts them around the whole declaration statement.
    ''' </summary>
    <Extension>
    Friend Function ConvertTriviaListKeepingDirectives(initialTriviaList As SyntaxTriviaList) As SyntaxTriviaList
        Dim previous As Boolean = s_keepModifierDirectives
        s_keepModifierDirectives = True
        Try
            Return initialTriviaList.ConvertTriviaList()
        Finally
            s_keepModifierDirectives = previous
        End Try
    End Function

    <Extension>
    Friend Function ConvertTriviaList(initialTriviaList As SyntaxTriviaList) As SyntaxTriviaList
        Dim newTriviaList As New List(Of SyntaxTrivia)
        If Not initialTriviaList.Any Then
            Return New SyntaxTriviaList
        End If
        Try
            For Each e As IndexClass(Of SyntaxTrivia) In initialTriviaList.WithIndex
                Dim trivia As SyntaxTrivia = e.Value
                Dim nextTrivia As SyntaxTrivia = initialTriviaList.GetForwardTriviaOrDefault(e.Index, lookaheadCount:=1)
                Dim structuredTrivia As CSS.StructuredTriviaSyntax = DirectCast(trivia.GetStructure, CSS.StructuredTriviaSyntax)
                If IsConditionalCompilationAmongModifiers(trivia) Then
                    ' VB can't have #If, #Else or #End If in the middle of a declaration, the branch that is in use is what is converted
                    Continue For
                End If
                Select Case trivia.RawKind
                    Case CS.SyntaxKind.WhitespaceTrivia
                        newTriviaList.Add(Factory.WhitespaceTrivia(trivia.ToString))
                        Continue For
                    Case CS.SyntaxKind.EndOfLineTrivia
                        newTriviaList.Add(VbEolTrivia)
                        Continue For
                    Case CS.SyntaxKind.None
                        Continue For
                    Case CS.SyntaxKind.SingleLineDocumentationCommentTrivia
                        Dim singleLineDocumentationComment As CSS.DocumentationCommentTriviaSyntax = CType(structuredTrivia, CSS.DocumentationCommentTriviaSyntax)
                        Dim walker As New XmlVisitor()
                        walker.Visit(singleLineDocumentationComment)

                        Dim xmlNodes As New List(Of VBS.XmlNodeSyntax)
                        For Each e1 As IndexClass(Of CSS.XmlNodeSyntax) In singleLineDocumentationComment.Content.WithIndex
                            Dim node As CSS.XmlNodeSyntax = e1.Value
                            If (Not node.IsKind(CS.SyntaxKind.XmlText)) AndAlso node.GetLeadingTrivia.Any AndAlso node.GetLeadingTrivia.First.IsKind(CS.SyntaxKind.DocumentationCommentExteriorTrivia) Then
                                If Not e1.IsLast Then
                                    Dim nextNode As CSS.XmlNodeSyntax = singleLineDocumentationComment.Content(e1.Index + 1)
                                    If (Not nextNode.IsKind(CS.SyntaxKind.XmlText)) OrElse
                                        nextNode.GetLeadingTrivia.Count = 0 OrElse
                                        Not nextNode.GetLeadingTrivia.First.IsKind(CS.SyntaxKind.DocumentationCommentExteriorTrivia) Then
                                        xmlNodes.Add(Factory.XmlText(" ").WithLeadingTrivia(Factory.DocumentationCommentExteriorTrivia("'''")))
                                    End If
                                End If
                                node = node.WithoutLeadingTrivia
                            End If
                            Try
                                Dim item As VBS.XmlNodeSyntax = DirectCast(node.Accept(walker), VBS.XmlNodeSyntax)
                                ' a kind of XML the visitor has no Visual Basic form for gives Nothing, which the list cannot hold
                                If item IsNot Nothing Then
                                    xmlNodes.Add(item)
                                End If
                            Catch ex As OperationCanceledException
                                Throw
                            Catch ex As Exception
                                Throw
                            End Try
                        Next
                        Dim documentationCommentTrivia As VBS.DocumentationCommentTriviaSyntax = Factory.DocumentationCommentTrivia(Factory.List(xmlNodes.ToArray))
                        If (Not documentationCommentTrivia.HasLeadingTrivia) OrElse (Not documentationCommentTrivia.GetLeadingTrivia(0).IsKind(VB.SyntaxKind.DocumentationCommentExteriorTrivia)) Then
                            documentationCommentTrivia = documentationCommentTrivia.WithLeadingTrivia(Factory.DocumentationCommentExteriorTrivia("''' "))
                        End If
                        newTriviaList.Add(Factory.Trivia(documentationCommentTrivia.WithTrailingTrivia(Factory.EndOfLine(""))))
                        Continue For
                    Case CS.SyntaxKind.SingleLineCommentTrivia
                        If trivia.ToFullString.EndsWith("*/", StringComparison.Ordinal) Then
                            newTriviaList.Add(Factory.CommentTrivia($"'{ReplaceLeadingSlashes(trivia.ToFullString.Substring(2, trivia.ToFullString.Length - 4))}"))
                        Else
                            newTriviaList.Add(Factory.CommentTrivia($"'{ReplaceLeadingSlashes(trivia.ToFullString.Substring(2))}"))
                        End If
                    Case CS.SyntaxKind.MultiLineCommentTrivia
                        Dim lines() As String = trivia.ToFullString.Substring(2).SplitLines
                        For Each line As String In lines
                            If line.EndsWith("*/", StringComparison.Ordinal) Then
                                newTriviaList.Add(Factory.CommentTrivia($"' {RemoveLeadingSpacesAndStar(line.Substring(0, line.Length - 2))}"))
                            Else
                                newTriviaList.Add(Factory.CommentTrivia($"' {RemoveLeadingSpacesAndStar(line)}"))
                                newTriviaList.Add(VbEolTrivia)
                            End If
                        Next
                    Case CS.SyntaxKind.DocumentationCommentExteriorTrivia
                        newTriviaList.Add(Factory.DocumentationCommentExteriorTrivia(trivia.ToString().Replace("///", "'''", StringComparison.Ordinal)))
                        Continue For
                    Case CS.SyntaxKind.MultiLineDocumentationCommentTrivia
                        For Each t1 As SyntaxNode In structuredTrivia.ChildNodes
                            Dim lines() As String = t1.ToFullString.Split(CType(vbLf, Char))
                            For Each e1 As IndexClass(Of String) In lines.WithIndex
                                Dim line As String = e1.Value
                                If line.StartsWith("/*", StringComparison.Ordinal) Then
                                    newTriviaList.Add(Factory.CommentTrivia($"' {RemoveLeadingSpacesAndStar(line.Substring(1, line.Length - 1))}"))
                                Else
                                    newTriviaList.Add(Factory.CommentTrivia($"' {RemoveLeadingSpacesAndStar(line)}"))
                                End If
                                If Not e1.IsLast Then
                                    newTriviaList.Add(VbEolTrivia)
                                End If
                            Next
                        Next
                    Case CS.SyntaxKind.IfDirectiveTrivia
                        Dim classDcl As CSS.ClassDeclarationSyntax = Nothing
                        Dim classDeclarationSyntax As CSS.ClassDeclarationSyntax = TryCast(trivia.Token.Parent, CSS.ClassDeclarationSyntax)
                        If classDeclarationSyntax IsNot Nothing Then
                            classDcl = classDeclarationSyntax
                            If classDcl.Keyword.SpanStart > trivia.SpanStart OrElse
                                (classDcl.BaseList IsNot Nothing AndAlso
                                 classDcl.BaseList.FullSpan.End < trivia.FullSpan.End) OrElse
                                (Not classDcl.OpenBraceToken.IsMissing AndAlso classDcl.OpenBraceToken.Span.End <= trivia.SpanStart) Then
                                ' before the class, after its base list, or in its body (the one before the closing brace
                                ' included): VB takes the directive as it is, only the ones in the header are put aside
                                classDcl = Nothing
                            End If
                        End If

                        If classDcl IsNot Nothing Then
                            IgnoredIfDepth += 1
                            newTriviaList.Add(Factory.CommentTrivia($"' TODO VB does not allow directives here, original statement {trivia.ToFullString.WithoutNewLines(" "c)}"))
                        Else
                            If trivia.Token.Parent?.AncestorsAndSelf.OfType(Of CSS.InitializerExpressionSyntax).Any Then
                                IgnoredIfDepth += 1
                            ElseIf classDcl IsNot Nothing Then
                                IgnoredIfDepth += 1
                                newTriviaList.Add(Factory.CommentTrivia($"' TODO VB does not allow directives here, original statement {trivia.ToFullString.WithoutNewLines(" "c)}"))
                            End If
                            Dim ifDirective As CSS.IfDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.IfDirectiveTriviaSyntax)
                            Dim expression1 As String = ifDirective.Condition.ConvertDirectiveCondition

                            newTriviaList.Add(Factory.Trivia(Factory.IfDirectiveTrivia(IfKeyword,
                                                                                   Factory.ParseExpression(expression1)).With(ifDirective.GetLeadingTrivia.ConvertTriviaList(),
                                                                                                                              ifDirective.Condition.GetTrailingTrivia.ConvertTriviaList()).WithAppendedTriviaFromEndOfDirectiveToken(ifDirective.EndOfDirectiveToken)))
                        End If
                    Case CS.SyntaxKind.ElifDirectiveTrivia
                        If IgnoredIfDepth = 0 AndAlso trivia.Token.Parent.AncestorsAndSelf.OfType(Of CSS.InitializerExpressionSyntax).Any Then
                            IgnoredIfDepth = 1
                        End If
                        Dim elIfDirective As CSS.ElifDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.ElifDirectiveTriviaSyntax)
                        Dim expression1 As String = elIfDirective.Condition.ConvertDirectiveCondition

                        Dim ifOrElseIfKeyword As SyntaxToken
                        If trivia.IsKind(CS.SyntaxKind.ElifDirectiveTrivia) Then
                            ifOrElseIfKeyword = ElseIfKeyword
                        Else
                            ifOrElseIfKeyword = IfKeyword
                        End If
                        newTriviaList.Add(Factory.Trivia(Factory.ElseIfDirectiveTrivia(ifOrElseIfKeyword, Factory.ParseExpression(expression1)).With(elIfDirective.GetLeadingTrivia.ConvertTriviaList(), elIfDirective.Condition.GetTrailingTrivia.ConvertTriviaList()).WithAppendedTriviaFromEndOfDirectiveToken(elIfDirective.EndOfDirectiveToken)))
                    Case CS.SyntaxKind.ElseDirectiveTrivia
                        If IgnoredIfDepth > 0 Then
                            newTriviaList.AddRange(SpaceLineContinue)
                            newTriviaList.Add(Factory.CommentTrivia($" ' TODO VB does not allow directives here, original statement {trivia.ToFullString.WithoutNewLines(" "c)}"))
                        Else
                            newTriviaList.Add(Factory.Trivia(Factory.ElseDirectiveTrivia.
                                                    NormalizeWhitespace.
                                                    WithConvertedTrailingTriviaFrom(DirectCast(structuredTrivia, CSS.ElseDirectiveTriviaSyntax).ElseKeyword).WithTrailingEol))
                        End If
                    Case CS.SyntaxKind.EndIfDirectiveTrivia
                        If IgnoredIfDepth > 0 Then
                            IgnoredIfDepth -= 1
                            newTriviaList.AddRange(SpaceLineContinue)
                            newTriviaList.Add(Factory.CommentTrivia($"' TODO VB does not allow directives here, original statement {trivia.ToFullString.WithoutNewLines(" "c)}"))
                        Else
                            Dim endIfDirective As CSS.EndIfDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.EndIfDirectiveTriviaSyntax)
                            newTriviaList.Add(Factory.Trivia(Factory.EndIfDirectiveTrivia.WithConvertedTrailingTriviaFrom(endIfDirective.EndIfKeyword).
                                                            WithAppendedTriviaFromEndOfDirectiveToken(endIfDirective.EndOfDirectiveToken))
                                    )
                        End If
                    Case CS.SyntaxKind.DisabledTextTrivia
                        If IgnoredIfDepth > 0 Then
                            Dim lines() As String = trivia.ToFullString.Substring(2).SplitLines
                            For Each line As String In lines
                                newTriviaList.AddRange(SpaceLineContinue)
                                newTriviaList.Add(Factory.CommentTrivia($" ' {line}"))
                                newTriviaList.Add(VbEolTrivia)
                            Next
                        ElseIf IsInterfacesOfBaseList(trivia) Then
                            ' more interfaces of the type (", IAsyncDisposable"): VB has them on a line of their own
                            Dim td As CSS.TypeDeclarationSyntax = DirectCast(trivia.Token.Parent, CSS.TypeDeclarationSyntax)
                            Dim names As String = trivia.ToString.Trim().TrimStart(","c).Trim()
                            newTriviaList.Add(Factory.DisabledTextTrivia($"{If(td.Keyword.IsKind(CS.SyntaxKind.InterfaceKeyword), "Inherits", "Implements")} {names}{vbCrLf}"))
                        ElseIf IsOnlyEmptyStatements(trivia.ToString()) Then
                            ' nothing to convert (an abstract member's ";"): the text stays as a comment, it is not work to do
                            For Each line As String In trivia.ToString().Replace(vbCrLf, vbLf, StringComparison.Ordinal).TrimEnd(vbLf(0)).Split(vbLf(0))
                                newTriviaList.Add(Factory.DisabledTextTrivia($"' {line.TrimEnd(vbCr(0))}{vbCrLf}"))
                            Next
                        Else
                            ' The inactive branch is C#, which VB cannot compile if that branch ever becomes active
                            Dim disabledLines() As String = trivia.ToString.Replace(vbCrLf, vbLf, StringComparison.Ordinal).TrimEnd(vbLf(0)).Split(vbLf(0))
                            newTriviaList.Add(Factory.DisabledTextTrivia($"' TODO: inactive branch not converted:{vbCrLf}"))
                            For Each line As String In disabledLines
                                newTriviaList.Add(Factory.DisabledTextTrivia($"' {line.TrimEnd(vbCr(0))}{vbCrLf}"))
                            Next
                        End If
                    Case CS.SyntaxKind.RegionDirectiveTrivia
                        Dim regionDirective As CSS.RegionDirectiveTriviaSyntax = CType(structuredTrivia, CSS.RegionDirectiveTriviaSyntax)
                        Dim endOfDirectiveToken As SyntaxToken = regionDirective.EndOfDirectiveToken
                        Dim nameString As String = $"""{endOfDirectiveToken.LeadingTrivia.ToString.RemoveAll("""")}"""
                        Dim regionDirectiveTriviaNode As VBS.RegionDirectiveTriviaSyntax =
                        Factory.RegionDirectiveTrivia(HashToken,
                                                      RegionKeyword,
                                                      Factory.StringLiteralToken(nameString, nameString)
                                                     ).WithConvertedTrailingTriviaFrom(endOfDirectiveToken)
                        newTriviaList.Add(Factory.Trivia(regionDirectiveTriviaNode.WithTrailingEol))
                    Case CS.SyntaxKind.EndRegionDirectiveTrivia
                        Dim endRegionDirective As CSS.EndRegionDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.EndRegionDirectiveTriviaSyntax)
                        newTriviaList.Add(Factory.Trivia(Factory.EndRegionDirectiveTrivia(HashToken, EndKeyword, RegionKeyword).
                                    WithAppendedTriviaFromEndOfDirectiveToken(endRegionDirective.EndOfDirectiveToken)))
                    Case CS.SyntaxKind.DefineDirectiveTrivia
                        Dim defineDirective As CSS.DefineDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.DefineDirectiveTriviaSyntax)
                        Dim name As SyntaxToken = Factory.Identifier(defineDirective.Name.ValueText)
                        Dim value As VBS.ExpressionSyntax = Factory.TrueLiteralExpression(TrueKeyword)
                        newTriviaList.Add(Factory.Trivia(Factory.ConstDirectiveTrivia(name, value) _
                                                                    .WithConvertedTriviaFrom(defineDirective) _
                                                                    .WithAppendedTriviaFromEndOfDirectiveToken(defineDirective.EndOfDirectiveToken)
                                                        )
                                          )
                    Case CS.SyntaxKind.UndefDirectiveTrivia
                        Dim undefinedDirective As CSS.UndefDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.UndefDirectiveTriviaSyntax)
                        Dim name As SyntaxToken = Factory.Identifier(undefinedDirective.Name.ValueText)
                        Dim value As VBS.ExpressionSyntax = NothingExpression
                        newTriviaList.Add(Factory.Trivia(Factory.ConstDirectiveTrivia(name, value) _
                                                                .WithConvertedTriviaFrom(undefinedDirective) _
                                                                .WithAppendedTriviaFromEndOfDirectiveToken(undefinedDirective.EndOfDirectiveToken)
                                                         )
                                         )

                    Case CS.SyntaxKind.PreprocessingMessageTrivia
                        newTriviaList.Add(Factory.CommentTrivia($" ' {trivia}"))
                    Case CS.SyntaxKind.LineDirectiveTrivia, CS.SyntaxKind.LineSpanDirectiveTrivia
                        newTriviaList.Add(Factory.CommentTrivia($"' TODO: Check VB does not support Line Directive trivia, Original Directive {trivia}"))
                    Case CS.SyntaxKind.PragmaChecksumDirectiveTrivia
                        Dim pragmaChecksumDirective As CSS.PragmaChecksumDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.PragmaChecksumDirectiveTriviaSyntax)
                        Dim guid1 As SyntaxToken = Factory.ParseToken(pragmaChecksumDirective.Guid.Text.ToUpperInvariant)
                        Dim bytes As SyntaxToken = Factory.ParseToken(pragmaChecksumDirective.Bytes.Text)
                        Dim externalSource As SyntaxToken = Factory.ParseToken(pragmaChecksumDirective.File.Text)
                        newTriviaList.Add(Factory.Trivia(
                        Factory.ExternalChecksumDirectiveTrivia(HashToken,
                                                                ExternalChecksumKeyword,
                                                                openParenToken,
                                                                externalSource,
                                                                CommaToken,
                                                                guid1,
                                                                CommaToken,
                                                                bytes,
                                                                CloseParenToken
                                                                ).WithAppendedTriviaFromEndOfDirectiveToken(pragmaChecksumDirective.EndOfDirectiveToken)
                                 ))
                    Case CS.SyntaxKind.SkippedTokensTrivia
                        Dim builder As New StringBuilder
                        For Each tok As SyntaxToken In CType(structuredTrivia, CSS.SkippedTokensTriviaSyntax).Tokens
                            builder.Append(tok.ToString)
                        Next
                        newTriviaList.Add(Factory.CommentTrivia($"' TODO: Error SkippedTokensTrivia '{builder}'"))
                    Case CS.SyntaxKind.BadDirectiveTrivia
                        newTriviaList.Add(Factory.CommentTrivia($"' TODO: Skipped BadDirectiveTrivia"))
                    Case CS.SyntaxKind.NullableDirectiveTrivia
                        Dim nullableDirective As CSS.NullableDirectiveTriviaSyntax = CType(structuredTrivia, CSS.NullableDirectiveTriviaSyntax)
                        newTriviaList.Add(Factory.CommentTrivia($"' #nullable {nullableDirective.SettingToken.Text} {nullableDirective.TargetToken.Text}".TrimEnd() & " is not used in Visual Basic"))
                        newTriviaList.AddRange(nullableDirective.TargetToken.TrailingTrivia.ConvertTriviaList())
                        newTriviaList.AddRange(nullableDirective.EndOfDirectiveToken.TrailingTrivia.ConvertTriviaList())
                    Case CS.SyntaxKind.ErrorDirectiveTrivia
                        Dim errorDirective As CSS.ErrorDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.ErrorDirectiveTriviaSyntax)
                        newTriviaList.Add(Factory.CommentTrivia($"' TODO: Check VB does not support Error Directive trivia, Original Directive {errorDirective.ToFullString.WithoutNewLines(" "c)}"))
                    Case CS.SyntaxKind.WarningDirectiveTrivia
                        Dim warningDirective As CSS.WarningDirectiveTriviaSyntax = DirectCast(structuredTrivia, CSS.WarningDirectiveTriviaSyntax)
                        newTriviaList.Add(Factory.CommentTrivia($"' TODO: Check VB does not support Warning Directive trivia, Original Directive {warningDirective.ToFullString.WithoutNewLines(" "c)}"))
                    Case CS.SyntaxKind.ConflictMarkerTrivia,
                         CS.SyntaxKind.LoadDirectiveTrivia,
                         CS.SyntaxKind.PragmaWarningDirectiveTrivia
                        Continue For
                    Case Else
                        Debug.WriteLine(CType(trivia.RawKind, VB.SyntaxKind).ToString)
                        Throw New NotImplementedException($"t.Kind({CType(trivia.RawKind, VB.SyntaxKind)}) Is unknown")
                End Select
                If Not nextTrivia.IsKind(CS.SyntaxKind.EndOfLineTrivia) AndAlso Not newTriviaList.Last.IsEndOfLine Then
                    newTriviaList.Add(VbEolTrivia)
                End If
            Next
        Catch ex As OperationCanceledException
            Throw
        Catch ex As Exception
            Throw
        End Try
        Return newTriviaList.ToSyntaxTriviaList
    End Function

    <Extension>
    Friend Function GetDocumentBanner(triviaList As SyntaxTriviaList) As SyntaxTriviaList
        Dim banner As New SyntaxTriviaList
        For Each e As IndexClass(Of SyntaxTrivia) In triviaList.WithIndex
            Dim t As SyntaxTrivia = e.Value
            Dim nextTrivia As SyntaxTrivia = triviaList.GetForwardTriviaOrDefault(e.Index, lookaheadCount:=1)

            If t.IsKind(CS.SyntaxKind.SingleLineCommentTrivia) Then
                If nextTrivia.IsKind(CS.SyntaxKind.EndOfLineTrivia) Then
                    banner = banner.Add(t)
                    banner = banner.Add(nextTrivia)
                    e.MoveNext()
                    Continue For
                End If
            End If
            Exit For
        Next
        Return banner.ConvertTriviaList
    End Function

    <Extension>
    Friend Function GetForwardTriviaOrDefault(triviaList As SyntaxTriviaList, index As Integer, lookaheadCount As Integer) As SyntaxTrivia
        Dim triviaIndex As Integer = index + lookaheadCount
        If triviaIndex < 0 Then
            Return New SyntaxTrivia
        End If
        Return If(triviaIndex < triviaList.Count, triviaList(triviaIndex), New SyntaxTrivia)
    End Function

    <Extension>
    Friend Function IndexOfLast(triviaList As SyntaxTriviaList, kind As VB.SyntaxKind) As Integer
        For i As Integer = triviaList.Count - 1 To 0 Step -1
            If triviaList(i).IsKind(kind) Then
                Return i
            End If
        Next
        Return -1
    End Function

    Friend Sub ModifyTrailingTrivia(modifierTriviaList As SyntaxTriviaList, ByRef newTrailingTrivia As SyntaxTriviaList)
        For Each t As SyntaxTrivia In modifierTriviaList
            Select Case t.RawKind
                Case VB.SyntaxKind.None
                Case VB.SyntaxKind.WhitespaceTrivia
                    newTrailingTrivia = newTrailingTrivia.Add(SpaceTrivia)
                Case VB.SyntaxKind.EndOfLineTrivia
                    newTrailingTrivia = newTrailingTrivia.Add(SpaceTrivia)
                Case VB.SyntaxKind.IfDirectiveTrivia, VB.SyntaxKind.ElseDirectiveTrivia, VB.SyntaxKind.ElseIfDirectiveTrivia,
                 VB.SyntaxKind.DisabledTextTrivia, VB.SyntaxKind.EndIfDirectiveTrivia
                    newTrailingTrivia = newTrailingTrivia.Add(t)
                Case VB.SyntaxKind.CommentTrivia
                    newTrailingTrivia = newTrailingTrivia.Add(t)
                Case VB.SyntaxKind.DocumentationCommentTrivia
                    newTrailingTrivia = newTrailingTrivia.Add(t)
                Case Else
                    Stop
            End Select
        Next
    End Sub

    <Extension>
    Friend Function ToSyntaxTriviaList(l As IEnumerable(Of SyntaxTrivia)) As SyntaxTriviaList
        Dim newSyntaxTriviaList As New SyntaxTriviaList
        Return newSyntaxTriviaList.AddRange(l)
    End Function

    <Extension>
    Friend Function WithLastLineContinuation(triviaList As SyntaxTriviaList) As SyntaxTriviaList
        Dim eolIndex As Integer = triviaList.IndexOfLast(VB.SyntaxKind.EndOfLineTrivia)
        Dim lastIndex As Integer = triviaList.Count - 1
        If lastIndex = -1 OrElse eolIndex = -1 Then
            triviaList = triviaList.AddRange(SpaceLineContinueEOL)
            Return triviaList
        End If
        triviaList = triviaList.InsertRange(eolIndex, SpaceLineContinue)
        Return triviaList
    End Function

    <Extension>
    Friend Function WithoutLastLineContinuation(triviaList As SyntaxTriviaList) As SyntaxTriviaList
        Dim lineContIndex As Integer = triviaList.IndexOfLast(VB.SyntaxKind.LineContinuationTrivia)
        If lineContIndex = -1 Then Return triviaList
        Dim returnList As SyntaxTriviaList = triviaList
        Return returnList.RemoveAt(lineContIndex).RemoveAt(lineContIndex - 1)
    End Function

End Module
