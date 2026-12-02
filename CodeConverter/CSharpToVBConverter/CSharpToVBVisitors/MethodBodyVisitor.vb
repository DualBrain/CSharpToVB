' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Diagnostics.CodeAnalysis
Imports System.Runtime.InteropServices
Imports System.Text
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public NotInheritable Class CSharpConverter

        <Guid("5AF92C9F-AE9B-4D2B-9BCE-6FD041654FC7")>
        Friend Class MethodBodyVisitor
            Inherits CS.CSharpSyntaxVisitor(Of SyntaxList(Of StatementSyntax))

            Private ReadOnly _blockInfo As New Stack(Of BlockInfo)()
            Private ReadOnly _nodesVisitor As NodesVisitor
            Private ReadOnly _semanticModel As SemanticModel

            ' currently only works with switch blocks
            Private _switchCount As Integer

            Friend Sub New(semanticModel As SemanticModel, nodesVisitor As NodesVisitor)
                _semanticModel = semanticModel
                _nodesVisitor = nodesVisitor
            End Sub

            Public Property IsIterator As Boolean

            Private Shared Iterator Function IndexedSelect(Of T, TReturn)(source As IEnumerable(Of T), transform As Func(Of Integer, T, TReturn)) As IEnumerable(Of TReturn)
                Dim i As Integer = 0
                For Each item As T In source
                    Yield transform(i, item)
                    i += 1
                Next item
            End Function

            Private Shared Function TrimParenthesis(node As CSS.IfStatementSyntax) As CSS.ExpressionSyntax
                Dim condition As CSS.ExpressionSyntax = node.Condition
                Do While TypeOf condition Is CSS.ParenthesizedExpressionSyntax
                    Dim pExp As CSS.ParenthesizedExpressionSyntax = CType(condition, CSS.ParenthesizedExpressionSyntax)
                    condition = pExp.Expression
                Loop
                Return condition
            End Function

            Private Shared Function TryGetBinaryExpression(node As CSS.IfStatementSyntax, ByRef binaryExpressionSyntax As CSS.BinaryExpressionSyntax, notEqualsExpression As CS.SyntaxKind, operand As CS.SyntaxKind) As Boolean
                binaryExpressionSyntax = TryCast(TrimParenthesis(node), CSS.BinaryExpressionSyntax)
                Return binaryExpressionSyntax IsNot Nothing AndAlso binaryExpressionSyntax.IsKind(notEqualsExpression) AndAlso (binaryExpressionSyntax.Left.IsKind(operand) OrElse binaryExpressionSyntax.Right.IsKind(operand))
            End Function

            Private Iterator Function AddLabels(blocks As CaseBlockSyntax(), gotoLabels As List(Of VB.VisualBasicSyntaxNode)) As IEnumerable(Of CaseBlockSyntax)
                For Each block As CaseBlockSyntax In blocks
                    Dim caseBlock As CaseBlockSyntax = block
                    For Each caseClause As CaseClauseSyntax In caseBlock.CaseStatement.Cases
                        If Not TypeOf caseClause Is SimpleCaseClauseSyntax AndAlso Not TypeOf caseClause Is ElseCaseClauseSyntax Then
                            ' Relational and range clauses can't be a goto case target
                            Continue For
                        End If
                        Dim expression As VB.VisualBasicSyntaxNode = If(TypeOf caseClause Is ElseCaseClauseSyntax, DirectCast(caseClause, VB.VisualBasicSyntaxNode), DirectCast(caseClause, SimpleCaseClauseSyntax).Value)
                        If gotoLabels.Any(Function(label As VB.VisualBasicSyntaxNode) label.IsEquivalentTo(expression.WithoutTrivia)) Then
                            caseBlock = caseBlock.WithStatements(caseBlock.Statements.Insert(0, Factory.LabelStatement(Me.MakeGotoSwitchLabel(expression))))
                        End If
                    Next

                    Yield caseBlock
                Next
            End Function

            Private Sub CollectElseBlocks(node As CSS.IfStatementSyntax, elseIfBlocks As List(Of ElseIfBlockSyntax), ByRef elseBlock As ElseBlockSyntax, ByRef openBraceLeadingTrivia As SyntaxTriviaList, ByRef closeBraceTrailingTrivia As SyntaxTriviaList)
                If node.Else Is Nothing Then
                    Exit Sub
                End If
                Dim savedNeedEndUsingCount As Integer = _nodesVisitor._neededEndUsingCount
                Try
                    _nodesVisitor._neededEndUsingCount = 0
                    If TypeOf node.Else.Statement Is CSS.IfStatementSyntax Then
                        Dim [elseIf] As CSS.IfStatementSyntax = DirectCast(node.Else.Statement, CSS.IfStatementSyntax)
                        Dim elseIfKeywordWithTrivia As SyntaxToken = ElseIfKeyword.WithLeadingTrivia(node.Else.Statement.GetLeadingTrivia.ConvertTriviaList()).WithPrependedLeadingTrivia(node.Else.GetLeadingTrivia.ConvertTriviaList())
                        Dim newThenTrailingTrivia As New SyntaxTriviaList
                        Dim condition As ExpressionSyntax = DirectCast([elseIf].Condition.Accept(_nodesVisitor), ExpressionSyntax)
                        newThenTrailingTrivia = newThenTrailingTrivia.AddRange(condition.GetTrailingTrivia)
                        If node.CloseParenToken.HasLeadingTrivia AndAlso node.CloseParenToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                            newThenTrailingTrivia = newThenTrailingTrivia.AddRange(node.CloseParenToken.LeadingTrivia.ConvertTriviaList())
                        End If
                        Dim thenKeywordWithTrivia As SyntaxToken = ThenKeyword.WithTrailingTrivia(newThenTrailingTrivia)
                        Dim elseIfStatement As ElseIfStatementSyntax = Factory.ElseIfStatement(elseIfKeywordWithTrivia, condition.WithTrailingTrivia(SpaceTrivia), thenKeywordWithTrivia)
                        Dim elseIfBlock As ElseIfBlockSyntax = Factory.ElseIfBlock(elseIfStatement.WithTrailingEol, Me.ConvertBlock([elseIf].Statement, openBraceLeadingTrivia, closeBraceTrailingTrivia))
                        elseIfBlocks.Add(elseIfBlock)
                        Me.CollectElseBlocks([elseIf], elseIfBlocks, elseBlock, openBraceLeadingTrivia, closeBraceTrailingTrivia)
                    Else
                        Dim statements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Else.Statement, openBraceLeadingTrivia, closeBraceTrailingTrivia)
                        statements = _nodesVisitor.AdjustUsingIfNeeded(statements)

                        Dim newTrailingTrivia As New SyntaxTriviaList
                        If node.Else.Statement.GetBraces.Item1.HasTrailingTrivia Then
                            newTrailingTrivia = newTrailingTrivia.AddRange(node.Else.Statement.GetBraces.Item1.TrailingTrivia.ConvertTriviaList())
                        End If
                        Dim elseStatement As ElseStatementSyntax = Factory.ElseStatement(ElseKeyword.WithConvertedLeadingTriviaFrom(node.Else.ElseKeyword)).WithTrailingTrivia(newTrailingTrivia)

                        If statements.Any AndAlso statements.LastOrDefault.GetTrailingTrivia.LastOrDefault.IsEndOfLine AndAlso openBraceLeadingTrivia.FirstOrDefault.IsEndOfLine Then
                            openBraceLeadingTrivia = openBraceLeadingTrivia.RemoveAt(0)
                        End If
                        elseBlock = Factory.ElseBlock(elseStatement, statements).WithPrependedLeadingTrivia(openBraceLeadingTrivia).WithAppendedTrailingTrivia(closeBraceTrailingTrivia)
                        openBraceLeadingTrivia = Nothing
                        closeBraceTrailingTrivia = Nothing
                    End If
                Finally
                    _nodesVisitor._neededEndUsingCount = savedNeedEndUsingCount
                End Try
            End Sub

            Private Function ConvertBlock(node As CSS.StatementSyntax, ByRef openBraceLeadingTrivia As SyntaxTriviaList, ByRef closeBraceTrailingTrivia As SyntaxTriviaList) As SyntaxList(Of StatementSyntax)
                Dim csBraces As (openBrace As SyntaxToken, closeBrace As SyntaxToken)
                Dim csOpenBrace As SyntaxToken
                Dim csCloseBrace As SyntaxToken

                csBraces = node.GetBraces
                csOpenBrace = If(csBraces.openBrace = Nothing, New SyntaxToken, csBraces.openBrace)
                csCloseBrace = If(csBraces.closeBrace = Nothing, New SyntaxToken, csBraces.closeBrace)

                If csOpenBrace.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    openBraceLeadingTrivia = csOpenBrace.LeadingTrivia.ConvertTriviaList()
                End If
                Dim openBraceTrailingTrivia As New SyntaxTriviaList
                If csOpenBrace.TrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    openBraceTrailingTrivia = csOpenBrace.TrailingTrivia.ConvertTriviaList()
                End If

                Dim closeBraceLeadingTrivia As New SyntaxTriviaList
                If csCloseBrace.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    closeBraceLeadingTrivia = csCloseBrace.LeadingTrivia.ConvertTriviaList()
                End If
                If csCloseBrace.TrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    closeBraceTrailingTrivia = csCloseBrace.TrailingTrivia.ConvertTriviaList()
                End If
                Dim savedNeedEndUsingCount As Integer = _nodesVisitor._neededEndUsingCount
                Try
                    _nodesVisitor._neededEndUsingCount = 0
                    Select Case True
                        Case TypeOf node Is CSS.BlockSyntax
                            Dim nodeBlock As CSS.BlockSyntax = DirectCast(node, CSS.BlockSyntax)
                            Dim vbBlock As New List(Of StatementSyntax)
                            For Each e As IndexClass(Of CSS.StatementSyntax) In Me.LocalFunctionsBeforeTheirFirstUse(nodeBlock).WithIndex
                                Dim statements As List(Of StatementSyntax) = e.Value.Accept(Me).ToList
                                If e.IsFirst AndAlso statements.Any Then
                                    statements(0) = statements(0).WithPrependedLeadingTrivia(openBraceTrailingTrivia)
                                End If
                                vbBlock.AddRange(statements)
                            Next

                            If vbBlock.Count = 0 Then
                                vbBlock.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(nodeBlock))
                            Else
                                If Not (vbBlock.First.IsKind(VB.SyntaxKind.EmptyStatement) OrElse
                                        (vbBlock.First.IsKind(VB.SyntaxKind.TryBlock) AndAlso vbBlock.First.GetLeadingTrivia.Count = 1)
                                       ) Then
                                    vbBlock.Item(0) = vbBlock(0).WithLeadingTrivia(nodeBlock.Statements(0).GetLeadingTrivia.ConvertTriviaList()).WithPrependedLeadingTrivia(node.GetLeadingTrivia.ConvertTriviaList()).RemoveExtraLeadingEol
                                End If
                                If vbBlock.Item(vbBlock.Count - 1).IsKind(VB.SyntaxKind.EmptyStatement) Then
                                    vbBlock.Item(vbBlock.Count - 1) = vbBlock.Last.WithoutTrailingTrivia().WithTrailingEol
                                Else
                                    vbBlock.Item(vbBlock.Count - 1) = vbBlock.Last.WithTrailingTrivia(nodeBlock.Statements.Last.GetTrailingTrivia.ConvertTriviaList()).WithTrailingEol
                                End If
                                If closeBraceLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                    vbBlock.Add(Factory.EmptyStatement.WithLeadingTrivia(closeBraceLeadingTrivia))
                                End If
                            End If
                            Return _nodesVisitor.AdjustUsingIfNeeded(Factory.List(vbBlock))
                        Case TypeOf node Is CSS.EmptyStatementSyntax
                            Return Factory.List(Of StatementSyntax)()
                    End Select
                Catch ex As Exception
                    Throw
                Finally
                    _nodesVisitor._neededEndUsingCount = savedNeedEndUsingCount
                End Try
                If TypeOf node IsNot CSS.LocalFunctionStatementSyntax Then
                    Return node.Accept(Me)
                End If
                Return Factory.SingletonList(Of StatementSyntax)(Factory.EmptyStatement)
            End Function

            ''' <summary>
            ''' Converts a catch filter. Variables its patterns declare can't be declared before it, so they are replaced by their value in the filter and declared at the start of the catch body.
            ''' </summary>
            Private Function ConvertCatchFilter(filter As CSS.CatchFilterClauseSyntax, ByRef declarations As List(Of LocalDeclarationStatementSyntax)) As ExpressionSyntax
                Dim saved As List(Of LocalDeclarationStatementSyntax) = _nodesVisitor._catchFilterDeclarations
                declarations = New List(Of LocalDeclarationStatementSyntax)
                _nodesVisitor._catchFilterDeclarations = declarations
                Dim expression As ExpressionSyntax
                Try
                    expression = DirectCast(filter.FilterExpression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia
                Finally
                    _nodesVisitor._catchFilterDeclarations = saved
                End Try
                For Each declaration As LocalDeclarationStatementSyntax In declarations
                    Dim declarator As VariableDeclaratorSyntax = declaration.Declarators(0)
                    Dim initializer As ExpressionSyntax = declarator.Initializer.Value
                    expression = ReplacePatternVariable(expression, declarator.Names(0).Identifier.ValueText, initializer.WithoutTrivia)
                Next
                Return expression
            End Function

            ''' <summary>
            ''' The enumerator an async iterator yields to, for a node that is directly in the body of one.
            ''' </summary>
            Private Function GetAsyncIteratorChannel(node As Microsoft.CodeAnalysis.SyntaxNode) As String
                Dim owner As Microsoft.CodeAnalysis.SyntaxNode = node.Ancestors().FirstOrDefault(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.LocalFunctionStatementSyntax OrElse TypeOf a Is CSS.AnonymousFunctionExpressionSyntax)
                If owner Is Nothing Then
                    Return _nodesVisitor._asyncIteratorChannel
                End If
                Dim localChannel As String = Nothing
                If TypeOf owner Is CSS.LocalFunctionStatementSyntax AndAlso _localIteratorChannels.TryGetValue(DirectCast(owner, CSS.LocalFunctionStatementSyntax), localChannel) Then
                    Return localChannel
                End If
                Return Nothing
            End Function

            Private Function ConvertCatchClause(index As Integer, catchClause As CSS.CatchClauseSyntax) As CatchBlockSyntax
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim vbStatements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(catchClause.Block, openBraceLeadingTrivia, closingBraceTrailingTrivia)

                If catchClause.Declaration Is Nothing Then
                    If catchClause.Filter IsNot Nothing Then
                        ' catch when (condition) has no type, which is Catch When in VB
                        Dim filterDeclarations As List(Of LocalDeclarationStatementSyntax) = Nothing
                        Dim filterOnly As CatchFilterClauseSyntax = Factory.CatchFilterClause(filter:=Me.ConvertCatchFilter(catchClause.Filter, filterDeclarations))
                        vbStatements = vbStatements.InsertRange(0, filterDeclarations)
                        Return Factory.CatchBlock(Factory.CatchStatement(Nothing, Nothing, filterOnly).WithTrailingTrivia(VbEolTrivia).WithAppendedTrailingTrivia(closingBraceTrailingTrivia), vbStatements)
                    End If
                    Return Factory.CatchBlock(Factory.CatchStatement().WithTrailingTrivia(VbEolTrivia).WithAppendedTrailingTrivia(closingBraceTrailingTrivia), vbStatements)
                End If
                If openBraceLeadingTrivia.ContainsCommentOrDirectiveTrivia OrElse closingBraceTrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    If vbStatements.Any Then
                        vbStatements = vbStatements.Replace(vbStatements(0), vbStatements(0).WithPrependedLeadingTrivia(openBraceLeadingTrivia))
                        Dim lastStatement As Integer = vbStatements.Count - 1
                        vbStatements = vbStatements.Replace(vbStatements(lastStatement), vbStatements(lastStatement).WithAppendedTrailingTrivia(closingBraceTrailingTrivia).WithTrailingEol)
                    Else
                        vbStatements.Add(Factory.EmptyStatement.With(openBraceLeadingTrivia, closingBraceTrailingTrivia).WithTrailingEol)
                    End If
                End If
                Dim type As TypeSyntax = DirectCast(catchClause.Declaration.Type.Accept(_nodesVisitor), TypeSyntax)
                Dim simpleTypeName As String
                simpleTypeName = If(TypeOf type Is QualifiedNameSyntax, DirectCast(type, QualifiedNameSyntax).Right.ToString(), type.ToString())
                Dim identifier As SyntaxToken = If(catchClause.Declaration.Identifier.IsKind(CS.SyntaxKind.None),
                                                        Factory.Identifier($"__unused{simpleTypeName}{index + 1}__"),
                                                        _nodesVisitor.GenerateSafeVbToken(catchClause.Declaration.Identifier, catchClause))
                Dim whenClause As CatchFilterClauseSyntax = Nothing
                If catchClause.Filter IsNot Nothing Then
                    Dim filterDeclarations As List(Of LocalDeclarationStatementSyntax) = Nothing
                    whenClause = Factory.CatchFilterClause(filter:=Me.ConvertCatchFilter(catchClause.Filter, filterDeclarations))
                    vbStatements = vbStatements.InsertRange(0, filterDeclarations)
                End If
                Dim catchStatement As CatchStatementSyntax = Factory.CatchStatement(
                                                                    Factory.IdentifierName(identifier),
                                                                    Factory.SimpleAsClause(type),
                                                                    whenClause).
                                                                    WithConvertedLeadingTriviaFrom(catchClause)
                If Not catchStatement.HasTrailingTrivia Then
                    catchStatement = catchStatement.WithTrailingTrivia(VbEolTrivia)
                ElseIf catchStatement.GetTrailingTrivia.Last <> VbEolTrivia Then
                    catchStatement = catchStatement.WithTrailingTrivia(VbEolTrivia)
                End If
                Return Factory.CatchBlock(catchStatement, vbStatements)
            End Function

            ''' <summary>True when a lambda or local function in the statement reads the variable and nothing in it assigns the variable or passes it by reference.</summary>
            Private Function LambdaUsesButDoesNotChange(body As CSS.StatementSyntax, variable As ILocalSymbol) As Boolean
                Dim isVariable As Func(Of SyntaxNode, Boolean) = Function(n As SyntaxNode) TypeOf n Is CSS.IdentifierNameSyntax AndAlso SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(n).Symbol, variable)
                Dim uses As List(Of SyntaxNode) = body.DescendantNodes().Where(isVariable).ToList()
                If uses.Count = 0 Then
                    Return False
                End If
                For Each use As SyntaxNode In uses
                    Dim parent As SyntaxNode = use.Parent
                    If (TypeOf parent Is CSS.AssignmentExpressionSyntax AndAlso DirectCast(parent, CSS.AssignmentExpressionSyntax).Left Is use) OrElse
                       (TypeOf parent Is CSS.ArgumentSyntax AndAlso Not DirectCast(parent, CSS.ArgumentSyntax).RefKindKeyword.IsKind(CS.SyntaxKind.None)) OrElse
                       TypeOf parent Is CSS.PostfixUnaryExpressionSyntax OrElse TypeOf parent Is CSS.RefExpressionSyntax OrElse
                       (TypeOf parent Is CSS.PrefixUnaryExpressionSyntax AndAlso parent.IsKind(CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression, CS.SyntaxKind.AddressOfExpression)) Then
                        Return False
                    End If
                Next
                ' a ref local that a ref conditional chooses from becomes handles whose lambdas read what the ref local was given
                Dim hasRefConditional As Boolean = body.DescendantNodes().OfType(Of CSS.ConditionalExpressionSyntax)().Any(Function(c As CSS.ConditionalExpressionSyntax) TypeOf c.WhenTrue Is CSS.RefExpressionSyntax)
                Return uses.Any(Function(use As SyntaxNode) use.Ancestors().TakeWhile(Function(a As SyntaxNode) a IsNot body).Any(Function(a As SyntaxNode) TypeOf a Is CSS.AnonymousFunctionExpressionSyntax OrElse TypeOf a Is CSS.LocalFunctionStatementSyntax OrElse (TypeOf a Is CSS.ConditionalExpressionSyntax AndAlso TypeOf DirectCast(a, CSS.ConditionalExpressionSyntax).WhenTrue Is CSS.RefExpressionSyntax) OrElse
                                                                                                                                                                                                                                                                                                                                                    (hasRefConditional AndAlso TypeOf a Is CSS.RefExpressionSyntax)))
            End Function

            Private Function ConvertForToSimpleForNext(node As CSS.ForStatementSyntax, <Out> ByRef block As StatementSyntax, ByRef hasVariable As Boolean) As Boolean
                block = Nothing
                hasVariable = node.Declaration IsNot Nothing AndAlso node.Declaration.Variables.Count = 1
                If Not (hasVariable OrElse node.Initializers.Count = 1) Then
                    Return False
                End If
                If node.Incrementors.Count <> 1 Then
                    Return False
                End If
                Dim iterator As AssignmentStatementSyntax
                If node.Incrementors.Any Then
                    iterator = TryCast(node.Incrementors.First.Accept(_nodesVisitor), AssignmentStatementSyntax)
                    If iterator Is Nothing OrElse Not iterator.IsKind(VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.SubtractAssignmentStatement) Then
                        Return False
                    End If
                Else
                    Return False
                End If
                Dim iteratorIdentifier As IdentifierNameSyntax = TryCast(iterator.Left, IdentifierNameSyntax)
                If iteratorIdentifier Is Nothing Then
                    Return False
                End If
                Dim stepExpr As LiteralExpressionSyntax = TryCast(iterator.Right, LiteralExpressionSyntax)
                If stepExpr Is Nothing OrElse Not (TypeOf stepExpr.Token.Value Is Integer) Then Return False
                Dim [step] As Integer = CInt(stepExpr.Token.Value)
                If iterator.OperatorToken.IsKind(VB.SyntaxKind.MinusToken, VB.SyntaxKind.MinusEqualsToken) Then
                    [step] = -[step]
                End If
                Dim condition As CSS.BinaryExpressionSyntax = TryCast(node.Condition, CSS.BinaryExpressionSyntax)
                If condition Is Nothing OrElse Not (TypeOf condition.Left Is CSS.IdentifierNameSyntax) Then
                    Return False
                End If
                If DirectCast(condition.Left, CSS.IdentifierNameSyntax).Identifier.IsEquivalentTo(iteratorIdentifier.Identifier) Then
                    Return False
                End If
                Dim toValue As ExpressionSyntax
                If iterator.IsKind(VB.SyntaxKind.SubtractAssignmentStatement) Then
                    If condition.IsKind(CS.SyntaxKind.GreaterThanOrEqualExpression) Then
                        toValue = DirectCast(condition.Right.Accept(_nodesVisitor), ExpressionSyntax)
                    ElseIf condition.IsKind(CS.SyntaxKind.GreaterThanExpression) Then
                        toValue = Factory.BinaryExpression(VB.SyntaxKind.AddExpression,
                                                                 DirectCast(condition.Right.Accept(_nodesVisitor), ExpressionSyntax),
                                                                 PlusToken,
                                                                 OneExpression)
                    Else
                        Return False
                    End If
                Else
                    If condition.IsKind(CS.SyntaxKind.LessThanOrEqualExpression) Then
                        toValue = DirectCast(condition.Right.Accept(_nodesVisitor), ExpressionSyntax)
                    ElseIf condition.IsKind(CS.SyntaxKind.LessThanExpression) Then
                        toValue = Factory.BinaryExpression(VB.SyntaxKind.SubtractExpression,
                                                                 DirectCast(condition.Right.Accept(_nodesVisitor), ExpressionSyntax),
                                                                 MinusToken,
                                                                 OneExpression)
                    Else
                        Return False
                    End If
                End If

                Dim controlVariable As VB.VisualBasicSyntaxNode
                Dim fromValue As ExpressionSyntax
                If hasVariable Then
                    Dim v As CSS.VariableDeclaratorSyntax = node.Declaration.Variables(0)
                    fromValue = DirectCast(v.Initializer?.Value.Accept(_nodesVisitor), ExpressionSyntax)
                    If fromValue Is Nothing Then
                        Return False
                    End If
                    Dim forVariableToken As SyntaxToken = _nodesVisitor.GenerateSafeVbToken(v.Identifier, node)
                    Dim names As SeparatedSyntaxList(Of ModifiedIdentifierSyntax) =
                        Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(forVariableToken))
                    controlVariable = Factory.VariableDeclarator(names,
                                                                 asClause:=If(node.Declaration.Type.IsVar, Nothing, Factory.SimpleAsClause(DirectCast(node.Declaration.Type.Accept(_nodesVisitor), TypeSyntax))),
                                                                 initializer:=Nothing
                                                                )
                Else
                    Dim initializer As CSS.AssignmentExpressionSyntax = TryCast(node.Initializers.FirstOrDefault(), CSS.AssignmentExpressionSyntax)
                    If initializer Is Nothing OrElse Not initializer.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                        Return False
                    End If
                    If TypeOf initializer.Left IsNot CSS.IdentifierNameSyntax Then
                        Return False
                    End If
                    If DirectCast(initializer.Left, CSS.IdentifierNameSyntax).Identifier.IsEquivalentTo(iteratorIdentifier.Identifier) Then
                        Return False
                    End If
                    controlVariable = initializer.Left.Accept(_nodesVisitor)
                    fromValue = DirectCast(initializer.Right.Accept(_nodesVisitor), ExpressionSyntax)
                End If

                Dim stmtFirstToken As SyntaxToken = node.Statement.GetFirstToken
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList

                ' a lambda that uses the variable of a VB For gets the warning that the variable is shared by all the iterations, it uses a copy that the iteration has
                Dim loopCopy As ILocalSymbol = Nothing
                Dim loopCopyName As String = Nothing
                If hasVariable AndAlso _nodesVisitor.IsRewriterOn(RewriterOptions.LoopVariableCopy) AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree Then
                    loopCopy = TryCast(_semanticModel.GetDeclaredSymbol(node.Declaration.Variables(0)), ILocalSymbol)
                    If loopCopy IsNot Nothing AndAlso LambdaUsesButDoesNotChange(node.Statement, loopCopy) Then
                        loopCopyName = _nodesVisitor.GetUniqueVariableNameInScope(node, node.Declaration.Variables(0).Identifier.ValueText & "Copy", _nodesVisitor._usedIdentifiers)
                        _nodesVisitor._declaredLocalNames(loopCopy) = loopCopyName
                    Else
                        loopCopy = Nothing
                    End If
                End If
                Dim statements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If loopCopy IsNot Nothing Then
                    _nodesVisitor._declaredLocalNames.Remove(loopCopy)
                    statements = statements.Insert(0, FactoryDimStatement(loopCopyName, Factory.SimpleAsClause(loopCopy.Type.ConvertToType().WithLeadingTrivia(SpaceTrivia)),
                                                                          Factory.EqualsValue(Factory.IdentifierName(_nodesVisitor.GenerateSafeVbToken(node.Declaration.Variables(0).Identifier, node)))).WithTrailingEol)
                End If

                Dim forStatementTrailingTrivia As SyntaxTriviaList = node.CloseParenToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)
                If stmtFirstToken.IsKind(CS.SyntaxKind.OpenBraceToken) Then
                    If stmtFirstToken.TrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                        forStatementTrailingTrivia = forStatementTrailingTrivia.AddRange(stmtFirstToken.TrailingTrivia.ConvertTriviaList())
                    End If
                End If

                Dim stepClause As ForStepClauseSyntax = If([step] = 1,
                                                           Nothing,
                                                           Factory.ForStepClause(Factory.LiteralExpression(VB.SyntaxKind.NumericLiteralExpression,
                                                                                                           Factory.Literal([step]))
                                                          ))
                ' a comment inside the bounds (i < input.Length /* more */) would end the line in the middle of the statement, it goes above the loop
                Dim movedComments As New List(Of SyntaxTrivia)
                Dim withoutComments As Func(Of ExpressionSyntax, ExpressionSyntax) =
                    Function(bound As ExpressionSyntax) As ExpressionSyntax
                        Dim comments As List(Of SyntaxTrivia) = bound.DescendantTrivia().Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia)).ToList()
                        If comments.Count = 0 Then
                            Return bound
                        End If
                        movedComments.AddRange(comments)
                        ' the end of the line that the comment was on goes with it
                        Dim toRemove As List(Of SyntaxTrivia) = bound.DescendantTrivia().Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.EndOfLineTrivia)).ToList()
                        Return bound.ReplaceTrivia(toRemove, Function(original As SyntaxTrivia, rewritten As SyntaxTrivia) Nothing)
                    End Function
                fromValue = withoutComments(fromValue)
                toValue = withoutComments(toValue)
                Dim forKeywordWithTrivia As SyntaxToken = ForKeyword.WithConvertedLeadingTriviaFrom(node.ForKeyword)
                If movedComments.Count > 0 Then
                    Dim leading As SyntaxTriviaList = forKeywordWithTrivia.LeadingTrivia
                    For Each comment As SyntaxTrivia In movedComments
                        leading = leading.Add(comment).Add(VbEolTrivia)
                    Next
                    forKeywordWithTrivia = forKeywordWithTrivia.WithLeadingTrivia(leading)
                End If
                Dim forStmt As ForStatementSyntax = Factory.ForStatement(forKeywordWithTrivia,
                                                                          controlVariable,
                                                                          EqualsToken,
                                                                          fromValue,
                                                                          ToKeyword,
                                                                          toValue,
                                                                          stepClause
                                                                         ).WithTrailingTrivia(forStatementTrailingTrivia).WithTrailingEol
                block = Factory.ForBlock(forStmt,
                                         statements,
                                         Factory.NextStatement().WithTrailingTrivia(closingBraceTrailingTrivia).WithTrailingEol
                                        )
                Return True
            End Function

            Private Function ConvertSingleBlock(node As CSS.ExpressionSyntax) As StatementSyntax
                Dim exprNode As VB.VisualBasicSyntaxNode = Nothing
                Dim newLeadingTrivia As New SyntaxTriviaList

                If TypeOf node Is CSS.AssignmentExpressionSyntax Then
                    Dim csAssignment As CSS.AssignmentExpressionSyntax = DirectCast(node, CSS.AssignmentExpressionSyntax)
                    If csAssignment.Left.IsKind(CS.SyntaxKind.ParenthesizedExpression) Then
                        Dim csLeft As CSS.ParenthesizedExpressionSyntax = DirectCast(csAssignment.Left, CSS.ParenthesizedExpressionSyntax)
                        Dim leftExpr As ExpressionSyntax = CType(csLeft.Expression.Accept(_nodesVisitor), ExpressionSyntax)
                        Dim rightExpr As ExpressionSyntax = DirectCast(csAssignment.Right.Accept(_nodesVisitor), ExpressionSyntax)
                        If csAssignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                            exprNode = Factory.SimpleAssignmentStatement(leftExpr, rightExpr).
                                                         WithConvertedTriviaFrom(node)
                            newLeadingTrivia = newLeadingTrivia.AddRange(node.CheckCorrectnessLeadingTrivia(attemptToPortMade:=False, "Parenthesized Expression Assignment"))
                        End If
                    End If
                ElseIf TypeOf node Is CSS.PostfixUnaryExpressionSyntax Then
                    Dim csPostFixUnaryExpression As CSS.PostfixUnaryExpressionSyntax = DirectCast(node, CSS.PostfixUnaryExpressionSyntax)
                    Dim csOperand As CSS.ParenthesizedExpressionSyntax = TryCast(csPostFixUnaryExpression.Operand, CSS.ParenthesizedExpressionSyntax)
                    If csOperand IsNot Nothing Then
                        Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                        Dim operandExpr As ExpressionSyntax = DirectCast(csOperand.Expression.Accept(_nodesVisitor), ExpressionSyntax)
                        exprNode = Factory.AssignmentStatement(CS.CSharpExtensions.Kind(node).GetExpressionKind(),
                                                               operandExpr,
                                                               kind.GetOperatorToken(isReferenceType:=False),
                                                               OneExpression)
                        newLeadingTrivia = newLeadingTrivia.AddRange(node.CheckCorrectnessLeadingTrivia(attemptToPortMade:=False, "Parenthesized Expression Assignment"))
                    End If
                End If
                If exprNode Is Nothing Then
                    exprNode = node.Accept(_nodesVisitor)
                    If exprNode.IsKind(VB.SyntaxKind.TryBlock) Then
                        Dim tmpTrivia As SyntaxTriviaList = exprNode.GetLeadingTrivia
                        If tmpTrivia.Count = 2 AndAlso tmpTrivia(0).IsComment AndAlso tmpTrivia(1).IsEndOfLine Then
                            newLeadingTrivia = newLeadingTrivia.AddRange(tmpTrivia)
                        Else
                            newLeadingTrivia = newLeadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                        End If
                    Else
                        newLeadingTrivia = newLeadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                    End If
                End If
                Dim newTrailingTrivia As SyntaxTriviaList = exprNode.GetTrailingTrivia
                exprNode = exprNode.WithoutTrivia
                If TypeOf exprNode IsNot StatementSyntax Then
                    Select Case True
                        Case TypeOf exprNode Is ObjectCreationExpressionSyntax
                            exprNode = FactoryDimStatement(_nodesVisitor.GetUniqueVariableNameInScope(node, "tempVar", _nodesVisitor._usedIdentifiers),
                                                          Factory.AsNewClause(DirectCast(exprNode, NewExpressionSyntax)),
                                                          initializer:=Nothing)
                        Case TypeOf exprNode Is InvocationExpressionSyntax
                            exprNode = If(exprNode.GetFirstToken.IsKind(VB.SyntaxKind.NewKeyword), Factory.CallStatement(DirectCast(exprNode, ExpressionSyntax).WithLeadingTrivia(SpaceTrivia)), DirectCast(Factory.ExpressionStatement(DirectCast(exprNode, ExpressionSyntax)), VB.VisualBasicSyntaxNode))
                        Case Else
                            exprNode = Factory.ExpressionStatement(DirectCast(exprNode, ExpressionSyntax))
                    End Select
                End If
                Return DirectCast(exprNode, StatementSyntax).WithLeadingTrivia(newLeadingTrivia).WithTrailingTrivia(newTrailingTrivia).WithTrailingEol
            End Function

            Private Function ConvertSingleExpression(node As CSS.ExpressionSyntax, leadingTrivia As SyntaxTriviaList, trailingTrivia As SyntaxTriviaList) As List(Of StatementSyntax)
                Dim statementList As New List(Of StatementSyntax)
                Dim oneStatement As VB.VisualBasicSyntaxNode = Nothing
                Dim newLeadingTrivia As New SyntaxTriviaList

                If leadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    Dim convertedLeadingTrivia As SyntaxTriviaList = leadingTrivia.ConvertTriviaList()
                    newLeadingTrivia = newLeadingTrivia.AddRange(convertedLeadingTrivia)
                End If

                Dim rightExpr As ExpressionSyntax
                Dim csAssignment As CSS.AssignmentExpressionSyntax = TryCast(node, CSS.AssignmentExpressionSyntax)
                If csAssignment IsNot Nothing Then
                    rightExpr = DirectCast(csAssignment.Right.Accept(_nodesVisitor), ExpressionSyntax)
                    If csAssignment.Left.IsKind(CS.SyntaxKind.ParenthesizedExpression) Then
                        Dim csLeft As CSS.ParenthesizedExpressionSyntax = DirectCast(csAssignment.Left, CSS.ParenthesizedExpressionSyntax)
                        Dim leftExpression As ExpressionSyntax = CType(csLeft.Expression.Accept(_nodesVisitor), ExpressionSyntax)
                        If csAssignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                            oneStatement = Factory.SimpleAssignmentStatement(leftExpression, rightExpr).
                                                         WithConvertedTriviaFrom(node)
                            newLeadingTrivia = newLeadingTrivia.AddRange(node.CheckCorrectnessLeadingTrivia(attemptToPortMade:=False, "Parenthesized Expression Assignment"))
                        End If
                    End If
                    ' Handle New Invocation Expression = something
                    'Dim x As IO.FileInfo = New IO.FileInfo("")
                    'x.IsReadOnly = True
                    If node.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                        Dim csMemberAccessExpression As CSS.MemberAccessExpressionSyntax = TryCast(csAssignment.Left, CSS.MemberAccessExpressionSyntax)
                        Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                        Dim operatorToken As SyntaxToken = kind.GetOperatorToken(isReferenceType:=False)
                        If csMemberAccessExpression IsNot Nothing Then
                            Dim csObjectCreationExpression As CSS.ObjectCreationExpressionSyntax = TryCast(csMemberAccessExpression.Expression, CSS.ObjectCreationExpressionSyntax)
                            If csObjectCreationExpression IsNot Nothing Then
                                Dim newExpression As NewExpressionSyntax = DirectCast(csObjectCreationExpression.Accept(_nodesVisitor), NewExpressionSyntax)
                                Dim nameToken As SyntaxToken = Factory.Identifier(_nodesVisitor.GetUniqueVariableNameInScope(node, "tempVar", _nodesVisitor._usedIdentifiers))
                                statementList.Add(FactoryDimStatement(nameToken,
                                                                      Factory.AsNewClause(newExpression.WithLeadingTrivia(SpaceTrivia)),
                                                                      initializer:=Nothing
                                                                      ).WithLeadingTrivia(newExpression.GetLeadingTrivia)
                                                  )
                                statementList.Add(Factory.AssignmentStatement(kind,
                                                                              Factory.SimpleMemberAccessExpression(Factory.IdentifierName(nameToken),
                                                                                                                   DotToken,
                                                                                                                   CType(csMemberAccessExpression.Name.Accept(_nodesVisitor), SimpleNameSyntax)),
                                                                              operatorToken,
                                                                              rightExpr).WithTrailingEol)
                                Return statementList
                            End If
                        End If
                        If TypeOf csAssignment.Left Is CSS.IdentifierNameSyntax AndAlso Not (_nodesVisitor._refLocalAliases.Count > 0 AndAlso _nodesVisitor._refLocalAliases.ContainsKey(If(_nodesVisitor._semanticModel.GetSymbolInfo(csAssignment.Left).Symbol, DirectCast(_nodesVisitor._semanticModel.Compilation.GlobalNamespace, ISymbol)))) Then
                            oneStatement = Factory.AssignmentStatement(kind,
                                                                       CType(csAssignment.Left.Accept(_nodesVisitor), ExpressionSyntax),
                                                                       operatorToken,
                                                                       rightExpr)
                        End If
                    ElseIf csAssignment.Left.IsKind(CS.SyntaxKind.SimpleMemberAccessExpression) AndAlso rightExpr.IsKind(VB.SyntaxKind.AddressOfExpression) Then
                        Dim vbMemberAccessExpression As MemberAccessExpressionSyntax = CType(csAssignment.Left.Accept(_nodesVisitor), MemberAccessExpressionSyntax)
                        Dim statementLeadingTrivia As New SyntaxTriviaList
                        If vbMemberAccessExpression.ContainsCommentOrDirectiveTrivia Then
                            statementLeadingTrivia = statementLeadingTrivia.AddRange(vbMemberAccessExpression.GetLeadingTrivia)
                            vbMemberAccessExpression = vbMemberAccessExpression.WithLeadingTrivia(SpaceTrivia)
                        Else
                            vbMemberAccessExpression = vbMemberAccessExpression.AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False)
                        End If
                        Dim handlerStatement As AddRemoveHandlerStatementSyntax
                        If node.IsKind(CS.SyntaxKind.AddAssignmentExpression) Then
                            handlerStatement = Factory.AddHandlerStatement(vbMemberAccessExpression, rightExpr)
                        Else
                            handlerStatement = Factory.RemoveHandlerStatement(vbMemberAccessExpression, rightExpr)
                        End If
                        statementList.Add(handlerStatement.WithLeadingTrivia(statementLeadingTrivia).WithTrailingEol)
                        Return statementList
                    End If
                ElseIf TypeOf node Is CSS.PostfixUnaryExpressionSyntax Then
                    Dim csPostFixUnaryExpression As CSS.PostfixUnaryExpressionSyntax = DirectCast(node, CSS.PostfixUnaryExpressionSyntax)
                    Dim csOperand As CSS.ParenthesizedExpressionSyntax = TryCast(csPostFixUnaryExpression.Operand, CSS.ParenthesizedExpressionSyntax)
                    If csOperand IsNot Nothing Then
                        Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                        Dim operandExpression As ExpressionSyntax = DirectCast(csOperand.Expression.Accept(_nodesVisitor), ExpressionSyntax)
                        oneStatement = Factory.AssignmentStatement(CS.CSharpExtensions.Kind(node).GetExpressionKind(),
                                                                   operandExpression,
                                                                   kind.GetOperatorToken(isReferenceType:=False),
                                                                   OneExpression)
                        newLeadingTrivia = newLeadingTrivia.AddRange(node.CheckCorrectnessLeadingTrivia(attemptToPortMade:=False, "Parenthesized Expression Assignment"))
                    End If
                End If
                Dim newTrailingTrivia As SyntaxTriviaList
                If trailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    newTrailingTrivia = newTrailingTrivia.AddRange(trailingTrivia.ConvertTriviaList())
                End If
                If oneStatement Is Nothing Then
                    oneStatement = node.Accept(_nodesVisitor)
                    If Not EndsWithSimilarTrivia(node.GetLeadingTrivia.ConvertTriviaList(), oneStatement.GetLeadingTrivia) Then
                        newLeadingTrivia = newLeadingTrivia.AddRange(oneStatement.GetLeadingTrivia)
                    End If

                    If Not EndsWithSimilarTrivia(node.GetTrailingTrivia.ConvertTriviaList(), oneStatement.GetTrailingTrivia) Then
                        newTrailingTrivia = newTrailingTrivia.AddRange(oneStatement.GetTrailingTrivia)
                    End If
                    If oneStatement.IsKind(VB.SyntaxKind.TryBlock) Then
                        Dim tryLeadingTrivia As SyntaxTriviaList = oneStatement.GetLeadingTrivia
                        If tryLeadingTrivia.Any Then
                            If tryLeadingTrivia(0).IsComment AndAlso tryLeadingTrivia(0).ToFullString = "' TODO: This Try Block can be removed" Then
                                statementList.AddRange(DirectCast(oneStatement, TryBlockSyntax).Statements)
                                Dim i As Integer
                                For i = 0 To newLeadingTrivia.Count - 1
                                    Dim t As SyntaxTrivia = newLeadingTrivia(i)
                                    If t.IsComment AndAlso t.ToFullString = "' TODO: This Try Block can be removed" Then
                                        Exit For
                                    End If
                                Next
                                newLeadingTrivia = newLeadingTrivia.RemoveAt(i)
                                While newLeadingTrivia.Count - 1 > i AndAlso newLeadingTrivia(i).IsEndOfLine
                                    Dim nextTrivia As SyntaxTrivia = newLeadingTrivia.GetForwardTriviaOrDefault(i, 1)
                                    If nextTrivia.IsWhitespace AndAlso i + 1 < newLeadingTrivia.Count - 1 Then
                                        newLeadingTrivia = newLeadingTrivia.RemoveAt(i + 1)
                                    End If
                                    newLeadingTrivia = newLeadingTrivia.RemoveAt(i)
                                End While
                                If newLeadingTrivia.Last.IsEndOfLine AndAlso newLeadingTrivia.GetForwardTriviaOrDefault(newLeadingTrivia.Count - 2, 0).IsWhitespace Then
                                    newLeadingTrivia = newLeadingTrivia.RemoveAt(newLeadingTrivia.Count - 1)
                                End If
                                statementList(0) = statementList(0).WithLeadingTrivia(newLeadingTrivia)
                                Dim endIndex As Integer = statementList.Count - 1
                                statementList(endIndex) = statementList(endIndex).WithTrailingTrivia(newTrailingTrivia).WithTrailingEol
                                Return statementList
                            End If
                        End If
                    End If
                End If
                newLeadingTrivia = New SyntaxTriviaList
                If leadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    newLeadingTrivia = newLeadingTrivia.AddRange(leadingTrivia.ConvertTriviaList())
                End If
                If Not EndsWithSimilarTrivia(node.GetLeadingTrivia, leadingTrivia) Then
                    newLeadingTrivia = newLeadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                End If
                oneStatement = oneStatement.WithoutTrivia
                If TypeOf oneStatement IsNot StatementSyntax Then
                    Select Case True
                        Case TypeOf oneStatement Is ObjectCreationExpressionSyntax
                            oneStatement = FactoryDimStatement(_nodesVisitor.GetUniqueVariableNameInScope(node, "tempVar", _nodesVisitor._usedIdentifiers),
                                                              Factory.AsNewClause(DirectCast(oneStatement, NewExpressionSyntax)),
                                                              initializer:=Nothing)
                        Case TypeOf oneStatement Is AwaitExpressionSyntax
                            oneStatement = Factory.ExpressionStatement(CType(oneStatement, AwaitExpressionSyntax))

                        Case TypeOf oneStatement Is InvocationExpressionSyntax
                            oneStatement = If(oneStatement.GetFirstToken.IsKind(VB.SyntaxKind.NewKeyword), Factory.CallStatement(DirectCast(oneStatement, ExpressionSyntax).WithLeadingTrivia(SpaceTrivia)), DirectCast(Factory.ExpressionStatement(DirectCast(oneStatement, ExpressionSyntax)), VB.VisualBasicSyntaxNode))
                        Case Else
                            oneStatement = Factory.ExpressionStatement(DirectCast(oneStatement, ExpressionSyntax))
                    End Select
                End If
                statementList.AddRange(ReplaceOneStatementWithMarkedStatements(node, DirectCast(oneStatement, StatementSyntax).WithLeadingTrivia(newLeadingTrivia).WithTrailingTrivia(newTrailingTrivia).WithTrailingEol))
                Return statementList
            End Function

            ''' <summary>
            ''' A switch that starts with a type pattern becomes Select Case True, so a constant label has to compare itself to the switch value.
            ''' </summary>
            ''' <summary>
            ''' A list or property/positional pattern label as a condition on the switch value, the variables it declares are declared in the case.
            ''' </summary>
            Private Function TryConvertPatternCase(section As CSS.SwitchSectionSyntax, patternLabel As CSS.CasePatternSwitchLabelSyntax, caseLabel As CSS.SwitchLabelSyntax,
                                                   ByRef caseLabelExpr As ExpressionSyntax, ByRef caseLabelWhenExpr As ExpressionSyntax, leadingStatements As List(Of StatementSyntax), ByRef csLabelTrailingTrivia As SyntaxTriviaList) As Boolean
                Dim subject As ExpressionSyntax = DirectCast(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia
                Dim condition As String = Nothing
                Dim bindings As New List(Of NodesVisitor.PatternBinding)
                If Not NodesVisitor.IsRepeatableSubject(subject) OrElse Not _nodesVisitor.TryGetCaseCondition(subject.ToString, patternLabel.Pattern, condition, bindings) Then
                    Return False
                End If
                caseLabelExpr = Factory.ParseExpression(condition)
                For Each prelude As StatementSyntax In _nodesVisitor.TakeDeconstructPrelude()
                    DirectCast(section.Parent, CSS.SwitchStatementSyntax).AddMarker(prelude, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                Next
                For Each binding As NodesVisitor.PatternBinding In bindings
                    leadingStatements.Add(binding.MatchedDeclaration())
                    If caseLabelWhenExpr IsNot Nothing Then
                        caseLabelWhenExpr = ReplacePatternVariable(caseLabelWhenExpr.WithoutTrivia, binding.Name.ValueText, Factory.ParseExpression(binding.Access))
                    End If
                Next
                If caseLabelWhenExpr IsNot Nothing Then
                    caseLabelExpr = Factory.AndAlsoExpression(caseLabelExpr, AndAlsoKeyword.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(SpaceTrivia), caseLabelWhenExpr.WithoutTrivia)
                    caseLabelWhenExpr = Nothing
                End If
                csLabelTrailingTrivia = csLabelTrailingTrivia.AddRange(caseLabel.GetTrailingTrivia)
                Return True
            End Function

            Private Function CompareToSwitchValueWhenSelectingTrue(section As CSS.SwitchSectionSyntax, labelExpression As ExpressionSyntax) As ExpressionSyntax
                Dim switchStatement As CSS.SwitchStatementSyntax = TryCast(section.Parent, CSS.SwitchStatementSyntax)
                If switchStatement Is Nothing OrElse Not SwitchSelectsTrue(switchStatement) Then
                    Return labelExpression
                End If
                Dim switchValue As ExpressionSyntax = DirectCast(switchStatement.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia
                If labelExpression.IsKind(VB.SyntaxKind.NothingLiteralExpression) Then
                    Return Factory.IsExpression(switchValue, NothingExpression)
                End If
                Dim switchType As ITypeSymbol = _semanticModel.GetTypeInfo(switchStatement.Expression).Type
                If switchType IsNot Nothing AndAlso switchType.SpecialType = SpecialType.System_Object Then
                    Return Factory.ParseExpression($"Object.Equals({switchValue}, {labelExpression.WithoutTrivia})")
                End If
                If _nodesVisitor.CompareIsText AndAlso switchType IsNot Nothing AndAlso switchType.SpecialType = SpecialType.System_String Then
                    Return Factory.ParseExpression($"String.Equals({switchValue}, {labelExpression.WithoutTrivia}, StringComparison.Ordinal)")
                End If
                Return Factory.EqualsExpression(switchValue, labelExpression.WithoutTrivia)
            End Function

            ''' <summary>
            ''' A switch with a type pattern label can't Select Case on the value, it becomes Select Case True with a condition per label.
            ''' </summary>
            Private Function SwitchSelectsTrue(switchStatement As CSS.SwitchStatementSyntax) As Boolean
                ' Select Case on a string would ignore case with Option Compare Text, on an Object it is late bound
                Dim subjectType As ITypeSymbol = _semanticModel.GetTypeInfo(switchStatement.Expression).Type
                If subjectType IsNot Nothing AndAlso (subjectType.SpecialType = SpecialType.System_Object OrElse (_nodesVisitor.CompareIsText AndAlso subjectType.SpecialType = SpecialType.System_String)) Then
                    Return True
                End If
                ' a guard is part of the condition of its label, which a Select Case on the value can't express
                Return switchStatement.Sections.Any(Function(s As CSS.SwitchSectionSyntax) s.Labels.OfType(Of CSS.CasePatternSwitchLabelSyntax).Any(
                                                        Function(l As CSS.CasePatternSwitchLabelSyntax) l.WhenClause IsNot Nothing OrElse TypeOf l.Pattern Is CSS.DeclarationPatternSyntax OrElse TypeOf l.Pattern Is CSS.TypePatternSyntax OrElse TypeOf l.Pattern Is CSS.ListPatternSyntax OrElse TypeOf l.Pattern Is CSS.RecursivePatternSyntax))
            End Function

            ''' <summary>
            ''' Replaces uses of a pattern variable in a condition that is evaluated before the variable is declared.
            ''' </summary>
            Private Shared Function ReplacePatternVariable(condition As ExpressionSyntax, name As String, replacement As ExpressionSyntax) As ExpressionSyntax
                Dim uses As List(Of IdentifierNameSyntax) = condition.DescendantNodesAndSelf().OfType(Of IdentifierNameSyntax)().
                    Where(Function(i As IdentifierNameSyntax) i.Identifier.ValueText.Equals(name, StringComparison.OrdinalIgnoreCase) AndAlso
                                                              Not (TypeOf i.Parent Is MemberAccessExpressionSyntax AndAlso DirectCast(i.Parent, MemberAccessExpressionSyntax).Name Is i)).ToList()
                Dim parenthesized As ExpressionSyntax = Factory.ParenthesizedExpression(replacement)
                Return condition.ReplaceNodes(uses, Function(original As IdentifierNameSyntax, rewritten As IdentifierNameSyntax) parenthesized)
            End Function

            ''' <summary>
            ''' case &lt; 0, case &gt;= 1 and &lt;= 5, case 1 or 2 become Case Is &lt; 0, Case 1 To 5, Case 1, 2.
            ''' </summary>
            Private Function TryConvertRelationalCaseClauses(pattern As CSS.PatternSyntax, clauses As List(Of CaseClauseSyntax)) As Boolean
                Select Case True
                    Case TypeOf pattern Is CSS.ParenthesizedPatternSyntax
                        Return Me.TryConvertRelationalCaseClauses(DirectCast(pattern, CSS.ParenthesizedPatternSyntax).Pattern, clauses)
                    Case TypeOf pattern Is CSS.RelationalPatternSyntax
                        Dim relational As CSS.RelationalPatternSyntax = DirectCast(pattern, CSS.RelationalPatternSyntax)
                        Dim value As ExpressionSyntax = DirectCast(relational.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia
                        Select Case relational.OperatorToken.RawKind
                            Case CS.SyntaxKind.LessThanToken
                                clauses.Add(Factory.RelationalCaseClause(VB.SyntaxKind.CaseLessThanClause, Factory.Token(VB.SyntaxKind.IsKeyword).WithTrailingTrivia(SpaceTrivia), Factory.Token(VB.SyntaxKind.LessThanToken).WithTrailingTrivia(SpaceTrivia), value))
                            Case CS.SyntaxKind.LessThanEqualsToken
                                clauses.Add(Factory.RelationalCaseClause(VB.SyntaxKind.CaseLessThanOrEqualClause, Factory.Token(VB.SyntaxKind.IsKeyword).WithTrailingTrivia(SpaceTrivia), Factory.Token(VB.SyntaxKind.LessThanEqualsToken).WithTrailingTrivia(SpaceTrivia), value))
                            Case CS.SyntaxKind.GreaterThanToken
                                clauses.Add(Factory.RelationalCaseClause(VB.SyntaxKind.CaseGreaterThanClause, Factory.Token(VB.SyntaxKind.IsKeyword).WithTrailingTrivia(SpaceTrivia), Factory.Token(VB.SyntaxKind.GreaterThanToken).WithTrailingTrivia(SpaceTrivia), value))
                            Case CS.SyntaxKind.GreaterThanEqualsToken
                                clauses.Add(Factory.RelationalCaseClause(VB.SyntaxKind.CaseGreaterThanOrEqualClause, Factory.Token(VB.SyntaxKind.IsKeyword).WithTrailingTrivia(SpaceTrivia), Factory.Token(VB.SyntaxKind.GreaterThanEqualsToken).WithTrailingTrivia(SpaceTrivia), value))
                            Case Else
                                Return False
                        End Select
                        Return True
                    Case TypeOf pattern Is CSS.ConstantPatternSyntax
                        clauses.Add(Factory.SimpleCaseClause(DirectCast(DirectCast(pattern, CSS.ConstantPatternSyntax).Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia))
                        Return True
                    Case TypeOf pattern Is CSS.BinaryPatternSyntax
                        Dim binary As CSS.BinaryPatternSyntax = DirectCast(pattern, CSS.BinaryPatternSyntax)
                        If binary.IsKind(CS.SyntaxKind.OrPattern) Then
                            Return Me.TryConvertRelationalCaseClauses(binary.Left, clauses) AndAlso Me.TryConvertRelationalCaseClauses(binary.Right, clauses)
                        End If
                        Dim lower As CSS.RelationalPatternSyntax = TryCast(binary.Left, CSS.RelationalPatternSyntax)
                        Dim upper As CSS.RelationalPatternSyntax = TryCast(binary.Right, CSS.RelationalPatternSyntax)
                        If lower IsNot Nothing AndAlso upper IsNot Nothing AndAlso
                           lower.OperatorToken.IsKind(CS.SyntaxKind.GreaterThanEqualsToken) AndAlso upper.OperatorToken.IsKind(CS.SyntaxKind.LessThanEqualsToken) Then
                            clauses.Add(Factory.RangeCaseClause(DirectCast(lower.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia,
                                                                DirectCast(upper.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia))
                            Return True
                        End If
                        Return False
                End Select
                Return False
            End Function

            Private Function ConvertSwitchSection(section As CSS.SwitchSectionSyntax) As CaseBlockSyntax
                Dim leadingStatements As New List(Of StatementSyntax)
                If section.Labels.OfType(Of CSS.DefaultSwitchLabelSyntax)().Any() Then
                    Return Factory.CaseElseBlock(Factory.CaseElseStatement(Factory.ElseCaseClause()), Me.ConvertSwitchSectionBlock(section, leadingStatements))
                End If
                Dim labelList As New List(Of CaseClauseSyntax)
                Dim vbLabelLeadingTrivia As SyntaxTriviaList = section.GetLeadingTrivia.ConvertTriviaList()
                Dim csLabelTrailingTrivia As New SyntaxTriviaList
                ' Find Case leading space
                For Each caseLabel As CSS.SwitchLabelSyntax In section.Labels
                    Dim caseLabelExpr As ExpressionSyntax
                    Dim caseLabelWhenExpr As ExpressionSyntax
                    Select Case True
                        Case TypeOf caseLabel Is CSS.CaseSwitchLabelSyntax
                            caseLabelExpr = DirectCast(CType(caseLabel, CSS.CaseSwitchLabelSyntax).Value.Accept(_nodesVisitor), ExpressionSyntax)
                            caseLabelExpr = Me.CompareToSwitchValueWhenSelectingTrue(section, caseLabelExpr)
                            caseLabelWhenExpr = Nothing
                        Case TypeOf caseLabel Is CSS.CasePatternSwitchLabelSyntax
                            Dim patternLabel As CSS.CasePatternSwitchLabelSyntax = DirectCast(caseLabel, CSS.CasePatternSwitchLabelSyntax)
                            Dim variableNameToken As SyntaxToken
                            caseLabelWhenExpr = CType(patternLabel.WhenClause?.Accept(_nodesVisitor), ExpressionSyntax)
                            Dim relationalClauses As New List(Of CaseClauseSyntax)
                            If caseLabelWhenExpr Is Nothing AndAlso Not SwitchSelectsTrue(DirectCast(section.Parent, CSS.SwitchStatementSyntax)) AndAlso Me.TryConvertRelationalCaseClauses(patternLabel.Pattern, relationalClauses) Then
                                labelList.AddRange(relationalClauses)
                                csLabelTrailingTrivia = csLabelTrailingTrivia.AddRange(caseLabel.GetTrailingTrivia)
                                Continue For
                            End If
                            If TypeOf patternLabel.Pattern Is CSS.ConstantPatternSyntax Then
                                Dim constantPattern As CSS.ConstantPatternSyntax = DirectCast(patternLabel.Pattern, CSS.ConstantPatternSyntax)
                                caseLabelExpr = DirectCast(constantPattern.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithConvertedLeadingTriviaFrom(patternLabel)
                                caseLabelExpr = Me.CompareToSwitchValueWhenSelectingTrue(section, caseLabelExpr)
                                If caseLabelWhenExpr IsNot Nothing Then
                                    caseLabelExpr = Factory.AndAlsoExpression(caseLabelExpr.WithoutTrivia, AndAlsoKeyword.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(SpaceTrivia), caseLabelWhenExpr.WithoutTrivia)
                                    caseLabelWhenExpr = Nothing
                                End If
                                csLabelTrailingTrivia = csLabelTrailingTrivia.AddRange(caseLabel.GetTrailingTrivia)
                            ElseIf TypeOf patternLabel.Pattern Is CSS.DeclarationPatternSyntax Then
                                Dim pattern As CSS.DeclarationPatternSyntax = DirectCast(patternLabel.Pattern, CSS.DeclarationPatternSyntax)
                                Dim type As TypeSyntax = DirectCast(pattern.Type.Accept(_nodesVisitor), TypeSyntax)
                                If TypeOf pattern.Designation Is CSS.SingleVariableDesignationSyntax Then
                                    variableNameToken = _nodesVisitor.GenerateSafeVbToken(DirectCast(pattern.Designation, CSS.SingleVariableDesignationSyntax).Identifier,
                                        section)
                                ElseIf TypeOf pattern.Designation Is CSS.DiscardDesignationSyntax Then
                                Else
                                    Stop
                                End If

                                Dim switchExpr As ExpressionSyntax = DirectCast(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression.Accept(_nodesVisitor), ExpressionSyntax)
                                If TypeOf pattern.Designation Is CSS.DiscardDesignationSyntax Then
                                    caseLabelExpr = _nodesVisitor.TypeTestExpression(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression, switchExpr, CType(pattern.Type.Accept(_nodesVisitor), TypeSyntax), pattern.Type)
                                Else
                                    leadingStatements.Add(FactoryDimStatement(variableNameToken,
                                                                                Factory.SimpleAsClause(type),
                                                                                Factory.EqualsValue(Factory.CTypeExpression(switchExpr, type))
                                                                                ))
                                    caseLabelExpr = _nodesVisitor.TypeTestExpression(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression, switchExpr.WithoutTrivia, CType(pattern.Type.Accept(_nodesVisitor), TypeSyntax), pattern.Type)
                                    If caseLabelWhenExpr IsNot Nothing Then
                                        ' Part of the condition, so a false condition moves on to the next case
                                        Dim castSwitchValue As ExpressionSyntax = Factory.DirectCastExpression(switchExpr.WithoutTrivia, CType(pattern.Type.Accept(_nodesVisitor), TypeSyntax))
                                        caseLabelExpr = Factory.AndAlsoExpression(caseLabelExpr, AndAlsoKeyword.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(SpaceTrivia),
                                                                                  ReplacePatternVariable(caseLabelWhenExpr.WithoutTrivia, variableNameToken.ValueText, castSwitchValue))
                                        caseLabelWhenExpr = Nothing
                                    End If
                                End If
                            ElseIf TypeOf patternLabel.Pattern Is CSS.TypePatternSyntax Then
                                Dim typeSwitchExpr As ExpressionSyntax = DirectCast(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression.Accept(_nodesVisitor), ExpressionSyntax)
                                caseLabelExpr = Factory.TypeOfIsExpression(typeSwitchExpr.WithoutTrivia, CType(DirectCast(patternLabel.Pattern, CSS.TypePatternSyntax).Type.Accept(_nodesVisitor), TypeSyntax))
                                If caseLabelWhenExpr IsNot Nothing Then
                                    caseLabelExpr = Factory.AndAlsoExpression(caseLabelExpr, AndAlsoKeyword.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(SpaceTrivia), caseLabelWhenExpr.WithoutTrivia)
                                    caseLabelWhenExpr = Nothing
                                End If
                            ElseIf TypeOf patternLabel.Pattern Is CSS.VarPatternSyntax Then
                                Dim switchExpression1 As ExpressionSyntax = DirectCast(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression.Accept(_nodesVisitor), ExpressionSyntax)
                                caseLabelExpr = Nothing

                                Dim varPattern As CSS.VarPatternSyntax = CType(patternLabel.Pattern, CSS.VarPatternSyntax)
                                If varPattern.Designation.IsKind(CS.SyntaxKind.DiscardDesignation) Then
                                    If patternLabel.WhenClause IsNot Nothing Then
                                        caseLabelWhenExpr = CType(patternLabel.WhenClause.Accept(_nodesVisitor), ExpressionSyntax)
                                    Else
                                        caseLabelExpr = Factory.IdentifierName("Else")
                                    End If
                                ElseIf varPattern.Designation.IsKind(CS.SyntaxKind.SingleVariableDesignation) Then
                                    variableNameToken = _nodesVisitor.GenerateSafeVbToken(DirectCast(varPattern.Designation, CSS.SingleVariableDesignationSyntax).Identifier,
                                        section)
                                    Dim switchValueType As ITypeSymbol = _semanticModel.GetTypeInfo(DirectCast(section.Parent, CSS.SwitchStatementSyntax).Expression).Type
                                    Dim varType As TypeSyntax = If(switchValueType Is Nothing OrElse switchValueType.IsErrorType, Factory.PredefinedType(ObjectKeyword), switchValueType.ConvertToType())
                                    leadingStatements.Add(FactoryDimStatement(variableNameToken,
                                                                                Factory.SimpleAsClause(varType),
                                                                                Factory.EqualsValue(switchExpression1)).WithTrailingEol)
                                    If patternLabel.WhenClause IsNot Nothing Then
                                        ' the guard is the condition of the case, with the switch value where it uses the variable
                                        caseLabelExpr = ReplacePatternVariable(DirectCast(patternLabel.WhenClause.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia, variableNameToken.ValueText, switchExpression1.WithoutTrivia)
                                        caseLabelWhenExpr = Nothing
                                    Else
                                        caseLabelExpr = Factory.IdentifierName("Else")
                                    End If
                                Else
                                    caseLabelExpr = Nothing
                                End If
                            ElseIf (TypeOf patternLabel.Pattern Is CSS.ListPatternSyntax OrElse TypeOf patternLabel.Pattern Is CSS.RecursivePatternSyntax) AndAlso
                                   Me.TryConvertPatternCase(section, patternLabel, caseLabel, caseLabelExpr, caseLabelWhenExpr, leadingStatements, csLabelTrailingTrivia) Then
                                ' the pattern is a condition on the switch value
                            ElseIf TypeOf patternLabel.Pattern Is CSS.RecursivePatternSyntax Then
                                caseLabelExpr = NothingExpression
                                vbLabelLeadingTrivia = vbLabelLeadingTrivia.AddRange(section.CheckCorrectnessLeadingTrivia(attemptToPortMade:=False, $"VB has no equivalent to the C# 'Recursive Pattern({patternLabel.Pattern}) in 'case' statements"))
                            Else
                                caseLabelExpr = Nothing
                            End If
                        Case Else
                            caseLabelExpr = Nothing
                            caseLabelWhenExpr = Nothing
                    End Select
                    If caseLabelExpr Is Nothing AndAlso caseLabelWhenExpr Is Nothing AndAlso TypeOf caseLabel Is CSS.CasePatternSwitchLabelSyntax Then
                        ' a pattern that has no Case form, the section can't match anything useful
                        caseLabelExpr = NothingExpression
                        vbLabelLeadingTrivia = vbLabelLeadingTrivia.AddRange(section.CheckCorrectnessLeadingTrivia(attemptToPortMade:=False, $"VB has no equivalent to the C# pattern '{DirectCast(caseLabel, CSS.CasePatternSwitchLabelSyntax).Pattern}' in 'case' statements"))
                    End If
                    If caseLabelExpr Is Nothing Then
                        labelList.Add(Factory.SimpleCaseClause(caseLabelWhenExpr))
                        csLabelTrailingTrivia = csLabelTrailingTrivia.AddRange(section.GetTrailingTrivia)
                    Else
                        If caseLabelWhenExpr Is Nothing Then
                            labelList.Add(Factory.SimpleCaseClause(caseLabelExpr.WithoutLeadingTrivia))
                        Else
                            ' TODO use line continuation instead of space
                            labelList.Add(Factory.SimpleCaseClause(caseLabelExpr.With({SpaceTrivia}, {SpaceTrivia})))
                            leadingStatements.Add(Factory.SingleLineIfStatement(caseLabelWhenExpr.With({SpaceTrivia}, {SpaceTrivia}),
                                                                                     Factory.SingletonList(Of StatementSyntax)(Factory.ExitSelectStatement),
                                                                                     elseClause:=Nothing
                                                                                     ).WithLeadingTrivia(caseLabelExpr.GetLeadingTrivia).
                                                                                       WithTrailingEol
                                                    )
                        End If
                    End If
                Next
                Dim commentString As New StringBuilder
                csLabelTrailingTrivia = csLabelTrailingTrivia.AddRange(section.GetTrailingTrivia)
                For Each t As SyntaxTrivia In csLabelTrailingTrivia.ConvertTriviaList()
                    Select Case t.RawKind
                        Case VB.SyntaxKind.WhitespaceTrivia
                            commentString.Append(t.ToString)
                        Case VB.SyntaxKind.EndOfLineTrivia
                            'ignore
                        Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                            commentString.Append(t.ToString.Trim.TrimStart("'"c).Trim)
                        Case Else
                            Stop
                    End Select
                Next
                Dim trailingTrivia As New SyntaxTriviaList
                If commentString.ToString.Trim.Length > 0 Then
                    trailingTrivia = trailingTrivia.AddRange({Factory.CommentTrivia($"'{commentString.ToString.Trim}"), VbEolTrivia})
                End If
                Return Factory.CaseBlock(Factory.CaseStatement(Factory.SeparatedList(labelList)) _
                                                .With(vbLabelLeadingTrivia, trailingTrivia) _
                                                .WithTrailingEol(),
                                         Me.ConvertSwitchSectionBlock(section, leadingStatements))
            End Function

            Private Function ConvertSwitchSectionBlock(section As CSS.SwitchSectionSyntax, statements As List(Of StatementSyntax)) As SyntaxList(Of StatementSyntax)
                Dim lastStatement As CSS.StatementSyntax = section.Statements.LastOrDefault()
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                For Each s As CSS.StatementSyntax In section.Statements
                    If s Is lastStatement AndAlso TypeOf s Is CSS.BreakStatementSyntax Then
                        If lastStatement.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia OrElse
                            lastStatement.GetTrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                            statements.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(lastStatement))
                        End If
                        Continue For
                    End If
                    statements.AddRange(Me.ConvertBlock(s, openBraceLeadingTrivia, closingBraceTrailingTrivia))
                    If openBraceLeadingTrivia.Any Then
                        statements(0) = statements.First.WithPrependedLeadingTrivia(openBraceLeadingTrivia)
                    End If
                    If closingBraceTrailingTrivia.Any Then
                        statements(statements.Count - 1) = statements.Last.WithAppendedTrailingTrivia(closingBraceTrailingTrivia)
                    End If
                Next
                Return Factory.List(statements)
            End Function

            Private Function MakeGotoSwitchLabel(expression As VB.VisualBasicSyntaxNode) As String
                If TypeOf expression Is ElseCaseClauseSyntax Then
                    Return $"_Select{_blockInfo.Peek().SwitchNumber}_CaseDefault"
                End If
                Dim expressionString As String = expression.ToString

                Return expressionString.GetSafeVbName()
            End Function

            Private Function TryConvertIfNotNullRaiseEvent(node As CSS.IfStatementSyntax, ByRef raiseEventStatement As StatementSyntax) As Boolean
                raiseEventStatement = Nothing
                Dim comparisonExpression As CSS.BinaryExpressionSyntax = Nothing
                Return TryGetBinaryExpression(node, comparisonExpression, CS.SyntaxKind.NotEqualsExpression, CS.SyntaxKind.NullLiteralExpression) AndAlso
                    Me.TryConvertRaiseEvent(node.Statement, raiseEventStatement)
            End Function

            Private Function TryConvertRaiseEvent(resultStatement As CSS.StatementSyntax, ByRef raiseEventStatement As StatementSyntax) As Boolean
                Dim singleStatement As CSS.ExpressionStatementSyntax
                Dim isBlock As Boolean = TypeOf resultStatement Is CSS.BlockSyntax
                Dim block As CSS.BlockSyntax = If(isBlock, CType(resultStatement, CSS.BlockSyntax), Nothing)
                If isBlock Then
                    If block.Statements.Count <> 1 Then
                        Return False
                    End If
                    singleStatement = TryCast(block.Statements(0), CSS.ExpressionStatementSyntax)
                Else
                    singleStatement = TryCast(resultStatement, CSS.ExpressionStatementSyntax)
                End If

                Dim isInvocationExpression As Boolean = TypeOf singleStatement?.Expression Is CSS.InvocationExpressionSyntax
                Dim singleInvocationExpression As CSS.InvocationExpressionSyntax = If(isInvocationExpression, CType(singleStatement?.Expression, CSS.InvocationExpressionSyntax), Nothing)
                If Not isInvocationExpression Then
                    Return False
                End If

                raiseEventStatement = TryCast(singleInvocationExpression.Accept(_nodesVisitor), RaiseEventStatementSyntax)
                If raiseEventStatement Is Nothing Then
                    Return False
                End If
                raiseEventStatement = raiseEventStatement.WithTrailingEol
                Return True
            End Function

            Private Function WillConvertToFor(node As CSS.ForStatementSyntax) As Boolean
                Dim hasVariable As Boolean = node.Declaration IsNot Nothing AndAlso node.Declaration.Variables.Count = 1
                If Not (hasVariable OrElse node.Initializers.Count = 1) Then
                    Return False
                End If
                If node.Incrementors.Count <> 1 Then
                    Return False
                End If
                Dim incrementors As VB.VisualBasicSyntaxNode = node.Incrementors.First?.Accept(_nodesVisitor)
                Dim iterator As AssignmentStatementSyntax = TryCast(incrementors, AssignmentStatementSyntax)
                If iterator Is Nothing OrElse Not iterator.IsKind(VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.SubtractAssignmentStatement) Then
                    Return False
                End If
                Dim iteratorIdentifier As IdentifierNameSyntax = TryCast(iterator.Left, IdentifierNameSyntax)
                If iteratorIdentifier Is Nothing Then
                    Return False
                End If
                Dim stepExpression As LiteralExpressionSyntax = TryCast(iterator.Right, LiteralExpressionSyntax)
                If stepExpression Is Nothing OrElse Not (TypeOf stepExpression.Token.Value Is Integer) Then
                    Return False
                End If
                Dim condition As CSS.BinaryExpressionSyntax = TryCast(node.Condition, CSS.BinaryExpressionSyntax)
                If condition Is Nothing OrElse Not (TypeOf condition.Left Is CSS.IdentifierNameSyntax) Then
                    Return False
                End If
                If DirectCast(condition.Left, CSS.IdentifierNameSyntax).Identifier.IsEquivalentTo(iteratorIdentifier.Identifier) Then
                    Return False
                End If
                If iterator.IsKind(VB.SyntaxKind.SubtractAssignmentStatement) Then
                    If condition.IsKind(CS.SyntaxKind.GreaterThanOrEqualExpression) Then
                    ElseIf condition.IsKind(CS.SyntaxKind.GreaterThanExpression) Then
                    Else
                        Return False
                    End If
                Else
                    If condition.IsKind(CS.SyntaxKind.LessThanOrEqualExpression) Then
                    ElseIf condition.IsKind(CS.SyntaxKind.LessThanExpression) Then
                    Else
                        Return False
                    End If
                End If

                Dim start As ExpressionSyntax
                If hasVariable Then
                    Dim v As CSS.VariableDeclaratorSyntax = node.Declaration.Variables(0)
                    start = DirectCast(v.Initializer?.Value.Accept(_nodesVisitor), ExpressionSyntax)
                    If start Is Nothing Then
                        Return False
                    End If
                Else
                    Dim initializer As CSS.AssignmentExpressionSyntax = TryCast(node.Initializers.FirstOrDefault(), CSS.AssignmentExpressionSyntax)
                    If initializer Is Nothing OrElse Not initializer.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                        Return False
                    End If
                    If TypeOf initializer.Left IsNot CSS.IdentifierNameSyntax Then
                        Return False
                    End If
                    If DirectCast(initializer.Left, CSS.IdentifierNameSyntax).Identifier.IsEquivalentTo(iteratorIdentifier.Identifier) Then
                        Return False
                    End If
                End If
                Return True
            End Function

            Friend Shared Function ContainsLocalFunctionReference(syntax As SyntaxNode, localFunctionSymbol As IMethodSymbol, semanticModel As SemanticModel) As Boolean
                Return syntax.DescendantNodes().
                                    OfType(Of CSS.SimpleNameSyntax)().
                                    Any(Function(name As CSS.SimpleNameSyntax) name.Identifier.ValueText = localFunctionSymbol.Name AndAlso
                                    SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(name).Symbol, localFunctionSymbol))
            End Function

            <ExcludeFromCodeCoverage>
            Public Overrides Function DefaultVisit(node As SyntaxNode) As SyntaxList(Of StatementSyntax)
                Throw New NotImplementedException(node.GetType().ToString & " not implemented!")
            End Function

            ''' <summary>
            ''' The statements of a block, with a local function that is written after its first use moved up to just before it: a lambda can't be
            ''' used before its declaration. It stays where it is when it uses a local that is declared in between.
            ''' </summary>
            Private Function LocalFunctionsBeforeTheirFirstUse(block As CSS.BlockSyntax) As List(Of CSS.StatementSyntax)
                Dim statements As List(Of CSS.StatementSyntax) = block.Statements.ToList()
                For Each localFunction As CSS.LocalFunctionStatementSyntax In block.Statements.OfType(Of CSS.LocalFunctionStatementSyntax)().ToList()
                    If localFunction.TypeParameterList IsNot Nothing Then
                        Continue For
                    End If
                    Dim symbol As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(localFunction), IMethodSymbol)
                    If symbol Is Nothing Then
                        Continue For
                    End If
                    Dim functionIndex As Integer = statements.IndexOf(localFunction)
                    Dim firstUse As Integer = statements.TakeWhile(Function(st As CSS.StatementSyntax) Not ContainsLocalFunctionReference(st, symbol, _semanticModel)).Count()
                    If firstUse >= functionIndex Then
                        Continue For
                    End If
                    Dim names As New HashSet(Of String)(localFunction.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)().Select(Function(n As CSS.IdentifierNameSyntax) n.Identifier.ValueText))
                    Dim declaredInBetween As Boolean = statements.Skip(firstUse).Take(functionIndex - firstUse).
                        OfType(Of CSS.LocalDeclarationStatementSyntax)().
                        Any(Function(d As CSS.LocalDeclarationStatementSyntax) d.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) names.Contains(v.Identifier.ValueText)))
                    If declaredInBetween Then
                        Continue For
                    End If
                    statements.RemoveAt(functionIndex)
                    statements.Insert(firstUse, localFunction)
                Next
                Return statements
            End Function

            Public Overrides Function VisitBlock(node As CSS.BlockSyntax) As SyntaxList(Of StatementSyntax)
                Dim savedNeedEndUsingCount As Integer = _nodesVisitor._neededEndUsingCount
                Try
                    _nodesVisitor._neededEndUsingCount = 0
                    Dim stmtList As SyntaxList(Of StatementSyntax) = Factory.List(Me.LocalFunctionsBeforeTheirFirstUse(node).Where(Function(s As CSS.StatementSyntax) Not (TypeOf s Is CSS.EmptyStatementSyntax)).SelectMany(Function(s As CSS.StatementSyntax) s.Accept(Me)))
                    Dim ifStatement As IfStatementSyntax = Nothing
                    Dim isSubBlock As Boolean = node.Parent.IsKind(CS.SyntaxKind.Block)
                    If isSubBlock AndAlso stmtList.Any Then
                        ifStatement = Factory.IfStatement(IfKeyword, Factory.TrueLiteralExpression(TrueKeyword), ThenKeyword)
                    End If
                    If node.OpenBraceToken.HasLeadingTrivia OrElse node.OpenBraceToken.HasTrailingTrivia Then
                        If stmtList.Any Then
                            If isSubBlock Then
                                ifStatement = ifStatement.WithPrependedLeadingTrivia(node.OpenBraceToken.TrailingTrivia.ConvertTriviaList()).WithLeadingTrivia(node.OpenBraceToken.LeadingTrivia.ConvertTriviaList())
                            Else
                                stmtList = stmtList.Replace(stmtList(0), stmtList(0).WithPrependedLeadingTrivia(node.OpenBraceToken.TrailingTrivia.ConvertTriviaList()).WithPrependedLeadingTrivia(node.OpenBraceToken.LeadingTrivia.ConvertTriviaList()))
                            End If
                        Else
                            stmtList = stmtList.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(node.OpenBraceToken))
                        End If
                    End If
                    If node.CloseBraceToken.HasLeadingTrivia OrElse node.OpenBraceToken.HasTrailingTrivia Then
                        If stmtList.Any Then
                            If isSubBlock AndAlso ifStatement IsNot Nothing Then
                                ifStatement = ifStatement.WithTrailingTrivia(node.OpenBraceToken.LeadingTrivia.ConvertTriviaList()).WithTrailingTrivia(node.OpenBraceToken.TrailingTrivia.ConvertTriviaList())
                            Else
                                stmtList = stmtList.Replace(stmtList.Last, stmtList.Last.WithAppendedTrailingTrivia(node.OpenBraceToken.LeadingTrivia.ConvertTriviaList()).WithAppendedTrailingTrivia(node.OpenBraceToken.TrailingTrivia.ConvertTriviaList()))
                            End If
                        Else
                            stmtList = stmtList.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(node.CloseBraceToken))
                        End If
                    End If
                    stmtList = _nodesVisitor.AdjustUsingIfNeeded(stmtList)
                    If Not isSubBlock OrElse ifStatement Is Nothing Then
                        Return stmtList
                    Else
                        Dim newStmtList As New SyntaxList(Of StatementSyntax)
                        Return newStmtList.Add(Factory.MultiLineIfBlock(ifStatement, stmtList, Nothing, Nothing))
                    End If
                Finally
                    _nodesVisitor._neededEndUsingCount = savedNeedEndUsingCount
                End Try
            End Function

            Public Overrides Function VisitBreakStatement(node As CSS.BreakStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim stmtKind As VB.SyntaxKind = VB.SyntaxKind.None
                Dim blockKeyword As SyntaxToken
                For Each stmt As CSS.StatementSyntax In node.GetAncestors(Of CSS.StatementSyntax)()
                    If TypeOf stmt Is CSS.DoStatementSyntax Then
                        stmtKind = VB.SyntaxKind.ExitDoStatement
                        blockKeyword = DoKeyword
                        Exit For
                    ElseIf TypeOf stmt Is CSS.WhileStatementSyntax Then
                        If Me.WhileBecomesDoLoop(DirectCast(stmt, CSS.WhileStatementSyntax)) Then
                            stmtKind = VB.SyntaxKind.ExitDoStatement
                            blockKeyword = DoKeyword
                        Else
                            stmtKind = VB.SyntaxKind.ExitWhileStatement
                            blockKeyword = WhileKeyword
                        End If
                        Exit For
                    ElseIf TypeOf stmt Is CSS.ForStatementSyntax Then
                        If Me.WillConvertToFor(DirectCast(stmt, CSS.ForStatementSyntax)) Then
                            stmtKind = VB.SyntaxKind.ExitForStatement
                            blockKeyword = ForKeyword
                            Exit For
                        Else
                            stmtKind = VB.SyntaxKind.ExitWhileStatement
                            blockKeyword = WhileKeyword
                            Exit For
                        End If
                    ElseIf TypeOf stmt Is CSS.ForEachStatementSyntax Then
                        ' await foreach is a While loop
                        Dim isAwaitLoop As Boolean = DirectCast(stmt, CSS.ForEachStatementSyntax).AwaitKeyword.IsKind(CS.SyntaxKind.AwaitKeyword)
                        stmtKind = If(isAwaitLoop, VB.SyntaxKind.ExitWhileStatement, VB.SyntaxKind.ExitForStatement)
                        blockKeyword = If(isAwaitLoop, WhileKeyword, ForKeyword)
                        Exit For
                    ElseIf TypeOf stmt Is CSS.SwitchStatementSyntax Then
                        stmtKind = VB.SyntaxKind.ExitSelectStatement
                        blockKeyword = SelectKeyword
                        Exit For
                    End If
                Next
                blockKeyword = blockKeyword.WithAppendedTrailingTrivia(node.SemicolonToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                Return Factory.SingletonList(Of StatementSyntax)(Factory.ExitStatement(stmtKind,
                                                                                       blockKeyword).
                                                                                           WithConvertedLeadingTriviaFrom(node).
                                                                                           WithTrailingEol
                                                                )
            End Function

            Public Overrides Function VisitCheckedStatement(node As CSS.CheckedStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                If node.Keyword.IsKind(CS.SyntaxKind.CheckedKeyword) Then
                    Return WrapInComment(Me.ConvertBlock(node.Block, openBraceLeadingTrivia, closingBraceTrailingTrivia), node, "Visual Basic Default Is checked math, check that this works for you!")
                End If
                If Not _nodesVisitor.HasUncheckedLeftovers(node.Block) Then
                    ' every operation that could overflow is written out to wrap around
                    Return Me.ConvertBlock(node.Block, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                End If
                Return WrapInComment(Me.ConvertBlock(node.Block, openBraceLeadingTrivia, closingBraceTrailingTrivia), node, "Visual Basic does Not support unchecked statements!")
            End Function

            Public Overrides Function VisitContinueStatement(node As CSS.ContinueStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim statementKind As VB.SyntaxKind = VB.SyntaxKind.None
                Dim blockKeyword As SyntaxToken
                Dim incrementsFirst As SyntaxList(Of StatementSyntax) = Nothing
                For Each stmt As CSS.StatementSyntax In node.GetAncestors(Of CSS.StatementSyntax)()
                    If TypeOf stmt Is CSS.DoStatementSyntax Then
                        statementKind = VB.SyntaxKind.ContinueDoStatement
                        blockKeyword = DoKeyword
                        Exit For
                    End If

                    If TypeOf stmt Is CSS.WhileStatementSyntax Then
                        If Me.WhileBecomesDoLoop(DirectCast(stmt, CSS.WhileStatementSyntax)) Then
                            statementKind = VB.SyntaxKind.ContinueDoStatement
                            blockKeyword = DoKeyword
                        Else
                            statementKind = VB.SyntaxKind.ContinueWhileStatement
                            blockKeyword = WhileKeyword
                        End If
                        Exit For
                    End If

                    If TypeOf stmt Is CSS.ForEachStatementSyntax OrElse TypeOf stmt Is CSS.ForEachVariableStatementSyntax Then
                        Dim isAwaitLoop As Boolean = TypeOf stmt Is CSS.ForEachStatementSyntax AndAlso DirectCast(stmt, CSS.ForEachStatementSyntax).AwaitKeyword.IsKind(CS.SyntaxKind.AwaitKeyword)
                        statementKind = If(isAwaitLoop, VB.SyntaxKind.ContinueWhileStatement, VB.SyntaxKind.ContinueForStatement)
                        blockKeyword = If(isAwaitLoop, WhileKeyword, ForKeyword)
                    End If

                    Dim forStatement As CSS.ForStatementSyntax = TryCast(stmt, CSS.ForStatementSyntax)
                    If forStatement IsNot Nothing Then
                        Dim isFor As Boolean = Me.WillConvertToFor(forStatement)
                        statementKind = If(isFor, VB.SyntaxKind.ContinueForStatement, VB.SyntaxKind.ContinueWhileStatement)
                        blockKeyword = If(isFor, ForKeyword, WhileKeyword)
                        If Not isFor AndAlso forStatement.Incrementors.Count > 0 AndAlso _nodesVisitor.IsRewriterOn(RewriterOptions.ContinueRunsIncrement) Then
                            ' the loop is a While, where the increment is the last statement of the body and a Continue would skip it
                            incrementsFirst = Factory.List(forStatement.Incrementors.Select(AddressOf Me.ConvertSingleBlock))
                        End If
                        Exit For
                    End If
                Next

                Dim continueStatement As StatementSyntax = Factory.ContinueStatement(statementKind,
                                              blockKeyword
                                              ).WithConvertedLeadingTriviaFrom(node) _
                                               .WithTrailingTrivia(node.SemicolonToken.CollectConvertedTokenTrivia(
                                                                                               getLeading:=True,
                                                                                               getTrailing:=True)
                                                                                               ) _
                                               .WithTrailingEol
                Return incrementsFirst.Add(continueStatement)
            End Function

            Public Overrides Function VisitDeclarationExpression(node As CSS.DeclarationExpressionSyntax) As SyntaxList(Of StatementSyntax)
                Return MyBase.VisitDeclarationExpression(node)
            End Function

            ''' <summary>Whether a continue in the body of <paramref name="node"/> belongs to that loop (it jumps to the condition).</summary>
            Private Shared Function HasOwnContinue(node As CSS.DoStatementSyntax) As Boolean
                Return node.Statement.DescendantNodes.OfType(Of CSS.ContinueStatementSyntax).Any(
                    Function(c As CSS.ContinueStatementSyntax) c.Ancestors.First(Function(a As SyntaxNode) TypeOf a Is CSS.WhileStatementSyntax OrElse TypeOf a Is CSS.DoStatementSyntax OrElse TypeOf a Is CSS.ForStatementSyntax OrElse TypeOf a Is CSS.ForEachStatementSyntax OrElse TypeOf a Is CSS.ForEachVariableStatementSyntax) Is node)
            End Function

            Public Overrides Function VisitDoStatement(node As CSS.DoStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim condition As ExpressionSyntax
                Dim loopAssignment As StatementSyntax = Nothing
                ' do { ... } while ((x = Next()) != null): the value is read after the body, just before the condition is checked
                ' (not when a continue would skip that read)
                If Not HasOwnContinue(node) AndAlso _nodesVisitor.TryHoistLoopCondition(node.Condition, loopAssignment, condition) Then
                Else
                    loopAssignment = Nothing
                    condition = DirectCast(node.Condition.Accept(_nodesVisitor), ExpressionSyntax)
                End If
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim stmt As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If loopAssignment IsNot Nothing Then
                    stmt = stmt.Add(loopAssignment)
                End If
                If openBraceLeadingTrivia.Any OrElse closingBraceTrailingTrivia.Any Then
                    Stop
                End If
                Dim doStmt As DoStatementSyntax = Factory.DoStatement(VB.SyntaxKind.SimpleDoStatement)
                Dim loopStmt As LoopStatementSyntax = Factory.LoopStatement(VB.SyntaxKind.LoopWhileStatement, Factory.WhileClause(condition).WithTrailingEol)
                Dim block As DoLoopBlockSyntax = Factory.DoLoopWhileBlock(doStmt, stmt, loopStmt)
                Return ReplaceOneStatementWithMarkedStatements(node, block)
            End Function

            Public Overrides Function VisitEmptyStatement(node As CSS.EmptyStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim leadingTrivia As SyntaxTriviaList = node.GetLeadingTrivia.ConvertTriviaList()
                Dim trailingTrivia As SyntaxTriviaList = node.GetTrailingTrivia.ConvertTriviaList()
                If Not leadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    leadingTrivia = New SyntaxTriviaList
                End If
                If Not trailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    trailingTrivia = New SyntaxTriviaList
                End If
                Return Factory.SingletonList(Of StatementSyntax)(Factory.EmptyStatement().With(leadingTrivia, trailingTrivia))
            End Function

            ''' <summary>
            ''' A statement that writes through a pointer or moves it (p[i] = v, *p = v, p++, p += n), written with the Marshal methods and IntPtr.Add.
            ''' </summary>
            Private Function TryConvertPointerStatement(node As CSS.ExpressionStatementSyntax) As StatementSyntax
                If Not ConvertsPointers(_semanticModel, node) Then
                    Return Nothing
                End If
                Dim expression As CSS.ExpressionSyntax = node.Expression
                Dim text As Func(Of CSS.ExpressionSyntax, String) = Function(e As CSS.ExpressionSyntax) e.Accept(_nodesVisitor).WithoutTrivia.ToString
                Dim step1 As CSS.ExpressionSyntax = Nothing
                Dim subtract As Boolean = False
                If expression.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression) Then
                    step1 = DirectCast(expression, CSS.PostfixUnaryExpressionSyntax).Operand
                    subtract = expression.IsKind(CS.SyntaxKind.PostDecrementExpression)
                ElseIf expression.IsKind(CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
                    step1 = DirectCast(expression, CSS.PrefixUnaryExpressionSyntax).Operand
                    subtract = expression.IsKind(CS.SyntaxKind.PreDecrementExpression)
                End If
                If step1 IsNot Nothing Then
                    Dim stepElement As PointerElement = ElementOfPointer(_semanticModel, step1)
                    If stepElement Is Nothing Then
                        Return Nothing
                    End If
                    Dim pointerName As String = text(step1)
                    Return Factory.ParseExecutableStatement($"{pointerName} = {MovedText(pointerName, "1", stepElement, subtract)}")
                End If
                Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(expression, CSS.AssignmentExpressionSyntax)
                If assignment Is Nothing OrElse Not assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression, CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression) Then
                    Return Nothing
                End If
                Dim right As String = text(assignment.Right)
                Dim left As CSS.ExpressionSyntax = assignment.Left
                Dim leftElement As PointerElement = ElementOfPointer(_semanticModel, left)
                If leftElement IsNot Nothing AndAlso TypeOf _semanticModel.GetTypeInfo(left).Type Is IPointerTypeSymbol Then
                    ' the pointer itself: p = q, p += n, p -= n
                    Dim target As String = text(left)
                    If assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                        Return Factory.ParseExecutableStatement($"{target} = {right}")
                    End If
                    Return Factory.ParseExecutableStatement($"{target} = {MovedText(target, right, leftElement, assignment.IsKind(CS.SyntaxKind.SubtractAssignmentExpression))}")
                End If
                Dim pointerText As String
                Dim indexText As String
                Dim element As PointerElement
                Dim access As CSS.ElementAccessExpressionSyntax = TryCast(left, CSS.ElementAccessExpressionSyntax)
                If access IsNot Nothing AndAlso access.ArgumentList.Arguments.Count = 1 Then
                    element = ElementOfPointer(_semanticModel, access.Expression)
                    pointerText = text(access.Expression)
                    indexText = text(access.ArgumentList.Arguments(0).Expression)
                ElseIf left.IsKind(CS.SyntaxKind.PointerIndirectionExpression) Then
                    element = ElementOfPointer(_semanticModel, DirectCast(left, CSS.PrefixUnaryExpressionSyntax).Operand)
                    pointerText = text(DirectCast(left, CSS.PrefixUnaryExpressionSyntax).Operand)
                    indexText = "0"
                Else
                    Return Nothing
                End If
                If element Is Nothing Then
                    Return Nothing
                End If
                Dim value As String = right
                If assignment.IsKind(CS.SyntaxKind.AddAssignmentExpression) Then
                    value = $"{ReadText(pointerText, indexText, element)} + ({right})"
                ElseIf assignment.IsKind(CS.SyntaxKind.SubtractAssignmentExpression) Then
                    value = $"{ReadText(pointerText, indexText, element)} - ({right})"
                End If
                Return Factory.ParseExecutableStatement(WriteText(pointerText, indexText, element, value))
            End Function

            ''' <summary>
            ''' The receiver of a member that is assigned (a[i].x = v, a[i].x += v, a[i].x++), when it is the ref returning indexer or property of a structure that can be assigned.
            ''' </summary>
            Private Function FindRefReceiver(target As CSS.ExpressionSyntax) As CSS.ExpressionSyntax
                Dim current As CSS.ExpressionSyntax = target
                Do While TypeOf current Is CSS.MemberAccessExpressionSyntax
                    Dim receiver As CSS.ExpressionSyntax = DirectCast(current, CSS.MemberAccessExpressionSyntax).Expression
                    Dim aliased As CSS.ExpressionSyntax = Nothing
                    ' what is returned stands for the receiver where it was written, a ref local keeps the text that it was given
                    Dim written As CSS.ExpressionSyntax = receiver
                    If TypeOf receiver Is CSS.IdentifierNameSyntax AndAlso _nodesVisitor._refLocalAliases.TryGetValue(_semanticModel.GetSymbolInfo(receiver).Symbol, aliased) Then
                        ' a ref local that stands for the indexer call
                        receiver = aliased
                    End If
                    Dim receiverSymbol As ISymbol = _semanticModel.GetSymbolInfo(receiver).Symbol
                    If TypeOf receiver Is CSS.IdentifierNameSyntax AndAlso receiverSymbol IsNot Nothing AndAlso _nodesVisitor._refLocalTexts.ContainsKey(receiverSymbol) Then
                        ' a ref local that stands for a handle or an element: a member of a structure in it is written by reading it, changing it and storing it
                        Dim aliasType As ITypeSymbol = _semanticModel.GetTypeInfo(receiver).Type
                        If aliasType IsNot Nothing AndAlso aliasType.IsValueType AndAlso aliasType.SpecialType = SpecialType.None Then
                            Return receiver
                        End If
                    End If
                    If TypeOf receiver Is CSS.InvocationExpressionSyntax AndAlso _nodesVisitor.IsRefHandleMethod(TryCast(receiverSymbol, IMethodSymbol)) Then
                        Dim handleType As ITypeSymbol = _semanticModel.GetTypeInfo(receiver).Type
                        If handleType IsNot Nothing AndAlso handleType.IsValueType AndAlso handleType.SpecialType = SpecialType.None AndAlso Not DirectCast(receiverSymbol, IMethodSymbol).ReturnsByRefReadonly Then
                            Return receiver
                        End If
                    End If
                    Dim symbol As IPropertySymbol = TryCast(receiverSymbol, IPropertySymbol)
                    Dim refMethod As IMethodSymbol = TryCast(receiverSymbol, IMethodSymbol)
                    If (symbol IsNot Nothing AndAlso symbol.ReturnsByRef AndAlso Not symbol.ReturnsByRefReadonly) OrElse (refMethod IsNot Nothing AndAlso refMethod.ReturnsByRef AndAlso Not refMethod.ReturnsByRefReadonly AndAlso TypeOf receiver Is CSS.InvocationExpressionSyntax) Then
                        Dim receiverType As ITypeSymbol = _semanticModel.GetTypeInfo(receiver).Type
                        If receiverType IsNot Nothing AndAlso receiverType.IsValueType AndAlso receiverType.SpecialType = SpecialType.None AndAlso (TypeOf receiver Is CSS.ElementAccessExpressionSyntax OrElse TypeOf receiver Is CSS.InvocationExpressionSyntax) Then
                            If refMethod IsNot Nothing Then
                                ' written back by the Sub that was made for the method, which there is only for a method that hands out one variable
                                Dim declaration As CSS.MethodDeclarationSyntax = refMethod.OriginalDefinition.DeclaringSyntaxReferences.Select(Function(r As SyntaxReference) TryCast(r.GetSyntax, CSS.MethodDeclarationSyntax)).FirstOrDefault(Function(m As CSS.MethodDeclarationSyntax) m IsNot Nothing)
                                If declaration Is Nothing OrElse NodesVisitor.GetRefReturnTarget(declaration) Is Nothing Then
                                    Return Nothing
                                End If
                            End If
                            ' evaluated twice, so it can't do anything
                            If Not TypeOf receiver Is CSS.InvocationExpressionSyntax AndAlso receiver.DescendantNodesAndSelf().Any(Function(n As Microsoft.CodeAnalysis.SyntaxNode) TypeOf n Is CSS.InvocationExpressionSyntax OrElse TypeOf n Is CSS.AssignmentExpressionSyntax OrElse TypeOf n Is CSS.ObjectCreationExpressionSyntax OrElse
                                                                                                                      n.IsKind(CS.SyntaxKind.PostIncrementExpression) OrElse n.IsKind(CS.SyntaxKind.PostDecrementExpression) OrElse n.IsKind(CS.SyntaxKind.PreIncrementExpression) OrElse n.IsKind(CS.SyntaxKind.PreDecrementExpression)) Then
                                Return Nothing
                            End If
                            Return written
                        End If
                    End If
                    current = receiver
                Loop
                Return Nothing
            End Function

            ''' <summary>
            ''' In a structure a lambda can't use the instance, so a statement that is a call (or the declaration of a local that a call gives) that changes a structure
            ''' of a ref indexer is written with a copy of the element that the call changes and that is stored again.
            ''' </summary>
            Private Function TryConvertRefElementCallInStructure(node As CSS.StatementSyntax, invocation As CSS.InvocationExpressionSyntax, declaredName As String, declaredType As ITypeSymbol) As List(Of StatementSyntax)
                If Not _nodesVisitor.IsRewriterOn(RewriterOptions.RefElementCall) OrElse Not _nodesVisitor.IsRewriterOn(RewriterOptions.RefHandles) OrElse
                   Not _nodesVisitor.IsRewriterOn(RewriterOptions.RefElementCallInStructure) Then
                    Return Nothing
                End If
                If Not TypeOf invocation.FirstAncestorOrSelf(Of CSS.TypeDeclarationSyntax)() Is CSS.StructDeclarationSyntax OrElse _semanticModel.GetEnclosingSymbol(invocation.SpanStart)?.IsStatic Then
                    Return Nothing
                End If
                Dim vbCall As InvocationExpressionSyntax = TryCast(invocation.Accept(_nodesVisitor), InvocationExpressionSyntax)
                Dim method As IMethodSymbol = Nothing
                Dim element As String = _nodesVisitor.RefElementCallElement(invocation, vbCall, True, method)
                If element Is Nothing Then
                    Return Nothing
                End If
                Dim callText As String = vbCall.WithoutTrivia.NormalizeWhitespace().ToString
                Dim receiverEnd As Integer = element.Length
                If Not callText.StartsWith(element, StringComparison.Ordinal) OrElse callText.Length <= receiverEnd OrElse callText(receiverEnd) <> "."c Then
                    Return Nothing
                End If
                Dim tempName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "refTemp", _nodesVisitor._usedIdentifiers)
                Dim callOnTemp As String = tempName & callText.Substring(receiverEnd)
                Dim statementText As String = callOnTemp
                If declaredName IsNot Nothing Then
                    statementText = $"Dim {declaredName}{If(declaredType Is Nothing, "", " As " & _nodesVisitor.ValueTypeText(declaredType))} = {callOnTemp}"
                End If
                Return New List(Of StatementSyntax) From {
                    Factory.ParseExecutableStatement($"Dim {tempName} = {element}{vbCrLf}").WithConvertedLeadingTriviaFrom(node).WithTrailingEol,
                    Factory.ParseExecutableStatement($"{statementText}{vbCrLf}").WithTrailingEol,
                    Factory.ParseExecutableStatement($"{element} = {tempName}{vbCrLf}").WithConvertedTrailingTriviaFrom(node).WithTrailingEol}
            End Function

            Private Function TryConvertAssignmentThroughRefReceiver(node As CSS.ExpressionStatementSyntax) As List(Of StatementSyntax)
                Dim target As CSS.ExpressionSyntax = Nothing
                Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(node.Expression, CSS.AssignmentExpressionSyntax)
                If assignment IsNot Nothing Then
                    target = assignment.Left
                ElseIf node.Expression.IsKind(CS.SyntaxKind.PostIncrementExpression) OrElse node.Expression.IsKind(CS.SyntaxKind.PostDecrementExpression) Then
                    target = DirectCast(node.Expression, CSS.PostfixUnaryExpressionSyntax).Operand
                ElseIf node.Expression.IsKind(CS.SyntaxKind.PreIncrementExpression) OrElse node.Expression.IsKind(CS.SyntaxKind.PreDecrementExpression) Then
                    target = DirectCast(node.Expression, CSS.PrefixUnaryExpressionSyntax).Operand
                End If
                If target Is Nothing OrElse Not TypeOf target Is CSS.MemberAccessExpressionSyntax Then
                    Return Nothing
                End If
                If Not _nodesVisitor.IsRewriterOn(RewriterOptions.RefHandles) Then
                    Return Nothing
                End If
                Dim receiver As CSS.ExpressionSyntax = Me.FindRefReceiver(target)
                If receiver Is Nothing Then
                    Return Nothing
                End If
                Dim receiverText As String = receiver.Accept(_nodesVisitor).WithoutTrivia.ToString
                ' a ref local that stands for a call is the call
                Dim receiverAlias As CSS.ExpressionSyntax = Nothing
                Dim resolvedReceiver As CSS.ExpressionSyntax = If(TypeOf receiver Is CSS.IdentifierNameSyntax AndAlso _nodesVisitor._refLocalAliases.TryGetValue(_semanticModel.GetSymbolInfo(receiver).Symbol, receiverAlias), receiverAlias, receiver)
                Dim converted As List(Of StatementSyntax) = Me.ConvertSingleExpression(node.Expression, node.GetLeadingTrivia, node.GetTrailingTrivia)
                If converted.Count <> 1 Then
                    Return Nothing
                End If
                Dim statementText As String = converted(0).WithoutTrivia.NormalizeWhitespace().ToString
                If Not statementText.StartsWith(receiverText, StringComparison.Ordinal) Then
                    Return Nothing
                End If
                Dim tempName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "refTemp", _nodesVisitor._usedIdentifiers)
                ' the arguments of a call that is written to are worked out once, as C# does
                Dim hoistedArguments As New List(Of StatementSyntax)
                Dim hoistedCall As ExpressionSyntax = Nothing
                If TypeOf receiver Is CSS.InvocationExpressionSyntax AndAlso Not _nodesVisitor.IsRefHandleMethod(TryCast(_semanticModel.GetSymbolInfo(receiver).Symbol, IMethodSymbol)) Then
                    Dim vbReceiverCall As InvocationExpressionSyntax = TryCast(receiver.Accept(_nodesVisitor), InvocationExpressionSyntax)
                    If vbReceiverCall IsNot Nothing AndAlso vbReceiverCall.ArgumentList IsNot Nothing Then
                        Dim newArguments As New List(Of ArgumentSyntax)
                        For Each argument As ArgumentSyntax In vbReceiverCall.ArgumentList.Arguments
                            Dim simple As SimpleArgumentSyntax = TryCast(argument, SimpleArgumentSyntax)
                            If simple IsNot Nothing AndAlso simple.NameColonEquals Is Nothing AndAlso Not (TypeOf simple.Expression Is IdentifierNameSyntax OrElse TypeOf simple.Expression Is LiteralExpressionSyntax) Then
                                Dim argumentName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "refArg", _nodesVisitor._usedIdentifiers)
                                hoistedArguments.Add(Factory.ParseExecutableStatement($"Dim {argumentName} = {simple.Expression.WithoutTrivia}{vbCrLf}").WithTrailingEol)
                                newArguments.Add(simple.WithExpression(Factory.IdentifierName(argumentName)))
                            Else
                                newArguments.Add(argument)
                            End If
                        Next
                        If hoistedArguments.Count > 0 Then
                            hoistedCall = vbReceiverCall.WithArgumentList(Factory.ArgumentList(Factory.SeparatedList(newArguments)))
                            Dim hoistedText As String = hoistedCall.WithoutTrivia.NormalizeWhitespace().ToString
                            statementText = hoistedText & statementText.Substring(receiverText.Length).Replace(receiverText, hoistedText)
                            receiverText = hoistedText
                        End If
                    End If
                End If
                If TypeOf resolvedReceiver Is CSS.InvocationExpressionSyntax AndAlso _nodesVisitor.IsRefHandleMethod(TryCast(_semanticModel.GetSymbolInfo(resolvedReceiver).Symbol, IMethodSymbol)) AndAlso receiverText.EndsWith(".Value", StringComparison.Ordinal) Then
                    ' the call is made once, the handle it gave reads the structure and stores it again
                    Dim handleName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "refHandle", _nodesVisitor._usedIdentifiers)
                    Return New List(Of StatementSyntax) From {
                        Factory.ParseExecutableStatement($"Dim {handleName} = {receiverText.Substring(0, receiverText.Length - ".Value".Length)}{vbCrLf}").WithConvertedLeadingTriviaFrom(node).WithTrailingEol,
                        Factory.ParseExecutableStatement($"Dim {tempName} = {handleName}.Value{vbCrLf}").WithTrailingEol,
                        Factory.ParseExecutableStatement($"{tempName}{statementText.Substring(receiverText.Length)}{vbCrLf}").WithTrailingEol,
                        Factory.ParseExecutableStatement($"{handleName}.Value = {tempName}{vbCrLf}").WithConvertedTrailingTriviaFrom(node).WithTrailingEol}
                End If
                Dim result As New List(Of StatementSyntax) From {
                    Factory.ParseExecutableStatement($"Dim {tempName} = {receiverText}{vbCrLf}").WithConvertedLeadingTriviaFrom(node).WithTrailingEol,
                    Factory.ParseExecutableStatement($"{tempName}{statementText.Substring(receiverText.Length)}{vbCrLf}").WithTrailingEol,
                    Nothing}
                Dim writeBack As StatementSyntax = Nothing
                If TypeOf resolvedReceiver Is CSS.InvocationExpressionSyntax Then
                    writeBack = _nodesVisitor.TryStoreIntoRefCall(receiver, If(hoistedCall, TryCast(receiver.Accept(_nodesVisitor), ExpressionSyntax)), "", tempName)
                    If writeBack Is Nothing Then
                        Return Nothing
                    End If
                Else
                    writeBack = Factory.ParseExecutableStatement($"{receiverText} = {tempName}{vbCrLf}")
                End If
                result(2) = writeBack.WithConvertedTrailingTriviaFrom(node).WithTrailingEol
                If hoistedArguments.Count > 0 Then
                    result(0) = result(0).WithoutLeadingTrivia
                    hoistedArguments(0) = hoistedArguments(0).WithConvertedLeadingTriviaFrom(node)
                    result.InsertRange(0, hoistedArguments)
                End If
                Return result
            End Function

            ''' <summary>a, a.b, this.a.b: reading it twice or assigning it first does nothing else</summary>
            Private Shared Function IsPlainMemberPath(target As CSS.ExpressionSyntax) As Boolean
                Do While TypeOf target Is CSS.MemberAccessExpressionSyntax AndAlso target.IsKind(CS.SyntaxKind.SimpleMemberAccessExpression)
                    target = DirectCast(target, CSS.MemberAccessExpressionSyntax).Expression
                Loop
                Return TypeOf target Is CSS.IdentifierNameSyntax OrElse TypeOf target Is CSS.ThisExpressionSyntax
            End Function

            Private Shared Function IsSimpleAssignmentTarget(target As CSS.ExpressionSyntax) As Boolean
                Return TypeOf target Is CSS.IdentifierNameSyntax OrElse (TypeOf target Is CSS.MemberAccessExpressionSyntax AndAlso TypeOf DirectCast(target, CSS.MemberAccessExpressionSyntax).Expression Is CSS.ThisExpressionSyntax)
            End Function

            Public Overrides Function VisitExpressionStatement(node As CSS.ExpressionStatementSyntax) As SyntaxList(Of StatementSyntax)
                ' this.button1.Click += new EventHandler(this.button1_Click) in InitializeComponent: the method has a Handles clause instead
                If _nodesVisitor.Wirings IsNot Nothing AndAlso _nodesVisitor.Wirings.IsHandledWiring(node) Then
                    Return New SyntaxList(Of StatementSyntax)
                End If
                Dim pointerStatement As StatementSyntax = Me.TryConvertPointerStatement(node)
                If pointerStatement IsNot Nothing Then
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.SingletonList(pointerStatement.WithConvertedLeadingTriviaFrom(node).WithTrailingEol))
                End If
                ' a?.b = c is parsed as a?.(b = c), it only assigns when a isn't Nothing
                Dim nullConditionalAccess As CSS.ConditionalAccessExpressionSyntax = TryCast(node.Expression, CSS.ConditionalAccessExpressionSyntax)
                Dim nullConditionalAssignment As CSS.AssignmentExpressionSyntax = TryCast(nullConditionalAccess?.WhenNotNull, CSS.AssignmentExpressionSyntax)
                If nullConditionalAccess IsNot Nothing AndAlso nullConditionalAssignment Is Nothing AndAlso
                   nullConditionalAccess.WhenNotNull.DescendantNodesAndSelf().OfType(Of CSS.AssignmentExpressionSyntax).Any(Function(a As CSS.AssignmentExpressionSyntax) a.Parent Is nullConditionalAccess.WhenNotNull OrElse a.Parent.IsKind(CS.SyntaxKind.ConditionalAccessExpression)) Then
                    ' a?.b?[i] = c, a chain with more than one ?
                    Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "null-conditional assignment", commentOutOriginalStatements:=True))
                End If
                Dim nullConditionalRaiseEvent As RaiseEventStatementSyntax = Nothing
                If nullConditionalAccess IsNot Nothing AndAlso _nodesVisitor.TryCreateNullConditionalRaiseEvent(nullConditionalAccess, nullConditionalRaiseEvent) Then
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.SingletonList(Of StatementSyntax)(nullConditionalRaiseEvent.WithConvertedLeadingTriviaFrom(node).WithTrailingEol))
                End If
                If nullConditionalAssignment IsNot Nothing Then
                    Dim guardedStatement As StatementSyntax = _nodesVisitor.TryConvertNullConditionalAssignment(nullConditionalAccess)
                    If guardedStatement Is Nothing Then
                        Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "null-conditional assignment", commentOutOriginalStatements:=True))
                    End If
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.SingletonList(guardedStatement.WithConvertedLeadingTriviaFrom(node).WithTrailingEol))
                End If
                ' if (c) a = b = x; has no place before it for the first assignment, both are written one after the other
                Dim chainOuter As CSS.AssignmentExpressionSyntax = TryCast(node.Expression, CSS.AssignmentExpressionSyntax)
                Dim chainInner As CSS.AssignmentExpressionSyntax = TryCast(chainOuter?.Right, CSS.AssignmentExpressionSyntax)
                If chainInner IsNot Nothing AndAlso chainOuter.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                    ' a = b = c = x: the targets from the left, and the value that is last
                    Dim chainTargets As New List(Of CSS.ExpressionSyntax) From {chainOuter.Left}
                    Dim chainValue As CSS.ExpressionSyntax = chainOuter.Right
                    Dim chainOk As Boolean = True
                    Do While TypeOf chainValue Is CSS.AssignmentExpressionSyntax
                        Dim link As CSS.AssignmentExpressionSyntax = DirectCast(chainValue, CSS.AssignmentExpressionSyntax)
                        If Not link.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                            chainOk = False
                            Exit Do
                        End If
                        chainTargets.Add(link.Left)
                        chainValue = link.Right
                    Loop
                    Dim embedded As Boolean = Not (TypeOf node.Parent Is CSS.BlockSyntax OrElse TypeOf node.Parent Is CSS.SwitchSectionSyntax OrElse TypeOf node.Parent Is CSS.GlobalStatementSyntax)
                    If chainOk AndAlso If(embedded,
                                          chainTargets.Count = 2 AndAlso chainTargets.All(AddressOf IsSimpleAssignmentTarget),
                                          _nodesVisitor.IsRewriterOn(RewriterOptions.ChainedPropertyAssignment) AndAlso chainTargets.All(AddressOf IsPlainMemberPath)) Then
                        Dim chainTexts As List(Of String) = chainTargets.Select(Function(t As CSS.ExpressionSyntax) t.Accept(_nodesVisitor).WithoutTrivia.ToString).ToList()
                        Dim chainStatements As New List(Of StatementSyntax)
                        Dim assignedText As String = chainValue.Accept(_nodesVisitor).WithoutTrivia.ToString
                        For position As Integer = chainTexts.Count - 1 To 0 Step -1
                            Dim chainStatement As StatementSyntax = Factory.ParseExecutableStatement($"{chainTexts(position)} = {assignedText}").WithTrailingEol
                            chainStatements.Add(If(position = chainTexts.Count - 1, chainStatement.WithConvertedLeadingTriviaFrom(node), chainStatement))
                            assignedText = chainTexts(position)
                        Next
                        Return ReplaceStatementsWithMarkedStatements(node, Factory.List(chainStatements))
                    End If
                End If
                Dim volatileAssignment As CSS.AssignmentExpressionSyntax = TryCast(node.Expression, CSS.AssignmentExpressionSyntax)
                If volatileAssignment IsNot Nothing Then
                    Dim volatileWrite As StatementSyntax = _nodesVisitor.TryConvertVolatileWrite(volatileAssignment)
                    If volatileWrite IsNot Nothing Then
                        Return ReplaceOneStatementWithMarkedStatements(node, volatileWrite.WithConvertedLeadingTriviaFrom(node).WithTrailingEol)
                    End If
                End If
                Dim refAssignment As CSS.AssignmentExpressionSyntax = TryCast(node.Expression, CSS.AssignmentExpressionSyntax)
                If refAssignment IsNot Nothing AndAlso refAssignment.IsKind(CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression) Then
                    ' a delegate variable, as opposed to an event, is combined with Delegate.Combine/Remove
                    Dim delegateSymbol As ISymbol = _semanticModel.GetSymbolInfo(refAssignment.Left).Symbol
                    Dim delegateType As ITypeSymbol = _semanticModel.GetTypeInfo(refAssignment.Left).Type
                    If delegateType IsNot Nothing AndAlso delegateType.TypeKind = TypeKind.Delegate AndAlso TypeOf delegateSymbol IsNot IEventSymbol AndAlso delegateSymbol IsNot Nothing Then
                        Dim delegateLeft As String = refAssignment.Left.Accept(_nodesVisitor).WithoutTrivia.ToString
                        Dim delegateRight As String = refAssignment.Right.Accept(_nodesVisitor).WithoutTrivia.ToString
                        Dim delegateTypeName As String = delegateType.ConvertToType.ToString.WithoutLeadingSystemDot
                        ' a value that is already the delegate type needs no cast, a lambda or method group does
                        Dim delegateOperand As String = If(SymbolEqualityComparer.Default.Equals(_semanticModel.GetTypeInfo(refAssignment.Right).Type, delegateType), delegateRight, $"CType({delegateRight}, {delegateTypeName})")
                        Dim combineMethod As String = If(refAssignment.IsKind(CS.SyntaxKind.AddAssignmentExpression), "Combine", "Remove")
                        Dim combineStatement As StatementSyntax = Factory.ParseExecutableStatement($"{delegateLeft} = CType([Delegate].{combineMethod}({delegateLeft}, {delegateOperand}), {delegateTypeName})")
                        Return ReplaceStatementsWithMarkedStatements(node, Factory.SingletonList(combineStatement.WithConvertedLeadingTriviaFrom(node).WithTrailingEol))
                    End If
                End If
                Dim repointed As List(Of StatementSyntax) = Me.TryRepointRefLocal(node)
                If repointed IsNot Nothing Then
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.List(repointed))
                End If
                If refAssignment IsNot Nothing Then
                    Dim assignedTarget As CSS.ExpressionSyntax = refAssignment.Left
                    Do While TypeOf assignedTarget Is CSS.ParenthesizedExpressionSyntax
                        assignedTarget = DirectCast(assignedTarget, CSS.ParenthesizedExpressionSyntax).Expression
                    Loop
                    Dim refConditional As CSS.ConditionalExpressionSyntax = TryCast(assignedTarget, CSS.ConditionalExpressionSyntax)
                    If refConditional IsNot Nothing AndAlso _nodesVisitor.IsRewriterOn(RewriterOptions.RefConditionalExpansion) AndAlso TypeOf refConditional.WhenTrue Is CSS.RefExpressionSyntax Then
                        If refAssignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression, CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression) AndAlso TypeOf refConditional.WhenFalse Is CSS.RefExpressionSyntax Then
                            ' the variable of the branch that is taken is assigned
                            Dim assignOperator As String = If(refAssignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression), "=", If(refAssignment.IsKind(CS.SyntaxKind.AddAssignmentExpression), "+=", "-="))
                            Dim assignedValue As String = refAssignment.Right.Accept(_nodesVisitor).WithoutTrivia.ToString
                            Dim whenTrueText As String = DirectCast(refConditional.WhenTrue, CSS.RefExpressionSyntax).Expression.Accept(_nodesVisitor).WithoutTrivia.ToString
                            Dim whenFalseText As String = DirectCast(refConditional.WhenFalse, CSS.RefExpressionSyntax).Expression.Accept(_nodesVisitor).WithoutTrivia.ToString
                            Dim ifBlock As StatementSyntax = Factory.ParseExecutableStatement($"If {refConditional.Condition.Accept(_nodesVisitor).WithoutTrivia.NormalizeWhitespace()} Then{vbCrLf}{whenTrueText} {assignOperator} {assignedValue}{vbCrLf}Else{vbCrLf}{whenFalseText} {assignOperator} {assignedValue}{vbCrLf}End If{vbCrLf}")
                            Return ReplaceStatementsWithMarkedStatements(node, Factory.SingletonList(ifBlock.WithConvertedLeadingTriviaFrom(node).WithTrailingEol))
                        End If
                        Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "Ref conditional", commentOutOriginalStatements:=True))
                    End If
                End If
                Dim callInStructure As CSS.InvocationExpressionSyntax = TryCast(node.Expression, CSS.InvocationExpressionSyntax)
                If callInStructure IsNot Nothing Then
                    Dim viaCopy As List(Of StatementSyntax) = Me.TryConvertRefElementCallInStructure(node, callInStructure, Nothing, Nothing)
                    If viaCopy IsNot Nothing Then
                        Return ReplaceStatementsWithMarkedStatements(node, Factory.List(viaCopy))
                    End If
                End If
                ' segs[i].field = x where the indexer hands out a reference to a structure: VB can't assign to a field of the value of a property
                Dim throughRef As List(Of StatementSyntax) = Me.TryConvertAssignmentThroughRefReceiver(node)
                If throughRef IsNot Nothing Then
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.List(throughRef))
                End If
                Dim statementList As List(Of StatementSyntax) = Me.ConvertSingleExpression(node.Expression,
                                                                                           node.GetLeadingTrivia,
                                                                                           node.GetTrailingTrivia)
                Return ReplaceStatementsWithMarkedStatements(node, statementList)
            End Function

            Public Overrides Function VisitFixedStatement(node As CSS.FixedStatementSyntax) As SyntaxList(Of StatementSyntax)
                Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "C# Fixed is not support by VB", commentOutOriginalStatements:=True))
            End Function

            Private Function IsNameOfModuleMemberInScope(node As SyntaxNode, name As String) As Boolean
                Dim namespaces As New List(Of INamespaceSymbol)
                For Each usingDirective As CSS.UsingDirectiveSyntax In node.SyntaxTree.GetRoot().DescendantNodes().OfType(Of CSS.UsingDirectiveSyntax)
                    If usingDirective.Alias IsNot Nothing OrElse usingDirective.StaticKeyword.IsKind(CS.SyntaxKind.StaticKeyword) OrElse usingDirective.Name Is Nothing Then
                        Continue For
                    End If
                    Dim importedNamespace As INamespaceSymbol = TryCast(_semanticModel.GetSymbolInfo(usingDirective.Name).Symbol, INamespaceSymbol)
                    If importedNamespace IsNot Nothing Then
                        namespaces.Add(importedNamespace)
                    End If
                Next
                Dim current As INamespaceSymbol = _semanticModel.GetEnclosingSymbol(node.SpanStart)?.ContainingNamespace
                While current IsNot Nothing AndAlso Not current.IsGlobalNamespace
                    namespaces.Add(current)
                    current = current.ContainingNamespace
                End While
                Return namespaces.Any(Function(n As INamespaceSymbol) n.GetTypeMembers().Any(Function(t As INamedTypeSymbol) t.IsStatic AndAlso t.TypeKind = TypeKind.Class AndAlso
                    t.GetMembers().Any(Function(m As ISymbol) (m.Kind = SymbolKind.Field OrElse m.Kind = SymbolKind.Property) AndAlso m.IsStatic AndAlso String.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))))
            End Function

            Private Shared ReadOnly VisualBasicRuntimeFunctionNames As HashSet(Of String) = CreateVisualBasicRuntimeFunctionNames()

            Private Shared Function CreateVisualBasicRuntimeFunctionNames() As HashSet(Of String)
                Dim names As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                For Each t As Type In GetType(Microsoft.VisualBasic.Strings).Assembly.GetExportedTypes()
                    If t.Namespace = "Microsoft.VisualBasic" AndAlso t.IsDefined(GetType(Microsoft.VisualBasic.CompilerServices.StandardModuleAttribute), False) Then
                        For Each m As Reflection.MethodInfo In t.GetMethods(Reflection.BindingFlags.Public Or Reflection.BindingFlags.Static)
                            names.Add(m.Name)
                        Next
                    End If
                Next
                Return names
            End Function

            Public Overrides Function VisitForEachStatement(node As CSS.ForEachStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim variableDeclarator As VariableDeclaratorSyntax
                Dim asClause As SimpleAsClauseSyntax = Nothing
                Dim forEachVariableToken As SyntaxToken = _nodesVisitor.GenerateSafeVbToken(node.Identifier, node)
                If node.Type.IsVar Then
                    Dim variableITypeSymbol As (_Error As Boolean, _ITypeSymbol As ITypeSymbol) = node.Expression.DetermineType(_semanticModel)
                    If variableITypeSymbol._Error = False Then
                        Dim type As TypeSyntax = variableITypeSymbol._ITypeSymbol.ConvertITypeSymbolToType
                        Select Case True
                            Case TypeOf type Is ArrayTypeSyntax
                                Dim arrayType As ArrayTypeSyntax = CType(type, ArrayTypeSyntax)
                                If arrayType.RankSpecifiers.Count > 1 Then
                                    ' a jagged array yields its inner arrays
                                    type = Factory.ArrayType(arrayType.ElementType, Factory.List(arrayType.RankSpecifiers.Skip(1)))
                                Else
                                    type = arrayType.ElementType
                                End If
                            Case TypeOf type Is GenericNameSyntax
                                Dim genericName As GenericNameSyntax = CType(type, GenericNameSyntax)
                                Select Case genericName.TypeArgumentList.Arguments.Count
                                    Case 1
                                        type = genericName.TypeArgumentList.Arguments(0)
                                    Case 2
                                        type = Factory.ParseTypeName($"KeyValuePair(Of {genericName.TypeArgumentList.Arguments(0)},{genericName.TypeArgumentList.Arguments(1)})")
                                    Case Else
                                        Stop
                                End Select
                        End Select

                        asClause = If(type IsNot Nothing, Factory.SimpleAsClause(type), Nothing)
                    End If
                Else
                    Dim vbType As TypeSyntax
                    If node.Type.IsKind(CS.SyntaxKind.IdentifierName) Then
                        vbType = Factory.IdentifierName(_nodesVisitor.GenerateSafeVbToken(DirectCast(node.Type, CSS.IdentifierNameSyntax).Identifier,
                            node,
                            isQualifiedName:=False,
                            isTypeName:=True)
                                                                           )
                    Else
                        vbType = DirectCast(node.Type.Accept(_nodesVisitor), TypeSyntax)
                    End If
                    asClause = Factory.SimpleAsClause(vbType)
                End If
                If _nodesVisitor.InferIsOn AndAlso node.AwaitKeyword.IsKind(CS.SyntaxKind.None) Then
                    ' VB takes the type of the loop variable from the elements, as C# does for var
                    If node.Type.IsVar Then
                        asClause = Nothing
                    Else
                        Dim elementType As ITypeSymbol = CS.CSharpExtensions.GetForEachStatementInfo(_semanticModel, node).ElementType
                        If elementType IsNot Nothing AndAlso SymbolEqualityComparer.Default.Equals(elementType, _semanticModel.GetTypeInfo(node.Type).Type) Then
                            asClause = Nothing
                        End If
                    End If
                End If
                If asClause Is Nothing Then
                    ' without a type VB uses what the name stands for when it is known, a method or a field of the type is, the loop needs its own variable
                    Dim loopLocal As ILocalSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), ILocalSymbol)
                    Dim loopElementType As ITypeSymbol = CS.CSharpExtensions.GetForEachStatementInfo(_semanticModel, node).ElementType
                    If loopLocal?.ContainingType IsNot Nothing AndAlso loopElementType IsNot Nothing AndAlso
                       loopLocal.ContainingType.GetMembers().Any(Function(m As ISymbol) Not m.IsImplicitlyDeclared AndAlso m.Kind <> SymbolKind.NamedType AndAlso (String.Equals(m.Name, loopLocal.Name, StringComparison.OrdinalIgnoreCase) OrElse (TypeOf m Is IPropertySymbol AndAlso DirectCast(m, IPropertySymbol).IsIndexer AndAlso String.Equals(m.MetadataName, loopLocal.Name, StringComparison.OrdinalIgnoreCase)))) Then
                        asClause = Factory.SimpleAsClause(loopElementType.ConvertToType)
                    ElseIf loopLocal IsNot Nothing AndAlso loopElementType IsNot Nothing AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso
                           _semanticModel.LookupSymbols(node.SpanStart).Any(Function(m As ISymbol) (m.Kind = SymbolKind.Field OrElse m.Kind = SymbolKind.Property OrElse m.Kind = SymbolKind.Local OrElse m.Kind = SymbolKind.Parameter) AndAlso String.Equals(m.Name, forEachVariableToken.ValueText, StringComparison.OrdinalIgnoreCase)) Then
                        ' a field that is imported (using static) or inherited and has the name apart from its case would be the loop variable of VB
                        asClause = Factory.SimpleAsClause(loopElementType.ConvertToType)
                    ElseIf loopLocal IsNot Nothing AndAlso loopElementType IsNot Nothing AndAlso VisualBasicRuntimeFunctionNames.Contains(forEachVariableToken.ValueText) Then
                        ' a function of the Visual Basic runtime (Space, Len, Left...) is found by its simple name, so VB would use it as the loop variable
                        asClause = Factory.SimpleAsClause(loopElementType.ConvertToType)
                    ElseIf loopLocal IsNot Nothing AndAlso loopElementType IsNot Nothing AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso Me.IsNameOfModuleMemberInScope(node, forEachVariableToken.ValueText) Then
                        ' the members of a module (a static class) of a namespace that is in use are found by their simple name in VB
                        asClause = Factory.SimpleAsClause(loopElementType.ConvertToType)
                    End If
                End If
                variableDeclarator = Factory.VariableDeclarator(Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(forEachVariableToken).WithTrailingTrivia(SpaceTrivia)),
                                                                  asClause,
                                                                  initializer:=Nothing)

                Dim expression As ExpressionSyntax = DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithConvertedTrailingTriviaFrom(node.CloseParenToken)
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim innerStatements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If openBraceLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    Stop
                End If
                If node.AwaitKeyword.IsKind(CS.SyntaxKind.None) Then

                    Dim forEachStatement As ForEachStatementSyntax = Factory.ForEachStatement(variableDeclarator, expression).WithTrailingEol
                    Dim block As ForEachBlockSyntax = Factory.ForEachBlock(forEachStatement.WithConvertedLeadingTriviaFrom(node.ForEachKeyword),
                                                                           innerStatements,
                                                                           Factory.NextStatement().WithLeadingTrivia(closingBraceTrailingTrivia).WithTrailingEol())
                    Return ReplaceOneStatementWithMarkedStatements(node, block)
                End If
                Dim messageEnumerator As SyntaxToken = Factory.Identifier(_nodesVisitor.GetUniqueVariableNameInScope(node, "messageEnumerator", _nodesVisitor._usedIdentifiers))
                Dim cancelExpression As ExpressionSyntax = Factory.ParseExpression("Threading.CancellationToken.None")
                Dim methodStatement As CSS.MethodDeclarationSyntax = node.Parent.GetAncestor(Of CSS.MethodDeclarationSyntax)
                If methodStatement IsNot Nothing Then
                    Dim methodAttributes As SyntaxList(Of CSS.AttributeListSyntax) = methodStatement.AttributeLists
                    If methodAttributes.Any Then
                        Dim needCancelToken As Boolean = False
                        For Each methodAttribute As CSS.AttributeListSyntax In methodAttributes
                            If methodAttribute.Attributes.Count > 0 Then
                                If TypeOf methodAttribute.Attributes(0).Name Is CSS.QualifiedNameSyntax Then
                                    Dim qualifiedName As CSS.QualifiedNameSyntax = CType(methodAttribute.Attributes(0).Name, CSS.QualifiedNameSyntax)
                                    If qualifiedName.Right.Identifier.ValueText.EndsWith("EnumeratorCancellationAttribute", StringComparison.OrdinalIgnoreCase) Then
                                        needCancelToken = True
                                        Exit For
                                    End If
                                ElseIf TypeOf methodAttribute.Attributes(0).Name Is CSS.IdentifierNameSyntax Then
                                    Dim identifierName As CSS.IdentifierNameSyntax = CType(methodAttribute.Attributes(0).Name, CSS.IdentifierNameSyntax)
                                    If identifierName.Identifier.ValueText.EndsWith("EnumeratorCancellationAttribute", StringComparison.OrdinalIgnoreCase) Then
                                        needCancelToken = True
                                        Exit For
                                    End If
                                End If
                            End If
                        Next
                        If needCancelToken Then
                            For Each parameter As CSS.ParameterSyntax In methodStatement.ParameterList.Parameters
                                If parameter.Type.ToString.EndsWith("CancellationToken", StringComparison.Ordinal) Then
                                    cancelExpression = Factory.ParseExpression(parameter.Identifier.ValueText)
                                    Exit For
                                End If
                            Next
                        End If
                    End If
                End If
                Dim memberAccessExpression As ExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression,
                                                                                                  expression.WithoutTrailingTrivia,
                                                                                                  DotToken,
                                                                                                  Factory.IdentifierName("GetAsyncEnumerator"))
                Dim argumentList As ArgumentListSyntax = Factory.ArgumentList(Factory.SingletonSeparatedList(Of ArgumentSyntax)(Factory.SimpleArgument(cancelExpression)))
                ' WithCancellation and ConfigureAwait already hold the token, their GetAsyncEnumerator takes nothing
                If _semanticModel.GetTypeInfo(node.Expression).Type?.Name = "ConfiguredCancelableAsyncEnumerable" Then
                    argumentList = Factory.ArgumentList()
                End If
                Dim invocationExpression As InvocationExpressionSyntax = Factory.InvocationExpression(memberAccessExpression, argumentList)
                Dim initializer As EqualsValueSyntax = Factory.EqualsValue(invocationExpression)
                Dim asyncBlock As New List(Of StatementSyntax) From {
                    FactoryDimStatement(messageEnumerator, asClause:=Nothing, initializer)
                }
                '    Try
                '    {
                Dim tryStatement As TryStatementSyntax = Factory.TryStatement()
                '        While (await messageEnumerator.MoveNextAsync())
                '        {
                Dim moveNextExpression As ExpressionSyntax = Factory.QualifiedName(Factory.IdentifierName(messageEnumerator),
                                                                                     DotToken,
                                                                                     Factory.IdentifierName("MoveNextAsync"))
                Dim whileStatement As WhileStatementSyntax = Factory.WhileStatement(Factory.AwaitExpression(moveNextExpression))
                '            var message = messageEnumerator.Current;
                Dim whileStatements As New List(Of StatementSyntax) From {
                    FactoryDimStatement(forEachVariableToken,
                                   asClause:=Nothing,
                                   Factory.EqualsValue(Factory.QualifiedName(Factory.IdentifierName(messageEnumerator),
                                                       DotToken,
                                                       Factory.IdentifierName("Current"))
                                                       )
                                  )
                }
                whileStatements.AddRange(innerStatements)

                '    Finally
                '    {
                '        If (messageEnumerator!= null) Then
                Dim condition As ExpressionSyntax = Factory.IsNotExpression(Factory.IdentifierName(messageEnumerator),
                                                                              NothingExpression)
                Dim ifStatement As IfStatementSyntax = Factory.IfStatement(IfKeyword, condition, ThenKeyword)
                '                                {
                '            await messageEnumerator.DisposeAsync();
                Dim disposeAsyncExpression As ExpressionSyntax = Factory.QualifiedName(Factory.IdentifierName(messageEnumerator),
                                                                                         DotToken,
                                                                                         Factory.IdentifierName("DisposeAsync"))
                Dim awaitStatement As StatementSyntax = Factory.ExpressionStatement(Factory.AwaitExpression(disposeAsyncExpression))
                '        }
                '    }
                Dim finallyStatements As SyntaxList(Of StatementSyntax) =
                    Factory.SingletonList(Of StatementSyntax)(Factory.MultiLineIfBlock(ifStatement,
                                                                                           Factory.SingletonList(awaitStatement),
                                                                                           elseBlock:=Nothing,
                                                                                           elseIfBlocks:=Nothing))
                If _semanticModel.GetTypeInfo(node.Expression).Type?.Name = "ConfiguredCancelableAsyncEnumerable" Then
                    ' its enumerator is a structure, there is nothing to compare with Nothing
                    finallyStatements = Factory.SingletonList(awaitStatement)
                End If
                Dim finallyBlock As FinallyBlockSyntax = Factory.FinallyBlock(finallyStatements)
                Dim whileBlock As WhileBlockSyntax = Factory.WhileBlock(whileStatement, Factory.List(whileStatements))
                Dim tryBlock As TryBlockSyntax = Factory.TryBlock(tryStatement,
                                                                    Factory.SingletonList(Of StatementSyntax)(whileBlock),
                                                                    catchBlocks:=Nothing,
                                                                    finallyBlock,
                                                                    Factory.EndTryStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), TryKeyword)).WithTrailingEol
                If Me.CanMoveFinally(node, tryBlock) Then
                    ' VB does not allow Await in a Finally
                    asyncBlock.AddRange(Me.MoveAwaitOutOfFinally(node, tryBlock))
                Else
                    asyncBlock.Add(tryBlock)
                End If
                Return ReplaceStatementsWithMarkedStatements(node,
                                                             Factory.List(asyncBlock))
            End Function

            Public Overrides Function VisitForEachVariableStatement(node As CSS.ForEachVariableStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim tupleExpression As CSS.TupleExpressionSyntax = TryCast(node.Variable, CSS.TupleExpressionSyntax)
                If tupleExpression IsNot Nothing Then
                    Dim forEachVariableToken As SyntaxToken = Factory.Identifier("tempTuple")
                    Dim variableIdentifier As IdentifierNameSyntax = Factory.IdentifierName(forEachVariableToken)

                    Dim nodes As New List(Of TupleElementSyntax)
                    Dim declarators As SeparatedSyntaxList(Of VariableDeclaratorSyntax)
                    Dim identifier As IdentifierNameSyntax
                    For Each e As IndexClass(Of CSS.ArgumentSyntax) In tupleExpression.Arguments.WithIndex
                        Dim arg As CSS.ArgumentSyntax = e.Value
                        If TypeOf arg.Expression Is CSS.DeclarationExpressionSyntax Then
                            Dim declarationExpression As CSS.DeclarationExpressionSyntax = CType(arg.Expression, CSS.DeclarationExpressionSyntax)
                            Dim typeName As TypeSyntax = CType(declarationExpression.Type.Accept(_nodesVisitor), TypeSyntax)
                            identifier = CType(declarationExpression.Designation.Accept(_nodesVisitor), IdentifierNameSyntax)
                            nodes.Add(Factory.NamedTupleElement(identifier.Identifier, Factory.SimpleAsClause(typeName)))
                            Dim expr As ExpressionSyntax = Factory.SimpleMemberAccessExpression(variableIdentifier, DotToken, identifier)
                            Dim initializer As EqualsValueSyntax = Factory.EqualsValue(expr)
                            Dim elementDeclarator As VariableDeclaratorSyntax = Factory.VariableDeclarator(Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(identifier.Identifier)),
                                                                                                           If(_nodesVisitor.InferIsOn, Nothing, Factory.SimpleAsClause(typeName)),
                                                                                                           initializer)
                            declarators = declarators.Add(elementDeclarator)
                        Else
                            identifier = Factory.IdentifierName($"_{e.Index + 1}")
                            nodes.Add(Factory.NamedTupleElement(identifier.Identifier, Factory.SimpleAsClause(PredefinedTypeObject)))
                        End If
                    Next
                    Dim nodeStatementList As List(Of (Integer, StatementSyntax)) = node.GetStatementsForNode(VB.SyntaxKind.LocalDeclarationStatement)
                    For Each nodeStatement As (Integer, StatementSyntax) In nodeStatementList
                        RemoveMarkedStatement(node, nodeStatement.Item2)
                    Next

                    Dim forEachVariable As TupleTypeSyntax = Factory.TupleType(Factory.SeparatedList(nodes))
                    Dim variableDeclarator As VariableDeclaratorSyntax = Factory.VariableDeclarator(Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(forEachVariableToken).WithTrailingTrivia(SpaceTrivia)),
                                                                                                    Factory.SimpleAsClause(forEachVariable),
                                                                                                    initializer:=Nothing)
                    Dim forEachStatement As ForEachStatementSyntax = Factory.ForEachStatement(variableDeclarator,
                                                                                              CType(node.Expression.Accept(_nodesVisitor), ExpressionSyntax)).WithTrailingEol
                    Dim openBraceLeadingTrivia As New SyntaxTriviaList
                    Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                    Dim innerStatements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)

                    Dim tupleDimStatement As StatementSyntax = Factory.LocalDeclarationStatement(DimModifier, declarators).WithTrailingEol
                    innerStatements = innerStatements.Insert(0, tupleDimStatement)
                    Dim block As ForEachBlockSyntax = Factory.ForEachBlock(forEachStatement.WithConvertedLeadingTriviaFrom(node.ForEachKeyword),
                                                                           innerStatements,
                                                                           Factory.NextStatement().WithLeadingTrivia(closingBraceTrailingTrivia).WithTrailingEol())
                    Return ReplaceOneStatementWithMarkedStatements(node, block)
                End If

                Dim declaration As CSS.DeclarationExpressionSyntax = TryCast(node.Variable, CSS.DeclarationExpressionSyntax)
                Dim designation As CSS.ParenthesizedVariableDesignationSyntax = TryCast(declaration?.Designation, CSS.ParenthesizedVariableDesignationSyntax)
                If designation IsNot Nothing AndAlso designation.Variables.All(Function(v As CSS.VariableDesignationSyntax) TypeOf v Is CSS.SingleVariableDesignationSyntax OrElse TypeOf v Is CSS.DiscardDesignationSyntax OrElse
                       (TypeOf v Is CSS.ParenthesizedVariableDesignationSyntax AndAlso CS.CSharpExtensions.GetForEachStatementInfo(_semanticModel, node).ElementType IsNot Nothing)) Then
                    ' foreach (var (a, b) in items): the element is deconstructed at the start of every iteration
                    Dim elementType As ITypeSymbol = CS.CSharpExtensions.GetForEachStatementInfo(_semanticModel, node).ElementType
                    ' a type that could not be resolved (a reference is missing) is taken as a tuple, which is what the code usually has
                    Dim isTuple As Boolean = elementType Is Nothing OrElse elementType.IsTupleType
                    Dim tempName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "tempTuple", _nodesVisitor._usedIdentifiers)
                    Dim tempIdentifier As IdentifierNameSyntax = Factory.IdentifierName(tempName)
                    Dim deconstruction As New List(Of StatementSyntax)
                    Dim deconstructArguments As New List(Of ArgumentSyntax)
                    ' a part that is deconstructed again, (key, (a, b)): its variables are taken from a variable that holds the part
                    Dim nestedParts As New List(Of (Designation As CSS.VariableDesignationSyntax, Name As String, PartType As ITypeSymbol))
                    For Each e As IndexClass(Of CSS.VariableDesignationSyntax) In designation.Variables.WithIndex
                        Dim singleVariable As CSS.SingleVariableDesignationSyntax = TryCast(e.Value, CSS.SingleVariableDesignationSyntax)
                        Dim nestedDesignation As CSS.ParenthesizedVariableDesignationSyntax = TryCast(e.Value, CSS.ParenthesizedVariableDesignationSyntax)
                        If singleVariable Is Nothing AndAlso nestedDesignation Is Nothing AndAlso isTuple Then
                            Continue For
                        End If
                        Dim variableName As SyntaxToken
                        Dim variableType As TypeSyntax
                        If nestedDesignation IsNot Nothing Then
                            Dim partType As ITypeSymbol = Nothing
                            If isTuple Then
                                If elementType.IsTupleType AndAlso e.Index < DirectCast(elementType, INamedTypeSymbol).TupleElements.Length Then
                                    partType = DirectCast(elementType, INamedTypeSymbol).TupleElements(e.Index).Type
                                End If
                            Else
                                Dim partMethod As IMethodSymbol = elementType.GetMembers("Deconstruct").OfType(Of IMethodSymbol).FirstOrDefault(Function(m As IMethodSymbol) m.Parameters.Length = designation.Variables.Count)
                                partType = partMethod?.Parameters(e.Index).Type
                            End If
                            variableName = Factory.Identifier(_nodesVisitor.GetUniqueVariableNameInScope(node, "tempPart", _nodesVisitor._usedIdentifiers))
                            variableType = If(partType Is Nothing, Nothing, partType.ConvertToType())
                            nestedParts.Add((nestedDesignation, variableName.ValueText, partType))
                        ElseIf singleVariable IsNot Nothing Then
                            variableName = _nodesVisitor.GenerateSafeVbToken(singleVariable.Identifier, node)
                            Dim local As ILocalSymbol = TryCast(_semanticModel.GetDeclaredSymbol(singleVariable), ILocalSymbol)
                            variableType = If(local Is Nothing, Nothing, local.Type.ConvertToType())
                        Else
                            variableName = Factory.Identifier(_nodesVisitor.GetUniqueVariableNameInScope(node, "discard", _nodesVisitor._usedIdentifiers))
                            variableType = Nothing
                            ' the type of the Deconstruct parameter that the discard stands for
                            Dim deconstructMethod As IMethodSymbol = elementType.GetMembers("Deconstruct").OfType(Of IMethodSymbol).FirstOrDefault(Function(m As IMethodSymbol) m.Parameters.Length = designation.Variables.Count)
                            If deconstructMethod IsNot Nothing Then
                                variableType = deconstructMethod.Parameters(e.Index).Type.ConvertToType()
                            End If
                        End If
                        If isTuple Then
                            deconstruction.Add(FactoryDimStatement(variableName,
                                                                   If(variableType Is Nothing, Nothing, Factory.SimpleAsClause(variableType)),
                                                                   Factory.EqualsValue(Factory.SimpleMemberAccessExpression(tempIdentifier, DotToken, Factory.IdentifierName($"Item{e.Index + 1}")))).WithTrailingEol)
                        Else
                            deconstruction.Add(FactoryDimStatement(variableName,
                                                                   If(variableType Is Nothing, Nothing, Factory.SimpleAsClause(variableType)),
                                                                   initializer:=Nothing).WithTrailingEol)
                            deconstructArguments.Add(Factory.SimpleArgument(Factory.IdentifierName(variableName)))
                        End If
                    Next
                    If Not isTuple Then
                        ' The Deconstruct method fills the variables through its out parameters
                        deconstruction.Add(Factory.CallStatement(Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(tempIdentifier, DotToken, Factory.IdentifierName("Deconstruct")),
                                                                                              Factory.ArgumentList(Factory.SeparatedList(deconstructArguments)))).WithTrailingEol)
                    End If
                    For Each nestedPart As (Designation As CSS.VariableDesignationSyntax, Name As String, PartType As ITypeSymbol) In nestedParts
                        If nestedPart.PartType IsNot Nothing Then
                            Dim nestedStatements As New SyntaxList(Of StatementSyntax)
                            _nodesVisitor.AddDesignationItems(node, nestedPart.Designation, nestedPart.Name, nestedPart.PartType, nestedStatements)
                            deconstruction.AddRange(nestedStatements)
                        End If
                    Next
                    Dim eachStatement As ForEachStatementSyntax = Factory.ForEachStatement(Factory.IdentifierName(tempName),
                                                                                           CType(node.Expression.Accept(_nodesVisitor), ExpressionSyntax)).WithTrailingEol
                    Dim bodyLeadingTrivia As New SyntaxTriviaList
                    Dim bodyTrailingTrivia As New SyntaxTriviaList
                    Dim body As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, bodyLeadingTrivia, bodyTrailingTrivia)
                    body = body.InsertRange(0, deconstruction)
                    Dim eachBlock As ForEachBlockSyntax = Factory.ForEachBlock(eachStatement.WithConvertedLeadingTriviaFrom(node.ForEachKeyword),
                                                                               body,
                                                                               Factory.NextStatement().WithLeadingTrivia(bodyTrailingTrivia).WithTrailingEol())
                    Return ReplaceOneStatementWithMarkedStatements(node, eachBlock)
                End If

                Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node,
                                                                                                 "For Each Variable statement",
                                                                                                 commentOutOriginalStatements:=True))
            End Function

            Public Overrides Function VisitForStatement(node As CSS.ForStatementSyntax) As SyntaxList(Of StatementSyntax)
                '   ForStatement -> ForNextStatement when for-loop is simple

                ' only the following forms of the for-statement are allowed:
                ' for (TypeReference name = start; name < oneAfterEnd; name += step)
                ' for (name = start; name < oneAfterEnd; name += step)
                ' for (TypeReference name = start; name <= end; name += step)
                ' for (name = start; name <= end; name += step)
                ' for (TypeReference name = start; name > oneAfterEnd; name -= step)
                ' for (name = start; name > oneAfterEnd; name -= step)
                ' for (TypeReference name = start; name >= end; name -= step)
                ' for (name = start; name >= end; name -= step)
                Dim block As StatementSyntax = Nothing

                ' check if the form Is valid And collect TypeReference, name, start, end And step
                Dim hasVariable As Boolean = False
                If Me.ConvertForToSimpleForNext(node, block, hasVariable) Then
                    Return ReplaceOneStatementWithMarkedStatements(node, block)
                Else
                    ' The variables of the for become locals of the enclosing block, which VB does not allow to share a name with
                    ' a local in any block inside of it, as the other for loops have
                    Dim savedEntries As New List(Of KeyValuePair(Of String, SymbolTableEntry))
                    If node.Declaration IsNot Nothing Then
                        Dim declaredNames As HashSet(Of String) = node.Declaration.Variables.Select(Function(v As CSS.VariableDeclaratorSyntax) v.Identifier.ValueText).ToHashSet(StringComparer.OrdinalIgnoreCase)
                        Dim scope As SyntaxNode = If(node.FirstAncestorOrSelf(Of CSS.MemberDeclarationSyntax)(), node.SyntaxTree.GetRoot())
                        For Each variable As CSS.VariableDeclaratorSyntax In node.Declaration.Variables
                            Dim name As String = variable.Identifier.ValueText
                            Dim isShared As Boolean = scope.DescendantNodes().Any(
                                Function(other As SyntaxNode) As Boolean
                                    If other Is variable OrElse node.Declaration.Contains(other) Then
                                        Return False
                                    End If
                                    Select Case True
                                        Case TypeOf other Is CSS.VariableDeclaratorSyntax
                                            Return String.Equals(DirectCast(other, CSS.VariableDeclaratorSyntax).Identifier.ValueText, name, StringComparison.OrdinalIgnoreCase) AndAlso Not TypeOf other.Parent?.Parent Is CSS.FieldDeclarationSyntax
                                        Case TypeOf other Is CSS.ForEachStatementSyntax
                                            Return String.Equals(DirectCast(other, CSS.ForEachStatementSyntax).Identifier.ValueText, name, StringComparison.OrdinalIgnoreCase)
                                        Case TypeOf other Is CSS.SingleVariableDesignationSyntax
                                            Return String.Equals(DirectCast(other, CSS.SingleVariableDesignationSyntax).Identifier.ValueText, name, StringComparison.OrdinalIgnoreCase)
                                    End Select
                                    Return False
                                End Function)
                            If isShared Then
                                Dim identifiersInScope As HashSet(Of String) = scope.DescendantTokens().Where(Function(t As SyntaxToken) t.IsKind(CS.SyntaxKind.IdentifierToken)).Select(Function(t As SyntaxToken) t.ValueText).ToHashSet(StringComparer.OrdinalIgnoreCase)
                                Dim suffix As Integer = 1
                                Do While identifiersInScope.Contains(name & suffix) OrElse _nodesVisitor._usedIdentifiers.Keys.Any(Function(k As String) String.Equals(k, name & suffix, StringComparison.OrdinalIgnoreCase)) OrElse
                                         _nodesVisitor._usedIdentifiers.Values.Any(Function(e As SymbolTableEntry) String.Equals(e.Name, name & suffix, StringComparison.OrdinalIgnoreCase))
                                    suffix += 1
                                Loop
                                Dim uniqueName As String = name & suffix.ToString(Globalization.CultureInfo.InvariantCulture)
                                _nodesVisitor._usedIdentifiers(uniqueName) = New SymbolTableEntry(uniqueName, isType:=False, isProperty:=False)
                                Dim previous As SymbolTableEntry = Nothing
                                _nodesVisitor._usedIdentifiers.TryGetValue(name, previous)
                                savedEntries.Add(New KeyValuePair(Of String, SymbolTableEntry)(name, previous))
                                _nodesVisitor._usedIdentifiers(name) = New SymbolTableEntry(uniqueName, isType:=False, isProperty:=False)
                            End If
                        Next
                    End If
                    Try
                        Return Me.ConvertForToWhile(node)
                    Finally
                        For Each saved As KeyValuePair(Of String, SymbolTableEntry) In savedEntries
                            If saved.Value Is Nothing Then
                                _nodesVisitor._usedIdentifiers.Remove(saved.Key)
                            Else
                                _nodesVisitor._usedIdentifiers(saved.Key) = saved.Value
                            End If
                        Next
                    End Try
                End If

            End Function

            Private Function ConvertForToWhile(node As CSS.ForStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim block As StatementSyntax
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim statements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia).AddRange(node.Incrementors.Select(AddressOf Me.ConvertSingleBlock))

                Dim trailingTrivia As SyntaxTriviaList = node.SecondSemicolonToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)
                trailingTrivia = trailingTrivia.AddRange(node.CloseParenToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                trailingTrivia = trailingTrivia.AddRange(node.GetBraces.Item1.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                Dim condition As ExpressionSyntax = If(node.Condition Is Nothing, Factory.TrueLiteralExpression(TrueKeyword).WithTrailingTrivia(trailingTrivia), DirectCast(node.Condition.Accept(_nodesVisitor), ExpressionSyntax))

                Dim whileStmt As WhileStatementSyntax = Factory.WhileStatement(WhileKeyword.WithConvertedLeadingTriviaFrom(node.ForKeyword),
                                                                                            condition
                                                                                            ).WithTrailingEol
                whileStmt = CType(PrependStatementWithMarkedStatementTrivia(node, whileStmt), WhileStatementSyntax)
                Dim endWhileStmt As EndBlockStatementSyntax = Factory.EndWhileStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), WhileKeyword).WithLeadingTrivia(closingBraceTrailingTrivia).WithConvertedTrailingTriviaFrom(node.GetBraces.Item2).WithTrailingEol
                block = Factory.WhileBlock(whileStmt, statements, endWhileStmt)
                Dim stmtList As SyntaxList(Of StatementSyntax) = Factory.List(node.Initializers.Select(AddressOf Me.ConvertSingleBlock)).Add(block)
                If node.Declaration IsNot Nothing Then
                    stmtList = stmtList.Insert(0, node.Declaration.Accept(Me).First.WithConvertedTrailingTriviaFrom(node.FirstSemicolonToken).WithTrailingEol)
                End If
                Return ReplaceStatementsWithMarkedStatements(node, stmtList)

            End Function

            Public Overrides Function VisitGotoStatement(node As CSS.GotoStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim labelNameToken As LabelSyntax
                If node.IsKind(CS.SyntaxKind.GotoCaseStatement, CS.SyntaxKind.GotoDefaultStatement) Then
                    If _blockInfo.Count = 0 Then Throw New InvalidOperationException("GoTo Case/GoTo Default outside switch Is illegal!")
                    Dim labelExpression As VB.VisualBasicSyntaxNode = If(node.Expression?.Accept(_nodesVisitor), Factory.ElseCaseClause())
                    _blockInfo.Peek()._goToCaseExpressions.Add(labelExpression)
                    labelNameToken = Factory.Label(VB.SyntaxKind.IdentifierLabel, Me.MakeGotoSwitchLabel(labelExpression))
                Else
                    labelNameToken = Factory.Label(VB.SyntaxKind.IdentifierLabel, _nodesVisitor.GenerateSafeVbToken(DirectCast(node.Expression, CSS.IdentifierNameSyntax).Identifier, node))
                End If

                Return Factory.SingletonList(Of StatementSyntax)(Factory.GoToStatement(labelNameToken).WithConvertedTriviaFrom(node).WithTrailingEol)
            End Function

            Public Overrides Function VisitIfStatement(node As CSS.IfStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim stmt As StatementSyntax = Nothing
                Dim savedNeedEndUsingCount As Integer = _nodesVisitor._neededEndUsingCount
                Try
                    _nodesVisitor._neededEndUsingCount = 0
                    If node.Else Is Nothing AndAlso Me.TryConvertIfNotNullRaiseEvent(node, stmt) Then
                        Return Factory.SingletonList(stmt)
                    End If

                    Dim listOfElseIfBlocks As New List(Of ElseIfBlockSyntax)()
                    Dim elseBlock As ElseBlockSyntax = Nothing
                    Dim openBraceLeadingTrivia As New SyntaxTriviaList
                    Dim closeBraceTrailingTrivia As New SyntaxTriviaList
                    Me.CollectElseBlocks(node, listOfElseIfBlocks, elseBlock, openBraceLeadingTrivia, closeBraceTrailingTrivia)

                    Dim openParenToken As SyntaxToken = node.OpenParenToken

                    Dim ifKeywordWithTrivia As SyntaxToken = IfKeyword.WithTrailingTrivia(SpaceTrivia).
                                                WithConvertedLeadingTriviaFrom(node.IfKeyword).
                                                WithAppendedTrailingTrivia(openParenToken.LeadingTrivia.ConvertTriviaList()).
                                                WithAppendedTrailingTrivia(openParenToken.TrailingTrivia.ConvertTriviaList())
                    ifKeywordWithTrivia = ifKeywordWithTrivia.WithModifiedTokenTrivia(leadingToken:=True, afterEol:=False, requireTrailingSpace:=True, finalLeadingDirectiveNotAllowed:=False)

                    Dim statementTrailingTrivia As SyntaxTriviaList
                    statementTrailingTrivia = node.CloseParenToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)
                    If statementTrailingTrivia.Any AndAlso Not statementTrailingTrivia(0).IsEndOfLine Then
                        statementTrailingTrivia = statementTrailingTrivia.Insert(0, VbEolTrivia)
                    End If
                    Dim conditionWithTrivia As ExpressionSyntax = DirectCast(node.Condition.Accept(_nodesVisitor), ExpressionSyntax).AdjustNodeTrivia(separatorFollows:=True)

                    If node.Statement.IsKind(CS.SyntaxKind.EmptyStatement) Then
                        statementTrailingTrivia = statementTrailingTrivia.InsertRange(0, DirectCast(node.Statement, CSS.EmptyStatementSyntax).SemicolonToken.TrailingTrivia.ConvertTriviaList())
                    End If
                    Dim ifStatement As IfStatementSyntax = Factory.IfStatement(ifKeywordWithTrivia.WithLeadingTrivia(),
                                                                                conditionWithTrivia,
                                                                                ThenKeyword
                                                                               ).With(ifKeywordWithTrivia.LeadingTrivia, statementTrailingTrivia).
                                                                               WithTrailingEol

                    Dim braces As (openBrace As SyntaxToken, closeBrace As SyntaxToken) = node.Statement.GetBraces
                    Dim closeBrace As SyntaxToken = braces.closeBrace
                    Dim endIfStatement As EndBlockStatementSyntax = Factory.EndIfStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), IfKeyword).WithConvertedTriviaFrom(closeBrace).WithTrailingEol
                    Dim elseIfBlocks As SyntaxList(Of ElseIfBlockSyntax) = Factory.List(listOfElseIfBlocks)
                    If elseBlock IsNot Nothing AndAlso elseBlock.Statements.Any AndAlso elseBlock.Statements.All(Function(s As StatementSyntax) s.IsKind(VB.SyntaxKind.EmptyStatement)) Then
                        endIfStatement = endIfStatement.WithLeadingTrivia(elseBlock.GetTrailingTrivia)
                        elseBlock = Factory.ElseBlock(Factory.ElseStatement(), statements:=Nothing)
                    End If
                    Dim statements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closeBraceTrailingTrivia)
                    If closeBraceTrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                        endIfStatement = endIfStatement.WithLeadingTrivia(closeBraceTrailingTrivia)
                    End If
                    If statements.LastOrDefault.IsKind(VB.SyntaxKind.EmptyStatement) Then
                        If EndsWithSimilarTrivia(endIfStatement.GetLeadingTrivia, statements.LastOrDefault.GetLeadingTrivia) Then
                            statements = statements.RemoveAt(statements.Count - 1)
                        End If
                    End If
                    If TypeOf node.Statement Is CSS.BlockSyntax Then
                        statements = _nodesVisitor.AdjustUsingIfNeeded(statements)
                        stmt = Factory.MultiLineIfBlock(ifStatement,
                                                        statements,
                                                        elseIfBlocks,
                                                        elseBlock,
                                                        endIfStatement.WithTrailingEol
                                                       )
                    Else
                        Dim isInvocationExpression As Boolean = False
                        If node.Statement.IsKind(CS.SyntaxKind.ExpressionStatement) Then
                            Dim exprStmt As CSS.ExpressionStatementSyntax = DirectCast(node.Statement, CSS.ExpressionStatementSyntax)
                            If exprStmt.Expression.IsKind(CS.SyntaxKind.InvocationExpression) Then
                                isInvocationExpression = exprStmt.Expression.DescendantNodes().OfType(Of CSS.ConditionalExpressionSyntax).Any
                            End If
                        End If
                        statements = _nodesVisitor.AdjustUsingIfNeeded(statements)
                        If listOfElseIfBlocks.Any() OrElse isInvocationExpression OrElse Not node.Statement.IsSimpleStatement Then
                            stmt = Factory.MultiLineIfBlock(ifStatement,
                                                            statements,
                                                            elseIfBlocks,
                                                            elseBlock,
                                                            endIfStatement.WithTrailingEol
                                                            )
                        Else
                            If ifStatement.GetTrailingTrivia.ContainsEolTrivia Then
                                Dim ifBlockStatements As SyntaxList(Of StatementSyntax) = statements
                                stmt = Factory.MultiLineIfBlock(ifStatement,
                                                                ifBlockStatements,
                                                                elseIfBlocks,
                                                                elseBlock,
                                                                endIfStatement.WithTrailingEol
                                                                )
                            Else
                                If elseBlock IsNot Nothing OrElse (statements.Count = 1 AndAlso TypeOf statements(0) Is EmptyStatementSyntax) Then
                                    stmt = Factory.MultiLineIfBlock(ifStatement,
                                                                    statements,
                                                                    elseIfBlocks:=Nothing,
                                                                    elseBlock,
                                                                    endIfStatement.WithTrailingEol
                                                                    )
                                Else
                                    stmt = Factory.SingleLineIfStatement(ifKeywordWithTrivia,
                                                                         conditionWithTrivia,
                                                                         ThenKeyword,
                                                                         statements,
                                                                         elseClause:=Nothing
                                                                         )
                                End If
                            End If
                        End If
                    End If
                Catch ex As Exception
                    Throw
                Finally
                    _nodesVisitor._neededEndUsingCount = savedNeedEndUsingCount
                End Try

                Return ReplaceOneStatementWithMarkedStatements(node, stmt)
            End Function

            Public Overrides Function VisitLabeledStatement(node As CSS.LabeledStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim statements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If openBraceLeadingTrivia.Any OrElse closingBraceTrailingTrivia.Any Then
                    Stop
                End If
                Return Factory.SingletonList(Of StatementSyntax)(Factory.LabelStatement(_nodesVisitor.GenerateSafeVbToken(node.Identifier, node))).AddRange(statements)
            End Function

            ''' <summary>
            ''' ref T x = ref y: where x is never pointed anywhere else and y can't change meaning, uses of x are written as y.
            ''' </summary>
            Private Function TryAliasRefLocal(node As CSS.LocalDeclarationStatementSyntax, ByRef snapshots As List(Of StatementSyntax)) As Boolean
                snapshots = New List(Of StatementSyntax)
                If node.Declaration.Variables.Count <> 1 Then
                    Return False
                End If
                Dim variable As CSS.VariableDeclaratorSyntax = node.Declaration.Variables(0)
                Dim refExpression As CSS.RefExpressionSyntax = TryCast(variable.Initializer?.Value, CSS.RefExpressionSyntax)
                If refExpression Is Nothing Then
                    Return False
                End If
                Dim target As CSS.ExpressionSyntax = refExpression.Expression
                If Not (TypeOf target Is CSS.IdentifierNameSyntax OrElse TypeOf target Is CSS.MemberAccessExpressionSyntax OrElse TypeOf target Is CSS.ElementAccessExpressionSyntax OrElse TypeOf target Is CSS.InvocationExpressionSyntax) Then
                    Return False
                End If
                ' a target that changes something (arr[--j]) would change it again at every use of the alias
                If target.DescendantNodesAndSelf.Any(Function(n As SyntaxNode) n.IsKind(CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression, CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.SimpleAssignmentExpression)) Then
                    Return False
                End If
                Dim localSymbol As ISymbol = _nodesVisitor._semanticModel.GetDeclaredSymbol(variable)
                ' only the block the alias lives in matters, a loop variable that moves between iterations is fine
                Dim scope As SyntaxNode = node.Parent
                If localSymbol Is Nothing OrElse scope Is Nothing Then
                    Return False
                End If
                Dim handleCall As CSS.InvocationExpressionSyntax = TryCast(target, CSS.InvocationExpressionSyntax)
                If handleCall IsNot Nothing AndAlso _nodesVisitor.IsRefHandleMethod(TryCast(_nodesVisitor._semanticModel.GetSymbolInfo(handleCall).Symbol, IMethodSymbol)) Then
                    ' the method gave a handle: it is kept in a variable and the ref local is its Value
                    Dim handleName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, $"{variable.Identifier.ValueText}Handle", _nodesVisitor._usedIdentifiers)
                    snapshots.Add(Factory.ParseExecutableStatement($"Dim {handleName} = {handleCall.Accept(_nodesVisitor).WithoutTrivia.ToString}{vbCrLf}"))
                    _nodesVisitor._refLocalTexts(localSymbol) = $"{handleName}.Value"
                    Return True
                End If
                Dim elementAccess As CSS.ElementAccessExpressionSyntax = TryCast(target, CSS.ElementAccessExpressionSyntax)
                If elementAccess IsNot Nothing AndAlso elementAccess.Expression.DescendantNodesAndSelf().OfType(Of CSS.InvocationExpressionSyntax).Any() Then
                    ' the call that gives what is indexed is made once
                    Dim sourceText As String = elementAccess.Expression.Accept(_nodesVisitor).WithoutTrivia.ToString
                    Dim fullText As String = elementAccess.Accept(_nodesVisitor).WithoutTrivia.ToString
                    If fullText.StartsWith(sourceText, StringComparison.Ordinal) Then
                        Dim sourceName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, $"{variable.Identifier.ValueText}Source", _nodesVisitor._usedIdentifiers)
                        snapshots.Add(Factory.ParseExecutableStatement($"Dim {sourceName} = {sourceText}{vbCrLf}"))
                        _nodesVisitor._refLocalTexts(localSymbol) = sourceName & fullText.Substring(sourceText.Length)
                        Return True
                    End If
                End If
                Dim model As SemanticModel = _nodesVisitor._semanticModel
                Dim targetSymbols As New List(Of ISymbol)
                Dim changedAfter As New List(Of ISymbol)
                For Each identifier As CSS.IdentifierNameSyntax In target.DescendantNodesAndSelf.OfType(Of CSS.IdentifierNameSyntax)
                    Dim symbol As ISymbol = model.GetSymbolInfo(identifier).Symbol
                    Dim field As IFieldSymbol = TryCast(symbol, IFieldSymbol)
                    If TypeOf symbol Is ILocalSymbol OrElse TypeOf symbol Is IParameterSymbol Then
                        targetSymbols.Add(symbol)
                    ElseIf field IsNot Nothing AndAlso Not field.IsConst AndAlso Not field.IsReadOnly AndAlso Not (TypeOf identifier.Parent Is CSS.MemberAccessExpressionSyntax AndAlso DirectCast(identifier.Parent, CSS.MemberAccessExpressionSyntax).Name Is identifier) Then
                        ' a field that is read without a receiver, which a later assignment can change as well
                        targetSymbols.Add(symbol)
                    End If
                Next
                For Each other As SyntaxNode In scope.DescendantNodes
                    Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(other, CSS.AssignmentExpressionSyntax)
                    Dim changed As CSS.ExpressionSyntax = Nothing
                    If assignment IsNot Nothing Then
                        changed = assignment.Left
                        If TypeOf assignment.Right Is CSS.RefExpressionSyntax AndAlso SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(assignment.Left).Symbol, localSymbol) Then
                            ' x is pointed somewhere else later
                            Return False
                        End If
                    ElseIf TypeOf other Is CSS.PrefixUnaryExpressionSyntax AndAlso other.IsKind(CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
                        changed = DirectCast(other, CSS.PrefixUnaryExpressionSyntax).Operand
                    ElseIf TypeOf other Is CSS.PostfixUnaryExpressionSyntax AndAlso other.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression) Then
                        changed = DirectCast(other, CSS.PostfixUnaryExpressionSyntax).Operand
                    End If
                    If changed IsNot Nothing AndAlso TypeOf changed Is CSS.IdentifierNameSyntax Then
                        Dim changedSymbol As ISymbol = model.GetSymbolInfo(changed).Symbol
                        If targetSymbols.Any(Function(t As ISymbol) SymbolEqualityComparer.Default.Equals(t, changedSymbol)) Then
                            If other.SpanStart < node.Span.End Then
                                ' it changes before the alias is made, the alias is made with what it is then
                                Continue For
                            End If
                            If Not changedAfter.Any(Function(c As ISymbol) SymbolEqualityComparer.Default.Equals(c, changedSymbol)) Then
                                changedAfter.Add(changedSymbol)
                            End If
                        End If
                    End If
                Next
                If changedAfter.Count > 0 Then
                    ' what the alias is made of changes later: it keeps the value it has now, in a variable of its own
                    Dim names As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)
                    For Each changedSymbol As ISymbol In changedAfter
                        Dim use As CSS.IdentifierNameSyntax = target.DescendantNodesAndSelf.OfType(Of CSS.IdentifierNameSyntax).FirstOrDefault(Function(i As CSS.IdentifierNameSyntax) SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(i).Symbol, changedSymbol))
                        If use Is Nothing Then
                            Return False
                        End If
                        Dim snapshotName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, $"{changedSymbol.Name}Snapshot", _nodesVisitor._usedIdentifiers)
                        names(changedSymbol) = snapshotName
                        snapshots.Add(Factory.ParseExecutableStatement($"Dim {snapshotName} = {use.Accept(_nodesVisitor).WithoutTrivia.ToString}{vbCrLf}"))
                    Next
                    _nodesVisitor._refLocalSnapshots(localSymbol) = names
                End If
                _nodesVisitor._refLocalAliases(localSymbol) = target
                Return True
            End Function

            ''' <summary>
            ''' The value that a ref (or a ref conditional) stands for, written as a value: ref (c ? ref a : ref b) is If(c, a, b).
            ''' </summary>
            Private Function RefValueText(expression As CSS.ExpressionSyntax) As String
                Select Case True
                    Case TypeOf expression Is CSS.RefExpressionSyntax
                        Return Me.RefValueText(DirectCast(expression, CSS.RefExpressionSyntax).Expression)
                    Case TypeOf expression Is CSS.ParenthesizedExpressionSyntax
                        Return Me.RefValueText(DirectCast(expression, CSS.ParenthesizedExpressionSyntax).Expression)
                    Case TypeOf expression Is CSS.ConditionalExpressionSyntax
                        Dim conditional As CSS.ConditionalExpressionSyntax = DirectCast(expression, CSS.ConditionalExpressionSyntax)
                        Return $"If({conditional.Condition.Accept(_nodesVisitor).WithoutTrivia.NormalizeWhitespace()}, {Me.RefValueText(conditional.WhenTrue)}, {Me.RefValueText(conditional.WhenFalse)})"
                End Select
                Return expression.Accept(_nodesVisitor).WithoutTrivia.ToString
            End Function

            ''' <summary>
            ''' True when nothing is stored through the ref local: it is only read, so a copy of what it refers to does the same.
            ''' </summary>
            Private Function IsOnlyReadThrough(node As CSS.LocalDeclarationStatementSyntax, localSymbol As ILocalSymbol) As Boolean
                Dim scope As SyntaxNode = node.Parent
                If scope Is Nothing Then
                    Return False
                End If
                For Each use As CSS.IdentifierNameSyntax In scope.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)
                    If use.SpanStart < node.Span.End OrElse Not SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(use).Symbol, localSymbol) Then
                        Continue For
                    End If
                    ' the use with the members that are read from it: x.a.b
                    Dim chain As CSS.ExpressionSyntax = use
                    Do While TypeOf chain.Parent Is CSS.MemberAccessExpressionSyntax AndAlso DirectCast(chain.Parent, CSS.MemberAccessExpressionSyntax).Expression Is chain
                        chain = DirectCast(chain.Parent, CSS.MemberAccessExpressionSyntax)
                    Loop
                    Dim isWholeVariable As Boolean = chain Is use
                    Dim parent As SyntaxNode = chain.Parent
                    Select Case True
                        Case TypeOf parent Is CSS.AssignmentExpressionSyntax AndAlso DirectCast(parent, CSS.AssignmentExpressionSyntax).Left Is chain
                            ' x.f = v changes the variable only when it holds a structure
                            If isWholeVariable OrElse localSymbol.Type.IsValueType Then
                                Return False
                            End If
                        Case parent.IsKind(CS.SyntaxKind.PreIncrementExpression) OrElse parent.IsKind(CS.SyntaxKind.PreDecrementExpression) OrElse parent.IsKind(CS.SyntaxKind.PostIncrementExpression) OrElse parent.IsKind(CS.SyntaxKind.PostDecrementExpression)
                            If isWholeVariable OrElse localSymbol.Type.IsValueType Then
                                Return False
                            End If
                        Case TypeOf parent Is CSS.ArgumentSyntax AndAlso (DirectCast(parent, CSS.ArgumentSyntax).RefKindKeyword.IsKind(CS.SyntaxKind.RefKeyword) OrElse DirectCast(parent, CSS.ArgumentSyntax).RefKindKeyword.IsKind(CS.SyntaxKind.OutKeyword))
                            Return False
                        Case TypeOf parent Is CSS.RefExpressionSyntax
                            Return False
                        Case TypeOf parent Is CSS.InvocationExpressionSyntax AndAlso DirectCast(parent, CSS.InvocationExpressionSyntax).Expression Is chain AndAlso Not isWholeVariable AndAlso localSymbol.Type.IsValueType
                            ' a method of a structure can change it, unless it says it doesn't
                            Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(parent).Symbol, IMethodSymbol)
                            If method Is Nothing OrElse Not (method.IsReadOnly OrElse localSymbol.Type.IsReadOnly) Then
                                Return False
                            End If
                    End Select
                Next
                Return True
            End Function

            ''' <summary>
            ''' The handle (a RefCompat) for what a ref expression refers to. What an element access is made of is evaluated here once, as C# does when the ref is made.
            ''' </summary>
            Private Function RefHandleText(target As CSS.ExpressionSyntax, valueType As ITypeSymbol, isReadOnly As Boolean, owner As CS.CSharpSyntaxNode, prelude As List(Of StatementSyntax)) As String
                Do While TypeOf target Is CSS.RefExpressionSyntax OrElse TypeOf target Is CSS.ParenthesizedExpressionSyntax
                    target = If(TypeOf target Is CSS.RefExpressionSyntax, DirectCast(target, CSS.RefExpressionSyntax).Expression, DirectCast(target, CSS.ParenthesizedExpressionSyntax).Expression)
                Loop
                Dim handleName As String = Nothing
                If TypeOf target Is CSS.IdentifierNameSyntax Then
                    Dim symbol As ISymbol = _semanticModel.GetSymbolInfo(target).Symbol
                    If symbol IsNot Nothing AndAlso _nodesVisitor._refLocalHandles.TryGetValue(symbol, handleName) Then
                        ' the same handle
                        Return handleName
                    End If
                End If
                Dim conditional As CSS.ConditionalExpressionSyntax = TryCast(target, CSS.ConditionalExpressionSyntax)
                If conditional IsNot Nothing AndAlso _nodesVisitor.IsRewriterOn(RewriterOptions.RefConditionalExpansion) AndAlso TypeOf conditional.WhenTrue Is CSS.RefExpressionSyntax Then
                    ' only the branch that is taken is evaluated
                    Dim conditionalName As String = _nodesVisitor.GetUniqueVariableNameInScope(owner, "refHandle", _nodesVisitor._usedIdentifiers)
                    Dim trueStatements As New List(Of StatementSyntax)
                    Dim falseStatements As New List(Of StatementSyntax)
                    Dim trueHandle As String = Me.RefHandleText(conditional.WhenTrue, valueType, isReadOnly, owner, trueStatements)
                    Dim falseHandle As String = Me.RefHandleText(conditional.WhenFalse, valueType, isReadOnly, owner, falseStatements)
                    Dim block As New System.Text.StringBuilder
                    block.Append($"If {conditional.Condition.Accept(_nodesVisitor).WithoutTrivia.NormalizeWhitespace()} Then{vbCrLf}")
                    For Each statement As StatementSyntax In trueStatements
                        block.Append(statement.WithoutTrivia.ToString).Append(vbCrLf)
                    Next
                    block.Append($"{conditionalName} = {trueHandle}{vbCrLf}Else{vbCrLf}")
                    For Each statement As StatementSyntax In falseStatements
                        block.Append(statement.WithoutTrivia.ToString).Append(vbCrLf)
                    Next
                    block.Append($"{conditionalName} = {falseHandle}{vbCrLf}End If{vbCrLf}")
                    prelude.Add(Factory.ParseExecutableStatement($"Dim {conditionalName} As RefCompat(Of {_nodesVisitor.ValueTypeText(valueType)}){vbCrLf}").WithTrailingEol)
                    prelude.Add(Factory.ParseExecutableStatement(block.ToString).WithTrailingEol)
                    Return conditionalName
                End If
                Dim elementAccess As CSS.ElementAccessExpressionSyntax = TryCast(target, CSS.ElementAccessExpressionSyntax)
                If elementAccess IsNot Nothing AndAlso TypeOf elementAccess.Expression IsNot CSS.ElementAccessExpressionSyntax Then
                    Dim receiverText As String = elementAccess.Expression.Accept(_nodesVisitor).WithoutTrivia.ToString
                    If Not (TypeOf elementAccess.Expression Is CSS.IdentifierNameSyntax OrElse (TypeOf elementAccess.Expression Is CSS.MemberAccessExpressionSyntax AndAlso Not elementAccess.Expression.DescendantNodes().OfType(Of CSS.InvocationExpressionSyntax).Any)) Then
                        Dim receiverName As String = _nodesVisitor.GetUniqueVariableNameInScope(owner, "refSource", _nodesVisitor._usedIdentifiers)
                        prelude.Add(Factory.ParseExecutableStatement($"Dim {receiverName} = {receiverText}{vbCrLf}").WithTrailingEol)
                        receiverText = receiverName
                    End If
                    Dim arguments As New List(Of String)
                    For Each argument As CSS.ArgumentSyntax In elementAccess.ArgumentList.Arguments
                        Dim argumentText As String = argument.Expression.Accept(_nodesVisitor).WithoutTrivia.ToString
                        If Not (TypeOf argument.Expression Is CSS.LiteralExpressionSyntax) Then
                            Dim indexName As String = _nodesVisitor.GetUniqueVariableNameInScope(owner, "refIndex", _nodesVisitor._usedIdentifiers)
                            prelude.Add(Factory.ParseExecutableStatement($"Dim {indexName} = {argumentText}{vbCrLf}").WithTrailingEol)
                            argumentText = indexName
                        End If
                        arguments.Add(argumentText)
                    Next
                    Dim elementText As String = $"{receiverText}({String.Join(", ", arguments)})"
                    Dim typeText As String = _nodesVisitor.ValueTypeText(valueType)
                    If isReadOnly Then
                        Return $"New RefCompat(Of {typeText})(Function() {elementText})"
                    End If
                    Return $"New RefCompat(Of {typeText})(Function() {elementText}, Sub(refValue) {elementText} = refValue)"
                End If
                Dim memberAccess As CSS.MemberAccessExpressionSyntax = TryCast(target, CSS.MemberAccessExpressionSyntax)
                If memberAccess IsNot Nothing AndAlso Not TypeOf memberAccess.Expression Is CSS.ThisExpressionSyntax AndAlso Not TypeOf memberAccess.Expression Is CSS.BaseExpressionSyntax Then
                    Dim receiverInfo As TypeInfo = _semanticModel.GetTypeInfo(memberAccess.Expression)
                    Dim receiverSymbol As ISymbol = _semanticModel.GetSymbolInfo(memberAccess.Expression).Symbol
                    If receiverInfo.Type IsNot Nothing AndAlso receiverInfo.Type.IsReferenceType AndAlso Not TypeOf receiverSymbol Is ITypeSymbol AndAlso Not TypeOf receiverSymbol Is INamespaceSymbol Then
                        ' the object is the one there is when the ref is made, a ref local that moves on (tail = ref tail.next) is not looked at again
                        Dim objectText As String = memberAccess.Expression.Accept(_nodesVisitor).WithoutTrivia.ToString
                        Dim memberText As String = memberAccess.Accept(_nodesVisitor).WithoutTrivia.ToString
                        If memberText.StartsWith(objectText, StringComparison.Ordinal) Then
                            Dim objectName As String = _nodesVisitor.GetUniqueVariableNameInScope(owner, "refObject", _nodesVisitor._usedIdentifiers)
                            prelude.Add(Factory.ParseExecutableStatement($"Dim {objectName} = {objectText}{vbCrLf}").WithTrailingEol)
                            Dim variableText As String = objectName & memberText.Substring(objectText.Length)
                            Dim memberTypeText As String = _nodesVisitor.ValueTypeText(valueType)
                            If isReadOnly Then
                                Return $"New RefCompat(Of {memberTypeText})(Function() {variableText})"
                            End If
                            Return $"New RefCompat(Of {memberTypeText})(Function() {variableText}, Sub(refValue) {variableText} = refValue)"
                        End If
                    End If
                End If
                Dim hoistedCall As ExpressionSyntax = Nothing
                Dim callTarget As CSS.InvocationExpressionSyntax = TryCast(target, CSS.InvocationExpressionSyntax)
                If callTarget IsNot Nothing AndAlso Not _nodesVisitor.IsRefHandleMethod(TryCast(_semanticModel.GetSymbolInfo(callTarget).Symbol, IMethodSymbol)) Then
                    ' the arguments of the call are worked out once, where the ref is made, as C# does (the handle reads and writes later)
                    Dim vbCall As InvocationExpressionSyntax = TryCast(callTarget.Accept(_nodesVisitor), InvocationExpressionSyntax)
                    If vbCall IsNot Nothing AndAlso vbCall.ArgumentList IsNot Nothing AndAlso vbCall.ArgumentList.Arguments.Count = callTarget.ArgumentList.Arguments.Count Then
                        Dim newArguments As New List(Of ArgumentSyntax)
                        Dim hoisted As Boolean = False
                        For Each argument As ArgumentSyntax In vbCall.ArgumentList.Arguments
                            Dim simple As SimpleArgumentSyntax = TryCast(argument, SimpleArgumentSyntax)
                            If simple IsNot Nothing AndAlso simple.NameColonEquals Is Nothing AndAlso TypeOf simple.Expression Is MemberAccessExpressionSyntax AndAlso simple.Expression.DescendantNodesAndSelf().OfType(Of IdentifierNameSyntax).Any(Function(i As IdentifierNameSyntax) _nodesVisitor._refLocalHandles.Values.Contains(i.Identifier.ValueText)) Then
                                Dim argumentName As String = _nodesVisitor.GetUniqueVariableNameInScope(owner, "refArg", _nodesVisitor._usedIdentifiers)
                                prelude.Add(Factory.ParseExecutableStatement($"Dim {argumentName} = {simple.Expression.WithoutTrivia}{vbCrLf}").WithTrailingEol)
                                newArguments.Add(simple.WithExpression(Factory.IdentifierName(argumentName)))
                                hoisted = True
                            Else
                                newArguments.Add(argument)
                            End If
                        Next
                        If hoisted Then
                            hoistedCall = vbCall.WithArgumentList(Factory.ArgumentList(Factory.SeparatedList(newArguments)))
                        End If
                    End If
                End If
                Dim handle As String = _nodesVisitor.CreateRefHandle(target, valueType, isReadOnly, hoistedCall).WithoutTrivia.ToString
                If TypeOf target Is CSS.InvocationExpressionSyntax AndAlso handle.EndsWith(".Value", StringComparison.Ordinal) Then
                    handle = handle.Substring(0, handle.Length - ".Value".Length)
                End If
                Return handle
            End Function

            ''' <summary>
            ''' A ref local that can't be one expression: it is a variable that holds a handle, and the ref local is the Value of the handle.
            ''' </summary>
            Private Function TryHandleRefLocal(node As CSS.LocalDeclarationStatementSyntax) As List(Of StatementSyntax)
                If Not _nodesVisitor.IsRewriterOn(RewriterOptions.RefHandles) Then
                    Return Nothing
                End If
                If node.Declaration.Variables.Count <> 1 Then
                    Return Nothing
                End If
                Dim variable As CSS.VariableDeclaratorSyntax = node.Declaration.Variables(0)
                Dim refExpression As CSS.RefExpressionSyntax = TryCast(variable.Initializer?.Value, CSS.RefExpressionSyntax)
                Dim localSymbol As ILocalSymbol = TryCast(_semanticModel.GetDeclaredSymbol(variable), ILocalSymbol)
                If refExpression Is Nothing OrElse localSymbol Is Nothing Then
                    Return Nothing
                End If
                Dim result As New List(Of StatementSyntax)
                Dim handleText As String = Me.RefHandleText(refExpression, localSymbol.Type, localSymbol.RefKind = RefKind.RefReadOnly, node, result)
                Dim handleName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, $"{variable.Identifier.ValueText}Ref", _nodesVisitor._usedIdentifiers)
                result.Add(Factory.ParseExecutableStatement($"Dim {handleName} As RefCompat(Of {_nodesVisitor.ValueTypeText(localSymbol.Type)}) = {handleText}{vbCrLf}").WithTrailingEol)
                result.Add(Factory.EmptyStatement.WithLeadingTrivia(Factory.CommentTrivia($"' {variable.Identifier.ValueText} is the Value of {handleName}, Visual Basic has no ref locals"), VbEolTrivia).WithTrailingEol)
                result(0) = result(0).WithConvertedLeadingTriviaFrom(node)
                _nodesVisitor._refLocalHandles(localSymbol) = handleName
                _nodesVisitor._refLocalTexts(localSymbol) = $"{handleName}.Value"
                Return result
            End Function

            ''' <summary>x = ref y for a ref local that is a handle: the handle is replaced.</summary>
            Private Function TryRepointRefLocal(node As CSS.ExpressionStatementSyntax) As List(Of StatementSyntax)
                If Not _nodesVisitor.IsRewriterOn(RewriterOptions.RefHandles) Then
                    Return Nothing
                End If
                Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(node.Expression, CSS.AssignmentExpressionSyntax)
                If assignment Is Nothing OrElse Not TypeOf assignment.Right Is CSS.RefExpressionSyntax OrElse Not TypeOf assignment.Left Is CSS.IdentifierNameSyntax Then
                    Return Nothing
                End If
                Dim localSymbol As ISymbol = _semanticModel.GetSymbolInfo(assignment.Left).Symbol
                Dim handleName As String = Nothing
                If localSymbol Is Nothing OrElse Not _nodesVisitor._refLocalHandles.TryGetValue(localSymbol, handleName) Then
                    Return Nothing
                End If
                Dim result As New List(Of StatementSyntax)
                Dim local As ILocalSymbol = TryCast(localSymbol, ILocalSymbol)
                Dim handleType As ITypeSymbol = If(local IsNot Nothing, local.Type, TryCast(localSymbol, IParameterSymbol)?.Type)
                If handleType Is Nothing Then
                    Return Nothing
                End If
                Dim handleText As String = Me.RefHandleText(assignment.Right, handleType, If(local IsNot Nothing, local.RefKind = RefKind.RefReadOnly, False), node, result)
                result.Add(Factory.ParseExecutableStatement($"{handleName} = {handleText}{vbCrLf}").WithTrailingEol)
                result(0) = result(0).WithConvertedLeadingTriviaFrom(node)
                result(result.Count - 1) = result(result.Count - 1).WithConvertedTrailingTriviaFrom(node).WithTrailingEol
                Return result
            End Function

            Private Function TryCopyReadOnlyRefLocal(node As CSS.LocalDeclarationStatementSyntax) As List(Of StatementSyntax)
                If node.Declaration.Variables.Count <> 1 Then
                    Return Nothing
                End If
                Dim variable As CSS.VariableDeclaratorSyntax = node.Declaration.Variables(0)
                Dim refExpression As CSS.RefExpressionSyntax = TryCast(variable.Initializer?.Value, CSS.RefExpressionSyntax)
                Dim localSymbol As ILocalSymbol = TryCast(_semanticModel.GetDeclaredSymbol(variable), ILocalSymbol)
                If refExpression Is Nothing OrElse localSymbol Is Nothing Then
                    Return Nothing
                End If
                ' a ref local that is pointed somewhere else later is not one value
                If node.Parent.DescendantNodes().OfType(Of CSS.AssignmentExpressionSyntax).Any(Function(a As CSS.AssignmentExpressionSyntax) TypeOf a.Right Is CSS.RefExpressionSyntax AndAlso SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(a.Left).Symbol, localSymbol)) Then
                    Return Nothing
                End If
                Dim isReadOnlyRef As Boolean = DirectCast(node.Declaration.Type, CSS.RefTypeSyntax).ReadOnlyKeyword.IsKind(CS.SyntaxKind.ReadOnlyKeyword)
                If Not isReadOnlyRef AndAlso Not Me.IsOnlyReadThrough(node, localSymbol) Then
                    Return Nothing
                End If
                Dim name As String = _nodesVisitor.GenerateSafeVbToken(variable.Identifier, variable).ValueText
                Dim innerType As CSS.TypeSyntax = DirectCast(node.Declaration.Type, CSS.RefTypeSyntax).Type
                Dim asText As String = If(innerType.IsVar, "", " As " & innerType.Accept(_nodesVisitor).WithoutTrivia.ToString)
                Dim declaration As StatementSyntax = Factory.ParseExecutableStatement($"Dim {name}{asText} = {Me.RefValueText(refExpression)}{vbCrLf}").WithConvertedLeadingTriviaFrom(node).WithTrailingEol
                Return New List(Of StatementSyntax) From {declaration}
            End Function

            Public Overrides Function VisitLocalDeclarationStatement(node As CSS.LocalDeclarationStatementSyntax) As SyntaxList(Of StatementSyntax)
                If TypeOf node.Declaration.Type Is CSS.PointerTypeSyntax AndAlso ConvertsPointers(_semanticModel, node) Then
                    ' byte* p = (byte*)ptr; is an IntPtr
                    Dim pointerDeclarations As New List(Of StatementSyntax)
                    For Each declarator As CSS.VariableDeclaratorSyntax In node.Declaration.Variables
                        Dim initializer As String = If(declarator.Initializer Is Nothing, "", " = " & declarator.Initializer.Value.Accept(_nodesVisitor).WithoutTrivia.ToString)
                        pointerDeclarations.Add(Factory.ParseExecutableStatement($"Dim {MakeVbSafeName(declarator.Identifier.ValueText)} As IntPtr{initializer}").WithConvertedLeadingTriviaFrom(node).WithTrailingEol)
                    Next
                    Return ReplaceStatementsWithMarkedStatements(node, pointerDeclarations)
                End If
                Dim aliasSnapshots As List(Of StatementSyntax) = Nothing
                If TypeOf node.Declaration.Type Is CSS.RefTypeSyntax AndAlso Me.TryAliasRefLocal(node, aliasSnapshots) Then
                    Dim aliasStatements As New List(Of StatementSyntax)(aliasSnapshots)
                    Dim aliasNote As String = If(aliasSnapshots.Count > 0 AndAlso Not _nodesVisitor._refLocalTexts.ContainsKey(_nodesVisitor._semanticModel.GetDeclaredSymbol(node.Declaration.Variables(0))), ", with the value it has here,", "")
                    aliasStatements.Add(Factory.EmptyStatement.WithLeadingTrivia(Factory.CommentTrivia($"' {node.Declaration.Variables(0).Identifier.ValueText} stands for {DirectCast(node.Declaration.Variables(0).Initializer.Value, CSS.RefExpressionSyntax).Expression.ToString.Replace(vbCr, "").Replace(vbLf, " ")}{aliasNote} below, Visual Basic has no ref locals"), VbEolTrivia).WithTrailingEol)
                    Return Factory.List(aliasStatements)
                End If
                Dim copiedRefLocal As List(Of StatementSyntax) = If(TypeOf node.Declaration.Type Is CSS.RefTypeSyntax, Me.TryCopyReadOnlyRefLocal(node), Nothing)
                If copiedRefLocal IsNot Nothing Then
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.List(copiedRefLocal))
                End If
                Dim handleLocal As List(Of StatementSyntax) = If(TypeOf node.Declaration.Type Is CSS.RefTypeSyntax, Me.TryHandleRefLocal(node), Nothing)
                If handleLocal IsNot Nothing Then
                    Return ReplaceStatementsWithMarkedStatements(node, Factory.List(handleLocal))
                End If
                If TypeOf node.Declaration.Type Is CSS.RefTypeSyntax Then
                    ' A ref local is an alias, copying the value would silently change what later writes do
                    Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "Ref local", commentOutOriginalStatements:=True))
                End If
                If node.Declaration.Variables.Count = 1 AndAlso TypeOf node.Declaration.Variables(0).Initializer?.Value Is CSS.InvocationExpressionSyntax AndAlso node.Modifiers.Count = 0 Then
                    Dim declarator As CSS.VariableDeclaratorSyntax = node.Declaration.Variables(0)
                    Dim localType As ITypeSymbol = If(node.Declaration.Type.IsVar, Nothing, _semanticModel.GetTypeInfo(node.Declaration.Type).Type)
                    Dim viaCopy As List(Of StatementSyntax) = Me.TryConvertRefElementCallInStructure(node, DirectCast(declarator.Initializer.Value, CSS.InvocationExpressionSyntax), MakeVbSafeName(declarator.Identifier.ValueText), localType)
                    If viaCopy IsNot Nothing Then
                        Return ReplaceStatementsWithMarkedStatements(node, Factory.List(viaCopy))
                    End If
                End If
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, _nodesVisitor.IsModule, TokenContext.Local).ToList
                If modifiers.Count = 0 Then
                    modifiers.Add(DimKeyword.WithTrailingTrivia(SpaceTrivia))
                End If
                Dim leadingTrivia As New SyntaxTriviaList
                Dim declarators As SeparatedSyntaxList(Of VariableDeclaratorSyntax) = node.Declaration.RemodelVariableDeclaration(_nodesVisitor, _semanticModel, isFieldDeclaration:=False, leadingTrivia)
                Dim localDeclStmt As StatementSyntax
                If node.UsingKeyword.IsKind(CS.SyntaxKind.UsingKeyword) AndAlso Not node.AwaitKeyword.IsKind(CS.SyntaxKind.AwaitKeyword) Then
                    localDeclStmt = Factory.UsingStatement(Nothing, declarators).WithLeadingTrivia(leadingTrivia).WithTrailingEol
                    _nodesVisitor._neededEndUsingCount += 1
                Else
                    localDeclStmt = Factory.LocalDeclarationStatement(Factory.TokenList(modifiers),
                                                                      declarators
                                                                     ).WithLeadingTrivia(leadingTrivia).
                                                                      WithAppendedTrailingTrivia(node.SemicolonToken.TrailingTrivia.ConvertTriviaList()).WithTrailingEol ' this picks up end of line comments
                End If
                ' Don't repeat leading comments
                If Not localDeclStmt.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    localDeclStmt = localDeclStmt.WithConvertedLeadingTriviaFrom(node)
                End If

                Dim stmtList As New List(Of StatementSyntax) From {
                    localDeclStmt
                }
                If node.UsingKeyword.IsKind(CS.SyntaxKind.UsingKeyword) AndAlso node.AwaitKeyword.IsKind(CS.SyntaxKind.AwaitKeyword) Then
                    ' the rest of the block is the body, it is wrapped once the block is complete
                    Dim siblings As SyntaxList(Of CSS.StatementSyntax) = If(TypeOf node.Parent Is CSS.BlockSyntax, DirectCast(node.Parent, CSS.BlockSyntax).Statements, DirectCast(node.Parent, CSS.SwitchSectionSyntax).Statements)
                    Dim following As List(Of CSS.StatementSyntax) = siblings.SkipWhile(Function(st As CSS.StatementSyntax) st IsNot node).Skip(1).ToList()
                    Dim mode As NodesVisitor.AwaitUsingMode
                    Dim returnType As String = Nothing
                    Me.ClassifyAwaitUsing(following, node.Parent, node, mode, returnType)
                    For Each variable As CSS.VariableDeclaratorSyntax In node.Declaration.Variables
                        Dim variableType As ITypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(variable), ILocalSymbol)?.Type
                        stmtList.Add(_nodesVisitor.CreateAwaitUsingMarker(Me.CreateAwaitUsingInfo(node, _nodesVisitor.GenerateSafeVbToken(variable.Identifier, variable).ValueText, variableType IsNot Nothing AndAlso variableType.IsValueType, mode, returnType)))
                    Next
                End If
                If node.SemicolonToken.HasLeadingTrivia And node.SemicolonToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    stmtList.Add(Factory.EmptyStatement.WithConvertedLeadingTriviaFrom(node.SemicolonToken))
                End If

                Return ReplaceStatementsWithMarkedStatements(node, stmtList)
            End Function

            ''' <summary>
            ''' The channel each async local function that yields writes to
            ''' </summary>
            Private ReadOnly _localIteratorChannels As New Dictionary(Of CSS.LocalFunctionStatementSyntax, String)

            Public Overrides Function VisitLocalFunctionStatement(node As CSS.LocalFunctionStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim hoistGeneric As Boolean = False
                Dim hoistedCaptures As List(Of NodesVisitor.HoistedCapture) = Nothing
                If node.TypeParameterList IsNot Nothing Then
                    ' a lambda can't have type parameters, a method can
                    If Not _nodesVisitor.TryGetHoistedLocalFunction(node, hoistedCaptures) Then
                        Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "Generic local function", commentOutOriginalStatements:=True))
                    End If
                    hoistGeneric = True
                ElseIf _nodesVisitor.MustBeHoisted(node) AndAlso _nodesVisitor.TryGetHoistedLocalFunction(node, hoistedCaptures) Then
                    ' an Action or a Func can't have a ByRef parameter, a method can
                    hoistGeneric = True
                End If
                Dim localFunctionSymbol As IMethodSymbol = CType(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)
                Dim indexOfFirstReferencingStatement As Integer
                Dim stmtWithIssues As CSS.StatementSyntax = Nothing
                If TypeOf node.Parent Is CSS.BlockSyntax Then
                    Dim parent As CSS.BlockSyntax = CType(node.Parent, CSS.BlockSyntax)
                    indexOfFirstReferencingStatement = parent.Statements.TakeWhile(Function(s As CSS.StatementSyntax) Not ContainsLocalFunctionReference(s, localFunctionSymbol, _semanticModel)).Count()
                    If indexOfFirstReferencingStatement = parent.Statements.Count Then
                        indexOfFirstReferencingStatement = 0
                    Else
                        For Each e As IndexClass(Of CSS.StatementSyntax) In parent.Statements.WithIndex
                            If TypeOf e.Value Is CSS.ReturnStatementSyntax Then
                                If indexOfFirstReferencingStatement > e.Index Then
                                    indexOfFirstReferencingStatement = e.Index
                                End If
                                Exit For
                            End If
                        Next
                    End If
                    stmtWithIssues = parent.Statements(indexOfFirstReferencingStatement)
                ElseIf TypeOf node.Parent Is CSS.SwitchSectionSyntax Then
                    Dim parent As CSS.SwitchSectionSyntax = CType(node.Parent, CSS.SwitchSectionSyntax)
                    indexOfFirstReferencingStatement = parent.Statements.TakeWhile(Function(s As CSS.StatementSyntax) Not ContainsLocalFunctionReference(s, localFunctionSymbol, _semanticModel)).Count()
                    If indexOfFirstReferencingStatement >= parent.Statements.Count Then
                        stmtWithIssues = CType(parent.Parent, CSS.StatementSyntax)
                    Else
                        stmtWithIssues = parent.Statements(indexOfFirstReferencingStatement)
                    End If
                ElseIf TypeOf node.Parent Is CSS.GlobalStatementSyntax Then
                    stmtWithIssues = node
                End If

                Dim parameters As SeparatedSyntaxList(Of CSS.ParameterSyntax) = node.ParameterList.Parameters
                Dim vbParameters As New SeparatedSyntaxList(Of ParameterSyntax)
                If parameters.Any Then
                    For index As Integer = 0 To parameters.Count - 1
                        vbParameters = vbParameters.Add(DirectCast(parameters(index).Accept(_nodesVisitor), ParameterSyntax))
                    Next
                End If
                Dim parameterList As ParameterListSyntax = Factory.ParameterList(openParenToken, vbParameters, CloseParenToken)
                Dim iSReturnVoid As Boolean = node.ReturnType Is Nothing OrElse node.ReturnType.ToString = "void"
                Dim lambdaHeader As LambdaHeaderSyntax
                Dim kind As VB.SyntaxKind
                Dim endBlock As EndBlockStatementSyntax
                Dim csBraces As (openBrace As SyntaxToken, closeBrace As SyntaxToken) = node.Body.GetBraces
                Dim asClause As SimpleAsClauseSyntax

                Dim typeList As New List(Of TypeSyntax)
                For Each parameter As ParameterSyntax In parameterList.Parameters
                    typeList.Add(parameter.AsClause.Type)
                Next
                Dim returnType As TypeSyntax = Nothing
                Dim modifiers As SyntaxTokenList = Factory.TokenList(ConvertModifiers(node.Modifiers, _nodesVisitor.IsModule, TokenContext.LocalFunction))
                ' an async local function that yields can't be Async and Iterator in VB, its body feeds a channel that it returns
                Dim streamType As INamedTypeSymbol = Nothing
                Dim channelName As String = Nothing
                If node.Body IsNot Nothing AndAlso node.Modifiers.Any(CS.SyntaxKind.AsyncKeyword) AndAlso
                   node.Body.DescendantNodes(Function(n As Microsoft.CodeAnalysis.SyntaxNode) Not TypeOf n Is CSS.LocalFunctionStatementSyntax AndAlso Not TypeOf n Is CSS.AnonymousFunctionExpressionSyntax).OfType(Of CSS.YieldStatementSyntax).Any Then
                    streamType = NodesVisitor.GetAsyncStreamType(localFunctionSymbol.ReturnType)
                End If
                If streamType IsNot Nothing Then
                    channelName = _nodesVisitor.GetUniqueVariableNameInScope(node, "channel", _nodesVisitor._usedIdentifiers)
                    _localIteratorChannels(node) = channelName
                    _nodesVisitor.PrepareAsyncStreamParameters(node, node.Body, NodesVisitor.AsyncStreamTokenName(channelName))
                    modifiers = Factory.TokenList(modifiers.Where(Function(m As SyntaxToken) Not m.IsKind(VB.SyntaxKind.AsyncKeyword)))
                ElseIf node.DescendantNodes().OfType(Of CSS.YieldStatementSyntax).Any Then
                    modifiers = modifiers.Add(IteratorKeyword)
                End If

                If iSReturnVoid Then
                    kind = VB.SyntaxKind.MultiLineSubLambdaExpression
                    lambdaHeader = Factory.SubLambdaHeader(attributeLists:=Nothing, modifiers, parameterList, asClause:=Nothing)
                    endBlock = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword).WithConvertedTriviaFrom(csBraces.closeBrace).WithTrailingEol
                Else
                    returnType = DirectCast(node.ReturnType.Accept(_nodesVisitor), TypeSyntax).WithLeadingTrivia(SpaceTrivia)
                    If node.Modifiers.Any(CS.SyntaxKind.AsyncKeyword) AndAlso System.Text.RegularExpressions.Regex.IsMatch(returnType.ToString, "(^|\.)ValueTask(\(|$)") Then
                        ' VB only allows Async on Subs and on Functions that return Task
                        returnType = Factory.ParseTypeName(System.Text.RegularExpressions.Regex.Replace(returnType.ToString.Trim(), "(^|\.)ValueTask(\(|$)", "$1Task$2")).WithLeadingTrivia(SpaceTrivia)
                    End If
                    typeList.Add(returnType)
                    kind = VB.SyntaxKind.MultiLineSubLambdaExpression
                    lambdaHeader = Factory.FunctionLambdaHeader(attributeLists:=Nothing, modifiers, parameterList, Factory.SimpleAsClause(returnType))
                    endBlock = Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword).WithConvertedTriviaFrom(csBraces.closeBrace)
                End If
                Dim nameToken As SyntaxToken = _nodesVisitor.GenerateSafeVbToken(node.Identifier, node)
                Dim body As New SyntaxList(Of StatementSyntax)
                If node.Body IsNot Nothing Then
                    body = ReplaceStatementsWithMarkedStatements(node, node.Body.Accept(Me))
                    If channelName IsNot Nothing Then
                        body = _nodesVisitor.WrapAsyncStreamBody(node, streamType, body, channelName, NodesVisitor.AsyncStreamTokenName(channelName))
                    End If
                ElseIf node.ExpressionBody IsNot Nothing Then
                    If node.ExpressionBody.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        body = node.ExpressionBody.WithoutLeadingTrivia.GetExpressionBodyStatements(iSReturnVoid, _nodesVisitor)
                    Else
                        body = node.ExpressionBody.GetExpressionBodyStatements(iSReturnVoid, _nodesVisitor)
                    End If
                ElseIf node.AttributeLists.Count > 0 Then
                    Dim returnAttributes As New SyntaxList(Of AttributeListSyntax)
                    Dim functionStmtTrailingTrivia As SyntaxTriviaList
                    Dim attributes As List(Of AttributeListSyntax) = _nodesVisitor.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, functionStmtTrailingTrivia)
                    If TypeOf node Is CSS.LocalFunctionStatementSyntax Then
                        Dim dllMethodStatement As MethodStatementSyntax = Factory.FunctionStatement(Factory.List(attributes), modifiers, nameToken, Nothing, parameterList, Factory.SimpleAsClause(returnType), Nothing, Nothing)
                        Dim dllDecl As MethodBlockSyntax = Factory.MethodBlock(VB.SyntaxKind.FunctionBlock, dllMethodStatement, Factory.EndFunctionStatement.WithAppendedEol)
                        Dim classWithIssues As CSS.ClassDeclarationSyntax = node.GetAncestor(Of CSS.ClassDeclarationSyntax)()

                        classWithIssues.AddMarker(dllDecl, StatementHandlingOption.AddMethod, True)
                        Return Factory.SingletonList(Of StatementSyntax)(Factory.EmptyStatement())
                    Else
                        Throw UnreachableException()
                    End If
                End If
                If hoistGeneric Then
                    ' it uses nothing of the method around it, so it is a method of the type
                    Dim methodModifiers As New List(Of SyntaxToken) From {Factory.Token(VB.SyntaxKind.PrivateKeyword).WithTrailingTrivia(SpaceTrivia)}
                    If Not _nodesVisitor.IsModule AndAlso node.GetAncestor(Of CSS.MemberDeclarationSyntax)()?.ChildTokens().Any(Function(t As Microsoft.CodeAnalysis.SyntaxToken) t.IsKind(CS.SyntaxKind.StaticKeyword)) <> False Then
                        methodModifiers.Add(Factory.Token(VB.SyntaxKind.SharedKeyword).WithTrailingTrivia(SpaceTrivia))
                    End If
                    ' a dropped keyword (static) is an empty token that only carries the whitespace around it, which cannot be part of a modifier list
                    methodModifiers.AddRange(modifiers.Where(Function(m As SyntaxToken) m.Text.Length > 0 AndAlso Not m.IsKind(VB.SyntaxKind.PrivateKeyword, VB.SyntaxKind.SharedKeyword, VB.SyntaxKind.PublicKeyword)).Select(Function(m As SyntaxToken) m.WithoutTrivia.WithTrailingTrivia(SpaceTrivia)))
                    Dim typeParameters As TypeParameterListSyntax = If(node.TypeParameterList Is Nothing, Factory.TypeParameterList(Factory.SeparatedList(Of TypeParameterSyntax)()), DirectCast(node.TypeParameterList.Accept(_nodesVisitor), TypeParameterListSyntax))
                    ' the type parameters of the method around it that it uses
                    For Each outerTypeParameter As ITypeParameterSymbol In _nodesVisitor.GetHoistedOuterTypeParameters(node)
                        Dim outerSyntax As CSS.TypeParameterSyntax = TryCast(outerTypeParameter.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(), CSS.TypeParameterSyntax)
                        If outerSyntax IsNot Nothing Then
                            typeParameters = typeParameters.AddParameters(DirectCast(outerSyntax.Accept(_nodesVisitor), TypeParameterSyntax))
                        End If
                    Next
                    If typeParameters.Parameters.Count = 0 Then
                        typeParameters = Nothing
                    End If
                    If _nodesVisitor.GetHoistedName(node) <> node.Identifier.ValueText Then
                        nameToken = Factory.Identifier(_nodesVisitor.GetHoistedName(node))
                    End If
                    ' the variables it reads are passed by every call
                    For Each capture As NodesVisitor.HoistedCapture In hoistedCaptures
                        Dim captureParameter As ParameterSyntax = Factory.Parameter(Factory.ModifiedIdentifier(capture.Name)).WithAsClause(Factory.SimpleAsClause(Factory.ParseTypeName(capture.VbType).WithLeadingTrivia(SpaceTrivia)))
                        ' optional parameters come last, and the ParamArray one after them
                        Dim firstOptional As Integer = parameterList.Parameters.ToList().FindIndex(Function(p As ParameterSyntax) p.Modifiers.Any(VB.SyntaxKind.OptionalKeyword) OrElse p.Modifiers.Any(VB.SyntaxKind.ParamArrayKeyword))
                        parameterList = If(firstOptional < 0, parameterList.AddParameters(captureParameter), parameterList.WithParameters(parameterList.Parameters.Insert(firstOptional, captureParameter)))
                    Next
                    Dim hoistedBody As SyntaxList(Of StatementSyntax) = Factory.List(body.Where(Function(st As StatementSyntax) Not (TypeOf st Is EmptyStatementSyntax AndAlso Not st.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia AndAlso Not st.GetTrailingTrivia.ContainsCommentOrDirectiveTrivia)))
                    Dim hoisted As MethodBlockSyntax
                    If iSReturnVoid Then
                        hoisted = Factory.MethodBlock(VB.SyntaxKind.SubBlock, Factory.SubStatement(Nothing, Factory.TokenList(methodModifiers), nameToken, typeParameters, parameterList, Nothing, Nothing, Nothing).WithTrailingEol,
                                                      hoistedBody, Factory.EndSubStatement.WithTrailingEol)
                    Else
                        hoisted = Factory.MethodBlock(VB.SyntaxKind.FunctionBlock, Factory.FunctionStatement(Nothing, Factory.TokenList(methodModifiers), nameToken, typeParameters, parameterList, Factory.SimpleAsClause(returnType), Nothing, Nothing).WithTrailingEol,
                                                      hoistedBody, Factory.EndFunctionStatement.WithTrailingEol)
                    End If
                    node.GetAncestor(Of CSS.TypeDeclarationSyntax)().AddMarker(hoisted, StatementHandlingOption.AddMethod, True)
                    Return Factory.SingletonList(Of StatementSyntax)(Factory.EmptyStatement.WithLeadingTrivia(Factory.CommentTrivia($"' The generic local function {node.Identifier.ValueText} was moved to a method"), VbEolTrivia))
                End If
                If TypeOf node.Parent Is CSS.GlobalStatementSyntax AndAlso Not node.Identifier.IsMissing Then
                    ' A top-level local function is a member of the module that holds Main
                    Dim memberStatement As MethodStatementSyntax
                    Dim memberBlock As MethodBlockSyntax
                    ' An empty body is not a statement, only the whitespace between the braces
                    body = Factory.List(body.Where(Function(st As StatementSyntax) Not (TypeOf st Is EmptyStatementSyntax AndAlso Not st.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia AndAlso Not st.GetTrailingTrivia.ContainsCommentOrDirectiveTrivia)))
                    If iSReturnVoid Then
                        memberStatement = Factory.SubStatement(Nothing, modifiers, nameToken, Nothing, parameterList, Nothing, Nothing, Nothing).WithTrailingEol
                        memberBlock = Factory.MethodBlock(VB.SyntaxKind.SubBlock, memberStatement, body, Factory.EndSubStatement.WithTrailingEol)
                    Else
                        memberStatement = Factory.FunctionStatement(Nothing, modifiers, nameToken, Nothing, parameterList, Factory.SimpleAsClause(returnType), Nothing, Nothing).WithTrailingEol
                        memberBlock = Factory.MethodBlock(VB.SyntaxKind.FunctionBlock, memberStatement, body, Factory.EndFunctionStatement.WithTrailingEol)
                    End If
                    Return Factory.SingletonList(Of StatementSyntax)(memberBlock)
                ElseIf TypeOf node.Parent Is CSS.GlobalStatementSyntax Then
                    Return body
                End If
                If typeList.Any Then
                    Dim typeArguments As TypeArgumentListSyntax = FactoryTypeArgumentList(typeList)
                    Dim genericName As TypeSyntax = Factory.GenericName(Factory.Identifier(If(iSReturnVoid, "Action", "Func")), typeArguments)
                    asClause = Factory.SimpleAsClause(genericName)
                Else
                    asClause = Factory.SimpleAsClause(Factory.IdentifierName("Action"))
                End If
                If node.ExpressionBody?.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    body = body.Replace(body(0), body(0).WithConvertedLeadingTriviaFrom(node.ExpressionBody))
                    Dim block As CSS.BlockSyntax = TryCast(node.Parent, CSS.BlockSyntax)
                    If block IsNot Nothing Then
                        If block.CloseBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                            body = body.Add(Factory.EmptyStatement.WithConvertedLeadingTriviaFrom(block.CloseBraceToken))
                        End If
                    End If
                End If
                body = _nodesVisitor.AdjustUsingIfNeeded(body)
                Dim lambdaExpression As MultiLineLambdaExpressionSyntax = Factory.MultiLineLambdaExpression(
                                                            kind,
                                                            lambdaHeader.WithoutLeadingTrivia.WithTrailingEol,
                                                            body,
                                                            endBlock)
                Dim initializer As EqualsValueSyntax = Factory.EqualsValue(lambdaExpression)
                Dim dimStatement As LocalDeclarationStatementSyntax = FactoryDimStatement(nameToken, asClause, initializer).WithConvertedTrailingTriviaFrom(node)
                If localFunctionSymbol IsNot Nothing Then
                    _nodesVisitor._localFunctionNames(localFunctionSymbol) = nameToken.ValueText
                End If
                ' only worth a look when the lambda behaves differently: it calls itself, or is used above its declaration
                If LocalFunctionNeedsCheck(node, localFunctionSymbol) Then
                    dimStatement = dimStatement.WithPrependedLeadingTrivia(Factory.CommentTrivia($"' TODO Check: Local function was replaced with Lambda"))
                End If
                If stmtWithIssues.Equals(node) Then
                    Return Factory.SingletonList(Of StatementSyntax)(dimStatement.WithConvertedTriviaFrom(node))
                End If
                Return Factory.SingletonList(Of StatementSyntax)(dimStatement)
            End Function

            Private Function LocalFunctionNeedsCheck(node As CSS.LocalFunctionStatementSyntax, symbol As IMethodSymbol) As Boolean
                If symbol Is Nothing OrElse node.Parent Is Nothing Then
                    Return True
                End If
                Dim name As String = node.Identifier.ValueText
                For Each reference As CSS.IdentifierNameSyntax In node.Parent.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)()
                    If reference.Identifier.ValueText <> name Then
                        Continue For
                    End If
                    If Not SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(reference).Symbol, symbol) Then
                        Continue For
                    End If
                    ' a call inside itself, or before the declaration
                    If node.Span.Contains(reference.Span) OrElse reference.SpanStart < node.SpanStart Then
                        Return True
                    End If
                Next
                Return False
            End Function

            Public Overrides Function VisitLockStatement(node As CSS.LockStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim lockStmt As SyncLockStatementSyntax = Factory.SyncLockStatement(DirectCast(node.Expression?.Accept(_nodesVisitor), ExpressionSyntax)).WithConvertedLeadingTriviaFrom(node)
                Dim csBraces As (openBrace As SyntaxToken, closeBrace As SyntaxToken)
                Dim openBraceLeadingTrivia As SyntaxTriviaList = csBraces.openBrace.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)
                Dim closingBraceTrailingTrivia As SyntaxTriviaList = csBraces.closeBrace.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)

                Dim statements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                Dim endSyncLockStmt As EndBlockStatementSyntax = Factory.EndSyncLockStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SyncLockKeyword).
                                                                                    WithLeadingTrivia(closingBraceTrailingTrivia).
                                                                                    WithAppendedTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList()).
                                                                                    WithTrailingEol
                Dim lockBlock As SyncLockBlockSyntax = Factory.SyncLockBlock(lockStmt.WithTrailingEol,
                                                                             statements,
                                                                             endSyncLockStmt)
                Return ReplaceOneStatementWithMarkedStatements(node, lockBlock)
            End Function

            Public Overrides Function VisitReturnStatement(node As CSS.ReturnStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim stmt As StatementSyntax
                Dim movedLeadingTrivia As New SyntaxTriviaList
                Dim expression As ExpressionSyntax
                If node.Expression Is Nothing Then
                    stmt = Factory.ReturnStatement.
                                        WithConvertedTriviaFrom(node).
                                        WithTrailingEol
                Else
                    expression = DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax)
                    ' TODO Handle ref expressions
                    If expression IsNot Nothing Then
                        movedLeadingTrivia = movedLeadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                        Dim properyDecl As CSS.PropertyDeclarationSyntax = TryCast(node.Parent?.Parent?.Parent?.Parent, CSS.PropertyDeclarationSyntax)
                        Dim exprBody As VBS.SimpleNameSyntax = TryCast(expression, VBS.SimpleNameSyntax)
                        If properyDecl IsNot Nothing AndAlso exprBody IsNot Nothing AndAlso properyDecl.Identifier.ValueText.Equals(exprBody.Identifier.ValueText, StringComparison.InvariantCultureIgnoreCase) Then
                           If expression.HasLeadingTrivia AndAlso Not expression.GetLeadingTrivia.ContainsEndIfTrivia Then
                                movedLeadingTrivia = movedLeadingTrivia.AddRange(expression.GetLeadingTrivia)
                            Else
                                node.AddMarker(Factory.EmptyStatement.WithLeadingTrivia(expression.GetLeadingTrivia), StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=False)
                            End If
                            expression = Factory.SimpleMemberAccessExpression(MeExpression, exprBody.WithLeadingTrivia()).WithLeadingTrivia(SpaceTrivia)
                            movedLeadingTrivia = movedLeadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                             expression = expression?.WithLeadingTrivia(SpaceTrivia)
                        End If
                    End If
                    stmt = Factory.ReturnStatement(expression?.WithLeadingTrivia(SpaceTrivia)).
                                            WithLeadingTrivia(movedLeadingTrivia).
                                            WithTrailingTrivia(node.SemicolonToken.TrailingTrivia.ConvertTriviaList()).
                                            WithTrailingEol
                End If
                Return ReplaceOneStatementWithMarkedStatements(node, stmt)
            End Function

            Public Overrides Function VisitSwitchStatement(node As CSS.SwitchStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim stmt As StatementSyntax
                _blockInfo.Push(New BlockInfo() With {.SwitchNumber = _switchCount})
                ' a switch inside this one is done before this one, the number is taken when it starts
                _switchCount += 1
                Try
                    Dim blocks As List(Of CaseBlockSyntax) = node.Sections.Select(AddressOf Me.ConvertSwitchSection).ToList
                    If _blockInfo.Peek()._goToCaseExpressions.Any AndAlso SwitchSelectsTrue(node) Then
                        ' The case clauses are conditions, so the target of a goto case is found through the labels of the C# sections
                        For sectionIndex As Integer = 0 To blocks.Count - 1
                            For Each label As CSS.SwitchLabelSyntax In node.Sections(sectionIndex).Labels
                                Dim labelValue As CSS.ExpressionSyntax = Nothing
                                If TypeOf label Is CSS.CaseSwitchLabelSyntax Then
                                    labelValue = DirectCast(label, CSS.CaseSwitchLabelSyntax).Value
                                ElseIf TypeOf label Is CSS.CasePatternSwitchLabelSyntax AndAlso TypeOf DirectCast(label, CSS.CasePatternSwitchLabelSyntax).Pattern Is CSS.ConstantPatternSyntax Then
                                    labelValue = DirectCast(DirectCast(label, CSS.CasePatternSwitchLabelSyntax).Pattern, CSS.ConstantPatternSyntax).Expression
                                End If
                                If labelValue Is Nothing Then
                                    Continue For
                                End If
                                Dim converted As VB.VisualBasicSyntaxNode = labelValue.Accept(_nodesVisitor)
                                If _blockInfo.Peek()._goToCaseExpressions.Any(Function(g As VB.VisualBasicSyntaxNode) g.IsEquivalentTo(converted.WithoutTrivia)) Then
                                    blocks(sectionIndex) = blocks(sectionIndex).WithStatements(blocks(sectionIndex).Statements.Insert(0, Factory.LabelStatement(Me.MakeGotoSwitchLabel(converted.WithoutTrivia))))
                                End If
                            Next
                        Next
                    End If
                    Dim orderedBlocks As New List(Of CaseBlockSyntax)
                    Dim caseElseIndex As Integer = -1
                    For blockIndex As Integer = 0 To blocks.Count - 1
                        If blocks(blockIndex).IsKind(VB.SyntaxKind.CaseElseBlock) Then
                            caseElseIndex = blockIndex
                        Else
                            orderedBlocks.Add(blocks(blockIndex))
                        End If
                    Next
                    If caseElseIndex >= 0 Then
                        orderedBlocks.Add(blocks(caseElseIndex))
                    End If
                    Dim expression As ExpressionSyntax = Nothing
                    Dim patternSwitch As CSS.CasePatternSwitchLabelSyntax = TryCast(node.Sections.FirstOrDefault()?.Labels.FirstOrDefault(), CSS.CasePatternSwitchLabelSyntax)
                    If SwitchSelectsTrue(node) Then
                        expression = Factory.TrueLiteralExpression(TrueKeyword)
                    ElseIf patternSwitch IsNot Nothing Then
                        If TypeOf patternSwitch.Pattern Is CSS.DeclarationPatternSyntax Then
                            expression = Factory.TrueLiteralExpression(TrueKeyword)
                        ElseIf TypeOf patternSwitch.Pattern Is CSS.VarPatternSyntax Then
                            ' TODO Handle
                        ElseIf TypeOf patternSwitch.Pattern Is CSS.ConstantPatternSyntax Then
                            expression = CType(patternSwitch.Pattern.Accept(_nodesVisitor), ExpressionSyntax)
                        ElseIf TypeOf patternSwitch.Pattern Is CSS.RecursivePatternSyntax Then
                            ' TODO Handle
                        Else
                            Stop
                        End If
                    End If
                    Dim endSelectStmt As EndBlockStatementSyntax = Factory.EndBlockStatement(
                                                                    VB.SyntaxKind.EndSelectStatement,
                                                                    EndKeyword.WithTrailingTrivia(SpaceTrivia),
                                                                    SelectKeyword).
                                                                        WithConvertedTriviaFrom(node.CloseBraceToken).
                                                                        WithTrailingEol
                    stmt = Factory.SelectBlock(
                                Factory.SelectStatement(SelectKeyword,
                                                            CaseKeyword,
                                                            If(expression, DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax))
                                                            ).WithTrailingEol,
                                Factory.List(nodes:=Me.AddLabels(blocks:=orderedBlocks.ToArray,
                                               gotoLabels:=_blockInfo.Peek()._goToCaseExpressions)
                                               ),
                                endSelectStmt
                                )
                Finally
                    _blockInfo.Pop()
                End Try
                Return ReplaceOneStatementWithMarkedStatements(node, stmt.WithConvertedLeadingTriviaFrom(node))
            End Function

            Public Overrides Function VisitThrowStatement(node As CSS.ThrowStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim stmt As StatementSyntax = If(node.Expression Is Nothing,
                            Factory.ThrowStatement().WithTrailingEol,
                            Factory.ThrowStatement(DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax)))
                Return ReplaceStatementsWithMarkedStatements(node, Factory.SingletonList(stmt.WithConvertedTriviaFrom(node).WithTrailingEol))
            End Function

            Public Overrides Function VisitTryStatement(node As CSS.TryStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim tryStmt As TryStatementSyntax = Factory.TryStatement.WithTrailingEol
                Dim catchBlocks As SyntaxList(Of CatchBlockSyntax) = Factory.List(IndexedSelect(node.Catches, AddressOf Me.ConvertCatchClause))
                Dim newTriviaList As New SyntaxTriviaList
                For blockIndex As Integer = 0 To catchBlocks.Count - 1
                    Dim catchBlock As CatchBlockSyntax = catchBlocks(blockIndex)
                    If catchBlock.Statements.Any AndAlso catchBlock.Statements(0).IsKind(VB.SyntaxKind.EmptyStatement) Then
                        Dim tempTriviaList As SyntaxTriviaList = catchBlock.Statements(0).GetTrailingTrivia
                        newTriviaList = newTriviaList.AddRange(catchBlock.GetBraces().Item2.LeadingTrivia)
                        catchBlocks.Replace(catchBlocks(blockIndex), Factory.CatchBlock(catchBlock.CatchStatement.WithLeadingTrivia(newTriviaList)))
                        newTriviaList = tempTriviaList
                    Else
                        catchBlocks = catchBlocks.Replace(catchBlock, catchBlock.WithLeadingTrivia(newTriviaList))
                        newTriviaList = New SyntaxTriviaList
                    End If
                Next
                If catchBlocks.Count - 1 >= 0 Then
                    catchBlocks = catchBlocks.Replace(catchBlocks(0), catchBlocks(0).WithConvertedTriviaFrom(node.Block.CloseBraceToken).WithTrailingEol)
                End If
                Dim finallyBlock As FinallyBlockSyntax = Nothing
                If node.Finally IsNot Nothing Then
                    Dim finallyStatements As SyntaxList(Of StatementSyntax) =
                        Me.ConvertBlock(node.Finally.Block,
                            openBraceLeadingTrivia,
                            closingBraceTrailingTrivia
                                        )
                    finallyBlock = Factory.FinallyBlock(Factory.FinallyStatement.WithLeadingTrivia(newTriviaList).WithTrailingEol, finallyStatements)
                    newTriviaList = New SyntaxTriviaList
                    If finallyBlock.Statements(0).IsKind(VB.SyntaxKind.EmptyStatement) Then
                        newTriviaList = newTriviaList.AddRange(finallyBlock.Statements(0).GetTrailingTrivia)
                        finallyBlock = finallyBlock.WithTrailingTrivia(VbEolTrivia)
                    End If
                End If
                Dim endTryStmt As EndBlockStatementSyntax = Factory.EndTryStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), TryKeyword).WithTrailingEol
                If node.Catches.Any Then
                    endTryStmt = endTryStmt.WithConvertedTriviaFrom(node.Catches.Last.Block.GetBraces.Item2)
                Else
                    endTryStmt = endTryStmt.WithLeadingTrivia(closingBraceTrailingTrivia)
                End If
                If newTriviaList.Any Then
                    endTryStmt = endTryStmt.WithLeadingTrivia(newTriviaList)
                End If
                Dim tryBlockStatements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Block, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If closingBraceTrailingTrivia.Any Then
                    If finallyBlock IsNot Nothing Then
                        finallyBlock = finallyBlock.WithPrependedLeadingTrivia(closingBraceTrailingTrivia)
                    End If
                End If

                If catchBlocks.Any AndAlso EndsWithSimilarTrivia(tryBlockStatements.LastOrDefault.GetLeadingTrivia, catchBlocks.FirstOrDefault.GetLeadingTrivia) Then
                    If tryBlockStatements.LastOrDefault.IsKind(VB.SyntaxKind.EmptyStatement) Then
                        tryBlockStatements = tryBlockStatements.RemoveAt(tryBlockStatements.Count - 1)
                    End If
                End If

                Dim block As TryBlockSyntax = Factory.TryBlock(tryStmt,
                                                                tryBlockStatements,
                                                                catchBlocks,
                                                                finallyBlock,
                                                                endTryStmt
                                                                )
                Dim awaitInFinallyComment As Boolean = False
                If block.FinallyBlock IsNot Nothing AndAlso block.FinallyBlock.Statements.Any(Function(s As StatementSyntax) ContainsAwait(s)) Then
                    Dim hasJump As Boolean = Not Me.CanMoveFinally(node, block)
                    If hasJump Then
                        awaitInFinallyComment = True
                    Else
                        Return ReplaceStatementsWithMarkedStatements(node, Me.MoveAwaitOutOfFinally(node, block).ToList)
                    End If
                End If
                If block.CatchBlocks.Any(Function(c As CatchBlockSyntax) ContainsAwait(c)) Then
                    Return ReplaceStatementsWithMarkedStatements(node, Me.MoveAwaitOutOfCatch(node, block).Select(Function(s As StatementSyntax) s).ToList)
                End If
                Dim converted As StatementSyntax = block.WithConvertedTriviaFrom(node)
                If awaitInFinallyComment Then
                    converted = converted.WithPrependedLeadingTrivia(Factory.CommentTrivia("' TODO: Visual Basic does not allow Await in a Finally block, and a Return, Exit, Continue or GoTo in the Try would skip it"), VbEolTrivia)
                End If
                Return ReplaceOneStatementWithMarkedStatements(node, converted)
            End Function

            ''' <summary>
            ''' The code of a finally can follow the Try if nothing but a Return, which is remembered, leaves it.
            ''' </summary>
            Private Function CanMoveFinally(node As CS.CSharpSyntaxNode, block As TryBlockSyntax) As Boolean
                Dim withoutFinally As TryBlockSyntax = block.WithFinallyBlock(Nothing)
                Dim inside As List(Of SyntaxNode) = withoutFinally.DescendantNodes(Function(n As SyntaxNode) Not TypeOf n Is LambdaExpressionSyntax).ToList
                For Each jump As SyntaxNode In inside
                    If TypeOf jump Is GoToStatementSyntax Then
                        Return False
                    End If
                    Dim isExit As Boolean = TypeOf jump Is ExitStatementSyntax
                    If isExit OrElse TypeOf jump Is ContinueStatementSyntax Then
                        ' fine as long as the loop or Select it leaves is inside the Try too
                        Dim exitKind As VB.SyntaxKind = VB.VisualBasicExtensions.Kind(jump)
                        Dim target As Func(Of SyntaxNode, Boolean) = Function(a As SyntaxNode) As Boolean
                                                                         Select Case exitKind
                                                                             Case VB.SyntaxKind.ExitWhileStatement, VB.SyntaxKind.ContinueWhileStatement
                                                                                 Return TypeOf a Is WhileBlockSyntax
                                                                             Case VB.SyntaxKind.ExitForStatement, VB.SyntaxKind.ContinueForStatement
                                                                                 Return TypeOf a Is ForBlockSyntax OrElse TypeOf a Is ForEachBlockSyntax
                                                                             Case VB.SyntaxKind.ExitDoStatement, VB.SyntaxKind.ContinueDoStatement
                                                                                 Return TypeOf a Is DoLoopBlockSyntax
                                                                             Case VB.SyntaxKind.ExitSelectStatement
                                                                                 Return TypeOf a Is SelectBlockSyntax
                                                                             Case Else
                                                                                 Return False
                                                                         End Select
                                                                     End Function
                        If Not jump.Ancestors().TakeWhile(Function(a As SyntaxNode) Not a.Equals(withoutFinally)).Any(target) Then
                            Return False
                        End If
                    End If
                Next
                Dim returns As List(Of ReturnStatementSyntax) = inside.OfType(Of ReturnStatementSyntax).ToList
                If Not returns.Any Then
                    Return True
                End If
                Dim hasValueUnused As Boolean
                Dim typeUnused As TypeSyntax = Nothing
                If Not Me.TryGetReturnValueType(node, hasValueUnused, typeUnused) Then
                    Return False
                End If
                ' a one line If can't take the extra statements (a Return in a Try inside of the Try leaves with a GoTo, see MoveAwaitOutOfFinally)
                Return Not returns.Any(Function(r As ReturnStatementSyntax) TypeOf r.Parent Is SingleLineIfStatementSyntax OrElse TypeOf r.Parent Is SingleLineElseClauseSyntax)
            End Function

            Private Shared Function ContainsAwait(catchBlock As CatchBlockSyntax) As Boolean
                Return catchBlock.Statements.Any(Function(s As StatementSyntax) ContainsAwait(s))
            End Function

            Private Shared Function ContainsAwait(statement As StatementSyntax) As Boolean
                Return statement.DescendantNodesAndSelf(Function(n As SyntaxNode) Not TypeOf n Is LambdaExpressionSyntax).OfType(Of AwaitExpressionSyntax).Any
            End Function

            ''' <summary>
            ''' VB does not allow Await in a Finally block. The exception of the Try is remembered, the code of
            ''' the Finally follows the End Try and then rethrows it.
            ''' </summary>
            Private Function MoveAwaitOutOfFinally(node As CS.CSharpSyntaxNode, block As TryBlockSyntax) As List(Of StatementSyntax)
                Dim withoutFinally As TryBlockSyntax = block.WithFinallyBlock(Nothing)
                Dim hasValue As Boolean
                Dim valueType As TypeSyntax = Nothing
                Dim resultName As String = Nothing
                Dim returnedName As String = Nothing
                Dim returns As List(Of ReturnStatementSyntax) = withoutFinally.DescendantNodes(Function(n As SyntaxNode) Not TypeOf n Is LambdaExpressionSyntax).OfType(Of ReturnStatementSyntax).ToList
                Dim leaveLabel As String = Nothing
                If returns.Any Then
                    Me.TryGetReturnValueType(node, hasValue, valueType)
                    resultName = If(hasValue, _nodesVisitor.GetUniqueVariableNameInScope(node, "result", _nodesVisitor._usedIdentifiers), Nothing)
                    returnedName = _nodesVisitor.GetUniqueVariableNameInScope(node, "returned", _nodesVisitor._usedIdentifiers)
                    Dim marker As New SyntaxAnnotation
                    withoutFinally = withoutFinally.ReplaceNodes(returns, Function(o As ReturnStatementSyntax, r As ReturnStatementSyntax) r.WithAdditionalAnnotations(marker))
                    Do
                        Dim target As ReturnStatementSyntax = withoutFinally.GetAnnotatedNodes(marker).OfType(Of ReturnStatementSyntax).FirstOrDefault
                        If target Is Nothing Then
                            Exit Do
                        End If
                        Dim replacement As New List(Of SyntaxNode)
                        If hasValue AndAlso target.Expression IsNot Nothing Then
                            replacement.Add(Factory.SimpleAssignmentStatement(Factory.IdentifierName(resultName), target.Expression.WithoutTrivia).WithLeadingTrivia(target.GetLeadingTrivia).WithTrailingEol)
                        End If
                        replacement.Add(Factory.SimpleAssignmentStatement(Factory.IdentifierName(returnedName), Factory.TrueLiteralExpression(TrueKeyword)).WithTrailingEol)
                        ' Exit Try only leaves the innermost Try, a Return inside of a Try that is inside of this one jumps to after it
                        Dim innerTry As TryBlockSyntax = target.Ancestors().OfType(Of TryBlockSyntax).FirstOrDefault
                        If innerTry IsNot Nothing AndAlso innerTry.Parent IsNot Nothing Then
                            If leaveLabel Is Nothing Then
                                leaveLabel = _nodesVisitor.GetUniqueVariableNameInScope(node, "leaveTry", _nodesVisitor._usedIdentifiers)
                            End If
                            replacement.Add(Factory.ParseExecutableStatement($"GoTo {leaveLabel}").WithTrailingEol)
                        Else
                            replacement.Add(Factory.ParseExecutableStatement("Exit Try").WithTrailingEol)
                        End If
                        withoutFinally = withoutFinally.ReplaceNode(target, replacement)
                    Loop
                End If
                Dim core As New List(Of StatementSyntax)
                If withoutFinally.CatchBlocks.Any(Function(c As CatchBlockSyntax) ContainsAwait(c)) Then
                    core.AddRange(Me.MoveAwaitOutOfCatch(node, withoutFinally))
                ElseIf withoutFinally.CatchBlocks.Any Then
                    core.Add(withoutFinally)
                Else
                    core.AddRange(withoutFinally.Statements)
                End If
                Dim pendingName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "pending", _nodesVisitor._usedIdentifiers)
                Dim sourceName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "failure", _nodesVisitor._usedIdentifiers)
                Dim pending As IdentifierNameSyntax = Factory.IdentifierName(pendingName)
                Dim catchAll As CatchBlockSyntax = Factory.CatchBlock(
                    Factory.CatchStatement(Factory.IdentifierName(sourceName), Factory.SimpleAsClause(Factory.ParseTypeName("Exception")), Nothing).WithTrailingEol,
                    Factory.SingletonList(Of StatementSyntax)(Factory.SimpleAssignmentStatement(pending, Factory.IdentifierName(sourceName)).WithTrailingEol))
                Dim outerTry As TryBlockSyntax = Factory.TryBlock(Factory.TryStatement.WithTrailingEol, Factory.List(core.Select(Function(s As StatementSyntax) s.WithTrailingEol)), Factory.SingletonList(catchAll), Nothing, Factory.EndTryStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), TryKeyword).WithTrailingEol)
                Dim statements As New List(Of StatementSyntax)
                If returnedName IsNot Nothing Then
                    statements.Add(FactoryDimStatement(returnedName, Factory.SimpleAsClause(Factory.PredefinedType(BooleanKeyword)), Factory.EqualsValue(Factory.FalseLiteralExpression(Factory.Token(VB.SyntaxKind.FalseKeyword)))).WithTrailingEol)
                    If hasValue Then
                        statements.Add(FactoryDimStatement(resultName, Factory.SimpleAsClause(valueType), Factory.EqualsValue(NothingExpression)).WithTrailingEol)
                    End If
                End If
                statements.Add(FactoryDimStatement(pendingName, Factory.SimpleAsClause(Factory.ParseTypeName("Exception")), Factory.EqualsValue(NothingExpression)).WithTrailingEol)
                statements.Add(outerTry)
                If leaveLabel IsNot Nothing Then
                    statements.Add(Factory.ParseExecutableStatement($"{leaveLabel}:").WithTrailingEol)
                End If
                statements.AddRange(block.FinallyBlock.Statements)
                statements.Add(Factory.MultiLineIfBlock(
                    Factory.IfStatement(IfKeyword.WithTrailingTrivia(SpaceTrivia), Factory.IsNotExpression(pending, NothingExpression), ThenKeyword).WithTrailingEol,
                    Factory.SingletonList(Of StatementSyntax)(Factory.ExpressionStatement(Factory.ParseExpression($"System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture({pendingName}).Throw()")).WithTrailingEol),
                    Nothing,
                    Nothing,
                    Factory.EndIfStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), IfKeyword).WithTrailingEol))
                If returnedName IsNot Nothing Then
                    statements.Add(Factory.MultiLineIfBlock(
                        Factory.IfStatement(IfKeyword.WithTrailingTrivia(SpaceTrivia), Factory.IdentifierName(returnedName), ThenKeyword).WithTrailingEol,
                        Factory.SingletonList(Of StatementSyntax)(If(hasValue, Factory.ReturnStatement(Factory.IdentifierName(resultName)), Factory.ReturnStatement).WithTrailingEol),
                        Nothing,
                        Nothing,
                        Factory.EndIfStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), IfKeyword).WithTrailingEol))
                End If
                statements(0) = statements(0).WithConvertedLeadingTriviaFrom(node)
                Return statements
            End Function

            ''' <summary>
            ''' VB does not allow Await in a Catch block. The exception is remembered there, and the body
            ''' of the catch runs after the End Try, a Finally block then encloses all of it.
            ''' </summary>
            Private Function MoveAwaitOutOfCatch(node As CS.CSharpSyntaxNode, block As TryBlockSyntax) As List(Of StatementSyntax)
                Dim declarations As New List(Of StatementSyntax)
                Dim afterTry As New List(Of StatementSyntax)
                Dim newCatchBlocks As New List(Of CatchBlockSyntax)
                For Each catchBlock As CatchBlockSyntax In block.CatchBlocks
                    If Not ContainsAwait(catchBlock) Then
                        newCatchBlocks.Add(catchBlock)
                        Continue For
                    End If
                    Dim captureName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "caught", _nodesVisitor._usedIdentifiers)
                    Dim capture As IdentifierNameSyntax = Factory.IdentifierName(captureName)
                    Dim catchStatement As CatchStatementSyntax = catchBlock.CatchStatement
                    Dim exceptionName As String = catchStatement.IdentifierName?.Identifier.ValueText
                    Dim condition As ExpressionSyntax
                    Dim body As SyntaxList(Of StatementSyntax) = catchBlock.Statements
                    Dim remember As StatementSyntax
                    If exceptionName IsNot Nothing AndAlso catchStatement.AsClause IsNot Nothing Then
                        declarations.Add(FactoryDimStatement(captureName, Factory.SimpleAsClause(catchStatement.AsClause.Type.WithoutTrivia), Factory.EqualsValue(NothingExpression)).WithTrailingEol)
                        remember = Factory.SimpleAssignmentStatement(capture, Factory.IdentifierName(exceptionName)).WithTrailingEol
                        condition = Factory.IsNotExpression(capture, NothingExpression)
                        body = Factory.List(body.Select(Function(s As StatementSyntax) DirectCast(New CaughtVariableRewriter(exceptionName, captureName).Visit(s), StatementSyntax)))
                    Else
                        declarations.Add(FactoryDimStatement(captureName, Factory.SimpleAsClause(Factory.PredefinedType(BooleanKeyword)), Factory.EqualsValue(Factory.FalseLiteralExpression(Factory.Token(VB.SyntaxKind.FalseKeyword)))).WithTrailingEol)
                        remember = Factory.SimpleAssignmentStatement(capture, Factory.TrueLiteralExpression(TrueKeyword)).WithTrailingEol
                        condition = capture
                    End If
                    newCatchBlocks.Add(catchBlock.WithStatements(Factory.SingletonList(remember)))
                    Dim ifBlock As StatementSyntax = Factory.MultiLineIfBlock(
                        Factory.IfStatement(IfKeyword.WithTrailingTrivia(SpaceTrivia), condition, ThenKeyword).WithTrailingEol,
                        body,
                        Nothing,
                        Nothing,
                        Factory.EndIfStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), IfKeyword).WithTrailingEol)
                    afterTry.Add(ifBlock)
                Next
                Dim innerTry As TryBlockSyntax = block.WithCatchBlocks(Factory.List(newCatchBlocks)).WithFinallyBlock(Nothing)
                Dim statements As New List(Of StatementSyntax)(declarations)
                statements.Add(innerTry)
                statements.AddRange(afterTry)
                If block.FinallyBlock IsNot Nothing Then
                    Dim outerTry As TryBlockSyntax = Factory.TryBlock(Factory.TryStatement.WithTrailingEol, Factory.List(statements), Nothing, block.FinallyBlock, Factory.EndTryStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), TryKeyword).WithTrailingEol)
                    Return New List(Of StatementSyntax) From {outerTry.WithConvertedTriviaFrom(node)}
                End If
                statements(0) = statements(0).WithConvertedLeadingTriviaFrom(node)
                Return statements
            End Function

            ''' <summary>
            ''' The type a Return of the method around node has to supply, nothing for a Sub or a Task.
            ''' </summary>
            Private Function TryGetReturnValueType(node As CS.CSharpSyntaxNode, ByRef hasValue As Boolean, ByRef valueType As TypeSyntax) As Boolean
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetEnclosingSymbol(node.SpanStart), IMethodSymbol)
                If method Is Nothing Then
                    Return False
                End If
                Dim returnType As ITypeSymbol = method.ReturnType
                If method.IsAsync Then
                    Dim named As INamedTypeSymbol = TryCast(returnType, INamedTypeSymbol)
                    returnType = If(named IsNot Nothing AndAlso named.IsGenericType AndAlso named.TypeArguments.Length = 1, named.TypeArguments(0), Nothing)
                ElseIf method.ReturnsVoid Then
                    returnType = Nothing
                End If
                hasValue = returnType IsNot Nothing
                valueType = If(hasValue, returnType.ConvertToType, Nothing)
                Return True
            End Function

            Private NotInheritable Class CaughtVariableRewriter
                Inherits VB.VisualBasicSyntaxRewriter

                Private ReadOnly _from As String
                Private ReadOnly _to As String

                Friend Sub New(from As String, [to] As String)
                    _from = from
                    _to = [to]
                End Sub

                Public Overrides Function VisitIdentifierName(node As IdentifierNameSyntax) As SyntaxNode
                    If String.Equals(node.Identifier.ValueText, _from, StringComparison.OrdinalIgnoreCase) AndAlso Not TypeOf node.Parent Is QualifiedNameSyntax AndAlso
                       Not (TypeOf node.Parent Is MemberAccessExpressionSyntax AndAlso DirectCast(node.Parent, MemberAccessExpressionSyntax).Name Is node) Then
                        Return node.WithIdentifier(Factory.Identifier(_to).WithTriviaFrom(node.Identifier))
                    End If
                    Return MyBase.VisitIdentifierName(node)
                End Function

                Public Overrides Function VisitThrowStatement(node As ThrowStatementSyntax) As SyntaxNode
                    If node.Expression Is Nothing Then
                        ' a bare Throw is only allowed inside the Catch
                        Return Factory.ExpressionStatement(Factory.ParseExpression($"System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture({_to}).Throw()")).WithTriviaFrom(node)
                    End If
                    Return MyBase.VisitThrowStatement(node)
                End Function
            End Class

            Public Overrides Function VisitUnsafeStatement(node As CSS.UnsafeStatementSyntax) As SyntaxList(Of StatementSyntax)
                Return Factory.SingletonList(Of StatementSyntax)(FlagUnsupportedStatements(node, "Unsafe statement", commentOutOriginalStatements:=True))
            End Function

            ''' <summary>
            ''' How the dispose of an await using is written for the statements it covers, by the jumps that can leave them (return, goto, break or continue of a statement around them).
            ''' </summary>
            Private Sub ClassifyAwaitUsing(statements As IEnumerable(Of CSS.StatementSyntax), boundary As Microsoft.CodeAnalysis.SyntaxNode, anchor As CS.CSharpSyntaxNode, ByRef mode As NodesVisitor.AwaitUsingMode, ByRef returnType As String)
                mode = NodesVisitor.AwaitUsingMode.Pending
                returnType = Nothing
                Dim hasReturn As Boolean = False
                Dim hasJump As Boolean = False
                For Each statement As CSS.StatementSyntax In statements.SelectMany(Function(st As CSS.StatementSyntax) st.DescendantNodesAndSelf(Function(n As Microsoft.CodeAnalysis.SyntaxNode) Not TypeOf n Is CSS.LocalFunctionStatementSyntax AndAlso Not TypeOf n Is CSS.AnonymousFunctionExpressionSyntax).OfType(Of CSS.StatementSyntax)())
                    If TypeOf statement Is CSS.ReturnStatementSyntax Then
                        hasReturn = True
                    ElseIf TypeOf statement Is CSS.YieldStatementSyntax Then
                        ' yield return hands over a value and goes on, yield break leaves
                        hasReturn = hasReturn OrElse statement.IsKind(CS.SyntaxKind.YieldBreakStatement)
                    ElseIf TypeOf statement Is CSS.GotoStatementSyntax Then
                        Dim internalTarget As Boolean
                        If statement.IsKind(CS.SyntaxKind.GotoStatement) Then
                            Dim labelName As String = TryCast(DirectCast(statement, CSS.GotoStatementSyntax).Expression, CSS.IdentifierNameSyntax)?.Identifier.ValueText
                            internalTarget = labelName IsNot Nothing AndAlso statements.Any(Function(st As CSS.StatementSyntax) st.DescendantNodesAndSelf().OfType(Of CSS.LabeledStatementSyntax).Any(Function(l As CSS.LabeledStatementSyntax) l.Identifier.ValueText = labelName))
                        Else
                            internalTarget = statement.Ancestors().TakeWhile(Function(a As Microsoft.CodeAnalysis.SyntaxNode) a IsNot boundary).Any(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.SwitchStatementSyntax)
                        End If
                        If Not internalTarget Then
                            hasJump = True
                        End If
                    Else
                        Dim isBreak As Boolean = TypeOf statement Is CSS.BreakStatementSyntax
                        If isBreak OrElse TypeOf statement Is CSS.ContinueStatementSyntax Then
                            Dim owner As Microsoft.CodeAnalysis.SyntaxNode = statement.Ancestors().TakeWhile(Function(a As Microsoft.CodeAnalysis.SyntaxNode) a IsNot boundary).FirstOrDefault(
                                Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.WhileStatementSyntax OrElse TypeOf a Is CSS.DoStatementSyntax OrElse TypeOf a Is CSS.ForStatementSyntax OrElse
                                    TypeOf a Is CSS.ForEachStatementSyntax OrElse TypeOf a Is CSS.ForEachVariableStatementSyntax OrElse (isBreak AndAlso TypeOf a Is CSS.SwitchStatementSyntax))
                            If owner Is Nothing Then
                                hasJump = True
                            End If
                        End If
                    End If
                Next
                If Not hasReturn Then
                    If hasJump Then
                        mode = NodesVisitor.AwaitUsingMode.Returning
                    End If
                    Return
                End If
                mode = NodesVisitor.AwaitUsingMode.Blocking
                If Me.GetAsyncIteratorChannel(anchor) IsNot Nothing Then
                    mode = NodesVisitor.AwaitUsingMode.Returning
                    Return
                End If
                Dim ownerNode As Microsoft.CodeAnalysis.SyntaxNode = anchor.Ancestors().FirstOrDefault(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.MethodDeclarationSyntax OrElse TypeOf a Is CSS.LocalFunctionStatementSyntax OrElse TypeOf a Is CSS.AnonymousFunctionExpressionSyntax)
                If ownerNode Is Nothing Then
                    If anchor.Ancestors().Any(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.GlobalStatementSyntax) Then
                        ' top-level statements, a return with a value is the exit code
                        mode = NodesVisitor.AwaitUsingMode.Returning
                        If statements.Any(Function(st As CSS.StatementSyntax) st.DescendantNodesAndSelf(Function(n As Microsoft.CodeAnalysis.SyntaxNode) Not TypeOf n Is CSS.LocalFunctionStatementSyntax AndAlso Not TypeOf n Is CSS.AnonymousFunctionExpressionSyntax).OfType(Of CSS.ReturnStatementSyntax).Any(Function(r As CSS.ReturnStatementSyntax) r.Expression IsNot Nothing)) Then
                            returnType = "Integer"
                        End If
                    End If
                    Return
                End If
                Dim method As IMethodSymbol = If(TypeOf ownerNode Is CSS.AnonymousFunctionExpressionSyntax, TryCast(_semanticModel.GetSymbolInfo(ownerNode).Symbol, IMethodSymbol), TryCast(_semanticModel.GetDeclaredSymbol(ownerNode), IMethodSymbol))
                If method Is Nothing AndAlso TypeOf ownerNode Is CSS.AnonymousFunctionExpressionSyntax Then
                    ' a lambda that has no symbol of its own has the signature of the delegate it is converted to
                    method = TryCast(_semanticModel.GetTypeInfo(ownerNode).ConvertedType, INamedTypeSymbol)?.DelegateInvokeMethod
                End If
                If method Is Nothing Then
                    Return
                End If
                Dim named As INamedTypeSymbol = TryCast(method.ReturnType, INamedTypeSymbol)
                If method.ReturnType.SpecialType = SpecialType.System_Void Then
                    mode = NodesVisitor.AwaitUsingMode.Returning
                ElseIf named IsNot Nothing AndAlso named.TypeArguments.Length = 0 Then
                    ' Task, ValueTask, or any other type an async method can return without a value
                    mode = NodesVisitor.AwaitUsingMode.Returning
                ElseIf named IsNot Nothing AndAlso named.TypeArguments.Length = 1 Then
                    ' Task(Of T), ValueTask(Of T) and other task types, an async method returns the T
                    mode = NodesVisitor.AwaitUsingMode.Returning
                    returnType = named.TypeArguments(0).ConvertToType.ToString
                End If
            End Sub

            Private Function CreateAwaitUsingInfo(anchor As CS.CSharpSyntaxNode, name As String, isValueType As Boolean, mode As NodesVisitor.AwaitUsingMode, returnType As String) As NodesVisitor.AwaitUsingInfo
                Dim info As New NodesVisitor.AwaitUsingInfo With {.Name = name, .IsValueType = isValueType, .Mode = mode, .ReturnType = returnType}
                If mode <> NodesVisitor.AwaitUsingMode.Blocking Then
                    info.PendingName = _nodesVisitor.GetUniqueVariableNameInScope(anchor, "pending", _nodesVisitor._usedIdentifiers)
                    info.FailureName = _nodesVisitor.GetUniqueVariableNameInScope(anchor, "failure", _nodesVisitor._usedIdentifiers)
                End If
                If mode = NodesVisitor.AwaitUsingMode.Returning Then
                    info.OutcomeName = _nodesVisitor.GetUniqueVariableNameInScope(anchor, "outcome", _nodesVisitor._usedIdentifiers)
                End If
                Return info
            End Function

            ''' <summary>
            ''' Whether the name of a variable is declared by something else in the member around it, which VB wouldn't allow next to the variable.
            ''' </summary>
            Private Function IsDeclaredElsewhere(node As CSS.UsingStatementSyntax, variable As CSS.VariableDeclaratorSyntax) As Boolean
                Dim name As String = variable.Identifier.ValueText
                Dim scope As Microsoft.CodeAnalysis.SyntaxNode = node.Ancestors().FirstOrDefault(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.MemberDeclarationSyntax OrElse TypeOf a Is CSS.GlobalStatementSyntax)
                If scope Is Nothing Then
                    Return False
                End If
                For Each other As Microsoft.CodeAnalysis.SyntaxNode In scope.DescendantNodes()
                    Dim token As SyntaxToken
                    If other Is variable Then
                        Continue For
                    ElseIf TypeOf other Is CSS.VariableDeclaratorSyntax Then
                        token = DirectCast(other, CSS.VariableDeclaratorSyntax).Identifier
                    ElseIf TypeOf other Is CSS.ParameterSyntax Then
                        token = DirectCast(other, CSS.ParameterSyntax).Identifier
                    ElseIf TypeOf other Is CSS.ForEachStatementSyntax Then
                        token = DirectCast(other, CSS.ForEachStatementSyntax).Identifier
                    ElseIf TypeOf other Is CSS.SingleVariableDesignationSyntax Then
                        token = DirectCast(other, CSS.SingleVariableDesignationSyntax).Identifier
                    ElseIf TypeOf other Is CSS.CatchDeclarationSyntax Then
                        token = DirectCast(other, CSS.CatchDeclarationSyntax).Identifier
                    Else
                        Continue For
                    End If
                    If String.Equals(token.ValueText, name, StringComparison.OrdinalIgnoreCase) Then
                        Return True
                    End If
                Next
                Return False
            End Function

            ''' <summary>
            ''' VB has no Await Using. The resources are declared and their DisposeAsync is awaited after a Try block that holds the body.
            ''' </summary>
            Private Function ConvertAwaitUsing(node As CSS.UsingStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim result As New List(Of StatementSyntax)
                Dim resources As New List(Of (name As String, isValueType As Boolean))
                Dim leadingTrivia As SyntaxTriviaList = node.GetLeadingTrivia.ConvertTriviaList()
                Dim needsScope As Boolean = False
                If node.Declaration IsNot Nothing Then
                    ' a variable of a using statement is only known inside of it in C#, in VB it would be known in the whole block around it
                    needsScope = node.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) Me.IsDeclaredElsewhere(node, v))
                    result.AddRange(Me.VisitVariableDeclaration(node.Declaration))
                    For Each variable As CSS.VariableDeclaratorSyntax In node.Declaration.Variables
                        Dim variableType As ITypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(variable), ILocalSymbol)?.Type
                        resources.Add((_nodesVisitor.GenerateSafeVbToken(variable.Identifier, variable).ValueText, variableType IsNot Nothing AndAlso variableType.IsValueType))
                    Next
                Else
                    Dim resourceName As String = _nodesVisitor.GetUniqueVariableNameInScope(node, "resource", _nodesVisitor._usedIdentifiers)
                    Dim resourceType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                    result.Add(Factory.ParseExecutableStatement($"Dim {resourceName} = {DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax).WithoutTrivia}").WithTrailingEol)
                    resources.Add((resourceName, resourceType IsNot Nothing AndAlso resourceType.IsValueType))
                End If
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim inner As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                ' Await isn't allowed in a Finally block, see AwaitUsingMode
                Dim mode As NodesVisitor.AwaitUsingMode
                Dim returnType As String = Nothing
                Me.ClassifyAwaitUsing({node.Statement}, node, node, mode, returnType)
                For index As Integer = resources.Count - 1 To 0 Step -1
                    inner = Factory.List(_nodesVisitor.WrapAwaitUsing(Me.CreateAwaitUsingInfo(node, resources(index).name, resources(index).isValueType, mode, returnType), inner))
                Next
                result.AddRange(inner)
                If needsScope Then
                    Dim scopeTemplate As VBS.MethodBlockSyntax = DirectCast(Factory.ParseCompilationUnit($"Async Sub T(){vbCrLf}If True Then{vbCrLf}Placeholder(){vbCrLf}End If{vbCrLf}End Sub{vbCrLf}").DescendantNodes().First(Function(n As Microsoft.CodeAnalysis.SyntaxNode) TypeOf n Is VBS.MethodBlockSyntax), VBS.MethodBlockSyntax)
                    Dim scopePlaceholder As StatementSyntax = scopeTemplate.DescendantNodes().OfType(Of ExpressionStatementSyntax).First(Function(st As ExpressionStatementSyntax) st.ToString.Trim = "Placeholder()")
                    result = scopeTemplate.ReplaceNode(scopePlaceholder, result.Select(Function(st As StatementSyntax) st.WithTrailingEol)).Statements.ToList()
                End If
                If result.Count > 0 Then
                    result(0) = result(0).WithPrependedLeadingTrivia(leadingTrivia)
                End If
                Return Factory.List(result)
            End Function

            Public Overrides Function VisitUsingStatement(node As CSS.UsingStatementSyntax) As SyntaxList(Of StatementSyntax)
                If node.AwaitKeyword.IsKind(CS.SyntaxKind.AwaitKeyword) Then
                    Return Me.ConvertAwaitUsing(node)
                End If
                Dim usingStmt As UsingStatementSyntax
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim leadingTrivia As New SyntaxTriviaList
                If node.Declaration Is Nothing Then
                    Dim usingBlock As UsingBlockSyntax
                    leadingTrivia = leadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                    If node.Expression IsNot Nothing AndAlso node.Expression.IsKind(CS.SyntaxKind.ConditionalAccessExpression) Then
                        Dim csConditionalAccessExpr As CSS.ConditionalAccessExpressionSyntax = DirectCast(node.Expression, CSS.ConditionalAccessExpressionSyntax)
                        Dim vbConditionalAccessExpr As VB.VisualBasicSyntaxNode = csConditionalAccessExpr.Expression.Accept(_nodesVisitor)
                        Dim condition As BinaryExpressionSyntax = Factory.IsNotExpression(left:=CType(vbConditionalAccessExpr, ExpressionSyntax),
                                                                                                right:=NothingExpression)
                        Dim ifStatement As IfStatementSyntax = Factory.IfStatement(condition)
                        usingStmt = Factory.UsingStatement(Factory.ParseExpression($"{vbConditionalAccessExpr}{csConditionalAccessExpr.WhenNotNull.Accept(_nodesVisitor)}"), Factory.SeparatedList(Of VariableDeclaratorSyntax)())
                        usingBlock = Factory.UsingBlock(usingStmt.WithTrailingEol, Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)).WithLeadingTrivia(leadingTrivia)
                        Dim ifStmtBlock As MultiLineIfBlockSyntax = Factory.MultiLineIfBlock(ifStatement, Factory.SingletonList(Of StatementSyntax)(usingBlock), elseIfBlocks:=Nothing, elseBlock:=Nothing).WithLeadingTrivia(leadingTrivia)
                        Return ReplaceOneStatementWithMarkedStatements(node, ifStmtBlock)
                    Else
                        usingStmt = Factory.UsingStatement(DirectCast(node.Expression?.Accept(_nodesVisitor), ExpressionSyntax), Factory.SeparatedList(Of VariableDeclaratorSyntax)())
                    End If
                Else
                    ' an #if before the using belongs in front of the whole block
                    leadingTrivia = leadingTrivia.AddRange(node.GetLeadingTrivia.ConvertTriviaList())
                    usingStmt = Factory.UsingStatement(expression:=Nothing, node.Declaration.RemodelVariableDeclaration(_nodesVisitor, _semanticModel, isFieldDeclaration:=False, leadingTrivia))
                End If

                Return ReplaceOneStatementWithMarkedStatements(node,
                                                               Factory.UsingBlock(usingStmt.WithTrailingEol,
                                                                                  Me.ConvertBlock(node.Statement,
                                                                                      openBraceLeadingTrivia,
                                                                                      closingBraceTrailingTrivia),
                                                                                  Factory.EndUsingStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia),
                                                                                                            UsingKeyword).WithConvertedTriviaFrom(node.Statement.GetBraces.Item2).
                                                                                                                                                WithTrailingEol()).WithLeadingTrivia(leadingTrivia))
            End Function

            Public Overrides Function VisitVariableDeclaration(node As CSS.VariableDeclarationSyntax) As SyntaxList(Of StatementSyntax)
                Dim leadingTrivia As New SyntaxTriviaList
                Dim vbType As TypeSyntax = DirectCast(node.Type.Accept(_nodesVisitor), TypeSyntax)
                If vbType.HasLeadingTrivia Then
                    leadingTrivia = leadingTrivia.AddRange(vbType.GetLeadingTrivia)
                    vbType = vbType.WithLeadingTrivia(SpaceTrivia)
                End If
                Dim collectedCommentTrivia As SyntaxTriviaList
                Dim vbDeclarators As New SeparatedSyntaxList(Of VariableDeclaratorSyntax)
                Dim asClause As SimpleAsClauseSyntax = If(node.Type.IsVar OrElse node.Type.IsKind(CS.SyntaxKind.RefType), Nothing, Factory.SimpleAsClause(vbType))
                For Each e As IndexClass(Of CSS.VariableDeclaratorSyntax) In node.Variables.WithIndex
                    Dim v As CSS.VariableDeclaratorSyntax = e.Value
                    If v.Initializer Is Nothing Then
                        Dim name As SeparatedSyntaxList(Of ModifiedIdentifierSyntax) =
                                Factory.SingletonSeparatedList(CType(v.Accept(_nodesVisitor), ModifiedIdentifierSyntax))

                        vbDeclarators = vbDeclarators.Add(Factory.VariableDeclarator(name,
                                                                                     asClause,
                                                                                     initializer:=Nothing
                                                                                     ).WithTrailingTrivia(collectedCommentTrivia))
                        Continue For
                    Else
                        Dim expr As ExpressionSyntax = DirectCast(v.Initializer.Value.Accept(_nodesVisitor), ExpressionSyntax)
                        If expr Is Nothing Then
                            expr = Factory.IdentifierName("HandleRefExpression").WithConvertedTriviaFrom(v.Initializer.Value)
                        End If
                        If expr.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                            leadingTrivia = leadingTrivia.AddRange(expr.GetLeadingTrivia)
                        End If
                        Dim initializer As EqualsValueSyntax = Factory.EqualsValue(expr.WithLeadingTrivia(SpaceTrivia))
                        Dim names As SeparatedSyntaxList(Of ModifiedIdentifierSyntax) = Factory.SingletonSeparatedList(CType(v.Accept(_nodesVisitor), ModifiedIdentifierSyntax))
                        Dim declarator As VariableDeclaratorSyntax = Factory.VariableDeclarator(names,
                                                                                              asClause,
                                                                                              initializer
                                                                                             )
                        If declarator.HasTrailingTrivia Then
                            Dim foundEol As Boolean = False
                            Dim nonCommentTrailingTrivia As New SyntaxTriviaList
                            For Each t As SyntaxTrivia In declarator.GetTrailingTrivia
                                Select Case t.RawKind
                                    Case VB.SyntaxKind.EndOfLineTrivia
                                        foundEol = True
                                    Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                                        collectedCommentTrivia = collectedCommentTrivia.Add(t)
                                    Case VB.SyntaxKind.WhitespaceTrivia
                                        collectedCommentTrivia = collectedCommentTrivia.Add(t)
                                        nonCommentTrailingTrivia = nonCommentTrailingTrivia.Add(t)
                                        'Case Else
                                        ' Directives are ignored but the results are converted. Disabled Text is deleted
                                End Select
                            Next
                            If foundEol Then
                                collectedCommentTrivia = collectedCommentTrivia.Add(VbEolTrivia)
                                declarator = declarator.WithTrailingTrivia(collectedCommentTrivia)
                                collectedCommentTrivia = New SyntaxTriviaList
                            Else
                                declarator = declarator.WithTrailingTrivia(nonCommentTrailingTrivia)
                            End If
                            If e.IsLast Then
                                If Not (declarator.HasTrailingTrivia _
                                        AndAlso declarator.GetTrailingTrivia.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia)) Then
                                    declarator = declarator.WithAppendedEol
                                End If
                            End If
                        End If
                        vbDeclarators = vbDeclarators.Add(declarator)
                    End If
                Next
                Dim localDeclStmt As LocalDeclarationStatementSyntax = FactoryDimStatement(vbDeclarators).WithoutTrivia.WithLeadingTrivia(leadingTrivia).WithAppendedTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList())

                ' this picks up end of line comments
                ' Don't repeat leading comments
                If Not localDeclStmt.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    localDeclStmt = localDeclStmt.WithConvertedLeadingTriviaFrom(node)
                End If
                Return Factory.SingletonList(Of StatementSyntax)(localDeclStmt)
            End Function

            ''' <summary>
            ''' while ((line = Read()) != null) { ... } as the loop one would write: the value is read first thing in the loop, which ends when
            ''' the condition does not hold. (Reading once before the loop and again at its end would skip the read for a continue.)
            ''' </summary>
            Private Function ConvertWhileWithAssignment(node As CSS.WhileStatementSyntax, assignment As StatementSyntax, condition As ExpressionSyntax) As SyntaxList(Of StatementSyntax)
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim body As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If openBraceLeadingTrivia.Any AndAlso body.Any Then
                    body = body.Replace(body.First, body.First.WithPrependedLeadingTrivia(openBraceLeadingTrivia))
                End If
                Dim statements As New List(Of StatementSyntax) From {assignment, Factory.ParseExecutableStatement($"If {NegatedLoopCondition(condition).WithoutTrivia} Then Exit Do").WithTrailingEol}
                statements.AddRange(body)
                Dim doStatement As DoStatementSyntax = Factory.DoStatement(VB.SyntaxKind.SimpleDoStatement).WithConvertedLeadingTriviaFrom(node.WhileKeyword).WithTrailingEol
                Dim loopStatement As LoopStatementSyntax = Factory.LoopStatement(VB.SyntaxKind.SimpleLoopStatement).WithLeadingTrivia(closingBraceTrailingTrivia).WithTrailingEol
                Return ReplaceOneStatementWithMarkedStatements(node, Factory.SimpleDoLoopBlock(doStatement, Factory.List(statements), loopStatement))
            End Function

            ''' <summary>The condition that ends a loop that continues while <paramref name="condition"/> holds.</summary>
            Private Shared Function NegatedLoopCondition(condition As ExpressionSyntax) As ExpressionSyntax
                Dim inner As ExpressionSyntax = condition
                Do While TypeOf inner Is ParenthesizedExpressionSyntax
                    inner = DirectCast(inner, ParenthesizedExpressionSyntax).Expression
                Loop
                Dim binary As BinaryExpressionSyntax = TryCast(inner, BinaryExpressionSyntax)
                If binary IsNot Nothing Then
                    Dim opposite As String = Nothing
                    Select Case binary.Kind
                        Case VB.SyntaxKind.EqualsExpression
                            opposite = "<>"
                        Case VB.SyntaxKind.NotEqualsExpression
                            opposite = "="
                        Case VB.SyntaxKind.IsExpression
                            opposite = "IsNot"
                        Case VB.SyntaxKind.IsNotExpression
                            opposite = "Is"
                    End Select
                    If opposite IsNot Nothing Then
                        Return Factory.ParseExpression($"{binary.Left.WithoutTrivia} {opposite} {binary.Right.WithoutTrivia}")
                    End If
                End If
                Return Factory.NotExpression(Factory.ParenthesizedExpression(condition.WithoutTrivia))
            End Function

            ''' <summary>Whether the C# while is written as a Do loop (its condition starts with an assignment), which break and continue have to know.</summary>
            Private Function WhileBecomesDoLoop(node As CSS.WhileStatementSyntax) As Boolean
                Return _nodesVisitor.LoopConditionAssignment(node.Condition) IsNot Nothing
            End Function

            ''' <summary>
            ''' VB does not see that a While True with no Exit never ends, a function that has no Return after it is warned about, a Do loop without a condition is known to.
            ''' </summary>
            Private Shared Function TryWriteAsDoLoop(block As WhileBlockSyntax) As DoLoopBlockSyntax
                Dim own As New List(Of ContinueStatementSyntax)
                For Each jump As SyntaxNode In block.Statements.SelectMany(Function(st As StatementSyntax) st.DescendantNodesAndSelf())
                    If Not jump.IsKind(VB.SyntaxKind.ExitWhileStatement, VB.SyntaxKind.ContinueWhileStatement) Then
                        Continue For
                    End If
                    ' a jump of an inner While is that loop's
                    If jump.Ancestors().First(Function(a As SyntaxNode) TypeOf a Is WhileBlockSyntax) IsNot block Then
                        Continue For
                    End If
                    ' a Do loop between would be the loop that Continue Do means
                    If jump.IsKind(VB.SyntaxKind.ExitWhileStatement) OrElse jump.Ancestors().TakeWhile(Function(a As SyntaxNode) a IsNot block).OfType(Of DoLoopBlockSyntax)().Any() Then
                        Return Nothing
                    End If
                    own.Add(DirectCast(jump, ContinueStatementSyntax))
                Next
                Dim statements As SyntaxList(Of StatementSyntax) = block.ReplaceNodes(own, Function(original As ContinueStatementSyntax, rewritten As ContinueStatementSyntax) Factory.ContinueStatement(VB.SyntaxKind.ContinueDoStatement, DoKeyword.WithTrailingTrivia(original.BlockKeyword.TrailingTrivia)).WithTriviaFrom(original)).Statements
                Return Factory.DoLoopBlock(VB.SyntaxKind.SimpleDoLoopBlock,
                                           Factory.DoStatement(VB.SyntaxKind.SimpleDoStatement).WithLeadingTrivia(block.WhileStatement.GetLeadingTrivia).WithTrailingEol,
                                           statements,
                                           Factory.LoopStatement(VB.SyntaxKind.SimpleLoopStatement).WithLeadingTrivia(block.EndWhileStatement.GetLeadingTrivia).WithTrailingTrivia(block.EndWhileStatement.GetTrailingTrivia))
            End Function

            Public Overrides Function VisitWhileStatement(node As CSS.WhileStatementSyntax) As SyntaxList(Of StatementSyntax)
                Dim loopAssignment As StatementSyntax = Nothing
                Dim remainingCondition As ExpressionSyntax = Nothing
                If _nodesVisitor.TryHoistLoopCondition(node.Condition, loopAssignment, remainingCondition) Then
                    Return Me.ConvertWhileWithAssignment(node, loopAssignment, remainingCondition)
                End If
                Dim condition As ExpressionSyntax = DirectCast(node.Condition.Accept(_nodesVisitor), ExpressionSyntax)
                Dim openBraceLeadingTrivia As New SyntaxTriviaList
                Dim closingBraceTrailingTrivia As New SyntaxTriviaList
                Dim whileStatements As SyntaxList(Of StatementSyntax) = Me.ConvertBlock(node.Statement, openBraceLeadingTrivia, closingBraceTrailingTrivia)
                If openBraceLeadingTrivia.Any Then
                    whileStatements = whileStatements.Replace(whileStatements.First, whileStatements.First.WithPrependedLeadingTrivia(openBraceLeadingTrivia))
                End If
                Dim endWhileStmt As EndBlockStatementSyntax = Factory.EndWhileStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), WhileKeyword).WithLeadingTrivia(closingBraceTrailingTrivia).WithTrailingEol
                Dim block As WhileBlockSyntax = Factory.WhileBlock(Factory.WhileStatement(condition).WithConvertedLeadingTriviaFrom(node.WhileKeyword).WithTrailingEol, whileStatements, endWhileStmt)
                If node.Condition.IsKind(CS.SyntaxKind.TrueLiteralExpression) AndAlso _nodesVisitor.IsRewriterOn(RewriterOptions.InfiniteLoopAsDo) Then
                    Dim doBlock As DoLoopBlockSyntax = TryWriteAsDoLoop(block)
                    If doBlock IsNot Nothing Then
                        Return ReplaceOneStatementWithMarkedStatements(node, doBlock)
                    End If
                End If
                Return ReplaceOneStatementWithMarkedStatements(node, block)
            End Function

            Public Overrides Function VisitYieldStatement(node As CSS.YieldStatementSyntax) As SyntaxList(Of StatementSyntax)
                ' A yield inside a local function makes that function an iterator, not the method around it
                Dim owner As Microsoft.CodeAnalysis.SyntaxNode = node.Ancestors().FirstOrDefault(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.LocalFunctionStatementSyntax OrElse TypeOf a Is CSS.AnonymousFunctionExpressionSyntax)
                Dim ownYield As Boolean = owner Is Nothing
                Dim channelName As String = Me.GetAsyncIteratorChannel(node)
                If ownYield AndAlso channelName Is Nothing Then
                    Me.IsIterator = True
                End If
                Dim stmt As StatementSyntax
                If node.Expression Is Nothing Then
                    stmt = Factory.ReturnStatement.WithTrailingEol
                ElseIf channelName IsNot Nothing Then
                    ' an async iterator hands the value to the enumerator it returns, and waits to be asked for the next one
                    Dim yielded As ExpressionSyntax = DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax)
                    ' a value that spans lines (an object initializer) goes on one line, or the text does not parse as an argument
                    Dim yieldedText As String = yielded.WithoutTrivia.NormalizeWhitespace().ToFullString
                    Dim oneLine As String = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(yieldedText, "[ 	]+_[ 	]*
?
[ 	]*", " "), "[ 	]*
?
[ 	]*", " ")
                    Dim yieldCall As ExpressionSyntax = Factory.ParseExpression($"{channelName}.YieldAsync({oneLine})")
                    If yieldCall.ContainsDiagnostics Then
                        yieldCall = Factory.ParseExpression($"{channelName}.YieldAsync({yieldedText})")
                    End If
                    stmt = Factory.ExpressionStatement(Factory.AwaitExpression(yieldCall)).WithTrailingEol
                Else
                    stmt = Factory.YieldStatement(DirectCast(node.Expression.Accept(_nodesVisitor), ExpressionSyntax)).WithTrailingEol
                End If
                Return ReplaceOneStatementWithMarkedStatements(node, stmt.WithConvertedTriviaFrom(node))
            End Function

            Private Class BlockInfo
                Public ReadOnly _goToCaseExpressions As New List(Of VB.VisualBasicSyntaxNode)()
                Public SwitchNumber As Integer
            End Class

        End Class

    End Class

End Namespace
