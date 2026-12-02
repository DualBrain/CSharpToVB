' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports ProgressReportLibrary
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public Class CSharpConverter

        Partial Friend Class NodesVisitor
            Inherits CS.CSharpSyntaxVisitor(Of VB.VisualBasicSyntaxNode)

            Private Shared Function ConvertConditionalAccessExpressionToComment(node As CSS.ConditionalAccessExpressionSyntax) As SyntaxTriviaList
                Dim leadingTriviaList As SyntaxTriviaList
                Dim stringList As String() = node.ToFullString.SplitLines
                leadingTriviaList = leadingTriviaList.Add(VbEolTrivia)
                leadingTriviaList = leadingTriviaList.Add(Factory.CommentTrivia($"' TODO VB does not allow directives here, original statement"))
                For Each s As String In stringList
                    leadingTriviaList = leadingTriviaList.Add(VbEolTrivia)
                    leadingTriviaList = leadingTriviaList.Add(Factory.CommentTrivia($"'    {s}"))
                Next
                Return leadingTriviaList
            End Function

            Private Shared Function FindMatchingStatement(indexedStatementList As List(Of (Integer, StatementSyntax)), name As SimpleNameSyntax, ByRef statementIndex As Integer, ByRef statement As LocalDeclarationStatementSyntax) As Boolean
                For statementIndex = 0 To indexedStatementList.Count - 1
                    Dim stmtTuple As (nodeIndex As Integer, stmt As StatementSyntax) = indexedStatementList(statementIndex)
                    statement = CType(stmtTuple.stmt, LocalDeclarationStatementSyntax)
                    If statement.Declarators(0).Names(0).Identifier.ValueText = name.Identifier.ValueText Then
                        Return True
                    End If
                Next
                Return False
            End Function

            Private Shared Function GetIdentifierNameFromName(expression As VBS.ExpressionSyntax) As VBS.IdentifierNameSyntax
                Select Case True
                    Case TypeOf expression Is VBS.IdentifierNameSyntax
                        Return DirectCast(expression, VBS.IdentifierNameSyntax)
                    Case TypeOf expression Is VBS.MemberAccessExpressionSyntax
                        Dim memberAccess As VBS.MemberAccessExpressionSyntax = DirectCast(expression, VBS.MemberAccessExpressionSyntax)
                        Dim name As String = memberAccess.Name.Identifier.Text
                        If name.StartsWith("_", StringComparison.OrdinalIgnoreCase) Then
                            Return Factory.IdentifierName(name.Substring(1))
                        End If
                        Return DirectCast(memberAccess.Name, VBS.IdentifierNameSyntax)
                    Case Else
                        Throw New NotSupportedException($"Cannot get SimpleNameSyntax from {expression.Kind()}:" & vbCrLf & "{expressionSyntax}")
                End Select
            End Function

            Private Shared Function GetTypeSyntaxFromPossibleAddressOf(vbSyntaxNode As VB.VisualBasicSyntaxNode) As TypeSyntax
                Dim addressOfExpr As UnaryExpressionSyntax = TryCast(vbSyntaxNode, UnaryExpressionSyntax)
                If addressOfExpr IsNot Nothing Then
                    vbSyntaxNode = addressOfExpr.Operand
                End If
                Return CType(vbSyntaxNode, TypeSyntax)
            End Function

            Private Shared Function IsInvokeIdentifier(sns As CSS.SimpleNameSyntax) As Boolean
                Return sns.Identifier.Value.Equals("Invoke")
            End Function

            Private Shared Function MemberAccess(ParamArray nameParts() As String) As MemberAccessExpressionSyntax
                Dim lhs As MemberAccessExpressionSyntax = Nothing
                For Each namePart As String In nameParts.Skip(1)
                    lhs = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression,
                                                         If(lhs, CType(Factory.IdentifierName(nameParts(0)), ExpressionSyntax)),
                                                         DotToken,
                                                         Factory.IdentifierName(namePart))
                Next
                Return lhs
            End Function

            Private Shared Function RestructureMemberAccessExpressionTrivia(node As CSS.MemberAccessExpressionSyntax, triviaList As SyntaxTriviaList, foundEol As Boolean, ByRef operatorTrailingTrivia As SyntaxTriviaList) As Boolean
                For Each trivia As SyntaxTrivia In triviaList
                    Select Case trivia.RawKind
                        Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                            operatorTrailingTrivia = operatorTrailingTrivia.Add(trivia)
                            foundEol = True
                        Case VB.SyntaxKind.EndOfLineTrivia
                            foundEol = True
                        Case VB.SyntaxKind.WhitespaceTrivia
                            operatorTrailingTrivia = operatorTrailingTrivia.Add(SpaceTrivia)
                        Case VB.SyntaxKind.DisableWarningDirectiveTrivia,
                             VB.SyntaxKind.EnableWarningDirectiveTrivia
                            ' Ignore
                        Case VB.SyntaxKind.IfDirectiveTrivia
                            Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                            stmtWithIssues.AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                        Case Else
                            Stop
                    End Select
                Next

                Return foundEol
            End Function

            ''' <summary>
            ''' Async Function() Await Task.Delay(1) has no value to return, so a lambda that returns a plain Task needs the multi-line form.
            ''' </summary>
            Private Function ExpandAsyncTaskLambda(node As CSS.AnonymousFunctionExpressionSyntax, converted As LambdaExpressionSyntax) As LambdaExpressionSyntax
                If converted.IsKind(VB.SyntaxKind.SingleLineFunctionLambdaExpression) AndAlso node.AsyncKeyword.IsKind(CS.SyntaxKind.AsyncKeyword) Then
                    Dim lambdaSymbol As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                    Dim taskType As INamedTypeSymbol = TryCast(lambdaSymbol?.ReturnType, INamedTypeSymbol)
                    If taskType IsNot Nothing AndAlso taskType.Name = "Task" AndAlso Not taskType.IsGenericType Then
                        Dim singleLine As SingleLineLambdaExpressionSyntax = DirectCast(converted, SingleLineLambdaExpressionSyntax)
                        Dim expandedText As String = singleLine.SubOrFunctionHeader.WithoutTrivia.ToString & vbCrLf & singleLine.Body.WithoutTrivia.ToString & vbCrLf & "End Function"
                        Dim expanded As ExpressionSyntax = Factory.ParseExpression(expandedText)
                        If TypeOf expanded Is LambdaExpressionSyntax AndAlso Not expanded.ContainsDiagnostics Then
                            Return DirectCast(expanded, LambdaExpressionSyntax).WithTriviaFrom(converted)
                        End If
                    End If
                End If
                Return converted
            End Function

            ''' <summary>True if the lambda is made into an Expression(Of TDelegate), an expression tree.</summary>
            Private Function IsExpressionTreeLambda(node As CSS.AnonymousFunctionExpressionSyntax) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.ExpressionTreeLambdas) Then
                    Return False
                End If
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim converted As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                Return converted IsNot Nothing AndAlso converted.OriginalDefinition.ToDisplayString() = "System.Linq.Expressions.Expression<TDelegate>"
            End Function

            Private Function ConvertLambdaExpression(node As CSS.AnonymousFunctionExpressionSyntax, block As Object, parameters As SeparatedSyntaxList(Of CSS.ParameterSyntax), modifiers As SyntaxTokenList) As LambdaExpressionSyntax
                Dim vbNodes As New List(Of ParameterSyntax)
                Dim vbSeparators As New List(Of SyntaxToken)
                Dim savedNeedEndUsingCount As Integer = _neededEndUsingCount
                Try
                    _neededEndUsingCount = 0
                    If parameters.Any Then
                        Dim csSeparators As New List(Of SyntaxToken)
                        csSeparators.AddRange(parameters.GetSeparators)

                        For index As Integer = 0 To parameters.SeparatorCount - 1
                            vbNodes.Add(DirectCast(parameters(index).Accept(Me), ParameterSyntax))
                            vbSeparators.Add(CommaToken.WithConvertedTriviaFrom(csSeparators(index)))
                        Next
                        If parameters.Last.Identifier.ValueText <> "_" OrElse parameters.Count > 1 Then
                            vbNodes.Add(DirectCast(parameters.Last.Accept(Me), ParameterSyntax))
                        End If
                    End If

                    Dim isErrorType As Boolean = True
                    Dim lambdaHeader As LambdaHeaderSyntax
                    Dim returnsVoid As Boolean
                    Dim symbol As IMethodSymbol
                    Try
                        symbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                        returnsVoid = symbol.ReturnsVoid
                        If Not returnsVoid Then
                            isErrorType = Not symbol.ReturnType.IsType
                        End If
                    Catch ex As OperationCanceledException
                        Throw
                    Catch ex As Exception
                        Throw
                    End Try
                    Dim isFunction As Boolean = Not (returnsVoid OrElse (TypeOf node.Body Is CSS.AssignmentExpressionSyntax AndAlso Not LambdaReturnsValue(node)))
                    Dim modifiersList As SyntaxTokenList
                    modifiersList = modifiersList.AddRange(ConvertModifiers(modifiers, Me.IsModule, TokenContext.Local))
                    Dim endSubOrFunctionStatement As EndBlockStatementSyntax
                    Dim parameterList As ParameterListSyntax = Factory.ParameterList(Factory.SeparatedList(vbNodes, vbSeparators))
                    Dim csBraces As (LeftBrace As SyntaxToken, RightBrace As SyntaxToken) = node.Body.GetBraces
                    Dim asClause As AsClauseSyntax = Nothing
                    If isFunction Then
                        Dim doNotAddAsClause As Boolean = isErrorType OrElse symbol.ReturnType.ToString.Contains("?"c, StringComparison.Ordinal) OrElse symbol.ReturnType.ToString.StartsWith("<anonymous type: ", StringComparison.Ordinal)
                        asClause = If(doNotAddAsClause,
                                    Nothing,
                                    Factory.SimpleAsClause(AsKeyword.With(SpaceTrivia, SpaceTrivia), New SyntaxList(Of AttributeListSyntax), symbol.ReturnType.ConvertToType)
                                    )
                        lambdaHeader = Factory.FunctionLambdaHeader(Factory.List(Of AttributeListSyntax)(), modifiersList, parameterList, asClause:=CType(asClause, SimpleAsClauseSyntax))
                        endSubOrFunctionStatement = Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword).WithConvertedTriviaFrom(csBraces.RightBrace)
                    Else
                        lambdaHeader = Factory.SubLambdaHeader(Factory.List(Of AttributeListSyntax)(), modifiersList, parameterList, asClause:=Nothing)
                        endSubOrFunctionStatement = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword).WithConvertedTriviaFrom(csBraces.RightBrace)
                    End If
                    Dim blockSyntax As CSS.BlockSyntax = TryCast(block, CSS.BlockSyntax)
                    If blockSyntax IsNot Nothing Then
                        block = blockSyntax.Statements
                    End If

                    Dim statements As New SyntaxList(Of StatementSyntax)
                    Dim endBlock As EndBlockStatementSyntax
                    Dim cSharpNode As CS.CSharpSyntaxNode = TryCast(block, CS.CSharpSyntaxNode)
                    If cSharpNode IsNot Nothing Then
                        Dim body As VB.VisualBasicSyntaxNode = cSharpNode.Accept(Me)
                        If Not isFunction AndAlso cSharpNode.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
                            ' () => i++ is a Sub, its value is not used
                            Dim isIncrement As Boolean = cSharpNode.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PreIncrementExpression)
                            Dim step1 As VB.SyntaxKind = If(isIncrement, VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.SubtractAssignmentStatement)
                            body = Factory.AssignmentStatement(step1, DirectCast(If(TypeOf cSharpNode Is CSS.PostfixUnaryExpressionSyntax, DirectCast(cSharpNode, CSS.PostfixUnaryExpressionSyntax).Operand, DirectCast(cSharpNode, CSS.PrefixUnaryExpressionSyntax).Operand).Accept(Me), ExpressionSyntax), step1.GetOperatorToken(isReferenceType:=False), OneExpression)
                        End If
                        If TypeOf cSharpNode Is CSS.ExpressionSyntax AndAlso TypeOf body Is ExpressionSyntax Then
                            ' Declarations hoisted out of an expression bodied lambda (pattern variables) go inside it
                            Dim bodyStatement As StatementSyntax = If(isFunction, DirectCast(Factory.ReturnStatement(DirectCast(body, ExpressionSyntax)), StatementSyntax), Factory.ExpressionStatement(DirectCast(body, ExpressionSyntax)))
                            Dim marked As SyntaxList(Of StatementSyntax) = ReplaceStatementsWithMarkedStatements(cSharpNode, Factory.SingletonList(bodyStatement))
                            If marked.Count > 1 Then
                                statements = Me.AdjustUsingIfNeeded(Factory.List(marked.Select(Function(s As StatementSyntax) s.WithTrailingEol)))
                                Return Factory.MultiLineLambdaExpression(If(isFunction, VB.SyntaxKind.MultiLineFunctionLambdaExpression, VB.SyntaxKind.MultiLineSubLambdaExpression), lambdaHeader.WithAsClause(Nothing).WithTrailingEol, statements, If(isFunction, Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword), Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword))).WithConvertedTriviaFrom(node)
                            End If
                        End If
                        If TypeOf block Is CSS.ThrowExpressionSyntax Then
                            statements = Factory.SingletonList(DirectCast(body, StatementSyntax).WithTrailingEol)
                            statements = Me.AdjustUsingIfNeeded(statements)
                            If isFunction Then
                                Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineFunctionLambdaExpression, lambdaHeader.WithTrailingEol, statements, endSubOrFunctionStatement).WithConvertedTriviaFrom(node)
                            End If
                            Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineSubLambdaExpression, lambdaHeader.WithTrailingEol, statements, endSubOrFunctionStatement).WithConvertedTriviaFrom(node)
                        End If
                        If TypeOf block Is CSS.ObjectCreationExpressionSyntax Then
                            If isFunction AndAlso Me.IsExpressionTreeLambda(node) AndAlso TypeOf body Is NewExpressionSyntax Then
                                ' an expression tree is made from a lambda of one line, a statement lambda can't be one
                                Return Factory.SingleLineLambdaExpression(VB.SyntaxKind.SingleLineFunctionLambdaExpression, lambdaHeader.WithAsClause(Nothing), DirectCast(body, NewExpressionSyntax)).WithConvertedTriviaFrom(node)
                            End If
                            If isFunction Then
                                statements = Factory.SingletonList(Of StatementSyntax)(Factory.ReturnStatement(DirectCast(body, NewExpressionSyntax)).WithTrailingEol)
                                statements = Me.AdjustUsingIfNeeded(statements)
                                Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineFunctionLambdaExpression, lambdaHeader.WithTrailingEol, statements, endSubOrFunctionStatement).WithConvertedTriviaFrom(node)
                            End If
                            asClause = Factory.AsNewClause(DirectCast(body, NewExpressionSyntax))
                            statements = Factory.SingletonList(Of StatementSyntax)(FactoryDimStatement("DoNotCare", asClause, initializer:=Nothing))
                            statements = Me.AdjustUsingIfNeeded(statements)
                            Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineSubLambdaExpression, lambdaHeader.WithTrailingEol, statements, endSubOrFunctionStatement).WithConvertedTriviaFrom(node)
                        End If
                        If body.IsKind(VB.SyntaxKind.SimpleAssignmentStatement) Then
                            Dim simpleAssignment As AssignmentStatementSyntax = DirectCast(body, AssignmentStatementSyntax)
                            If simpleAssignment.Left.IsKind(VB.SyntaxKind.SimpleMemberAccessExpression) Then
                                Dim memberAccessExpression As MemberAccessExpressionSyntax = DirectCast(simpleAssignment.Left, MemberAccessExpressionSyntax)
                                Select Case memberAccessExpression.Expression.Kind
                                    Case VB.SyntaxKind.ObjectCreationExpression, VB.SyntaxKind.SimpleMemberAccessExpression
                                        endBlock = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword).WithTrailingEol
                                        Dim uniqueName As String = Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers)
                                        Dim nameToken As SyntaxToken = Factory.Identifier(uniqueName)
                                        Dim uniqueIdentifier As IdentifierNameSyntax = Factory.IdentifierName(nameToken)
                                        Dim dimStatement As LocalDeclarationStatementSyntax

                                        If TypeOf memberAccessExpression.Expression Is NewExpressionSyntax Then
                                            asClause = Factory.AsNewClause(DirectCast(memberAccessExpression.Expression, NewExpressionSyntax))
                                            dimStatement = FactoryDimStatement(nameToken, asClause, initializer:=Nothing)
                                        ElseIf TypeOf memberAccessExpression.Expression Is MemberAccessExpressionSyntax Then
                                            Dim memberAccess As MemberAccessExpressionSyntax = DirectCast(memberAccessExpression.Expression, MemberAccessExpressionSyntax)
                                            If TypeOf memberAccess.Expression IsNot NewExpressionSyntax Then
                                                Exit Select
                                            End If
                                            asClause = Factory.AsNewClause(DirectCast(memberAccess.Expression, NewExpressionSyntax))
                                            dimStatement = FactoryDimStatement(nameToken, asClause, initializer:=Nothing)
                                        Else
                                            Exit Select
                                        End If
                                        statements = statements.Add(dimStatement)
                                        statements = statements.Add(Factory.SimpleAssignmentStatement(Factory.QualifiedName(uniqueIdentifier, memberAccessExpression.Name), simpleAssignment.Right).WithTrailingEol)
                                        statements = Me.AdjustUsingIfNeeded(statements)
                                        Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineSubLambdaExpression, lambdaHeader.WithTrailingEol, statements, endBlock).WithConvertedTriviaFrom(node)
                                    Case VB.SyntaxKind.IdentifierName, VB.SyntaxKind.InvocationExpression, VB.SyntaxKind.MeExpression
                                        ' handled below
                                    Case Else
                                        Stop
                                End Select
                            End If
                        End If
                        If isFunction AndAlso TypeOf body Is ExpressionSyntax AndAlso TypeOf cSharpNode Is CSS.ExpressionSyntax AndAlso Me.IsExpressionTreeLambda(node) AndAlso Not WithoutLineEndAtTheEnd(DirectCast(body, ExpressionSyntax)).ToFullString.Contains(vbCrLf, StringComparison.OrdinalIgnoreCase) Then
                            ' an expression tree is made from a lambda of one line, the line end after the body belongs to what follows it
                            Return Factory.SingleLineLambdaExpression(VB.SyntaxKind.SingleLineFunctionLambdaExpression, lambdaHeader.WithAsClause(Nothing), WithoutLineEndAtTheEnd(DirectCast(body, ExpressionSyntax))).WithConvertedTriviaFrom(node)
                        End If
                        If Not isFunction AndAlso TypeOf body Is ExpressionSyntax AndAlso TypeOf cSharpNode Is CSS.ExpressionSyntax AndAlso Me.IsExpressionTreeLambda(node) AndAlso Not WithoutLineEndAtTheEnd(DirectCast(body, ExpressionSyntax)).ToFullString.Contains(vbCrLf, StringComparison.OrdinalIgnoreCase) Then
                            ' an expression tree is made from a lambda of one line, a Sub that calls a method is one (the line end after the call belongs to what follows it)
                            Dim callBody As ExpressionSyntax = WithoutLineEndAtTheEnd(DirectCast(body, ExpressionSyntax))
                            Dim callStatement As VB.VisualBasicSyntaxNode = If(callBody.GetFirstToken.IsKind(VB.SyntaxKind.OpenParenToken, VB.SyntaxKind.NewKeyword), DirectCast(Factory.CallStatement(callBody.WithoutLeadingTrivia.WithLeadingTrivia(SpaceTrivia)), VB.VisualBasicSyntaxNode), DirectCast(callBody, VB.VisualBasicSyntaxNode))
                            Return Factory.SingleLineLambdaExpression(VB.SyntaxKind.SingleLineSubLambdaExpression, lambdaHeader.WithAsClause(Nothing), callStatement).WithConvertedTriviaFrom(node)
                        End If
                        If body.ToFullString.Contains(vbCrLf, StringComparison.OrdinalIgnoreCase) Then
                            If TypeOf body Is StatementSyntax Then
                                statements = Factory.SingletonList(CType(body, StatementSyntax))
                            ElseIf Not isFunction Then
                                ' A Sub has no value to return
                                statements = Factory.SingletonList(Of StatementSyntax)(Factory.ExpressionStatement(WithoutLineEndAtTheEnd(CType(body, ExpressionSyntax))).WithTrailingEol)
                            Else
                                ' the line end after the body (the next argument or the closing parenthesis is on the next line) ends the statement, it is not a continuation of it
                                statements = Factory.SingletonList(Of StatementSyntax)(Factory.ReturnStatement(WithoutLineEndAtTheEnd(CType(body, ExpressionSyntax))).WithTrailingEol)
                            End If
                            statements = Me.AdjustUsingIfNeeded(statements)

                            If isFunction Then
                                Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineFunctionLambdaExpression, lambdaHeader.WithAsClause(Nothing), statements, Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword)).WithConvertedTriviaFrom(node)
                            End If
                            Return Factory.MultiLineLambdaExpression(VB.SyntaxKind.MultiLineSubLambdaExpression, lambdaHeader.WithAsClause(Nothing), statements, Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword)).WithConvertedTriviaFrom(node)
                        Else
                            If isFunction Then
                                Return Factory.SingleLineLambdaExpression(VB.SyntaxKind.SingleLineFunctionLambdaExpression, lambdaHeader.WithAsClause(Nothing), body).WithConvertedTriviaFrom(node)
                            End If
                            Dim subBody As VB.VisualBasicSyntaxNode = body
                            Dim bodyExpression As ExpressionSyntax = TryCast(body, ExpressionSyntax)
                            If bodyExpression IsNot Nothing Then
                                Dim firstToken As SyntaxToken = bodyExpression.GetFirstToken
                                If firstToken.IsKind(VB.SyntaxKind.OpenParenToken, VB.SyntaxKind.NewKeyword) Then
                                    ' a statement can't start with a parenthesis or New: the call is made with Call
                                    subBody = Factory.CallStatement(bodyExpression.WithoutLeadingTrivia.WithLeadingTrivia(SpaceTrivia))
                                End If
                            End If
                            Return Factory.SingleLineLambdaExpression(VB.SyntaxKind.SingleLineSubLambdaExpression, lambdaHeader.WithAsClause(Nothing), subBody).WithConvertedTriviaFrom(node)
                        End If
                    End If

                    ' TypeOf block Is SyntaxList(Of CSS.StatementSyntax)
                    Dim methodBodyVisitor As New MethodBodyVisitor(_semanticModel, Me)
                    statements = statements.AddRange(Factory.List(DirectCast(block, SyntaxList(Of CSS.StatementSyntax)).SelectMany(Function(s As CSS.StatementSyntax) s.Accept(methodBodyVisitor))))
                    statements = Me.AdjustUsingIfNeeded(statements)
                    Dim expression As ExpressionSyntax = Nothing
                    If asClause Is Nothing AndAlso statements.Count = 1 AndAlso statements(0).TryUnpackExpression(expression) Then
                        Return Factory.SingleLineLambdaExpression(
                            If(isFunction,
                                VB.SyntaxKind.SingleLineFunctionLambdaExpression,
                                VB.SyntaxKind.SingleLineSubLambdaExpression),
                                lambdaHeader.WithAsClause(Nothing),
                                expression).WithConvertedTriviaFrom(node).
                                            WithPrependedLeadingTrivia(statements(0).GetLeadingTrivia
                            )
                    End If

                    If Not isFunction AndAlso statements.Count = 1 AndAlso (TypeOf statements(0) Is ExpressionStatementSyntax OrElse TypeOf statements(0) Is CallStatementSyntax) AndAlso Me.IsExpressionTreeLambda(node) AndAlso Not statements(0).WithoutTrivia.ToString.Contains(vbCrLf, StringComparison.Ordinal) Then
                        ' an expression tree is made from a lambda of one line, a Sub that calls a method is one
                        Return Factory.SingleLineLambdaExpression(VB.SyntaxKind.SingleLineSubLambdaExpression, lambdaHeader.WithAsClause(Nothing), statements(0).WithoutTrivia).WithConvertedTriviaFrom(node)
                    End If

                    Dim expressionKind As VB.SyntaxKind
                    If isFunction Then
                        endBlock = Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword).WithConvertedTriviaFrom(csBraces.RightBrace)
                        expressionKind = VB.SyntaxKind.MultiLineFunctionLambdaExpression
                    Else
                        endBlock = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword).WithConvertedTriviaFrom(csBraces.RightBrace)
                        expressionKind = VB.SyntaxKind.MultiLineSubLambdaExpression
                    End If
                    Return Factory.MultiLineLambdaExpression(kind:=expressionKind,
                                                               lambdaHeader.WithTrailingEol,
                                                               statements,
                                                               endBlock)
                Finally
                    _neededEndUsingCount = savedNeedEndUsingCount
                End Try

            End Function

            Private Shared Function WithoutLineEndAtTheEnd(expression As ExpressionSyntax) As ExpressionSyntax
                Dim kept As IEnumerable(Of SyntaxTrivia) = expression.GetTrailingTrivia.Where(Function(t As SyntaxTrivia) Not t.IsKind(VB.SyntaxKind.EndOfLineTrivia) AndAlso Not t.IsKind(VB.SyntaxKind.LineContinuationTrivia))
                Return expression.WithTrailingTrivia(kept)
            End Function

            Private Function FitsInInteger(csExpression As CSS.ExpressionSyntax) As Boolean
                Dim sourceType As ITypeSymbol = _semanticModel.GetTypeInfo(csExpression).Type
                If sourceType Is Nothing OrElse sourceType.TypeKind = TypeKind.Error Then
                    Return False
                End If
                If sourceType.TypeKind = TypeKind.Enum Then
                    sourceType = DirectCast(sourceType, INamedTypeSymbol).EnumUnderlyingType
                End If
                Select Case sourceType.SpecialType
                    Case SpecialType.System_SByte, SpecialType.System_Byte, SpecialType.System_Int16, SpecialType.System_UInt16, SpecialType.System_Int32
                        Return True
                    Case SpecialType.None
                        Return sourceType.TypeKind = TypeKind.Struct OrElse sourceType.TypeKind = TypeKind.Class
                    Case Else
                        Return False
                End Select
            End Function

            Private Function IsConcatenateStringsExpression(node As CSS.BinaryExpressionSyntax) As Boolean
                If Not node.IsKind(CS.SyntaxKind.AddExpression) Then
                    Return False
                End If
                Dim resultType As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                If resultType IsNot Nothing AndAlso resultType.TypeKind <> TypeKind.Error AndAlso resultType.SpecialType <> SpecialType.System_String AndAlso resultType.SpecialType <> SpecialType.System_Object Then
                    ' XNamespace + "name" is a user defined operator, only a string result is a concatenation
                    Return False
                End If
                If Me.IsStringExpression(node.Left) AndAlso Me.IsStringExpression(node.Right) Then
                    Return True
                End If
                Dim leftTypeInfo As TypeInfo
                Dim rightTypeInfo As TypeInfo
                Try
                    leftTypeInfo = _semanticModel.GetTypeInfo(node.Left)
                    rightTypeInfo = _semanticModel.GetTypeInfo(node.Right)
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    Throw
                End Try
                Dim leftAndRightIsString As Boolean? = leftTypeInfo.ConvertedType?.SpecialType = SpecialType.System_String OrElse rightTypeInfo.ConvertedType?.SpecialType = SpecialType.System_String
                Return leftAndRightIsString.HasValue AndAlso leftAndRightIsString.Value
            End Function

            Private Function IsNameOfExpression(node As CSS.InvocationExpressionSyntax) As Boolean
                Dim isIdentifierName As Boolean = TypeOf node.Expression Is CSS.IdentifierNameSyntax
                Dim methodIdentifier As CSS.IdentifierNameSyntax = If(isIdentifierName, CType(node.Expression, CSS.IdentifierNameSyntax), Nothing)
                ' ReSharper disable once InconsistentNaming
                Return isIdentifierName AndAlso methodIdentifier?.Identifier.Text = "nameof" AndAlso _semanticModel.GetSymbolInfo(methodIdentifier).ExtractBestMatch(Of ISymbol)(Function(_1) True) Is Nothing
            End Function

            Private Function IsStringExpression(node As SyntaxNode) As Boolean
                If node.IsKind(CS.SyntaxKind.StringLiteralExpression, CS.SyntaxKind.CharacterLiteralExpression, CS.SyntaxKind.InterpolatedStringExpression) Then
                    Return True
                End If
                ' Extra to pick up more strings
                If node.ToString.
                        TrimEnd(")"c).
                        TrimEnd("("c).
                        EndsWith("ToString", StringComparison.OrdinalIgnoreCase) Then
                    Return True
                End If
                Dim typeInf As TypeInfo
                Try
                    If TypeOf node Is CSS.BinaryExpressionSyntax Then
                        Dim binExpr As CSS.BinaryExpressionSyntax = CType(node, CSS.BinaryExpressionSyntax)
                        If Not binExpr.IsKind(CS.SyntaxKind.AddExpression) Then
                            Return False
                        End If
                        typeInf = _semanticModel.GetTypeInfo(binExpr)
                        If typeInf.IsString Then
                            Return True
                        End If
                        typeInf = _semanticModel.GetTypeInfo(binExpr.Left)
                        If typeInf.IsString Then
                            Return True
                        End If
                        typeInf = _semanticModel.GetTypeInfo(binExpr.Right)
                    ElseIf TypeOf node Is CSS.MemberAccessExpressionSyntax Then
                        typeInf = _semanticModel.GetTypeInfo(CType(node, CSS.MemberAccessExpressionSyntax).Expression)
                    Else
                        typeInf = _semanticModel.GetTypeInfo(node)
                    End If
                Catch ex As Exception
                    Throw
                End Try
                Return typeInf.IsString
            End Function

            ''' <summary>
            ''' x += y as a value that couldn't come first: the helper reads x once, runs the compound assignment on a copy
            ''' (so it is the same one a statement would be) and stores the result.
            ''' </summary>
            Private Function TryConvertCompoundAsValue(node As CSS.AssignmentExpressionSyntax) As ExpressionSyntax
                Dim leftType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Left).Type
                If leftType Is Nothing OrElse leftType.IsErrorType OrElse leftType.IsTupleType OrElse leftType.TypeKind = TypeKind.Pointer Then
                    Return Nothing
                End If
                Dim parameterName As String = "__current"
                Dim parameter As ExpressionSyntax = Factory.IdentifierName(parameterName).WithTrailingTrivia(SpaceTrivia)
                ' the right side goes in as an argument, so that the lambda doesn't capture anything (VB can't capture ByRef parameters)
                Dim right As ExpressionSyntax = DirectCast(node.Right.Accept(Me), ExpressionSyntax)
                If IsAscWCall(right.WithoutTrivia) Then
                    ' h ^= c with an unsigned left side: the character code has to be unsigned too
                    Select Case leftType.SpecialType
                        Case SpecialType.System_UInt64
                            right = Factory.ParseExpression($"CULng({right.WithoutTrivia})")
                        Case SpecialType.System_UInt32
                            right = Factory.ParseExpression($"CUInt({right.WithoutTrivia})")
                        Case SpecialType.System_Int64
                            right = Factory.ParseExpression($"CLng({right.WithoutTrivia})")
                    End Select
                End If
                Dim operand As ExpressionSyntax = Factory.IdentifierName("__operand")
                Dim update As StatementSyntax = If(Me.TryWrapUncheckedCompound(node, parameter, operand, skipRepeatable:=True), Me.MakeAssignmentStatement(node, parameter, operand))
                If TypeOf update IsNot AssignmentStatementSyntax Then
                    Return Nothing
                End If
                _inlineCompoundHelperMarkers.Add(node.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault())
                Dim lambda As ExpressionSyntax = Factory.ParseExpression($"Function({parameterName}, __operand)" & vbCrLf & update.NormalizeWhitespace().ToString().Replace(parameterName & "&=", parameterName & " &=", StringComparison.Ordinal) & vbCrLf & $"Return {parameterName}" & vbCrLf & "End Function")
                Return Factory.InvocationExpression(Factory.IdentifierName("__InlineCompoundHelper"),
                                                    Factory.ArgumentList(Factory.SeparatedList(New ArgumentSyntax() {
                                                        Factory.SimpleArgument(DirectCast(node.Left.Accept(Me), ExpressionSyntax).WithoutTrivia),
                                                        Factory.SimpleArgument(right.WithoutTrivia),
                                                        Factory.SimpleArgument(lambda)})))
            End Function

            ''' <summary>
            ''' Whether the delegate a lambda is for returns something, its body then is a value even when it is an assignment.
            ''' </summary>
            Private Function LambdaReturnsValue(lambda As CSS.AnonymousFunctionExpressionSyntax) As Boolean
                Dim invoke As IMethodSymbol = TryCast(_semanticModel.GetTypeInfo(lambda).ConvertedType, INamedTypeSymbol)?.DelegateInvokeMethod
                Return invoke IsNot Nothing AndAlso Not invoke.ReturnsVoid AndAlso Not invoke.ReturnType.IsErrorType
            End Function

            Private Function MakeAssignmentStatement(node As CSS.AssignmentExpressionSyntax, leftNode As ExpressionSyntax, rightNode As ExpressionSyntax) As StatementSyntax
                Dim addressOfExpr As UnaryExpressionSyntax = TryCast(leftNode, UnaryExpressionSyntax)
                If addressOfExpr IsNot Nothing Then
                    leftNode = addressOfExpr.Operand
                End If
                If node.IsKind(CS.SyntaxKind.CoalesceAssignmentExpression) Then
                    Dim possibleNullNode As ExpressionSyntax = DirectCast(node.Right.Accept(Me).WithLeadingTrivia(SpaceTrivia), ExpressionSyntax)
                    Dim rightBinaryExpression As BinaryConditionalExpressionSyntax = Factory.BinaryConditionalExpression(leftNode.WithoutTrivia, possibleNullNode)
                    Dim assignmentStmt As AssignmentStatementSyntax = Factory.SimpleAssignmentStatement(leftNode, rightBinaryExpression)
                    Dim newLeadingTrivia As New SyntaxTriviaList
                    If assignmentStmt.HasLeadingTrivia Then
                        newLeadingTrivia = newLeadingTrivia.AddRange(assignmentStmt.GetLeadingTrivia)
                        assignmentStmt = assignmentStmt.WithLeadingTrivia(SpaceTrivia)
                    End If
                    Return assignmentStmt.With(newLeadingTrivia, node.GetTrailingTrivia.ConvertTriviaList())
                End If
                If node.IsKind(CS.SyntaxKind.UnsignedRightShiftAssignmentExpression) Then
                    Dim shifted As ExpressionSyntax = MakeUnsignedRightShift(_semanticModel.GetTypeInfo(node.Left).Type, leftNode, rightNode)
                    Return Factory.SimpleAssignmentStatement(leftNode.AdjustNodeTrivia(separatorFollows:=True), shifted)
                End If
                Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                Dim operatorToken As SyntaxToken = kind.GetOperatorToken(isReferenceType:=False)
                If node.Right.IsKind(CS.SyntaxKind.CoalesceExpression) Then
                    Dim csRight As CSS.BinaryExpressionSyntax = DirectCast(node.Right, CSS.BinaryExpressionSyntax)
                    If csRight.Right.IsKind(CS.SyntaxKind.ThrowExpression) Then
                        Dim testNode As ExpressionSyntax = rightNode.WithLeadingTrivia(SpaceTrivia)
                        Dim rightExpression As ThrowStatementSyntax = DirectCast(csRight.Right.Accept(Me).WithConvertedTriviaFrom(csRight.Right), ThrowStatementSyntax).WithTrailingEol
                        Dim statements As SyntaxList(Of StatementSyntax) = Factory.SingletonList(Of StatementSyntax)(rightExpression)

                        Dim testTrailingTrivia As SyntaxTriviaList = testNode.GetTrailingTrivia
                        Select Case testTrailingTrivia.Count
                            Case 0
                                testTrailingTrivia = testTrailingTrivia.Add(SpaceTrivia)
                            Case 1
                                Select Case testTrailingTrivia(0).RawKind
                                    Case VB.SyntaxKind.WhitespaceTrivia
                                    Case VB.SyntaxKind.EndOfLineTrivia
                                        testTrailingTrivia = testTrailingTrivia.InsertRange(0, SpaceLineContinueSpace)
                                    Case Else
                                        Throw UnexpectedValue(testTrailingTrivia.Count, NameOf(testTrailingTrivia.Count))
                                End Select
                        End Select
                        testNode = testNode.WithTrailingTrivia(testTrailingTrivia)
                        Dim condition As ExpressionSyntax = Factory.IsExpression(testNode, NothingExpression)
                        Dim ifBlock As SingleLineIfStatementSyntax =
                                            Factory.SingleLineIfStatement(condition,
                                                                          statements,
                                                                          elseClause:=Nothing
                                                                         )
                        Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                        stmtWithIssues.AddMarker(ifBlock, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                        rightNode = DirectCast(csRight.Left.Accept(Me), ExpressionSyntax)
                    Else
                        rightNode = DirectCast(node.Right.Accept(Me), ExpressionSyntax)
                    End If
                Else
                    If rightNode Is Nothing Then
                        rightNode = Factory.IdentifierName("HandleRefExpression")
                    End If
                End If
                Dim smallConversion As String = Nothing
                Dim smallOperator As String = Nothing
                Select Case _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType
                    Case SpecialType.System_SByte
                        smallConversion = "CSByte"
                    Case SpecialType.System_Byte
                        smallConversion = "CByte"
                    Case SpecialType.System_Int16
                        smallConversion = "CShort"
                    Case SpecialType.System_UInt16
                        smallConversion = "CUShort"
                End Select
                If smallConversion IsNot Nothing Then
                    Select Case CS.CSharpExtensions.Kind(node)
                        Case CS.SyntaxKind.AddAssignmentExpression
                            smallOperator = "+"
                        Case CS.SyntaxKind.SubtractAssignmentExpression
                            smallOperator = "-"
                        Case CS.SyntaxKind.MultiplyAssignmentExpression
                            smallOperator = "*"
                        Case CS.SyntaxKind.DivideAssignmentExpression
                            smallOperator = "\"
                        Case CS.SyntaxKind.ModuloAssignmentExpression
                            smallOperator = "Mod"
                        Case CS.SyntaxKind.AndAssignmentExpression
                            smallOperator = "And"
                        Case CS.SyntaxKind.OrAssignmentExpression
                            smallOperator = "Or"
                        Case CS.SyntaxKind.ExclusiveOrAssignmentExpression
                            smallOperator = "Xor"
                    End Select
                End If
                If smallConversion Is Nothing AndAlso (node.IsKind(CS.SyntaxKind.AddAssignmentExpression) OrElse node.IsKind(CS.SyntaxKind.SubtractAssignmentExpression)) Then
                    Dim enumType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Left).Type
                    If enumType IsNot Nothing AndAlso enumType.TypeKind = TypeKind.Enum Then
                        ' c += n on an enum is Integer math in VB, which takes a conversion to store it back
                        Return Factory.SimpleAssignmentStatement(leftNode, Factory.ParseExpression($"CType({leftNode.WithoutTrivia} {If(node.IsKind(CS.SyntaxKind.AddAssignmentExpression), "+", "-")} ({rightNode.WithoutTrivia}), {enumType.ConvertToType.WithoutTrivia})"))
                    End If
                End If
                If smallOperator IsNot Nothing Then
                    ' VB does the math of a Byte, SByte, Short or UShort as Integer, and it takes a conversion to store it back
                    Return Factory.SimpleAssignmentStatement(leftNode, Factory.ParseExpression($"{smallConversion}({leftNode.WithoutTrivia} {smallOperator} ({rightNode.WithoutTrivia}))"))
                End If
                If node.IsKind(CS.SyntaxKind.AndAssignmentExpression,
                               CS.SyntaxKind.OrAssignmentExpression,
                               CS.SyntaxKind.ExclusiveOrAssignmentExpression,
                               CS.SyntaxKind.ModuloAssignmentExpression) Then
                    Dim bitwiseRight As ExpressionSyntax = rightNode.WithoutTrivia
                    If IsAscWCall(bitwiseRight) Then
                        ' h ^= c with an unsigned left side: the character code has to be unsigned too
                        Select Case _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType
                            Case SpecialType.System_UInt64
                                bitwiseRight = Factory.ParseExpression($"CULng({bitwiseRight})")
                            Case SpecialType.System_UInt32
                                bitwiseRight = Factory.ParseExpression($"CUInt({bitwiseRight})")
                            Case SpecialType.System_Int64
                                bitwiseRight = Factory.ParseExpression($"CLng({bitwiseRight})")
                        End Select
                    End If
                    Return Factory.SimpleAssignmentStatement(leftNode, Factory.BinaryExpression(kind, leftNode.WithoutTrivia, operatorToken, bitwiseRight))
                End If
                If (kind = VB.SyntaxKind.AddAssignmentStatement OrElse kind = VB.SyntaxKind.SubtractAssignmentStatement) AndAlso
                    _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType = SpecialType.System_Char Then
                    ' c += 1 moves the character code, VB cannot add to a Char
                    Dim charRight As ExpressionSyntax = rightNode.WithoutTrivia
                    Dim charRightCall As InvocationExpressionSyntax = TryCast(charRight, InvocationExpressionSyntax)
                    Dim charRightName As String = If(charRightCall Is Nothing, "", charRightCall.Expression.ToString)
                    If charRightName = "AscW" Then
                        ' already a character code
                    ElseIf charRightName = "ChrW" AndAlso charRightCall.ArgumentList.Arguments.Count = 1 Then
                        charRight = charRightCall.ArgumentList.Arguments(0).GetExpression
                    ElseIf _semanticModel.GetTypeInfo(node.Right).Type?.SpecialType = SpecialType.System_Char Then
                        charRight = FactoryAscW(charRight)
                    End If
                    Dim charKind As VB.SyntaxKind = If(kind = VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.AddExpression, VB.SyntaxKind.SubtractExpression)
                    Dim charCode As ExpressionSyntax = Factory.BinaryExpression(charKind, FactoryAscW(leftNode.WithoutTrivia), charKind.GetOperatorToken(isReferenceType:=False), charRight)
                    Return Factory.SimpleAssignmentStatement(leftNode, Factory.ParseExpression(Me.ChrWText(node, charCode.ToString)))
                End If
                If kind = VB.SyntaxKind.AddAssignmentStatement Then
                    If rightNode.IsKind(VB.SyntaxKind.ObjectCreationExpression) Then
                        Dim rightObjectCreation As ObjectCreationExpressionSyntax = DirectCast(rightNode, ObjectCreationExpressionSyntax)
                        If rightObjectCreation.ArgumentList.Arguments.Count = 1 AndAlso
                            rightObjectCreation.ArgumentList.Arguments(0).IsKind(VB.SyntaxKind.SimpleArgument) Then
                            If DirectCast(rightObjectCreation.ArgumentList.Arguments(0), SimpleArgumentSyntax).Expression.IsKind(VB.SyntaxKind.AddressOfExpression) Then
                                Return Factory.AddHandlerStatement(leftNode.WithLeadingTrivia(SpaceTrivia), rightNode).WithLeadingTrivia(leftNode.GetLeadingTrivia)
                            End If
                        End If
                    Else
                        Dim isStringType As Boolean = False
                        Dim typeRight = node.Right.DetermineTypeSyntax(_semanticModel)
                        Dim typeLeft = node.Left.DetermineTypeSyntax(_semanticModel)
                        If Not typeLeft._Error Then
                            isStringType = typeLeft._ITypeSymbol.ToString = "String"
                        End If
                        If Not typeRight._Error Then
                            isStringType = isStringType AndAlso typeRight._ITypeSymbol.ToString = "String"
                        End If
                        If _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType = SpecialType.System_String Then
                            ' s += 1 appends to the string in C#, in VB + would try to add numbers
                            isStringType = True
                        End If
                        If isStringType Then
                            kind = VB.SyntaxKind.ConcatenateAssignmentStatement
                            If TypeOf rightNode Is ExpressionSyntax Then
                                rightNode = DirectCast(Me.ObjectOperandAsString(node.Right, rightNode), ExpressionSyntax)
                            End If
                        End If
                    End If
                End If
                If kind = VB.SyntaxKind.DivideAssignmentStatement AndAlso IsIntegralType(_semanticModel.GetTypeInfo(node.Left).Type) Then
                    Return Factory.AssignmentStatement(VB.SyntaxKind.IntegerDivideAssignmentStatement,
                                                       leftNode.AdjustNodeTrivia(separatorFollows:=True), BackslashEqualsToken,
                                                       rightNode)
                End If
                Return Factory.AssignmentStatement(kind,
                                                   leftNode.AdjustNodeTrivia(separatorFollows:=True), kind.GetOperatorToken(isReferenceType:=False),
                                                   rightNode)
            End Function

            ''' <summary>
            ''' VB has no unsigned right shift (>>>), so the sign bits that an arithmetic shift fills in are masked off.
            ''' A shift count of zero is not handled for negative values.
            ''' </summary>
            Private Shared Function MakeUnsignedRightShift(leftType As ITypeSymbol, left As ExpressionSyntax, right As ExpressionSyntax) As ExpressionSyntax
                Dim l As String = left.WithoutTrivia.ToString
                Dim r As String = right.WithoutTrivia.ToString
                Dim text As String
                Select Case leftType?.SpecialType
                    Case SpecialType.System_UInt32, SpecialType.System_UInt64, SpecialType.System_UInt16, SpecialType.System_Byte
                        text = $"({l} >> {r})"
                    Case SpecialType.System_Int64
                        text = $"(({l} >> {r}) And (Long.MaxValue >> ({r} - 1)))"
                    Case Else
                        text = $"CInt((CLng({l}) And &HFFFFFFFFL) >> {r})"
                End Select
                Return Factory.ParseExpression(text)
            End Function

            Private Shared Function IsIntegralType(type As ITypeSymbol) As Boolean
                If type Is Nothing Then Return False
                Select Case type.SpecialType
                    Case SpecialType.System_SByte, SpecialType.System_Byte, SpecialType.System_Int16, SpecialType.System_UInt16,
                         SpecialType.System_Int32, SpecialType.System_UInt32, SpecialType.System_Int64, SpecialType.System_UInt64
                        Return True
                End Select
                Return False
            End Function

            Private Function ReduceArrayUpperBoundExpression(expr As CSS.ExpressionSyntax) As ExpressionSyntax
                Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(expr)
                If constant.HasValue AndAlso TypeOf constant.Value Is Integer Then
                    Return Factory.NumericLiteralExpression(Factory.Literal(CInt(constant.Value) - 1))
                End If
                Return Factory.BinaryExpression(kind:=VB.SyntaxKind.SubtractExpression, left:=DirectCast(expr.Accept(Me), ExpressionSyntax), operatorToken:=MinusToken, right:=OneExpression)
            End Function

            Private Function TryCreateRaiseEventStatement(invokedCsExpression As CSS.ExpressionSyntax, argumentListSyntax As CSS.ArgumentListSyntax, ByRef visitInvocationExpression As VB.VisualBasicSyntaxNode) As Boolean
                Dim isInvoked As Boolean = TypeOf invokedCsExpression Is CSS.MemberAccessExpressionSyntax
                Dim csMemberAccess As CSS.MemberAccessExpressionSyntax = If(isInvoked, CType(invokedCsExpression, CSS.MemberAccessExpressionSyntax), Nothing)
                If isInvoked AndAlso IsInvokeIdentifier(csMemberAccess.Name) Then
                    invokedCsExpression = csMemberAccess.Expression
                End If

                If _commonConversions.IsEventHandlerIdentifier(invokedCsExpression) Then
                    Dim expressionSyntax As ExpressionSyntax = CType(invokedCsExpression.Accept(Me), ExpressionSyntax)
                    Dim identifierName As IdentifierNameSyntax = GetIdentifierNameFromName(expressionSyntax)
                    Dim argumentList As ArgumentListSyntax = CType(argumentListSyntax.Accept(Me), ArgumentListSyntax)
                    visitInvocationExpression = Factory.RaiseEventStatement(identifierName, argumentList)
                    Return True
                End If

                visitInvocationExpression = Nothing
                Return False
            End Function

            ''' <summary>
            ''' Converts Changed?.Invoke(a, b) on an event to RaiseEvent Changed(a, b)
            ''' </summary>
            Friend Function TryCreateNullConditionalRaiseEvent(node As CSS.ConditionalAccessExpressionSyntax, ByRef raiseEventStatement As VBS.RaiseEventStatementSyntax) As Boolean
                raiseEventStatement = Nothing
                Dim invocation As CSS.InvocationExpressionSyntax = TryCast(node.WhenNotNull, CSS.InvocationExpressionSyntax)
                Dim binding As CSS.MemberBindingExpressionSyntax = TryCast(invocation?.Expression, CSS.MemberBindingExpressionSyntax)
                If binding Is Nothing OrElse Not IsInvokeIdentifier(binding.Name) Then
                    Return False
                End If
                If Not _commonConversions.IsEventHandlerIdentifier(node.Expression) Then
                    Return False
                End If
                Dim expressionSyntax As ExpressionSyntax = CType(node.Expression.Accept(Me), ExpressionSyntax)
                Dim argumentList As ArgumentListSyntax = CType(invocation.ArgumentList.Accept(Me), ArgumentListSyntax)
                raiseEventStatement = Factory.RaiseEventStatement(GetIdentifierNameFromName(expressionSyntax), argumentList)
                Return True
            End Function

            Public Overrides Function VisitAnonymousMethodExpression(node As CSS.AnonymousMethodExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim parameters As New SeparatedSyntaxList(Of CSS.ParameterSyntax)
                If node.ParameterList IsNot Nothing Then
                    parameters = CType(node.ParameterList?.Parameters, SeparatedSyntaxList(Of CSS.ParameterSyntax))
                End If
                Return Me.ConvertLambdaExpression(node, node.Block.Statements, parameters, Factory.TokenList(node.AsyncKeyword)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitAnonymousObjectCreationExpression(node As CSS.AnonymousObjectCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim fieldInitializers As New List(Of FieldInitializerSyntax)
                For Each e As IndexClass(Of CSS.AnonymousObjectMemberDeclaratorSyntax) In node.Initializers.WithIndex
                    Dim initializer As CSS.AnonymousObjectMemberDeclaratorSyntax = e.Value
                    Dim leadingTrivia As SyntaxTriviaList = Factory.TriviaList(initializer.GetLeadingTrivia.ConvertTriviaList())
                    Dim removeLeadingTrivia As Boolean = False
                    If leadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        If Not leadingTrivia.ContainsEndIfTrivia Then
                            leadingTrivia = leadingTrivia.Insert(0, Factory.CommentTrivia(" ' TODO: Comment moved from middle of expression to end, check for correct placement"))
                        End If
                        Dim statement As EmptyStatementSyntax = Factory.EmptyStatement.WithLeadingTrivia(leadingTrivia)
                        GetStatementWithIssues(node).AddMarker(statement, StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=True)
                        removeLeadingTrivia = True
                    End If
                    Dim fieldInitializer As FieldInitializerSyntax = DirectCast(initializer.Accept(Me), FieldInitializerSyntax)
                    If removeLeadingTrivia Then
                        fieldInitializer = fieldInitializer.WithoutLeadingTrivia
                    End If
                    Dim field As FieldInitializerSyntax = fieldInitializer.NormalizeWhitespaceEx(useDefaultCasing:=True, preserveCRLF:=True)
                    Dim firstTrivia As Boolean = True
                    Dim foundComment As Boolean = False
                    Dim fieldLeadingTrivia As SyntaxTriviaList = field.GetLeadingTrivia
                    Dim comment As String = ""
                    Dim newFieldLeadingTrivia As SyntaxTriviaList
                    For Each trivia As IndexClass(Of SyntaxTrivia) In fieldLeadingTrivia.WithIndex
                        Dim t As SyntaxTrivia = trivia.Value
                        Select Case t.RawKind
                            Case VB.SyntaxKind.WhitespaceTrivia
                                If firstTrivia = True Then
                                    newFieldLeadingTrivia = newFieldLeadingTrivia.Add(t)
                                End If
                            Case VB.SyntaxKind.EndOfLineTrivia
                                If foundComment Then
                                    If trivia.IsLast Then
                                        newFieldLeadingTrivia = newFieldLeadingTrivia.Add(t)
                                    End If
                                    ' skip any EOL
                                Else
                                    newFieldLeadingTrivia = newFieldLeadingTrivia.Add(t)
                                End If
                            Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                                If foundComment Then
                                    comment &= t.ToString.TrimStart.TrimStart("'"c)
                                Else
                                    foundComment = True
                                    comment = t.ToString
                                End If
                            Case Else
                                Stop
                        End Select
                        firstTrivia = False
                    Next
                    If comment.Any Then
                        newFieldLeadingTrivia = newFieldLeadingTrivia.Add(Factory.CommentTrivia(comment))
                    End If
                    fieldInitializers.Add(field.WithLeadingTrivia(newFieldLeadingTrivia))
                Next
                If fieldInitializers.Any Then
                    Return Factory.AnonymousObjectCreationExpression(Factory.ObjectMemberInitializer(Factory.SeparatedList(fieldInitializers)))
                End If
                Return Factory.ObjectCreationExpression(Factory.PredefinedType(ObjectKeyword))
            End Function

            Public Overrides Function VisitArrayCreationExpression(node As CSS.ArrayCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Me.ConvertArrayCreation(node, node.Type, node.Initializer)
            End Function

            ''' <summary>
            ''' Shared by new T[n] and stackalloc T[n]: VB has no stack allocation, so the stackalloc form becomes a normal array.
            ''' </summary>
            ''' <summary>
            ''' C# takes a long or unsigned size for an array, VB takes an Integer only.
            ''' </summary>
            Private Function NarrowArrayBoundToInteger(size As CSS.ExpressionSyntax, upperBound As ExpressionSyntax) As ExpressionSyntax
                If size.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return upperBound
                End If
                Select Case _semanticModel.GetTypeInfo(size).Type?.SpecialType
                    Case SpecialType.System_Int64, SpecialType.System_UInt64, SpecialType.System_UInt32
                        Return Factory.ParseExpression($"CInt({upperBound.WithoutTrivia})").WithTriviaFrom(upperBound)
                    Case Else
                        Return upperBound
                End Select
            End Function

            Friend Function ConvertArrayCreation(node As CS.CSharpSyntaxNode, arrayTypeSyntax As CSS.ArrayTypeSyntax, csInitializer As CSS.InitializerExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim upperBoundArguments As IEnumerable(Of ArgumentSyntax) = arrayTypeSyntax.RankSpecifiers.First()?.Sizes.Where(Function(s As CSS.ExpressionSyntax) Not (TypeOf s Is CSS.OmittedArraySizeExpressionSyntax)).Select(Function(s As CSS.ExpressionSyntax) DirectCast(Factory.SimpleArgument(Me.NarrowArrayBoundToInteger(s, Me.ReduceArrayUpperBoundExpression(s))), ArgumentSyntax))
                Dim cleanUpperBounds As New List(Of ArgumentSyntax)
                For Each argument As ArgumentSyntax In upperBoundArguments
                    If argument.ToString <> "-1" Then
                        cleanUpperBounds.Add(argument)
                    End If
                Next
                upperBoundArguments = cleanUpperBounds
                Dim rankSpecifiers As IEnumerable(Of ArrayRankSpecifierSyntax) = arrayTypeSyntax.RankSpecifiers.Select(Function(rs As CSS.ArrayRankSpecifierSyntax) DirectCast(rs.Accept(Me), ArrayRankSpecifierSyntax))
                Dim attributeLists As SyntaxList(Of AttributeListSyntax) = Factory.List(Of AttributeListSyntax)()
                Dim vbNode As VB.VisualBasicSyntaxNode = arrayTypeSyntax.ElementType.Accept(Me)
                Dim arrayType As TypeSyntax
                If TypeOf vbNode Is TypeSyntax Then
                    arrayType = DirectCast(vbNode, TypeSyntax)
                Else
                    Throw UnreachableException
                End If
                Dim tupleElementType As TupleTypeSyntax = TryCast(arrayType, TupleTypeSyntax)
                If tupleElementType IsNot Nothing AndAlso upperBoundArguments.Any() Then
                    ' New (a As Integer, b As Boolean)(n) reads as a tuple followed by arguments, the type is the ValueTuple
                    Dim elementTypes As New List(Of String)
                    For Each tupleElement As TupleElementSyntax In tupleElementType.Elements
                        Dim typedElement As TypedTupleElementSyntax = TryCast(tupleElement, TypedTupleElementSyntax)
                        Dim namedElement As NamedTupleElementSyntax = TryCast(tupleElement, NamedTupleElementSyntax)
                        If typedElement IsNot Nothing Then
                            elementTypes.Add(typedElement.Type.WithoutTrivia.ToString)
                        ElseIf namedElement?.AsClause IsNot Nothing Then
                            elementTypes.Add(namedElement.AsClause.Type.WithoutTrivia.ToString)
                        End If
                    Next
                    If elementTypes.Count = tupleElementType.Elements.Count Then
                        arrayType = Factory.ParseTypeName($"ValueTuple(Of {String.Join(", ", elementTypes)})")
                    End If
                End If
                If tupleElementType IsNot Nothing AndAlso Not upperBoundArguments.Any() Then
                    arrayType = arrayType.WithLeadingTrivia(SpaceTrivia)
                End If
                Dim arrayBounds As ArgumentListSyntax = If(upperBoundArguments.Any(), Factory.ArgumentList(arguments:=Factory.SeparatedList(upperBoundArguments)), Nothing)
                Dim rankSpecifiersList As SyntaxList(Of ArrayRankSpecifierSyntax) = If(upperBoundArguments.Any(), Factory.List(rankSpecifiers.Skip(1)), Factory.List(rankSpecifiers))
                ' new T[]?[n]: the element is an array, its ranks follow the ones of the creation
                Dim elementArray As ArrayTypeSyntax = TryCast(arrayType, ArrayTypeSyntax)
                If elementArray IsNot Nothing Then
                    arrayType = elementArray.ElementType
                    rankSpecifiersList = rankSpecifiersList.AddRange(elementArray.RankSpecifiers)
                End If
                Dim initializer As CollectionInitializerSyntax = If(DirectCast(csInitializer?.Accept(Me), CollectionInitializerSyntax), Factory.CollectionInitializer())
                Return Factory.ArrayCreationExpression(
                                                    NewKeyword.WithTrailingTrivia(SpaceTrivia),
                                                    attributeLists,
                                                    arrayType,
                                                    arrayBounds,
                                                    rankSpecifiersList,
                                                    initializer
                                                            ).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitAssignmentExpression(node As CSS.AssignmentExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim left As ExpressionSyntax
                Dim right As ExpressionSyntax
                If node.IsReturnValueDiscarded Then
                    left = CType(node.Left.Accept(Me), ExpressionSyntax)
                    right = CType(node.Right.Accept(Me), ExpressionSyntax)
                    If _semanticModel.GetTypeInfo(node.Right).ConvertedType.IsDelegateType() Then
                        If _semanticModel.GetSymbolInfo(node.Left).Symbol?.Kind <> SymbolKind.Event Then
                            Dim kind1? As CS.SyntaxKind = node.GetAncestor(Of CSS.AccessorDeclarationSyntax)()?.Kind()
                            If kind1 IsNot Nothing AndAlso (kind1.Value = CS.SyntaxKind.AddAccessorDeclaration OrElse kind1.Value = CS.SyntaxKind.RemoveAccessorDeclaration) Then
                                Dim methodName As String = If(kind1.Value = CS.SyntaxKind.AddAccessorDeclaration, "Combine", "Remove")
                                Dim delegateMethod As MemberAccessExpressionSyntax = MemberAccess("[Delegate]", methodName)
                                Dim invokeDelegateMethod As InvocationExpressionSyntax = Factory.InvocationExpression(delegateMethod, CreateArgList({left, right}))
                                Return Factory.SimpleAssignmentStatement(left, invokeDelegateMethod)
                            End If
                        Else
                            If node.OperatorToken.IsKind(CS.SyntaxKind.PlusEqualsToken) Then
                                Return Factory.AddHandlerStatement(left.WithLeadingTrivia(SpaceTrivia), right).WithLeadingTrivia(left.GetLeadingTrivia)
                            End If
                            If node.OperatorToken.IsKind(CS.SyntaxKind.MinusEqualsToken) Then
                                Return Factory.RemoveHandlerStatement(left.WithLeadingTrivia(SpaceTrivia), right).WithLeadingTrivia(left.GetLeadingTrivia)
                            End If
                        End If

                    End If
                    If node.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) OrElse RefCompoundOperator(node.Kind) IsNot Nothing Then
                        Dim storedIntoRef As StatementSyntax = Me.TryStoreIntoRefCall(node.Left, left, If(node.IsKind(CS.SyntaxKind.SimpleAssignmentExpression), "", RefCompoundOperator(node.Kind)), right.WithoutTrivia.ToString)
                        If storedIntoRef IsNot Nothing Then
                            Return storedIntoRef
                        End If
                    End If
                    Dim wrappedCompound As StatementSyntax = Me.TryWrapUncheckedCompound(node, left, right)
                    If wrappedCompound IsNot Nothing Then
                        Return wrappedCompound
                    End If
                    wrappedCompound = Me.TryWrapUncheckedCompoundByHelper(node)
                    If wrappedCompound IsNot Nothing Then
                        Return wrappedCompound
                    End If
                    Return Me.MakeAssignmentStatement(node, left, right)
                End If

                If TypeOf node.Parent Is CSS.ForStatementSyntax OrElse (TypeOf node.Parent Is CSS.ParenthesizedLambdaExpressionSyntax AndAlso Not LambdaReturnsValue(DirectCast(node.Parent, CSS.ParenthesizedLambdaExpressionSyntax))) Then
                    Return Me.MakeAssignmentStatement(node, CType(node.Left.Accept(Me), ExpressionSyntax), CType(node.Right.Accept(Me), ExpressionSyntax)).WithConvertedTriviaFrom(node)
                End If

                If TypeOf node.Parent Is CSS.InitializerExpressionSyntax Then
                    If node.DescendantNodesAndSelf.OfType(Of CSS.ImplicitElementAccessSyntax).Any(Function(i As CSS.ImplicitElementAccessSyntax) i.ArgumentList.Arguments.Any(Function(a As CSS.ArgumentSyntax) a.Expression.IsKind(CS.SyntaxKind.IndexExpression))) Then
                        Dim initializerStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                        initializerStatement.AddMarker(FlagUnsupportedStatements(initializerStatement, "Index from end in an object initializer", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                        Return Factory.NamedFieldInitializer(Factory.IdentifierName("DoNotCare"), NothingExpression)
                    End If
                    Dim nodeLeft As CSS.ImplicitElementAccessSyntax = TryCast(node.Left, CSS.ImplicitElementAccessSyntax)
                    If nodeLeft IsNot Nothing then
                        Dim nodeRight As VB.VisualBasicSyntaxNode = node.Right.Accept(Me)
                        Dim objectMemberInitializerSyntax As ObjectMemberInitializerSyntax = TryCast(nodeRight, ObjectMemberInitializerSyntax)
                        If objectMemberInitializerSyntax IsNot Nothing Then
                            Dim initializers As SeparatedSyntaxList(Of ExpressionSyntax)
                            For Each field As NamedFieldInitializerSyntax In objectMemberInitializerSyntax.Initializers
                                initializers = initializers.Add(Factory.EqualsExpression(field.Name, field.Expression))
                            Next
                            nodeRight = Factory.CollectionInitializer(initializers)
                        End If
                        Dim leftNode As ExpressionSyntax
                        If nodeLeft.ArgumentList.Arguments.Count > 1 Then
                            Dim arguments As SeparatedSyntaxList(Of SimpleArgumentSyntax)
                            For Each arg As CSS.ArgumentSyntax In nodeLeft.ArgumentList.Arguments
                                Dim simpleArg As SimpleArgumentSyntax = CType(arg.Accept(Me), SimpleArgumentSyntax)
                                arguments = arguments.Add(simpleArg)
                            Next
                            leftNode = Factory.TupleExpression(arguments)
                        Else
                            leftNode = CType(node.Left.Accept(Me), ExpressionSyntax)
                        End If
                        Dim rightNode As ExpressionSyntax = CType(nodeRight, ExpressionSyntax)
                        Return Factory.CollectionInitializer(Factory.SeparatedList({leftNode,
                                                                                    rightNode})).WithConvertedTriviaFrom(node)
                    End If
                    If node.Parent.IsKind(CS.SyntaxKind.ObjectInitializerExpression) Then
                        Dim nodeRight As VB.VisualBasicSyntaxNode = node.Right.Accept(Me)
                        If TypeOf nodeRight Is ObjectCollectionInitializerSyntax Then
                            ' Member = { ... } adds to the existing collection, VB has no form for it
                            Dim nestedInitializerStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                            nestedInitializerStatement.AddMarker(FlagUnsupportedStatements(nestedInitializerStatement, "nested collection initializers in an object initializer", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                            Return Factory.NamedFieldInitializer(Factory.IdentifierName(node.Left.ToString), NothingExpression)
                        End If
                        If TypeOf nodeRight Is ObjectMemberInitializerSyntax Then
                            Dim objectMemberInitializer As ObjectMemberInitializerSyntax = DirectCast(nodeRight, ObjectMemberInitializerSyntax)
                            Dim attributeLists As SyntaxList(Of AttributeListSyntax) = Nothing
                            Dim argumentList As ArgumentListSyntax = Nothing
                            Dim toDoObjectNameGoesHere As TypeSyntax = Factory.ParseTypeName("TODO_ObjectNameGoesHere")
                            Dim objectCreationExpression As ObjectCreationExpressionSyntax = Factory.ObjectCreationExpression(NewKeyword, attributeLists, toDoObjectNameGoesHere, argumentList, objectMemberInitializer)
                            If node.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                Stop
                            End If
                            Return Factory.NamedFieldInitializer(DirectCast(CType(node.Left.Accept(Me), ExpressionSyntax),
                                                                 IdentifierNameSyntax).WithoutLeadingTrivia,
                                objectCreationExpression).WithConvertedTrailingTriviaFrom(node)
                        ElseIf TypeOf nodeRight Is CollectionInitializerSyntax Then
                            Dim collection As CollectionInitializerSyntax = CType(nodeRight, CollectionInitializerSyntax)
                            If TypeOf node.Right Is CSS.ImplicitArrayCreationExpressionSyntax Then
                                ' new[] { ... } is an array, which VB writes as { ... } and types from its elements
                                Return Factory.NamedFieldInitializer(DirectCast(CType(node.Left.Accept(Me), ExpressionSyntax), IdentifierNameSyntax).WithoutLeadingTrivia,
                                                                     collection).WithConvertedTrailingTriviaFrom(node)
                            End If
                            Dim simpleAssignment As CSS.AssignmentExpressionSyntax = node
                            Dim tInfo As TypeInfo = _semanticModel.GetTypeInfo(simpleAssignment.Left)
                            Dim initializer As ObjectCollectionInitializerSyntax = Factory.ObjectCollectionInitializer(FromKeyword, collection)
                            Dim type1 As TypeSyntax
                            If tInfo.Type Is Nothing OrElse tInfo.Type.IsErrorType Then
                                type1 = ConvertSimpleTypeToType("UnknownTypeTryConvertProject")
                            Else
                                type1 = tInfo.Type.ConvertToType().GetElementType
                            End If
                            Dim objectCreationExpression As ObjectCreationExpressionSyntax =
                                        Factory.ObjectCreationExpression(NewKeyword,
                                                                         attributeLists:=Nothing,
                                                                         type1,
                                                                         argumentList:=Nothing,
                                                                         initializer
                                                                        )
                            Return Factory.NamedFieldInitializer(DirectCast(CType(node.Left.Accept(Me), ExpressionSyntax), IdentifierNameSyntax).WithoutLeadingTrivia,
                                                                   objectCreationExpression).WithConvertedTrailingTriviaFrom(node)
                        End If
                        Dim vbNode As VB.VisualBasicSyntaxNode
                        If TypeOf node.Left Is CSS.IdentifierNameSyntax Then
                            Dim identifier As String = node.Left.ToString()
                            Dim keywordKind As VB.SyntaxKind = VB.SyntaxFacts.GetKeywordKind(identifier)
                            If VB.SyntaxFacts.IsPredefinedType(keywordKind) Then
                                identifier = $"[{identifier}]"
                            ElseIf Me.IsFieldDeclaredInThisFile(DirectCast(node.Left, CSS.IdentifierNameSyntax)) Then
                                ' the field has the name that its declaration was given
                                Dim leftName As CSS.IdentifierNameSyntax = DirectCast(node.Left, CSS.IdentifierNameSyntax)
                                identifier = Me.GenerateSafeVbToken(leftName.Identifier, leftName, isQualifiedName:=Not _usedIdentifiers.ContainsKey(identifier), isTypeName:=False).ToString
                            End If
                            vbNode = Factory.IdentifierName(identifier).WithConvertedTriviaFrom(node.Left)
                        Else
                            vbNode = node.Left.Accept(Me)
                        End If
                        If TypeOf vbNode Is IdentifierNameSyntax Then
                            If node.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(node.GetLeadingTrivia.ConvertTriviaList()), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                            End If
                            Return Factory.NamedFieldInitializer(DirectCast(vbNode.WithoutLeadingTrivia, IdentifierNameSyntax), DirectCast(nodeRight, ExpressionSyntax)).WithConvertedTrailingTriviaFrom(node)
                        End If
                        If TypeOf vbNode Is MemberAccessExpressionSyntax Then
                            Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                            Dim operatorToken As SyntaxToken = kind.GetOperatorToken(isReferenceType:=False)
                            Return Factory.AssignmentStatement(kind, DirectCast(vbNode, MemberAccessExpressionSyntax), operatorToken, DirectCast(nodeRight, ExpressionSyntax)).WithConvertedTriviaFrom(node)
                        Else
                            Stop
                        End If
                    End If
                End If

                If TypeOf node.Parent Is CSS.ArrowExpressionClauseSyntax AndAlso
                    TypeOf node.Left IsNot CSS.TupleExpressionSyntax Then
                    If node.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                        Return Factory.SimpleAssignmentStatement(CType(node.Left.Accept(Me), ExpressionSyntax), CType(node.Right.Accept(Me), ExpressionSyntax))
                    End If
                    Return Me.MakeAssignmentStatement(node, CType(node.Left.Accept(Me), ExpressionSyntax), CType(node.Right.Accept(Me), ExpressionSyntax))
                End If
                Dim rightTypeInfo As TypeInfo = _semanticModel.GetTypeInfo(node.Right)
                Dim isDelegate As Boolean
                If rightTypeInfo.ConvertedType IsNot Nothing Then
                    isDelegate = rightTypeInfo.ConvertedType.IsDelegateType
                    If Not isDelegate Then
                        isDelegate = rightTypeInfo.ConvertedType.ToString().StartsWith("System.EventHandler", StringComparison.Ordinal)
                    End If
                Else
                    If rightTypeInfo.Type IsNot Nothing Then
                        isDelegate = rightTypeInfo.Type.IsDelegateType
                        If Not isDelegate Then
                            isDelegate = rightTypeInfo.Type.ToString.StartsWith("System.EventHandler", StringComparison.Ordinal)
                        End If
                    End If
                End If
                If isDelegate OrElse node.Right.IsKind(CS.SyntaxKind.ParenthesizedLambdaExpression) Then
                    If node.OperatorToken.IsKind(CS.SyntaxKind.PlusEqualsToken) Then
                        Return Factory.AddHandlerStatement(CType(node.Left.Accept(Me), ExpressionSyntax).WithLeadingTrivia(SpaceTrivia), CType(node.Right.Accept(Me), ExpressionSyntax)).WithConvertedTriviaFrom(node)
                    End If

                    If node.OperatorToken.IsKind(CS.SyntaxKind.MinusEqualsToken) Then
                        ' TODO capture and leading comments from node.left
                        Return Factory.RemoveHandlerStatement(CType(node.Left.Accept(Me), ExpressionSyntax).WithLeadingTrivia(SpaceTrivia), CType(node.Right.Accept(Me), ExpressionSyntax)).WithConvertedTriviaFrom(node)
                    End If
                End If

                If node.Left.IsKind(CS.SyntaxKind.DeclarationExpression, CS.SyntaxKind.TupleExpression) Then
                    Dim initializer As EqualsValueSyntax = Factory.EqualsValue(CType(node.Right.Accept(Me), ExpressionSyntax))
                    Dim statementList As New SyntaxList(Of StatementSyntax)
                    Dim variableNames As New List(Of String)
                    If node.Left.IsKind(CS.SyntaxKind.DeclarationExpression) Then
                        Dim nodeLeft As CSS.DeclarationExpressionSyntax = DirectCast(node.Left, CSS.DeclarationExpressionSyntax)
                        Dim designation As CSS.ParenthesizedVariableDesignationSyntax = DirectCast(nodeLeft.Designation, CSS.ParenthesizedVariableDesignationSyntax)
                        For Each e As IndexClass(Of CSS.VariableDesignationSyntax) In designation.Variables.WithIndex
                            If e.Value.RawKind = CS.SyntaxKind.ParenthesizedVariableDesignation Then
                                Dim sBuilder As New StringBuilder
                                CreateDesignationName(ProcessVariableDesignation(CType(e.Value, CSS.ParenthesizedVariableDesignationSyntax)), sBuilder)
                                variableNames.Add(sBuilder.ToString)
                            Else
                                If e.Value.IsKind(CS.SyntaxKind.DiscardDesignation) Then
                                    variableNames.Add($"__DiscardDesignation{e.Index}")
                                Else
                                    variableNames.Add(e.Value.Accept(Me).ToString)
                                End If
                            End If
                        Next
                        Dim tupleType As TupleTypeSyntax = Nothing
                        Dim simpleAs As SimpleAsClauseSyntax = Nothing
                        Dim identifierName As String = Me.GetUniqueVariableNameInScope(node, "TempVar", _usedIdentifiers)
                        Dim tempIdentifier As SeparatedSyntaxList(Of ModifiedIdentifierSyntax)
                        If rightTypeInfo.ConvertedType IsNot Nothing AndAlso Not rightTypeInfo.ConvertedType.IsErrorType Then
                            If TypeOf rightTypeInfo.Type Is INamedTypeSymbol Then
                                Dim possibleTupleType As INamedTypeSymbol = DirectCast(rightTypeInfo.ConvertedType, INamedTypeSymbol)
                                If possibleTupleType.IsTupleType Then
                                    identifierName = Me.GetUniqueVariableNameInScope(node, "TupleTempVar", _usedIdentifiers)
                                    tempIdentifier = Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(identifierName))
                                    tupleType = CType(possibleTupleType.TupleElements(0).ContainingType.ToString.ConvertCsStringToName, TupleTypeSyntax)
                                    If tupleType.Elements.All(Function(t As TupleElementSyntax) As Boolean
                                                                  If TypeOf t IsNot TypedTupleElementSyntax Then
                                                                      Return False
                                                                  End If
                                                                  Dim typedTupleElement As TypedTupleElementSyntax = CType(t, TypedTupleElementSyntax)
                                                                  Return typedTupleElement.Type.RawKind <> VB.SyntaxKind.PredefinedType
                                                              End Function) Then
                                        simpleAs = Factory.SimpleAsClause(AsKeyword.WithTrailingTrivia(SpaceTrivia), attributeLists:=Nothing, tupleType.WithLeadingTrivia(SpaceTrivia)).WithLeadingTrivia(SpaceTrivia)
                                    End If
                                Else
                                    simpleAs = Factory.SimpleAsClause(
                                            AsKeyword.WithTrailingTrivia(SpaceTrivia),
                                            attributeLists:=Nothing,
                                            ConvertToType(possibleTupleType.ToString).WithLeadingTrivia(SpaceTrivia)
                                            ).WithLeadingTrivia(SpaceTrivia)
                                End If
                            End If
                        End If
                        If tempIdentifier.Count = 0 Then
                            tempIdentifier = Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(identifierName))
                        End If
                        statementList = statementList.Add(FactoryDimStatement(tempIdentifier(0).Identifier, simpleAs, initializer).
                                                            WithPrependedLeadingTrivia(Factory.CommentTrivia($" ' TODO: Visual Basic has no equivalent to C# deconstruction declarations, an attempt was made to convert."), VbEolTrivia))

                        ' a type with a Deconstruct method (and no properties named like its parameters) fills the variables through its out parameters
                        Dim deconstructMethod As IMethodSymbol = Nothing
                        If rightTypeInfo.Type IsNot Nothing AndAlso Not rightTypeInfo.Type.IsTupleType AndAlso Not rightTypeInfo.Type.IsErrorType AndAlso
                           designation.Variables.All(Function(v As CSS.VariableDesignationSyntax) TypeOf v Is CSS.SingleVariableDesignationSyntax) Then
                            deconstructMethod = rightTypeInfo.Type.GetMembers("Deconstruct").OfType(Of IMethodSymbol).FirstOrDefault(Function(m As IMethodSymbol) Not m.IsStatic AndAlso m.Parameters.Length = variableNames.Count AndAlso m.Parameters.All(Function(pr As IParameterSymbol) pr.RefKind = RefKind.Out))
                            If deconstructMethod IsNot Nothing AndAlso deconstructMethod.Parameters.All(Function(pr As IParameterSymbol) rightTypeInfo.Type.GetMembers().OfType(Of IPropertySymbol).Any(Function(pp As IPropertySymbol) String.Equals(pp.Name, pr.Name, StringComparison.OrdinalIgnoreCase))) Then
                                deconstructMethod = Nothing
                            End If
                        End If
                        If deconstructMethod IsNot Nothing Then
                            Dim deconstructArguments As New List(Of ArgumentSyntax)
                            For variableIndex As Integer = 0 To variableNames.Count - 1
                                Dim parameterType As TypeSyntax = deconstructMethod.Parameters(variableIndex).Type.ConvertToType()
                                statementList = statementList.Add(FactoryDimStatement(variableNames(variableIndex), Factory.SimpleAsClause(parameterType), initializer:=Nothing))
                                deconstructArguments.Add(Factory.SimpleArgument(Factory.IdentifierName(variableNames(variableIndex))))
                            Next
                            statementList = statementList.Add(Factory.CallStatement(Factory.InvocationExpression(Factory.ParseExpression($"{identifierName}.Deconstruct"), Factory.ArgumentList(Factory.SeparatedList(deconstructArguments)))))
                        End If
                        For variableIndex As Integer = 0 To If(deconstructMethod IsNot Nothing, -1, variableNames.Count - 1)
                            If variableNames(variableIndex) = $"__DiscardDesignation{variableIndex}" Then
                                Continue For
                            End If
                            Dim asClause As AsClauseSyntax = Nothing
                            If nodeLeft.Type Is Nothing Then
                                Stop
                            Else
                                Dim tempType As TypeSyntax
                                If Not nodeLeft.Type.IsVar AndAlso tupleType IsNot Nothing Then
                                    If TypeOf tupleType.Elements(variableIndex) Is NamedTupleElementSyntax Then
                                        tempType =
                                            CType(tupleType.Elements(variableIndex), NamedTupleElementSyntax).AsClause.
                                                Type
                                    Else
                                        tempType = Factory.ParseTypeName(tupleType.Elements(variableIndex).ToString)
                                    End If
                                    asClause = Factory.SimpleAsClause(tempType)
                                Else
                                End If
                            End If
                            Dim memberName As String = $"item{variableIndex + 1}"
                            ' A record deconstructs into its positional properties, which are named like the Deconstruct parameters
                            If rightTypeInfo.Type IsNot Nothing AndAlso Not rightTypeInfo.Type.IsTupleType Then
                                Dim deconstruct As IMethodSymbol = rightTypeInfo.Type.GetMembers("Deconstruct").OfType(Of IMethodSymbol).FirstOrDefault(Function(m As IMethodSymbol) m.Parameters.Length = variableNames.Count)
                                If deconstruct IsNot Nothing Then
                                    Dim parameterName As String = deconstruct.Parameters(variableIndex).Name
                                    Dim matchingProperty As IPropertySymbol = rightTypeInfo.Type.GetMembers().OfType(Of IPropertySymbol).FirstOrDefault(Function(pr As IPropertySymbol) String.Equals(pr.Name, parameterName, StringComparison.OrdinalIgnoreCase))
                                    If matchingProperty IsNot Nothing Then
                                        memberName = matchingProperty.Name
                                    End If
                                End If
                            End If
                            initializer = Factory.EqualsValue(Factory.InvocationExpression(Factory.ParseExpression($"{identifierName}.{memberName}")))

                            statementList = statementList.Add(FactoryDimStatement(variableNames(variableIndex), asClause, initializer))
                            ' a nested deconstruction var (a, (b, c)) declares the inner variables from the temporary
                            If TypeOf designation.Variables(variableIndex) Is CSS.ParenthesizedVariableDesignationSyntax Then
                                Me.AddNestedDeconstruction(DirectCast(designation.Variables(variableIndex), CSS.ParenthesizedVariableDesignationSyntax), variableNames(variableIndex), statementList)
                            End If
                        Next
                    End If

                    ' Handle assignment to a Tuple of Variables that already exist
                    If node.Left.IsKind(CS.SyntaxKind.TupleExpression) AndAlso Me.TryAddNestedTupleAssignment(node, rightTypeInfo.Type, initializer, statementList) Then
                        ' (int a, (string b, double c)) = ... was written out item by item
                    ElseIf node.Left.IsKind(CS.SyntaxKind.TupleExpression) Then
                        Dim leftTupleNode As TupleExpressionSyntax = DirectCast(CType(node.Left.Accept(Me), ExpressionSyntax).WithConvertedTriviaFrom(node.Left), TupleExpressionSyntax)

                        variableNames = New List(Of String)
                        Dim identifierName As String = Me.GetUniqueVariableNameInScope(node, "TupleTempVar", _usedIdentifiers)
                        Dim csLeftTuple As CSS.TupleExpressionSyntax = DirectCast(node.Left, CSS.TupleExpressionSyntax)
                        For Each argument As IndexClass(Of SimpleArgumentSyntax) In leftTupleNode.Arguments.WithIndex
                            Dim csArgument As CSS.IdentifierNameSyntax = TryCast(csLeftTuple.Arguments(argument.Index).Expression, CSS.IdentifierNameSyntax)
                            ' a discard is not assigned
                            variableNames.Add(If(csArgument IsNot Nothing AndAlso csArgument.Identifier.Text = "_" AndAlso TypeOf _semanticModel.GetSymbolInfo(csArgument).Symbol Is IDiscardSymbol, "__", argument.Value.ToString))
                        Next
                        Dim tupleList As New List(Of String)
                        Dim builder As New StringBuilder()
                        If rightTypeInfo.Type Is Nothing OrElse rightTypeInfo.Type.IsErrorType Then
                            For Each a As CSS.ArgumentSyntax In DirectCast(node.Left, CSS.TupleExpressionSyntax).Arguments
                                If TypeOf a.Expression Is CSS.DeclarationExpressionSyntax Then
                                    Dim t As CSS.DeclarationExpressionSyntax = DirectCast(a.Expression, CSS.DeclarationExpressionSyntax)
                                    tupleList.Add(ConvertToType(t.Type.ToString).ToString)
                                ElseIf TypeOf a.Expression Is CSS.IdentifierNameSyntax Then
                                    tupleList.Add("Object")
                                Else
                                    ' We are going to ignore this
                                    tupleList.Add(Me.TupleElementTypeText(a.Expression))
                                End If
                            Next
                        Else
                            If TypeOf rightTypeInfo.Type Is INamedTypeSymbol Then
                                Dim type As INamedTypeSymbol = DirectCast(rightTypeInfo.ConvertedType, INamedTypeSymbol)
                                Dim typeAsFullString As String = type.ConvertToType.ToFullString
                                builder = builder.Append(typeAsFullString)
                            ElseIf TypeOf rightTypeInfo.Type Is ITypeSymbol Then
                                Try
                                    For Each a As CSS.ArgumentSyntax In DirectCast(node.Left, CSS.TupleExpressionSyntax).Arguments
                                        If TypeOf a.Expression Is CSS.DeclarationExpressionSyntax Then
                                            Dim t As CSS.DeclarationExpressionSyntax = DirectCast(a.Expression, CSS.DeclarationExpressionSyntax)
                                            tupleList.Add(ConvertToType(t.Type.ToString).ToString)
                                        ElseIf TypeOf a.Expression Is CSS.IdentifierNameSyntax Then
                                            tupleList.Add("Object")
                                        Else
                                            ' We are going to ignore this
                                            tupleList.Add(Me.TupleElementTypeText(a.Expression))
                                        End If
                                    Next
                                Catch ex As OperationCanceledException
                                    Throw
                                Catch ex As Exception
                                    Throw
                                End Try
                            Else
                                Stop
                            End If
                        End If
                        If tupleList.Count > 0 Then
                            builder.Append("("c)
                            For Each e As IndexClass(Of String) In tupleList.WithIndex
                                If Not e.IsLast Then
                                    builder.Append(e.Value & ", ")
                                End If
                            Next
                            builder.Append(tupleList.Last & ")")
                        End If
                        Dim tupleTypeStr As String = builder.ToString

                        Dim tupleType As TypeSyntax = Factory.ParseTypeName(tupleTypeStr).WithLeadingTrivia(SpaceTrivia)
                        Dim simpleAs As SimpleAsClauseSyntax = Factory.SimpleAsClause(AsKeyword.With(SpaceTrivia, SpaceTrivia), attributeLists:=Nothing, tupleType).WithLeadingTrivia(SpaceTrivia)
                        statementList = statementList.Add(FactoryDimStatement(identifierName, simpleAs, initializer).WithTrailingTrivia(ColonTrivia))
                        Dim statementNode As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                        Dim indexedStatementList As List(Of (Integer, StatementSyntax)) = statementNode.GetStatementsForNode(VB.SyntaxKind.LocalDeclarationStatement)

                        For Each e As IndexClass(Of String) In variableNames.WithIndex
                            If e.Value = "__" Then
                                _discardHelperMarkers.Add(node.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault())
                                Continue For
                            End If

                            Dim statement As LocalDeclarationStatementSyntax = Nothing

                            Dim newLeftNode As IdentifierNameSyntax = Factory.IdentifierName(e.Value)
                            Dim assignmentStmt As StatementSyntax
                            Dim newRightNode As ExpressionSyntax = Factory.InvocationExpression(Factory.ParseExpression($"{identifierName}.item{e.Index + 1}"))
                            Dim stmtIndex As Integer = Nothing
                            If FindMatchingStatement(indexedStatementList, newLeftNode, stmtIndex, statement) Then
                                With statement
                                    Dim variableDeclarator As VariableDeclaratorSyntax = Factory.VariableDeclarator(statement.Declarators(0).Names, statement.Declarators(0).AsClause, Factory.EqualsValue(newRightNode))
                                    Dim declarators As SeparatedSyntaxList(Of VariableDeclaratorSyntax) = Factory.SingletonSeparatedList(variableDeclarator)
                                    assignmentStmt = Factory.LocalDeclarationStatement(.Modifiers, declarators)
                                End With
                                RemoveMarkedStatement(statementNode, statement)
                            Else
                                Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                                Dim operatorToken As SyntaxToken = kind.GetOperatorToken(isReferenceType:=False)
                                assignmentStmt = Factory.AssignmentStatement(kind,
                                                                             newLeftNode,
                                                                             operatorToken,
                                                                             newRightNode)
                            End If
                            If e.IsLast Then
                                statementList = statementList.Add(assignmentStmt.WithLeadingTrivia(SpaceTrivia))
                            Else
                                statementList = statementList.Add(assignmentStmt.With({SpaceTrivia}, ColonTrivia))
                            End If
                        Next
                    End If
                    Dim tryStatement As TryStatementSyntax = Factory.TryStatement.
                        WithLeadingTrivia(VbEolTrivia).
                        WithPrependedLeadingTrivia(Factory.CommentTrivia("' TODO: This Try Block can be removed"))
                    Dim throwStatement As SyntaxList(Of StatementSyntax) = Factory.SingletonList(Of StatementSyntax)(Factory.ThrowStatement)
                    Dim catchBlock As SyntaxList(Of CatchBlockSyntax) = Factory.SingletonList(Factory.CatchBlock(Factory.CatchStatement,
                                                                                                                         throwStatement)
                                                                                                    )
                    Return Factory.TryBlock(tryStatement,
                                             statementList,
                                             catchBlock,
                                             finallyBlock:=Nothing,
                                             Factory.EndTryStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), TryKeyword).WithTrailingEol
                                             )
                End If

                If Not node.IsKind(CS.SyntaxKind.CoalesceAssignmentExpression) AndAlso Not node.Left.IsKind(CS.SyntaxKind.TupleExpression, CS.SyntaxKind.DeclarationExpression) Then
                    ' x = y used as a value (if ((n = Read()) <> 0), a = b = 0): the assignment comes first, then x is the value
                    Dim hoistedCompound As ExpressionSyntax = Nothing
                    If Me.TryHoistIncrement(node, node.Left, DirectCast(node.Left.Accept(Me), ExpressionSyntax), False, True, hoistedCompound, compound:=node) Then
                        Return hoistedCompound.WithConvertedTriviaFrom(node)
                    End If
                End If
                If Not node.IsKind(CS.SyntaxKind.SimpleAssignmentExpression, CS.SyntaxKind.CoalesceAssignmentExpression) AndAlso Not node.Left.IsKind(CS.SyntaxKind.TupleExpression, CS.SyntaxKind.DeclarationExpression) Then
                    Dim compoundCall As ExpressionSyntax = Me.TryConvertCompoundAsValue(node)
                    If compoundCall IsNot Nothing Then
                        Return compoundCall.WithConvertedTriviaFrom(node)
                    End If
                End If
                _inlineAssignHelperMarkers.Add(node.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault())
                Return Factory.InvocationExpression(
                    expression:=Factory.IdentifierName("__InlineAssignHelper"),
                    argumentList:=Factory.ArgumentList(Factory.SeparatedList((New ArgumentSyntax() {
                                                                            Factory.SimpleArgument(CType(node.Left.Accept(Me).WithoutTrailingTrivia, ExpressionSyntax)),
                                                                            Factory.SimpleArgument(CType(node.Right.Accept(Me).WithoutTrailingTrivia, ExpressionSyntax))
                                                                                                       }))
                                                        )).WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' == and != with a nullable operand: two nulls are equal and one null is not, where VB's = and <> give Nothing
            ''' </summary>
            Private Function TryConvertLiftedEquality(node As CSS.BinaryExpressionSyntax, leftNode As ExpressionSyntax, rightNode As ExpressionSyntax) As ExpressionSyntax
                If Not node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) Then
                    Return Nothing
                End If
                Dim leftType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Left).Type
                Dim rightType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Right).Type
                If leftType Is Nothing OrElse rightType Is Nothing OrElse leftType.IsErrorType OrElse rightType.IsErrorType Then
                    Return Nothing
                End If
                Dim leftNullable As Boolean = leftType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T
                Dim rightNullable As Boolean = rightType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T
                If Not (leftNullable OrElse rightNullable) OrElse (Not leftNullable AndAlso Not leftType.IsValueType) OrElse (Not rightNullable AndAlso Not rightType.IsValueType) Then
                    Return Nothing
                End If
                Dim operatorMethod As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If operatorMethod Is Nothing OrElse operatorMethod.Parameters.Length <> 2 OrElse Not operatorMethod.Parameters(0).Type.IsValueType OrElse
                   Not operatorMethod.MethodKind.Equals(MethodKind.BuiltinOperator) AndAlso Not operatorMethod.ContainingType.IsValueType Then
                    Return Nothing
                End If
                Dim operandType As ITypeSymbol = operatorMethod.Parameters(0).Type
                If operandType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    operandType = DirectCast(operandType, INamedTypeSymbol).TypeArguments(0)
                End If
                Dim callName As ExpressionSyntax = Factory.ParseExpression($"Nullable.Equals(Of {operandType.ConvertToType.ToString})")
                Dim arguments As ArgumentListSyntax = Factory.ArgumentList(Factory.SeparatedList(New ArgumentSyntax() {Factory.SimpleArgument(leftNode.WithoutTrivia), Factory.SimpleArgument(rightNode.WithoutTrivia.WithLeadingTrivia(SpaceTrivia))}))
                Dim equalsCall As ExpressionSyntax = Factory.InvocationExpression(callName, arguments)
                If node.IsKind(CS.SyntaxKind.NotEqualsExpression) Then
                    Return Factory.NotExpression(equalsCall).WithConvertedTriviaFrom(node)
                End If
                Return equalsCall.WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitAwaitExpression(node As CSS.AwaitExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.AwaitExpression(AwaitKeyword.WithTrailingTrivia(SpaceTrivia), expression:=DirectCast(node.Expression.Accept(Me), ExpressionSyntax)).WithConvertedLeadingTriviaFrom(node)
            End Function

            Public Overrides Function VisitBaseExpression(node As CSS.BaseExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return MyBaseExpression
            End Function

            ''' <summary>
            ''' An Object can't be an operand of & with Option Strict On, Convert.ToString gives what C# concatenates (nothing for null)
            ''' </summary>
            Private Function ObjectOperandAsString(csOperand As CSS.ExpressionSyntax, vbOperand As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
                Dim vbExpression As ExpressionSyntax = TryCast(vbOperand, ExpressionSyntax)
                If vbExpression IsNot Nothing AndAlso Me.NeedsToStringInConcatenation(csOperand) Then
                    Return Factory.ParseExpression($"Convert.ToString({vbExpression.WithoutTrivia})").WithTriviaFrom(vbExpression)
                End If
                Return vbOperand
            End Function

            ''' <summary>
            ''' How tightly a VB binary operator binds, higher binds tighter. VB orders them differently than C# (integer division is below *, Mod below integer division, comparisons share one level, Or and Xor share one).
            ''' </summary>
            Private Shared Function VbPrecedence(kind As VB.SyntaxKind) As Integer
                Select Case kind
                    Case VB.SyntaxKind.ExponentiateExpression
                        Return 12
                    Case VB.SyntaxKind.MultiplyExpression, VB.SyntaxKind.DivideExpression
                        Return 10
                    Case VB.SyntaxKind.IntegerDivideExpression
                        Return 9
                    Case VB.SyntaxKind.ModuloExpression
                        Return 8
                    Case VB.SyntaxKind.AddExpression, VB.SyntaxKind.SubtractExpression
                        Return 7
                    Case VB.SyntaxKind.ConcatenateExpression
                        Return 6
                    Case VB.SyntaxKind.LeftShiftExpression, VB.SyntaxKind.RightShiftExpression
                        Return 5
                    Case VB.SyntaxKind.EqualsExpression, VB.SyntaxKind.NotEqualsExpression, VB.SyntaxKind.LessThanExpression, VB.SyntaxKind.LessThanOrEqualExpression,
                         VB.SyntaxKind.GreaterThanExpression, VB.SyntaxKind.GreaterThanOrEqualExpression, VB.SyntaxKind.IsExpression, VB.SyntaxKind.IsNotExpression, VB.SyntaxKind.LikeExpression
                        Return 4
                    Case VB.SyntaxKind.AndExpression, VB.SyntaxKind.AndAlsoExpression
                        Return 2
                    Case VB.SyntaxKind.OrExpression, VB.SyntaxKind.OrElseExpression, VB.SyntaxKind.ExclusiveOrExpression
                        Return 1
                End Select
                Return 0
            End Function

            ''' <summary>
            ''' C# groups a / b * c and a | b ^ c the way it reads, VB would group them differently, so the operand that VB would take apart is put in parentheses
            ''' </summary>
            Private Shared Function WithVbPrecedence(expression As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
                Dim binary As BinaryExpressionSyntax = TryCast(expression, BinaryExpressionSyntax)
                If binary Is Nothing Then
                    Return expression
                End If
                Dim parentLevel As Integer = VbPrecedence(binary.Kind)
                If parentLevel = 0 Then
                    Return expression
                End If
                Dim left As ExpressionSyntax = binary.Left
                Dim right As ExpressionSyntax = binary.Right
                Dim leftChild As BinaryExpressionSyntax = TryCast(left, BinaryExpressionSyntax)
                Dim rightChild As BinaryExpressionSyntax = TryCast(right, BinaryExpressionSyntax)
                If leftChild IsNot Nothing AndAlso VbPrecedence(leftChild.Kind) <> 0 AndAlso VbPrecedence(leftChild.Kind) < parentLevel Then
                    left = Factory.ParenthesizedExpression(leftChild.WithoutTrivia).WithTriviaFrom(leftChild)
                End If
                ' Not binds looser than the comparisons and arithmetic, so (Not a) <> b needs its parentheses
                Dim leftNot As UnaryExpressionSyntax = TryCast(left, UnaryExpressionSyntax)
                If leftNot IsNot Nothing AndAlso leftNot.Kind = VB.SyntaxKind.NotExpression AndAlso parentLevel > 3 Then
                    left = Factory.ParenthesizedExpression(leftNot.WithoutTrivia).WithTriviaFrom(leftNot)
                End If
                If rightChild IsNot Nothing AndAlso VbPrecedence(rightChild.Kind) <> 0 AndAlso VbPrecedence(rightChild.Kind) <= parentLevel Then
                    right = Factory.ParenthesizedExpression(rightChild.WithoutTrivia).WithTriviaFrom(rightChild)
                End If
                If left Is binary.Left AndAlso right Is binary.Right Then
                    Return expression
                End If
                Return binary.WithLeft(left).WithRight(right)
            End Function

            ''' <summary>
            ''' How many binary expressions are being converted inside of each other on this thread.
            ''' </summary>
            Private _binaryDepth As Integer

            Public Overrides Function VisitBinaryExpression(node As CSS.BinaryExpressionSyntax) As VB.VisualBasicSyntaxNode
                If _binaryDepth >= 40 Then
                    ' a chain of hundreds of operands (a || b || c ...) is as many levels deep, each of them takes a lot of stack,
                    ' so the rest of the chain is converted on a thread with a stack of its own
                    Dim deepResult As VB.VisualBasicSyntaxNode = Nothing
                    Dim deepFailure As Exception = Nothing
                    Dim savedDepth As Integer = _binaryDepth
                    _binaryDepth = 0
                    Dim deepThread As New Threading.Thread(Sub()
                                                               Try
                                                                   deepResult = Me.VisitBinaryExpression(node)
                                                               Catch ex As Exception
                                                                   deepFailure = ex
                                                               End Try
                                                           End Sub, 64 * 1024 * 1024)
                    deepThread.Start()
                    deepThread.Join()
                    _binaryDepth = savedDepth
                    If deepFailure IsNot Nothing Then
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(deepFailure).Throw()
                    End If
                    Return deepResult
                End If
                _binaryDepth += 1
                Try
                    Return Me.VisitBinaryExpressionCore(node)
                Finally
                    _binaryDepth -= 1
                End Try
            End Function

            Private Function VisitBinaryExpressionCore(node As CSS.BinaryExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim wrapped As ExpressionSyntax = Me.TryWrapUncheckedArithmetic(node)
                If wrapped IsNot Nothing Then
                    Return wrapped.WithConvertedTriviaFrom(node)
                End If
                Dim userConverted As ExpressionSyntax = Me.TryConvertOperandsOfBuiltinComparison(node)
                If userConverted IsNot Nothing Then
                    Return userConverted.WithConvertedTriviaFrom(node)
                End If
                Dim converted As VB.VisualBasicSyntaxNode = WithVbPrecedence(Me.ConvertBinaryExpression(node))
                If node.IsKind(CS.SyntaxKind.LessThanExpression, CS.SyntaxKind.LessThanOrEqualExpression, CS.SyntaxKind.GreaterThanExpression, CS.SyntaxKind.GreaterThanOrEqualExpression) AndAlso
                   (IsNullableValueType(node.Left) OrElse IsNullableValueType(node.Right)) AndAlso TypeOf converted Is ExpressionSyntax AndAlso Not IsConditionOfStatement(node) Then
                    ' A comparison with a missing value is False in C#, in VB it is Nothing
                    Return Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(Factory.ParenthesizedExpression(DirectCast(converted, ExpressionSyntax).WithoutTrivia), Factory.IdentifierName("GetValueOrDefault")), Factory.ArgumentList()).WithTriviaFrom(converted)
                End If
                If node.IsKind(CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression) AndAlso TypeOf converted Is ExpressionSyntax AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree Then
                    ' an enum plus or minus a number is Integer math in VB, which takes a conversion to be the enum
                    Dim resultType As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                    If resultType IsNot Nothing AndAlso resultType.TypeKind = TypeKind.Enum Then
                        Return Factory.CTypeExpression(DirectCast(converted, ExpressionSyntax).WithoutTrivia, resultType.ConvertToType.WithoutTrivia).WithTriviaFrom(converted)
                    End If
                End If
                Return converted
            End Function

            ''' <summary>
            ''' C# converts an operand with a user defined conversion to the type of the comparison (a struct to the enum it holds),
            ''' VB does not look for such a conversion to find an operator, so the conversion is written.
            ''' </summary>
            Private Function TryConvertOperandsOfBuiltinComparison(node As CSS.BinaryExpressionSyntax) As ExpressionSyntax
                If Not node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression, CS.SyntaxKind.LessThanExpression, CS.SyntaxKind.LessThanOrEqualExpression, CS.SyntaxKind.GreaterThanExpression, CS.SyntaxKind.GreaterThanOrEqualExpression) OrElse
                   node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim operatorMethod As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If operatorMethod Is Nothing OrElse operatorMethod.MethodKind <> MethodKind.BuiltinOperator Then
                    Return Nothing
                End If
                Dim operands As New List(Of String)
                Dim anyConverted As Boolean = False
                For Each operand As CSS.ExpressionSyntax In {node.Left, node.Right}
                    Dim operandNode As VB.VisualBasicSyntaxNode = operand.Accept(Me).WithoutTrivia
                    Dim operandText As String = operandNode.ToString
                    Dim operandInfo As TypeInfo = _semanticModel.GetTypeInfo(operand)
                    If operandInfo.Type IsNot Nothing AndAlso operandInfo.ConvertedType IsNot Nothing AndAlso CS.CSharpExtensions.GetConversion(_semanticModel, operand).IsUserDefined Then
                        operandText = $"CType({operandText}, {operandInfo.ConvertedType.ConvertToType.ToString})"
                        anyConverted = True
                    ElseIf Not (TypeOf operandNode Is IdentifierNameSyntax OrElse TypeOf operandNode Is MemberAccessExpressionSyntax OrElse TypeOf operandNode Is LiteralExpressionSyntax OrElse TypeOf operandNode Is InvocationExpressionSyntax) Then
                        operandText = $"({operandText})"
                    End If
                    operands.Add(operandText)
                Next
                If Not anyConverted Then
                    Return Nothing
                End If
                Dim vbOperator As String
                Select Case node.Kind
                    Case CS.SyntaxKind.EqualsExpression
                        vbOperator = "="
                    Case CS.SyntaxKind.NotEqualsExpression
                        vbOperator = "<>"
                    Case CS.SyntaxKind.LessThanExpression
                        vbOperator = "<"
                    Case CS.SyntaxKind.LessThanOrEqualExpression
                        vbOperator = "<="
                    Case CS.SyntaxKind.GreaterThanExpression
                        vbOperator = ">"
                    Case Else
                        vbOperator = ">="
                End Select
                Return Factory.ParseExpression($"{operands(0)} {vbOperator} {operands(1)}")
            End Function

            Private Function IsNullableValueType(expression As CSS.ExpressionSyntax) As Boolean
                Dim type As ITypeSymbol = _semanticModel.GetTypeInfo(expression).Type
                Return type IsNot Nothing AndAlso type.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T
            End Function

            Private Shared Function IsConditionOfStatement(node As CSS.ExpressionSyntax) As Boolean
                Dim parent As SyntaxNode = node.Parent
                Return TypeOf parent Is CSS.IfStatementSyntax OrElse TypeOf parent Is CSS.WhileStatementSyntax OrElse TypeOf parent Is CSS.DoStatementSyntax
            End Function

            ''' <summary>
            ''' The operand of ||, &amp;&amp; and ! that is a Boolean through a user-defined conversion (implicit operator bool): Visual Basic
            ''' does not use the conversion for OrElse, AndAlso and Not, so it is written out.
            ''' </summary>
            Private Function AsBooleanOperand(csOperand As CSS.ExpressionSyntax, vbOperand As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
                Dim typeInfo As TypeInfo = _semanticModel.GetTypeInfo(csOperand)
                If typeInfo.Type Is Nothing OrElse typeInfo.Type.SpecialType = SpecialType.System_Boolean OrElse typeInfo.ConvertedType?.SpecialType <> SpecialType.System_Boolean Then
                    Return vbOperand
                End If
                Dim conversion As CS.Conversion = CS.CSharpExtensions.GetConversion(_semanticModel, csOperand)
                If Not conversion.IsUserDefined Then
                    Return vbOperand
                End If
                Return Factory.ParseExpression($"CBool({vbOperand.WithoutTrivia})").WithTriviaFrom(vbOperand)
            End Function

            Private Function ConvertBinaryExpression(node As CSS.BinaryExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim operatorToken As SyntaxToken
                Try
                    If node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) AndAlso
                       _semanticModel.GetTypeInfo(node.Left).Type?.IsTupleType = True AndAlso _semanticModel.GetTypeInfo(node.Right).Type?.IsTupleType = True Then
                        ' VB can't compare tuples with = or <>
                        Dim tupleLeft As String = node.Left.Accept(Me).WithoutTrivia.ToString
                        Dim tupleRight As String = node.Right.Accept(Me).WithoutTrivia.ToString
                        Dim tupleEquals As String = $"({tupleLeft}).Equals({tupleRight})"
                        Return Factory.ParseExpression(If(node.IsKind(CS.SyntaxKind.NotEqualsExpression), $"Not {tupleEquals}", tupleEquals)).WithConvertedTriviaFrom(node)
                    End If
                    If node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) Then
                        Dim operatorMethod As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                        If operatorMethod IsNot Nothing AndAlso operatorMethod.IsImplicitlyDeclared AndAlso operatorMethod.MethodKind = MethodKind.UserDefinedOperator AndAlso operatorMethod.ContainingType.IsRecord Then
                            ' the == of a record compares the values, the class the converted record is written as has no such operator
                            Dim recordLeft As String = node.Left.Accept(Me).WithoutTrivia.ToString
                            Dim recordRight As String = node.Right.Accept(Me).WithoutTrivia.ToString
                            Dim recordEquals As String = $"Object.Equals({recordLeft}, {recordRight})"
                            Return Factory.ParseExpression(If(node.IsKind(CS.SyntaxKind.NotEqualsExpression), $"Not {recordEquals}", recordEquals)).WithConvertedTriviaFrom(node)
                        End If
                    End If
                    If node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) AndAlso Me.IsRewriterOn(RewriterOptions.ExpressionTreeStringEquality) AndAlso
                       _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType = SpecialType.System_String AndAlso _semanticModel.GetTypeInfo(node.Right).Type?.SpecialType = SpecialType.System_String AndAlso
                       node.Ancestors().OfType(Of CSS.AnonymousFunctionExpressionSyntax)().Any(Function(l As CSS.AnonymousFunctionExpressionSyntax) Me.IsExpressionTreeLambda(l)) Then
                        ' VB compares strings with a call of its runtime, which an expression tree holds as a comparison without the operator method that C# has
                        Dim operatorName As String = If(node.IsKind(CS.SyntaxKind.EqualsExpression), "op_Equality", "op_Inequality")
                        Return Factory.ParseExpression($"String.{operatorName}({node.Left.Accept(Me).WithoutTrivia},{node.Right.Accept(Me).WithoutTrivia})").WithConvertedTriviaFrom(node)
                    End If
                    If node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.StringNullVersusEmpty) AndAlso
                       _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType = SpecialType.System_String AndAlso _semanticModel.GetTypeInfo(node.Right).Type?.SpecialType = SpecialType.System_String AndAlso
                       Not Me.IsNonEmptyStringConstant(node.Left) AndAlso Not Me.IsNonEmptyStringConstant(node.Right) Then
                        ' VB takes Nothing and "" as equal in = and <>, C# does not
                        Dim nullLeft As String = node.Left.Accept(Me).WithoutTrivia.ToString
                        Dim nullRight As String = node.Right.Accept(Me).WithoutTrivia.ToString
                        Dim nullEquals As String = $"String.Equals({nullLeft}, {nullRight})"
                        Return Factory.ParseExpression(If(node.IsKind(CS.SyntaxKind.NotEqualsExpression), $"Not {nullEquals}", nullEquals)).WithConvertedTriviaFrom(node)
                    End If
                    If node.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) AndAlso _defaultVbOptions.OptionCompare = "Text" AndAlso
                       _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType = SpecialType.System_String AndAlso _semanticModel.GetTypeInfo(node.Right).Type?.SpecialType = SpecialType.System_String Then
                        ' With Option Compare Text = and <> ignore case, C# compares the characters exactly
                        Dim stringLeft As String = node.Left.Accept(Me).WithoutTrivia.ToString
                        Dim stringRight As String = node.Right.Accept(Me).WithoutTrivia.ToString
                        Dim stringEquals As String = $"String.Equals({stringLeft}, {stringRight}, StringComparison.Ordinal)"
                        Return Factory.ParseExpression(If(node.IsKind(CS.SyntaxKind.NotEqualsExpression), $"Not {stringEquals}", stringEquals)).WithConvertedTriviaFrom(node)
                    End If
                    Dim retExp As ExpressionSyntax
                    Dim leftNode As VB.VisualBasicSyntaxNode
                    Dim rightNode As VB.VisualBasicSyntaxNode
                    Dim leftExp As ExpressionSyntax
                    Dim rightExp As ExpressionSyntax
                    If Me.IsConcatenateStringsExpression(node) Then
                        Dim csNodesOrTokens As New List(Of SyntaxNodeOrToken)
                        ' 1 + 2 + "a" is 3a: an addition of numbers inside of the concatenation stays an addition
                        Dim isStringAddition As Func(Of SyntaxNode, Boolean) = Function(a As SyntaxNode) As Boolean
                                                                                   If a Is node Then
                                                                                       Return True
                                                                                   End If
                                                                                   Dim addType As ITypeSymbol = _semanticModel.GetTypeInfo(DirectCast(a, CSS.ExpressionSyntax)).Type
                                                                                   Return a.IsKind(CS.SyntaxKind.AddExpression) AndAlso (addType Is Nothing OrElse addType.TypeKind = TypeKind.Error OrElse addType.SpecialType = SpecialType.System_String)
                                                                               End Function
                        For Each n As SyntaxNodeOrToken In node.DescendantNodesAndTokens(Function(a As SyntaxNode) isStringAddition(a))
                            If n.IsNode Then
                                If Not isStringAddition(CType(n, SyntaxNode)) Then
                                    csNodesOrTokens.Add(n)
                                End If
                            Else
                                csNodesOrTokens.Add(n)
                            End If
                        Next
                        Dim vbNode As VB.VisualBasicSyntaxNode = Me.ObjectOperandAsString(CType(CType(csNodesOrTokens(0), SyntaxNode), CSS.ExpressionSyntax), CType(CType(csNodesOrTokens(0), SyntaxNode), CSS.ExpressionSyntax).Accept(Me))
                        retExp = CType(vbNode.ConvertAndModifyNodeTrivia(csNodesOrTokens, 0, isStatement:=False), ExpressionSyntax)
                        For nodeOrTokenIndex As Integer = 1 To csNodesOrTokens.Count - 1 Step 2
                            operatorToken = AmpersandToken.ConvertAndModifyTokenTrivia(csNodesOrTokens, nodeOrTokenIndex)
                            vbNode = Me.ObjectOperandAsString(CType(CType(csNodesOrTokens(nodeOrTokenIndex + 1), SyntaxNode), CSS.ExpressionSyntax), CType(CType(csNodesOrTokens(nodeOrTokenIndex + 1), SyntaxNode), CSS.ExpressionSyntax).Accept(Me))
                            rightNode = vbNode.ConvertAndModifyNodeTrivia(csNodesOrTokens, nodeOrTokenIndex + 1, isStatement:=False)
                            retExp = Factory.ConcatenateExpression(retExp,
                                                                   operatorToken,
                                                                   DirectCast(rightNode, ExpressionSyntax))
                        Next
                        Return retExp
                    End If
                    If node.IsKind(CS.SyntaxKind.UnsignedRightShiftExpression) Then
                        Return MakeUnsignedRightShift(_semanticModel.GetTypeInfo(node.Left).Type, CType(node.Left.Accept(Me), ExpressionSyntax), CType(node.Right.Accept(Me), ExpressionSyntax))
                    End If
                    Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                    leftNode = node.Left.Accept(Me)
                    rightNode = node.Right.Accept(Me)
                    If node.IsKind(CS.SyntaxKind.LogicalAndExpression, CS.SyntaxKind.LogicalOrExpression) Then
                        leftNode = Me.AsBooleanOperand(node.Left, leftNode)
                        rightNode = Me.AsBooleanOperand(node.Right, rightNode)
                    End If
                    If node.IsKind(CS.SyntaxKind.LeftShiftExpression, CS.SyntaxKind.RightShiftExpression) Then
                        Select Case _semanticModel.GetTypeInfo(node.Left).Type?.SpecialType
                            Case SpecialType.System_Byte, SpecialType.System_SByte, SpecialType.System_Int16, SpecialType.System_UInt16
                                ' C# shifts these as Integer, in VB the result would keep the small type and lose the bits
                                leftNode = Factory.ParseExpression($"CInt({leftNode.WithoutTrivia})").WithTriviaFrom(leftNode)
                        End Select
                    End If
                    Select Case node.Kind
                        Case CS.SyntaxKind.CoalesceExpression
                            leftExp = DirectCast(node.Left.Accept(Me), ExpressionSyntax).AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False)
                            Dim ifKeywordWithTrivia As SyntaxToken = IfKeyword
                            Dim visualBasicSyntaxNode As ExpressionSyntax = TryCast(rightNode, ExpressionSyntax)
                            If visualBasicSyntaxNode IsNot Nothing Then
                                rightExp = visualBasicSyntaxNode.AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False)
                                If leftExp.ContainsEolTrivia OrElse leftExp.ContainsCommentOrDirectiveTrivia Then
                                    If leftExp.HasLeadingTrivia Then
                                        ifKeywordWithTrivia = ifKeywordWithTrivia.WithLeadingTrivia(leftExp.GetLeadingTrivia)
                                    End If
                                    If node.OperatorToken.HasLeadingTrivia AndAlso node.OperatorToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                        Dim stmtTrivia As SyntaxTriviaList = node.OperatorToken.LeadingTrivia.ConvertTriviaList()
                                        GetStatementWithIssues(node).AddMarker(
                                            Factory.EmptyStatement.WithLeadingTrivia(stmtTrivia),
                                            StatementHandlingOption.AppendEmptyStatement,
                                            allowDuplicates:=True)
                                        rightExp = rightExp.WithLeadingTrivia(stmtTrivia.Last)
                                    End If
                                End If

                                Dim lastLeadingTrivia As SyntaxTrivia = rightExp.GetLeadingTrivia.LastOrDefault
                                If (Not (lastLeadingTrivia.IsWhitespace AndAlso Not lastLeadingTrivia.Span.IsEmpty)) AndAlso node.OperatorToken.LeadingTrivia.LastOrDefault.IsWhitespace Then
                                    rightExp = rightExp.WithLeadingTrivia({node.OperatorToken.LeadingTrivia.Last}.ToSyntaxTriviaList.ConvertTriviaList())
                                End If

                                Return Factory.BinaryConditionalExpression(ifKeywordWithTrivia,
                                                                             openParenToken,
                                                                             leftExp,
                                                                             CommaToken,
                                                                             rightExp,
                                                                             CloseParenToken)
                            End If
                            If TypeOf rightNode Is ThrowStatementSyntax Then
                                Dim condition As ExpressionSyntax = Factory.IsExpression(leftExp, NothingExpression)

                                Dim statements As SyntaxList(Of StatementSyntax) = Factory.SingletonList(DirectCast(rightNode, StatementSyntax))
                                Dim ifBlock As StatementSyntax = Factory.SingleLineIfStatement(ifKeywordWithTrivia,
                                                                                               condition,
                                                                                               ThenKeyword,
                                                                                               statements,
                                                                                               elseClause:=Nothing).WithTrailingEol
                                GetStatementWithIssues(node).AddMarker(ifBlock, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                                Return Me.ValueOfNullableOperand(node.Left, DirectCast(leftNode, ExpressionSyntax))
                            Else
                                Stop
                            End If
                        Case CS.SyntaxKind.AsExpression
                            leftExp = DirectCast(leftNode, ExpressionSyntax)
                            If TypeOf rightNode Is NullableTypeSyntax Then
                                ' TryCast needs a reference type: o as int? is the value when o is an int
                                Dim nullableTarget As NullableTypeSyntax = DirectCast(rightNode, NullableTypeSyntax)
                                Return Factory.ParseExpression($"If(TypeOf {leftExp.WithoutTrivia} Is {nullableTarget.ElementType.WithoutTrivia}, DirectCast({leftExp.WithoutTrivia}, {nullableTarget.WithoutTrivia}), Nothing)")
                            End If
                            Dim asSource As ITypeSymbol = _semanticModel.GetTypeInfo(node.Left).Type
                            Dim asTarget As ITypeSymbol = _semanticModel.GetTypeInfo(node.Right).Type
                            If TypeOf asSource Is INamedTypeSymbol AndAlso TypeOf asTarget Is INamedTypeSymbol AndAlso asSource.TypeKind <> TypeKind.Interface AndAlso asTarget.TypeKind <> TypeKind.Interface AndAlso
                               Me.IsOtherInstanceOfGenericWithTypeParameter(DirectCast(asSource, INamedTypeSymbol), DirectCast(asTarget, INamedTypeSymbol)) Then
                                ' C# lets a generic type be tested against another instance of itself where an argument is a type parameter, VB sees them as unrelated
                                leftExp = Factory.ParseExpression($"CObj({leftExp.WithoutTrivia})").WithTriviaFrom(leftExp)
                            End If
                            Dim commaTokenWithTrivia As SyntaxToken = CommaToken
                            If leftExp.ContainsEolTrivia Then
                                leftExp = leftExp.WithRestructuredEolTrivia
                                commaTokenWithTrivia = commaTokenWithTrivia.WithTrailingTrivia(VbEolTrivia)
                            End If
                            Return Factory.TryCastExpression(
                                                TryCastKeyword,
                                                openParenToken,
                                                leftExp,
                                                commaTokenWithTrivia,
                                                DirectCast(rightNode, TypeSyntax),
                                                CloseParenToken)
                        Case CS.SyntaxKind.IsExpression
                            ' x is Color.Red is parsed like a type test, but Red is a constant: it is a comparison
                            If Not TypeOf _semanticModel.GetSymbolInfo(node.Right).Symbol Is ITypeSymbol AndAlso _semanticModel.GetConstantValue(node.Right).HasValue AndAlso Not node.Right.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                                Dim comparison As ExpressionSyntax = Factory.ParseExpression(Me.ConstantPatternCondition(node.Right, DirectCast(leftNode, ExpressionSyntax).WithoutTrivia.ToString, rightNode.WithoutTrivia.ToString))
                                Return If(TypeOf node.Parent Is CSS.BinaryExpressionSyntax OrElse TypeOf node.Parent Is CSS.PrefixUnaryExpressionSyntax, Factory.ParenthesizedExpression(comparison), comparison)
                            End If
                            Dim newLeadingTrivia As New SyntaxTriviaList
                            If leftNode.HasLeadingTrivia AndAlso leftNode.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                newLeadingTrivia = leftNode.GetLeadingTrivia
                                leftNode = leftNode.WithoutTrivia.WithTrailingTrivia(SpaceTrivia)
                            End If
                            If rightNode.HasLeadingTrivia AndAlso rightNode.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                newLeadingTrivia = newLeadingTrivia.AddRange(rightNode.GetLeadingTrivia)
                                rightNode = rightNode.WithoutTrivia.WithTrailingTrivia(SpaceTrivia)
                            End If
                            Return Me.TypeTestExpression(node.Left, DirectCast(leftNode, ExpressionSyntax), DirectCast(rightNode, TypeSyntax), TryCast(node.Right, CSS.TypeSyntax)).WithLeadingTrivia(newLeadingTrivia)
                        Case CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression
                            Dim otherArgument As ExpressionSyntax = Nothing
                            If node.Left.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                                otherArgument = DirectCast(rightNode, ExpressionSyntax).With({SpaceTrivia}, {SpaceTrivia})
                            End If

                            If node.Right.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                                otherArgument = DirectCast(leftNode, ExpressionSyntax).With({SpaceTrivia}, {SpaceTrivia})
                            ElseIf node.Right.IsKind(CS.SyntaxKind.SizeOfExpression) AndAlso DirectCast(node.Right, CSS.SizeOfExpressionSyntax).Type.IsKind(CS.SyntaxKind.PointerType) Then
                                rightNode = IntPrtSizeExpression
                            End If

                            If otherArgument IsNot Nothing Then
                                Dim comparedType As ITypeSymbol = _semanticModel.GetTypeInfo(If(node.Right.IsKind(CS.SyntaxKind.NullLiteralExpression), node.Left, node.Right)).Type
                                If Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso comparedType IsNot Nothing AndAlso (comparedType.OriginalDefinition.ToString().Equals("System.Span<T>", StringComparison.Ordinal) OrElse comparedType.OriginalDefinition.ToString().Equals("System.ReadOnlySpan<T>", StringComparison.Ordinal)) Then
                                    ' a span has no Nothing: the one made from no array is the default
                                    Dim isDefault As ExpressionSyntax = Factory.ParseExpression($"{otherArgument.WithoutTrivia}.IsDefault")
                                    Return If(node.IsKind(CS.SyntaxKind.EqualsExpression), isDefault, Factory.ParseExpression($"Not {isDefault}"))
                                End If
                                If node.IsKind(CS.SyntaxKind.EqualsExpression) Then
                                    Return Factory.IsExpression(otherArgument, NothingExpression.WithConvertedTriviaFrom(node.Right))
                                End If
                                Return Factory.IsNotExpression(otherArgument, NothingExpression.WithConvertedTriviaFrom(node.Right))
                            End If
                    End Select

                    Dim liftedEquality As ExpressionSyntax = Me.TryConvertLiftedEquality(node, DirectCast(leftNode, ExpressionSyntax), DirectCast(rightNode, ExpressionSyntax))
                    If liftedEquality IsNot Nothing Then
                        Return liftedEquality
                    End If

                    ' Handle all other expressions here
                    rightExp = DirectCast(rightNode, ExpressionSyntax).AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=True).RemoveExtraLeadingEol
                    Dim leftTrailingTrivia As SyntaxTriviaList = leftNode.GetTrailingTrivia
                    If leftTrailingTrivia.ToList.Count = 1 AndAlso leftTrailingTrivia(0).ToString.Trim = "?" Then
                        Dim originalIdentifier As IdentifierNameSyntax = rightExp.DescendantNodes.
                                                                           OfType(Of IdentifierNameSyntax).
                                                                           First(Function(b As IdentifierNameSyntax) b.Kind() = VB.SyntaxKind.IdentifierName)
                        Dim newIdentifierWithQuestionMark As IdentifierNameSyntax =
                                    Factory.IdentifierName($"{leftNode}?")
                        Return rightExp.ReplaceNode(originalIdentifier, newIdentifierWithQuestionMark)
                    End If

                    leftExp = CType(leftNode, ExpressionSyntax).AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False)
                    Dim isReferenceType As Boolean = node.Left.IsReferenceComparison(node.Right, _semanticModel)
                    If isReferenceType AndAlso TypeOf node Is CSS.BinaryExpressionSyntax Then
                        ' A user defined == or != must be called, Is would compare the references
                        Dim operatorMethod As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                        If operatorMethod IsNot Nothing AndAlso operatorMethod.MethodKind = MethodKind.UserDefinedOperator Then
                            isReferenceType = False
                        End If
                    End If
                    Dim isIntegerMathOperation As Boolean = False
                    operatorToken = kind.GetOperatorToken(isReferenceType, isIntegerMathOperation).WithConvertedTriviaFrom(node.OperatorToken)
                    If CommentsBreakTheExpression(leftExp.GetTrailingTrivia, operatorToken.LeadingTrivia, operatorToken.TrailingTrivia, rightExp.GetLeadingTrivia) AndAlso Me.TryMoveCommentsAboveStatement(node, leftExp.GetTrailingTrivia, operatorToken.LeadingTrivia, operatorToken.TrailingTrivia, rightExp.GetLeadingTrivia) Then
                        ' a comment line cannot be in the middle of an expression, the expression is on one line below its comments
                        leftExp = leftExp.WithoutTrailingTrivia.WithTrailingTrivia(SpaceTrivia)
                        operatorToken = kind.GetOperatorToken(isReferenceType, isIntegerMathOperation).WithoutTrivia.WithTrailingTrivia(SpaceTrivia)
                        rightExp = rightExp.WithoutLeadingTrivia
                    Else
                        If operatorToken.HasLeadingTrivia Then
                            operatorToken = operatorToken.AdjustTokenLeadingTrivia()
                        End If

                        If operatorToken.HasTrailingTrivia Then
                            operatorToken = operatorToken.AdjustTokenTrailingTrivia(removeTrailingLineContinuation:=False)
                        End If
                    End If

                    If isReferenceType AndAlso operatorToken.IsKind(VB.SyntaxKind.IsKeyword, VB.SyntaxKind.IsNotKeyword) Then
                        If operatorToken.IsKind(VB.SyntaxKind.IsKeyword) Then
                            Return Factory.IsExpression(leftExp,
                                                        operatorToken,
                                                        rightExp
                                                        )
                        End If
                        Return Factory.IsNotExpression(leftExp,
                                                       operatorToken,
                                                       rightExp
                                                       )
                    Else
                    End If
                    Dim typeLeft As String = _semanticModel.GetTypeInfo(node.Left).Type?.ToString()
                    Dim typeRight As String = _semanticModel.GetTypeInfo(node.Right).Type?.ToString()

                    Dim leftNodeIsChar As Boolean = If(typeLeft?.Equals("char", StringComparison.Ordinal), False)
                    Dim rightNodeIsChar As Boolean = If(typeRight?.Equals("char", StringComparison.Ordinal), False)
                    If isIntegerMathOperation AndAlso (leftNodeIsChar OrElse rightNodeIsChar) Then
                        Return Factory.BinaryExpression(kind,
                                                       If(leftNodeIsChar AndAlso Not IsAscWCall(leftExp), FactoryAscW(leftExp), leftExp),
                                                        operatorToken,
                                                        If(rightNodeIsChar AndAlso Not IsAscWCall(rightExp), FactoryAscW(rightExp), rightExp)
                                                        )

                    End If
                    If kind = VB.SyntaxKind.DivideExpression AndAlso IsIntegralType(_semanticModel.GetTypeInfo(node).Type) Then
                        ' C# truncates integer division, VB's / produces a Double
                        Return Factory.IntegerDivideExpression(leftExp, BackslashToken.WithTriviaFrom(operatorToken), rightExp)
                    End If
                    Return Factory.BinaryExpression(kind,
                                                    leftExp,
                                                    operatorToken,
                                                    rightExp
                                                    )
                Catch ex As InsufficientExecutionStackException
                    _reportException?.Invoke(ex)
                    Return Nothing
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    Throw
                End Try
            End Function

            Public Overrides Function VisitCastExpression(node As CSS.CastExpressionSyntax) As VB.VisualBasicSyntaxNode
                If TypeOf node.Type Is CSS.PointerTypeSyntax AndAlso ConvertsPointers(_semanticModel, node) Then
                    ' (byte*)ptr is the same address, held in an IntPtr
                    Return DirectCast(node.Expression.Accept(Me), ExpressionSyntax).WithConvertedTriviaFrom(node)
                End If
                Dim wrapped As ExpressionSyntax = Me.TryWrapUncheckedCast(node)
                If wrapped IsNot Nothing Then
                    Return wrapped.WithConvertedTriviaFrom(node)
                End If
                Return Me.ConvertCastExpression(node)
            End Function

            ''' <summary>C# truncates toward zero where the VB conversions round. Math.Truncate is in every framework, Fix is not in the ones of netstandard.</summary>
            Private Shared Function TruncatedIfFloat(expr As ExpressionSyntax, sourceType As ITypeSymbol) As ExpressionSyntax
                If sourceType Is Nothing OrElse Not (sourceType.SpecialType = SpecialType.System_Double OrElse sourceType.SpecialType = SpecialType.System_Single OrElse sourceType.SpecialType = SpecialType.System_Decimal) Then
                    Return expr
                End If
                Return Factory.InvocationExpression(Factory.ParseExpression("Math.Truncate"), Factory.ArgumentList(Factory.SingletonSeparatedList(Of ArgumentSyntax)(Factory.SimpleArgument(expr))))
            End Function

            '''<summary>
            '''unchecked((Kind)(-1)): VB does not take a constant that the enum can't hold, the value that C# makes of it is written.
            '''</summary>
            Private Function WrappedEnumConstant(node As CSS.CastExpressionSyntax, type As ITypeSymbol) As ExpressionSyntax
                Dim underlying As ITypeSymbol = TryCast(type, INamedTypeSymbol)?.EnumUnderlyingType
                If underlying Is Nothing OrElse Not Me.IsRewriterOn(RewriterOptions.UncheckedWrapping) Then
                    Return Nothing
                End If
                Dim constant As Microsoft.CodeAnalysis.Optional(Of Object) = _semanticModel.GetConstantValue(node.Expression)
                If Not constant.HasValue OrElse constant.Value Is Nothing Then
                    Return Nothing
                End If
                Dim bits As Integer
                Dim isSigned As Boolean
                Select Case underlying.SpecialType
                    Case SpecialType.System_SByte : bits = 8 : isSigned = True
                    Case SpecialType.System_Byte : bits = 8
                    Case SpecialType.System_Int16 : bits = 16 : isSigned = True
                    Case SpecialType.System_UInt16 : bits = 16
                    Case SpecialType.System_Int32 : bits = 32 : isSigned = True
                    Case SpecialType.System_UInt32 : bits = 32
                    Case SpecialType.System_Int64 : bits = 64 : isSigned = True
                    Case SpecialType.System_UInt64 : bits = 64
                    Case Else
                        Return Nothing
                End Select
                Dim original As System.Numerics.BigInteger
                Select Case constant.Value.GetType()
                    Case GetType(SByte), GetType(Byte), GetType(Short), GetType(UShort), GetType(Integer), GetType(UInteger), GetType(Long), GetType(ULong)
                        original = System.Numerics.BigInteger.Parse(System.Convert.ToString(constant.Value, Globalization.CultureInfo.InvariantCulture), Globalization.CultureInfo.InvariantCulture)
                    Case Else
                        Return Nothing
                End Select
                Dim modulus As System.Numerics.BigInteger = System.Numerics.BigInteger.Pow(2, bits)
                Dim wrapped As System.Numerics.BigInteger = ((original Mod modulus) + modulus) Mod modulus
                If isSigned AndAlso wrapped >= modulus / 2 Then
                    wrapped -= modulus
                End If
                If wrapped = original Then
                    Return Nothing
                End If
                Return Factory.ParseExpression(wrapped.ToString(Globalization.CultureInfo.InvariantCulture))
            End Function

            Private Function ConvertCastExpression(node As CSS.CastExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim cTypeExpression As VB.VisualBasicSyntaxNode
                Dim newTrailingTrivia As SyntaxTriviaList
                Try
                    Dim type As ITypeSymbol = _semanticModel.GetTypeInfo(node.Type).Type
                    Dim wrappedEnumValue As ExpressionSyntax = Me.WrappedEnumConstant(node, type)
                    If wrappedEnumValue IsNot Nothing Then
                        Return Factory.CTypeExpression(wrappedEnumValue, DirectCast(node.Type.Accept(Me), TypeSyntax).WithoutTrivia).WithConvertedTriviaFrom(node)
                    End If
                    Dim expr As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                    newTrailingTrivia = newTrailingTrivia.AddRange(expr.GetTrailingTrivia)
                    newTrailingTrivia = newTrailingTrivia.AddRange(node.GetTrailingTrivia.ConvertTriviaList())
                    expr = expr.WithoutTrivia

                    ' the constraint Delegate or Enum of a type parameter is left out in VB, which then has no conversion from those types to it
                    If TypeOf type Is ITypeParameterSymbol AndAlso DirectCast(type, ITypeParameterSymbol).ConstraintTypes.Any(Function(c As ITypeSymbol) c.SpecialType = SpecialType.System_Delegate OrElse c.SpecialType = SpecialType.System_Enum OrElse c.SpecialType = SpecialType.System_MulticastDelegate) AndAlso
                       _semanticModel.GetTypeInfo(node.Expression).Type?.TypeKind <> TypeKind.TypeParameter Then
                        expr = Factory.PredefinedCastExpression(CObjKeyword, expr)
                    End If
                    Dim exprTypeStr As String = _semanticModel.GetTypeInfo(node.Expression).Type?.ToString
                                        Dim sourceType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                    If sourceType IsNot Nothing AndAlso (sourceType.SpecialType = SpecialType.System_Object OrElse sourceType.TypeKind = TypeKind.Dynamic) AndAlso
                       ((type.SpecialType >= SpecialType.System_Boolean AndAlso type.SpecialType <= SpecialType.System_Decimal) OrElse type.SpecialType = SpecialType.System_DateTime) Then
                        ' unboxing: the value has to be of exactly this type, which is what DirectCast checks
                        Return Factory.DirectCastExpression(expr, DirectCast(node.Type.Accept(Me), TypeSyntax).WithoutTrivia).WithConvertedTriviaFrom(node)
                    End If
                    If _semanticModel.GetTypeInfo(node.Expression).Type?.SpecialType = SpecialType.System_Char AndAlso
                       type.SpecialType >= SpecialType.System_SByte AndAlso type.SpecialType <= SpecialType.System_Double AndAlso type.SpecialType <> SpecialType.System_Char Then
                        ' The number of a character is AscW(c), converted to the type asked for
                        Dim charCode As ExpressionSyntax = FactoryAscW(expr)
                        Dim numberCast As ExpressionSyntax
                        Select Case type.SpecialType
                            Case SpecialType.System_SByte
                                numberCast = Factory.PredefinedCastExpression(CSByteKeyword, charCode)
                            Case SpecialType.System_Byte
                                numberCast = Factory.PredefinedCastExpression(CByteKeyword, charCode)
                            Case SpecialType.System_Int16
                                numberCast = Factory.PredefinedCastExpression(CShortKeyword, charCode)
                            Case SpecialType.System_UInt16
                                numberCast = Factory.PredefinedCastExpression(CUShortKeyword, charCode)
                            Case SpecialType.System_UInt32
                                numberCast = Factory.PredefinedCastExpression(CUIntKeyword, charCode)
                            Case SpecialType.System_Int64
                                numberCast = Factory.PredefinedCastExpression(CLngKeyword, charCode)
                            Case SpecialType.System_UInt64
                                numberCast = Factory.PredefinedCastExpression(CULngKeyword, charCode)
                            Case SpecialType.System_Single
                                numberCast = Factory.PredefinedCastExpression(CSngKeyword, charCode)
                            Case SpecialType.System_Double
                                numberCast = Factory.PredefinedCastExpression(CDblKeyword, charCode)
                            Case SpecialType.System_Decimal
                                numberCast = Factory.PredefinedCastExpression(CDecKeyword, charCode)
                            Case Else
                                numberCast = charCode
                        End Select
                        Return numberCast.WithConvertedTriviaFrom(node)
                    End If
                    If sourceType IsNot Nothing AndAlso (sourceType.SpecialType = SpecialType.System_Double OrElse sourceType.SpecialType = SpecialType.System_Single OrElse sourceType.SpecialType = SpecialType.System_Decimal) AndAlso
                       (type.SpecialType = SpecialType.System_SByte OrElse type.SpecialType = SpecialType.System_Byte OrElse type.SpecialType = SpecialType.System_UInt16 OrElse type.SpecialType = SpecialType.System_UInt32 OrElse type.SpecialType = SpecialType.System_UInt64) Then
                        ' the C# cast truncates toward zero where the VB conversion rounds
                        expr = TruncatedIfFloat(expr, sourceType)
                    End If
                    Select Case type.SpecialType
                        Case SpecialType.System_Object
                            cTypeExpression = Factory.PredefinedCastExpression(CObjKeyword, expr)
                        Case SpecialType.System_Boolean
                            cTypeExpression = Factory.PredefinedCastExpression(CBoolKeyword, expr)
                        Case SpecialType.System_Char
                            If node.Parent.IsKind(CS.SyntaxKind.AttributeArgument) Then
                                cTypeExpression = expr
                            ElseIf sourceType IsNot Nothing AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.CharCastWrapping) AndAlso Not _semanticModel.GetConstantValue(node.Expression).HasValue AndAlso
                                   (sourceType.SpecialType = SpecialType.System_Int32 OrElse sourceType.SpecialType = SpecialType.System_UInt32 OrElse sourceType.SpecialType = SpecialType.System_Int64) Then
                                ' (char)n keeps the lower 16 bits in C#, ChrW throws for a number that is negative or above 65535
                                cTypeExpression = Factory.ParseExpression($"ChrW(CInt(({expr}) And &HFFFF))")
                            ElseIf {"int", "ushort"}.Contains(exprTypeStr, StringComparer.OrdinalIgnoreCase) Then
                                cTypeExpression = Factory.ParseExpression($"ChrW({expr})")
                            ElseIf sourceType IsNot Nothing AndAlso (sourceType.TypeKind = TypeKind.Enum OrElse (sourceType.SpecialType >= SpecialType.System_SByte AndAlso sourceType.SpecialType <= SpecialType.System_Decimal AndAlso sourceType.SpecialType <> SpecialType.System_Char)) Then
                                ' CChar doesn't convert a number or an enum, the character with that code is ChrW
                                cTypeExpression = Factory.ParseExpression($"ChrW(CInt({expr}))")
                            Else
                                cTypeExpression = Factory.PredefinedCastExpression(CCharKeyword, expr)
                            End If
                        Case SpecialType.System_SByte
                            cTypeExpression = Factory.PredefinedCastExpression(CSByteKeyword, expr)
                        Case SpecialType.System_Byte
                            If expr.IsKind(VB.SyntaxKind.CharacterLiteralExpression) Then
                                cTypeExpression = Factory.ParseExpression($"AscW({expr})")
                            Else
                                cTypeExpression = Factory.PredefinedCastExpression(CByteKeyword, expr)
                            End If
                        Case SpecialType.System_Int16
                            cTypeExpression = Factory.PredefinedCastExpression(CShortKeyword, TruncatedIfFloat(expr, sourceType))
                        Case SpecialType.System_UInt16
                            If exprTypeStr = "char" Then
                                cTypeExpression = Factory.ParseExpression($"AscW({expr})")
                            Else
                                cTypeExpression = Factory.PredefinedCastExpression(CUShortKeyword, expr)
                            End If
                        Case SpecialType.System_Int32
                            If exprTypeStr = "char" Then
                                cTypeExpression = Factory.ParseExpression($"ChrW({expr})").WithTrailingTrivia(newTrailingTrivia)
                            ElseIf sourceType IsNot Nothing AndAlso (sourceType.SpecialType = SpecialType.System_Double OrElse sourceType.SpecialType = SpecialType.System_Single OrElse sourceType.SpecialType = SpecialType.System_Decimal) Then
                                ' truncated toward zero, Mod Integer.MaxValue would turn Integer.MaxValue itself into 0
                                Dim truncated As ExpressionSyntax = TruncatedIfFloat(expr, sourceType)
                                cTypeExpression = Factory.PredefinedCastExpression(CIntKeyword, truncated).WithTrailingTrivia(newTrailingTrivia)
                            ElseIf Me.FitsInInteger(node.Expression) Then
                                ' nothing to truncate: an enum, a number of up to 32 bits or a user defined conversion
                                cTypeExpression = Factory.PredefinedCastExpression(CIntKeyword, expr).WithTrailingTrivia(newTrailingTrivia)
                            ElseIf sourceType IsNot Nothing AndAlso (sourceType.SpecialType = SpecialType.System_Int64 OrElse sourceType.SpecialType = SpecialType.System_UInt32 OrElse sourceType.SpecialType = SpecialType.System_UInt64) Then
                                ' C# drops the high bits: keep the low 32 and give bit 31 its sign, without ever overflowing
                                Dim low32 As String = If(sourceType.SpecialType = SpecialType.System_UInt64, $"CLng({expr.WithoutTrivia} And &HFFFFFFFFUL)", $"({expr.WithoutTrivia} And &HFFFFFFFFL)")
                                cTypeExpression = Factory.ParseExpression($"CInt(({low32} Xor &H80000000L) - &H80000000L)").WithTrailingTrivia(newTrailingTrivia)
                            Else
                                cTypeExpression = Factory.PredefinedCastExpression(CLngKeyword, TruncatedIfFloat(expr, sourceType))
                                Dim rightExpression As ExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, PredefinedTypeInteger, DotToken, MaxValueIdentifier)
                                cTypeExpression = Factory.PredefinedCastExpression(CIntKeyword, Factory.BinaryExpression(VB.SyntaxKind.ModuloExpression, CType(cTypeExpression, ExpressionSyntax), ModKeyword.With(SpaceTrivia, SpaceTrivia), rightExpression).WithTrailingTrivia(newTrailingTrivia).WithMax1Eol())
                            End If
                        Case SpecialType.System_UInt32
                            cTypeExpression = Factory.PredefinedCastExpression(CUIntKeyword, expr)
                        Case SpecialType.System_Int64
                            cTypeExpression = Factory.PredefinedCastExpression(CLngKeyword, TruncatedIfFloat(expr, sourceType))
                        Case SpecialType.System_UInt64
                            cTypeExpression = Factory.PredefinedCastExpression(CULngKeyword, expr)
                        Case SpecialType.System_Decimal
                            cTypeExpression = Factory.PredefinedCastExpression(CDecKeyword, expr)
                        Case SpecialType.System_Single
                            cTypeExpression = Factory.PredefinedCastExpression(CSngKeyword, expr)
                        Case SpecialType.System_Double
                            cTypeExpression = Factory.PredefinedCastExpression(CDblKeyword, expr)
                        Case SpecialType.System_String
                            cTypeExpression = Factory.PredefinedCastExpression(CStrKeyword, expr)
                        Case SpecialType.System_DateTime
                            cTypeExpression = Factory.PredefinedCastExpression(CDateKeyword, expr)
                        Case Else
                            ' Added support to correctly handle AddressOf
                            Dim typeOrAddressOf As VB.VisualBasicSyntaxNode = node.Type.Accept(Me)
                            If typeOrAddressOf.IsKind(VB.SyntaxKind.AddressOfExpression) Then
                                Dim unaryExpression As UnaryExpressionSyntax = DirectCast(typeOrAddressOf, UnaryExpressionSyntax)
                                If unaryExpression.Operand.ToString.StartsWith("&", StringComparison.OrdinalIgnoreCase) Then
                                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                                    stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, "pointers", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=True)
                                    cTypeExpression = expr
                                ElseIf node.Type.IsKind(CS.SyntaxKind.PointerType) Then
                                    Return Factory.CTypeExpression(expr, Factory.ParseTypeName("IntPtr"))
                                Else
                                    cTypeExpression = Factory.CTypeExpression(expr, Factory.ParseTypeName(unaryExpression.Operand.ToString.RemoveAll("&")))
                                End If
                            ElseIf node.Type.DetermineType(_semanticModel)._ITypeSymbol.IsDelegateType Then
                                If expr.IsKind(VB.SyntaxKind.AddressOfExpression) Then
                                    cTypeExpression = Factory.CTypeExpression(expr, DirectCast(typeOrAddressOf, TypeSyntax))
                                ElseIf expr.IsKind(VB.SyntaxKind.ParenthesizedExpression) Then
                                    cTypeExpression = Factory.CTypeExpression(CType(expr, ParenthesizedExpressionSyntax).Expression, DirectCast(typeOrAddressOf, TypeSyntax))
                                ElseIf TypeOf expr Is VB.Syntax.LambdaExpressionSyntax OrElse expr.IsKind(VB.SyntaxKind.NothingLiteralExpression) OrElse TypeOf expr Is InvocationExpressionSyntax OrElse TypeOf expr Is ObjectCreationExpressionSyntax Then
                                    ' a call that makes a delegate is converted, it is not a method
                                    cTypeExpression = Factory.CTypeExpression(expr, DirectCast(typeOrAddressOf, TypeSyntax))
                                Else
                                    cTypeExpression = Factory.CTypeExpression(Factory.AddressOfExpression(expr), DirectCast(typeOrAddressOf, TypeSyntax))
                                End If
                            Else
                                cTypeExpression = Factory.CTypeExpression(expr, DirectCast(typeOrAddressOf, TypeSyntax))
                            End If
                    End Select
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    Throw
                End Try
                Return cTypeExpression.WithConvertedLeadingTriviaFrom(node).WithTrailingTrivia(newTrailingTrivia)
            End Function

            ''' <summary>The literal of the value of a constant unchecked expression of an integer type, Nothing when it is not one.</summary>
            Private Function UncheckedConstantLiteral(node As CSS.CheckedExpressionSyntax) As String
                Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(node)
                If Not constant.HasValue OrElse constant.Value Is Nothing Then
                    Return Nothing
                End If
                Dim invariant As Globalization.CultureInfo = Globalization.CultureInfo.InvariantCulture
                Select Case True
                    Case TypeOf constant.Value Is Integer
                        Dim intValue As Integer = DirectCast(constant.Value, Integer)
                        Return If(intValue = Integer.MinValue, "Integer.MinValue", intValue.ToString(invariant))
                    Case TypeOf constant.Value Is UInteger
                        Return DirectCast(constant.Value, UInteger).ToString(invariant) & "UI"
                    Case TypeOf constant.Value Is Long
                        Dim longValue As Long = DirectCast(constant.Value, Long)
                        Return If(longValue = Long.MinValue, "Long.MinValue", longValue.ToString(invariant) & "L")
                    Case TypeOf constant.Value Is ULong
                        Return DirectCast(constant.Value, ULong).ToString(invariant) & "UL"
                End Select
                Return Nothing
            End Function

            Public Overrides Function VisitCheckedExpression(node As CSS.CheckedExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim unchecked As Boolean = node.Keyword.IsKind(CS.SyntaxKind.UncheckedKeyword)
                ' a constant is folded by the compiler, the value that unchecked gives is written as it is
                If unchecked AndAlso Me.IsRewriterOn(RewriterOptions.UncheckedWrapping) Then
                    Dim constantLiteral As String = Me.UncheckedConstantLiteral(node)
                    If constantLiteral IsNot Nothing Then
                        Return Factory.ParseExpression(constantLiteral).WithConvertedTriviaFrom(node)
                    End If
                End If
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                Dim leadingTrivia As SyntaxTriviaList = statementWithIssue.CheckCorrectnessLeadingTrivia(attemptToPortMade:=True, "VB has no direct equivalent To C# unchecked")
                ' Only notify once on one line TODO Merge the comments

                Dim expression As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                If unchecked AndAlso _lastUncheckedWrapped IsNot Nothing AndAlso _lastUncheckedWrapped Is StripParentheses(node.Expression) Then
                    ' the wrap around is written out, there is nothing to check
                    Return expression
                End If
                If TypeOf expression Is PredefinedCastExpressionSyntax Then
                    Dim castExpression As PredefinedCastExpressionSyntax = DirectCast(expression, PredefinedCastExpressionSyntax)
                    If unchecked Then
                        statementWithIssue.AddMarker(Factory.EmptyStatement.WithLeadingTrivia(leadingTrivia), StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                        Return Factory.ParseExpression($"{castExpression.Keyword}(Val(""&H"" & Hex({castExpression.Expression})))")
                    Else
                        Return Factory.ParseExpression($"{castExpression.Keyword}({castExpression.Expression})")
                    End If
                End If
                If TypeOf expression Is BinaryConditionalExpressionSyntax OrElse
                    TypeOf expression Is BinaryExpressionSyntax OrElse
                    TypeOf expression Is InvocationExpressionSyntax OrElse
                    TypeOf expression Is LiteralExpressionSyntax OrElse
                    TypeOf expression Is ObjectCreationExpressionSyntax Then
                    If unchecked Then
                        statementWithIssue.AddMarker(Factory.EmptyStatement.WithLeadingTrivia(leadingTrivia), StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                        ' There is no Unchecked() in VB, the overflow check can only be turned off for the whole project
                        Return expression
                    Else
                        Return expression
                    End If
                End If
                If TypeOf expression Is CTypeExpressionSyntax OrElse
                    TypeOf expression Is TernaryConditionalExpressionSyntax OrElse
                    TypeOf expression Is UnaryExpressionSyntax OrElse
                    TypeOf expression Is ParenthesizedExpressionSyntax OrElse
                    TypeOf expression Is IdentifierNameSyntax Then
                    Return expression
                End If
                Throw UnreachableException
            End Function

            Friend Function IsEventAssignment(assignment As CSS.AssignmentExpressionSyntax) As Boolean
                Return assignment IsNot Nothing AndAlso assignment.SyntaxTree Is _semanticModel.SyntaxTree AndAlso TypeOf _semanticModel.GetSymbolInfo(assignment.Left).Symbol Is IEventSymbol
            End Function

            ''' <summary>
            ''' a?.b = c, a?.b += c or a?.Event -= c as a statement that only runs when a is not Nothing, Nothing when it can't be written like that.
            ''' </summary>
            Friend Function TryConvertNullConditionalAssignment(nullConditionalAccess As CSS.ConditionalAccessExpressionSyntax) As StatementSyntax
                Dim nullConditionalAssignment As CSS.AssignmentExpressionSyntax = TryCast(nullConditionalAccess?.WhenNotNull, CSS.AssignmentExpressionSyntax)
                If nullConditionalAssignment Is Nothing Then
                    Return Nothing
                End If
                Dim receiver As ExpressionSyntax = DirectCast(nullConditionalAccess.Expression.Accept(Me), ExpressionSyntax).WithoutTrivia
                If Not {"=", "+=", "-=", "*=", "/="}.Contains(nullConditionalAssignment.OperatorToken.Text) OrElse Not NodesVisitor.IsRepeatableSubject(receiver) Then
                    Return Nothing
                End If
                Dim targetPart As String = nullConditionalAssignment.Left.Accept(Me).WithoutTrivia.ToString
                Dim assignedValue As String = nullConditionalAssignment.Right.Accept(Me).WithoutTrivia.ToString
                Dim target As String = $"{receiver}{targetPart}"
                If nullConditionalAssignment.IsKind(CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression) AndAlso
                   nullConditionalAssignment.SyntaxTree Is _semanticModel.SyntaxTree AndAlso TypeOf _semanticModel.GetSymbolInfo(nullConditionalAssignment.Left).Symbol Is IEventSymbol Then
                    ' an event is subscribed to and unsubscribed from by a statement of its own
                    Return Factory.ParseExecutableStatement($"If {receiver} IsNot Nothing Then {If(nullConditionalAssignment.IsKind(CS.SyntaxKind.AddAssignmentExpression), "AddHandler", "RemoveHandler")} {target}, {assignedValue}")
                End If
                Return Factory.ParseExecutableStatement($"If {receiver} IsNot Nothing Then {target} {nullConditionalAssignment.OperatorToken.Text} {assignedValue}")
            End Function

            Public Overrides Function VisitConditionalAccessExpression(node As CSS.ConditionalAccessExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim expression As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                Dim trailingTriviaList As SyntaxTriviaList
                If expression.ContainsEolTrivia Then
                    trailingTriviaList = trailingTriviaList.AddRange(expression.WithRestructuredEolTrivia.GetTrailingTrivia)
                    expression = expression.WithoutTrailingTrivia
                End If
                If node.OperatorToken.ContainsDirectives Then
                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    stmtWithIssues.AddMarker(Factory.EmptyStatement().WithLeadingTrivia(ConvertConditionalAccessExpressionToComment(node)).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                End If
                Dim whenNotNull As ExpressionSyntax = DirectCast(node.WhenNotNull.Accept(Me), ExpressionSyntax)
                Dim outerAccess As CSS.ConditionalAccessExpressionSyntax = TryCast(node.Parent, CSS.ConditionalAccessExpressionSyntax)
                If outerAccess IsNot Nothing AndAlso outerAccess.WhenNotNull Is node AndAlso trailingTriviaList.Count = 0 Then
                    ' In a?.B()?.C the value of B() is already known to exist inside the chain, and VB has no ?. for a value type
                    Dim receiverType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                    If receiverType IsNot Nothing AndAlso receiverType.IsValueType AndAlso receiverType.OriginalDefinition.SpecialType <> SpecialType.System_Nullable_T Then
                        Return Factory.ParseExpression($"{expression.WithoutTrivia}{whenNotNull.WithoutTrivia}").WithConvertedTriviaFrom(node)
                    End If
                End If
                Return Factory.ConditionalAccessExpression(expression, QuestionToken.WithTrailingTrivia(trailingTriviaList), whenNotNull).WithConvertedTriviaFrom(node)
            End Function

            Private Shared Function CommentsWithoutContinuation(trivia As SyntaxTriviaList) As SyntaxTriviaList
                If Not trivia.ContainsCommentTrivia Then
                    Return SyntaxTriviaList.Empty
                End If
                Dim kept As New List(Of SyntaxTrivia)
                For Each t As SyntaxTrivia In trivia
                    If Not t.IsKind(VB.SyntaxKind.LineContinuationTrivia) Then
                        kept.Add(t)
                    End If
                Next
                If kept.Count = 0 OrElse Not kept.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                    kept.Add(Factory.CarriageReturnLineFeed)
                End If
                Return Factory.TriviaList(kept)
            End Function

            Public Overrides Function VisitConditionalExpression(node As CSS.ConditionalExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim nodesOrTokens As New List(Of SyntaxNodeOrToken) From {
                    node.Condition,
                    node.ColonToken,
                    node.WhenTrue,
                    node.QuestionToken,
                    node.WhenFalse
                }

                Dim condition As ExpressionSyntax = DirectCast(node.Condition.Accept(Me).ConvertAndModifyNodeTrivia(nodesOrTokens, 0, isStatement:=False), ExpressionSyntax)

                Dim csWhenTrue As CSS.ExpressionSyntax = node.WhenTrue
                Dim whenTrue As ExpressionSyntax = Nothing
                If Not csWhenTrue.IsKind(CS.SyntaxKind.ThrowExpression) Then
                    whenTrue = DirectCast(node.WhenTrue.Accept(Me).ConvertAndModifyNodeTrivia(nodesOrTokens, index:=2, isStatement:=False), ExpressionSyntax)
                    If whenTrue.GetTrailingTrivia.ContainsCommentTrivia Then
                        whenTrue = whenTrue.WithTrailingEol(removeLastLineContinuation:=False)
                    End If
                End If

                Dim firstCommaToken As SyntaxToken = CommaToken.ConvertAndModifyTokenTrivia(nodesOrTokens, index:=1)

                Dim csWhenFalse As CSS.ExpressionSyntax = node.WhenFalse
                Dim whenFalse As ExpressionSyntax = Nothing
                If Not csWhenFalse.IsKind(CS.SyntaxKind.ThrowExpression) Then
                    whenFalse = DirectCast(node.WhenFalse.Accept(Me).ConvertAndModifyNodeTrivia(nodesOrTokens, index:=4, isStatement:=True), ExpressionSyntax)
                    If whenFalse.GetTrailingTrivia.ContainsCommentTrivia Then
                        whenFalse = whenFalse.WithTrailingEol
                    End If
                End If

                Dim ifKeywordWithTrivia As SyntaxToken = IfKeyword.WithConvertedLeadingTriviaFrom(node.Condition.GetFirstToken)
                Dim secondCommaToken As SyntaxToken = CommaToken.ConvertAndModifyTokenTrivia(nodesOrTokens, index:=3)
                ' A comment after an operand goes after the comma that follows it, VB cannot continue a line with _ before a comma
                Dim commentsAfterCondition As SyntaxTriviaList = CommentsWithoutContinuation(condition.GetTrailingTrivia)
                If commentsAfterCondition.Any Then
                    firstCommaToken = firstCommaToken.WithTrailingTrivia(commentsAfterCondition)
                End If
                If whenTrue IsNot Nothing Then
                    Dim commentsAfterWhenTrue As SyntaxTriviaList = CommentsWithoutContinuation(whenTrue.GetTrailingTrivia)
                    If commentsAfterWhenTrue.Any Then
                        whenTrue = whenTrue.WithTrailingTrivia(SyntaxTriviaList.Empty)
                        secondCommaToken = secondCommaToken.WithTrailingTrivia(commentsAfterWhenTrue)
                    End If
                End If
                If Not secondCommaToken.TrailingTrivia.ContainsCommentOrDirectiveTrivia AndAlso (whenFalse Is Nothing OrElse Not whenFalse.GetLeadingTrivia.Any) Then
                    secondCommaToken = secondCommaToken.WithTrailingTrivia(SpaceTrivia)
                End If
                If Not (csWhenFalse.IsKind(CS.SyntaxKind.ThrowExpression) OrElse csWhenTrue.IsKind(CS.SyntaxKind.ThrowExpression)) Then
                    ' If(b, Nothing, 0) gives 0 in VB, so a null branch of a nullable result has to carry the nullable type
                    Dim resultType As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                    If resultType IsNot Nothing AndAlso resultType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T AndAlso
                       Not (TypeOf whenTrue Is CTypeExpressionSyntax OrElse TypeOf whenFalse Is CTypeExpressionSyntax) Then
                        If csWhenTrue.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                            whenTrue = Factory.CTypeExpression(NothingExpression, resultType.ConvertToType).WithTriviaFrom(whenTrue)
                        ElseIf csWhenFalse.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                            whenFalse = Factory.CTypeExpression(NothingExpression, resultType.ConvertToType).WithTriviaFrom(whenFalse)
                        End If
                    End If
                    ' If(b, New A, New B) has no common type in VB, a branch is converted to the type the conditional has
                    If whenTrue IsNot Nothing AndAlso whenFalse IsNot Nothing AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso Not TypeOf whenTrue Is CTypeExpressionSyntax Then
                        Dim typeOfTrue As ITypeSymbol = _semanticModel.GetTypeInfo(csWhenTrue).Type
                        Dim typeOfFalse As ITypeSymbol = _semanticModel.GetTypeInfo(csWhenFalse).Type
                        Dim typeOfBoth As ITypeSymbol = If(_semanticModel.GetTypeInfo(node).Type, _semanticModel.GetTypeInfo(node).ConvertedType)
                        If typeOfTrue IsNot Nothing AndAlso typeOfFalse IsNot Nothing AndAlso typeOfBoth IsNot Nothing AndAlso
                           typeOfTrue.IsReferenceType AndAlso typeOfFalse.IsReferenceType AndAlso typeOfBoth.IsReferenceType AndAlso
                           typeOfTrue.TypeKind <> TypeKind.Error AndAlso typeOfFalse.TypeKind <> TypeKind.Error AndAlso typeOfBoth.TypeKind <> TypeKind.Error AndAlso
                           Not SymbolEqualityComparer.Default.Equals(typeOfTrue, typeOfFalse) AndAlso Not SymbolEqualityComparer.Default.Equals(typeOfTrue, typeOfBoth) Then
                            whenTrue = Factory.CTypeExpression(whenTrue.WithoutTrivia, typeOfBoth.ConvertToType.WithoutTrivia).WithTriviaFrom(whenTrue)
                        End If
                    End If
                    Return Factory.TernaryConditionalExpression(
                    ifKeywordWithTrivia,
                    openParenToken,
                    condition.WithoutTrivia,
                    firstCommaToken,
                    whenTrue,
                    secondCommaToken,
                    whenFalse,
                    CloseParenToken)
                End If
                Dim throwStmt As ThrowStatementSyntax
                Dim resultExpr As ExpressionSyntax
                If Not csWhenFalse.IsKind(CS.SyntaxKind.ThrowExpression) Then
                    throwStmt = DirectCast(csWhenTrue.Accept(Me).WithConvertedTriviaFrom(csWhenTrue), ThrowStatementSyntax).WithTrailingEol
                    resultExpr = DirectCast(csWhenFalse.Accept(Me).WithConvertedTriviaFrom(csWhenFalse), ExpressionSyntax)
                Else
                    condition = Factory.NotExpression(condition.WithoutTrivia)
                    throwStmt = DirectCast(csWhenFalse.Accept(Me).WithConvertedTriviaFrom(csWhenFalse), ThrowStatementSyntax).WithTrailingEol
                    resultExpr = DirectCast(csWhenTrue.Accept(Me).WithConvertedTriviaFrom(csWhenTrue), ExpressionSyntax)
                End If
                Dim stmtList As SyntaxList(Of StatementSyntax) = Factory.SingletonList(Of StatementSyntax)(throwStmt)

                Dim ifBlock As SingleLineIfStatementSyntax = Factory.SingleLineIfStatement(condition.WithTrailingTrivia({SpaceTrivia}),
                                                                                                 stmtList,
                                                                                                 elseClause:=Nothing
                                                                                                 )
                Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                stmtWithIssues.AddMarker(ifBlock, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                Return resultExpr
            End Function

            Public Overrides Function VisitDeclarationExpression(node As CSS.DeclarationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return node.Designation.Accept(Me)
            End Function

            Public Overrides Function VisitDefaultExpression(node As CSS.DefaultExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.ParseExpression($"CType(Nothing, {node.Type.Accept(Me).WithLeadingTrivia(SpaceTrivia)})").WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' The text of a range bound and whether it counts from the end (^n).
            ''' </summary>
            Private Function GetRangeBound(bound As CSS.ExpressionSyntax) As (Text As String, FromEnd As Boolean)
                If bound.IsKind(CS.SyntaxKind.IndexExpression) Then
                    Dim offset As CSS.ExpressionSyntax = CType(bound, CSS.PrefixUnaryExpressionSyntax).Operand
                    Return (offset.Accept(Me).WithoutTrivia.ToString, True)
                End If
                Return (bound.Accept(Me).WithoutTrivia.ToString, False)
            End Function

            ''' <summary>
            ''' A range used as a value (System.Range), e.g. Range r = 1..3
            ''' </summary>
            Public Overrides Function VisitRangeExpression(node As CSS.RangeExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim startText As String = "Index.Start"
                If node.LeftOperand IsNot Nothing Then
                    Dim bound As (Text As String, FromEnd As Boolean) = Me.GetRangeBound(node.LeftOperand)
                    startText = If(bound.FromEnd, $"New Index({bound.Text}, True)", bound.Text)
                End If
                Dim endText As String = "Index.End"
                If node.RightOperand IsNot Nothing Then
                    Dim bound As (Text As String, FromEnd As Boolean) = Me.GetRangeBound(node.RightOperand)
                    endText = If(bound.FromEnd, $"New Index({bound.Text}, True)", bound.Text)
                End If
                Return Factory.ParseExpression($"New Range({startText}, {endText})").WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' x[a..b]: Substring for strings, RuntimeHelpers.GetSubArray for arrays.
            ''' </summary>
            Private Function ConvertRangeElementAccess(node As CSS.ElementAccessExpressionSyntax, range As CSS.RangeExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim target As String = node.Expression.Accept(Me).WithoutTrivia.ToString
                Dim targetType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                Dim startBound As (Text As String, FromEnd As Boolean)? = Nothing
                If range.LeftOperand IsNot Nothing Then
                    startBound = Me.GetRangeBound(range.LeftOperand)
                End If
                Dim endBound As (Text As String, FromEnd As Boolean)? = Nothing
                If range.RightOperand IsNot Nothing Then
                    endBound = Me.GetRangeBound(range.RightOperand)
                End If

                ' strings have Substring, and a Span, a Memory or an ArraySegment has the Slice that C# uses for a range
                Dim sliceMethod As String = Nothing
                Dim lengthName As String = "Length"
                If targetType IsNot Nothing Then
                    If targetType.SpecialType = SpecialType.System_String Then
                        sliceMethod = "Substring"
                    ElseIf targetType.GetMembers("Slice").OfType(Of IMethodSymbol).Any(Function(m As IMethodSymbol) m.Parameters.Length = 2 AndAlso m.Parameters.All(Function(parameter As IParameterSymbol) parameter.Type.SpecialType = SpecialType.System_Int32)) Then
                        sliceMethod = "Slice"
                        If Not targetType.GetMembers("Length").Any() AndAlso targetType.GetMembers("Count").Any() Then
                            lengthName = "Count"
                        End If
                    End If
                End If
                If sliceMethod IsNot Nothing Then
                    Dim startText As String = "0"
                    If startBound.HasValue Then
                        startText = If(startBound.Value.FromEnd, $"{target}.{lengthName} - {startBound.Value.Text}", startBound.Value.Text)
                    End If
                    If Not endBound.HasValue Then
                        Return Factory.ParseExpression($"{target}.{sliceMethod}({startText})")
                    End If
                    Dim endText As String = If(endBound.Value.FromEnd, $"{target}.{lengthName} - {endBound.Value.Text}", endBound.Value.Text)
                    If startText = "0" Then
                        Return Factory.ParseExpression($"{target}.{sliceMethod}(0, {endText})")
                    End If
                    Dim startNumber As Integer
                    Dim endNumber As Integer
                    If Integer.TryParse(startText, startNumber) AndAlso Integer.TryParse(endText, endNumber) Then
                        Return Factory.ParseExpression($"{target}.{sliceMethod}({startText}, {endNumber - startNumber})")
                    End If
                    ' Substring and Slice take a length, not an end position
                    Dim startOperand As String = If(startText.All(Function(c As Char) Char.IsLetterOrDigit(c) OrElse c = "_"c), startText, $"({startText})")
                    Return Factory.ParseExpression($"{target}.{sliceMethod}({startText}, {endText} - {startOperand})")
                End If

                If TypeOf targetType Is IArrayTypeSymbol Then
                    Dim startIndex As String = If(Not startBound.HasValue, "Index.Start", If(startBound.Value.FromEnd, $"New Index({startBound.Value.Text}, True)", startBound.Value.Text))
                    Dim endIndex As String = If(Not endBound.HasValue, "Index.End", If(endBound.Value.FromEnd, $"New Index({endBound.Value.Text}, True)", endBound.Value.Text))
                    Return Factory.ParseExpression($"System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray({target}, New Range({startIndex}, {endIndex}))")
                End If

                Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, $"Range expressions on {If(targetType?.Name, "this type")}", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                Return NothingExpression
            End Function

            Private Sub AddNestedDeconstruction(designation As CSS.ParenthesizedVariableDesignationSyntax, tempName As String, ByRef statementList As SyntaxList(Of StatementSyntax))
                For Each e As IndexClass(Of CSS.VariableDesignationSyntax) In designation.Variables.WithIndex
                    If e.Value.IsKind(CS.SyntaxKind.DiscardDesignation) Then
                        Continue For
                    End If
                    Dim itemAccess As ExpressionSyntax = Factory.ParseExpression($"{tempName}.item{e.Index + 1}")
                    If TypeOf e.Value Is CSS.ParenthesizedVariableDesignationSyntax Then
                        Dim sBuilder As New StringBuilder
                        CreateDesignationName(ProcessVariableDesignation(CType(e.Value, CSS.ParenthesizedVariableDesignationSyntax)), sBuilder)
                        statementList = statementList.Add(FactoryDimStatement(sBuilder.ToString, asClause:=Nothing, Factory.EqualsValue(itemAccess)))
                        Me.AddNestedDeconstruction(CType(e.Value, CSS.ParenthesizedVariableDesignationSyntax), sBuilder.ToString, statementList)
                    Else
                        statementList = statementList.Add(FactoryDimStatement(e.Value.Accept(Me).ToString, asClause:=Nothing, Factory.EqualsValue(itemAccess)))
                    End If
                Next
            End Sub

            ''' <summary>
            ''' (int a, (string b, double c)) = tuple: a temporary holds the tuple and every variable is taken from its items
            ''' </summary>
            Private Function TryAddNestedTupleAssignment(node As CSS.AssignmentExpressionSyntax, rightType As ITypeSymbol, initializer As EqualsValueSyntax, ByRef statementList As SyntaxList(Of StatementSyntax)) As Boolean
                Dim leftTuple As CSS.TupleExpressionSyntax = DirectCast(node.Left, CSS.TupleExpressionSyntax)
                If Not leftTuple.Arguments.Any(Function(a As CSS.ArgumentSyntax) a.Expression.IsKind(CS.SyntaxKind.TupleExpression) OrElse
                                                   (TypeOf a.Expression Is CSS.DeclarationExpressionSyntax AndAlso TypeOf DirectCast(a.Expression, CSS.DeclarationExpressionSyntax).Designation Is CSS.ParenthesizedVariableDesignationSyntax)) Then
                    Return False
                End If
                If rightType Is Nothing OrElse Not rightType.IsTupleType OrElse rightType.IsErrorType Then
                    Return False
                End If
                Dim tempName As String = Me.GetUniqueVariableNameInScope(node, "TupleTempVar", _usedIdentifiers)
                statementList = statementList.Add(FactoryDimStatement(tempName, Factory.SimpleAsClause(rightType.ConvertToType), initializer))
                Me.AddTupleItems(node, leftTuple, tempName, rightType, statementList)
                Return True
            End Function

            Private Sub AddTupleItems(node As CS.CSharpSyntaxNode, leftTuple As CSS.TupleExpressionSyntax, access As String, tupleType As ITypeSymbol, ByRef statementList As SyntaxList(Of StatementSyntax))
                Dim elements As System.Collections.Immutable.ImmutableArray(Of IFieldSymbol) = DirectCast(tupleType, INamedTypeSymbol).TupleElements
                For index As Integer = 0 To leftTuple.Arguments.Count - 1
                    Dim itemAccess As String = $"{access}.Item{index + 1}"
                    Dim itemType As ITypeSymbol = elements(index).Type
                    Dim target As CSS.ExpressionSyntax = leftTuple.Arguments(index).Expression
                    If TypeOf target Is CSS.TupleExpressionSyntax Then
                        If itemType.IsTupleType Then
                            Me.AddTupleItems(node, DirectCast(target, CSS.TupleExpressionSyntax), itemAccess, itemType, statementList)
                        End If
                    ElseIf TypeOf target Is CSS.DeclarationExpressionSyntax Then
                        Me.AddDesignationItems(node, DirectCast(target, CSS.DeclarationExpressionSyntax).Designation, itemAccess, itemType, statementList)
                    ElseIf target.IsKind(CS.SyntaxKind.IdentifierName) AndAlso TypeOf _semanticModel.GetSymbolInfo(target).Symbol Is IDiscardSymbol Then
                        Continue For
                    Else
                        statementList = statementList.Add(Factory.SimpleAssignmentStatement(CType(target.Accept(Me), ExpressionSyntax).WithoutTrivia, Factory.ParseExpression(itemAccess)).WithTrailingEol)
                    End If
                Next
            End Sub

            Friend Sub AddDesignationItems(node As CS.CSharpSyntaxNode, designation As CSS.VariableDesignationSyntax, access As String, itemType As ITypeSymbol, ByRef statementList As SyntaxList(Of StatementSyntax))
                Dim singleVariable As CSS.SingleVariableDesignationSyntax = TryCast(designation, CSS.SingleVariableDesignationSyntax)
                If singleVariable IsNot Nothing Then
                    Dim local As ILocalSymbol = TryCast(_semanticModel.GetDeclaredSymbol(singleVariable), ILocalSymbol)
                    Dim variableType As ITypeSymbol = If(local Is Nothing, itemType, local.Type)
                    statementList = statementList.Add(FactoryDimStatement(Me.GenerateSafeVbToken(singleVariable.Identifier, node), Factory.SimpleAsClause(variableType.ConvertToType), Factory.EqualsValue(Factory.ParseExpression(access))))
                    Return
                End If
                Dim parenthesized As CSS.ParenthesizedVariableDesignationSyntax = TryCast(designation, CSS.ParenthesizedVariableDesignationSyntax)
                If parenthesized IsNot Nothing AndAlso itemType.IsTupleType Then
                    Dim elements As System.Collections.Immutable.ImmutableArray(Of IFieldSymbol) = DirectCast(itemType, INamedTypeSymbol).TupleElements
                    For index As Integer = 0 To parenthesized.Variables.Count - 1
                        Me.AddDesignationItems(node, parenthesized.Variables(index), $"{access}.Item{index + 1}", elements(index).Type, statementList)
                    Next
                End If
            End Sub

            Public Overrides Function VisitElementAccessExpression(node As CSS.ElementAccessExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Me.WithNativeIntegerConversion(node, Me.ConvertElementAccessExpression(node))
            End Function

            Private Function ConvertElementAccessExpression(node As CSS.ElementAccessExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim pointerElement As PointerElement = If(ConvertsPointers(_semanticModel, node), ElementOfPointer(_semanticModel, node.Expression), Nothing)
                If pointerElement IsNot Nothing AndAlso node.ArgumentList.Arguments.Count = 1 Then
                    ' p[i] on a pointer, read from the memory it points at
                    Return Factory.ParseExpression(ReadText(node.Expression.Accept(Me).WithoutTrivia.ToString, node.ArgumentList.Arguments(0).Expression.Accept(Me).WithoutTrivia.ToString, pointerElement)).WithConvertedTriviaFrom(node)
                End If
                If node.ArgumentList.Arguments.Count = 1 AndAlso node.ArgumentList.Arguments(0).Expression.IsKind(CS.SyntaxKind.RangeExpression) Then
                    Return Me.ConvertRangeElementAccess(node, CType(node.ArgumentList.Arguments(0).Expression, CSS.RangeExpressionSyntax))
                End If
                If node.ArgumentList.Arguments.Count = 1 AndAlso TypeOf _semanticModel.GetTypeInfo(node.Expression).Type Is IArrayTypeSymbol AndAlso
                   _semanticModel.GetTypeInfo(node.ArgumentList.Arguments(0).Expression).Type?.ToString() = "System.Range" Then
                    ' A System.Range held in a variable
                    Return Factory.ParseExpression($"System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray({node.Expression.Accept(Me).WithoutTrivia}, {node.ArgumentList.Arguments(0).Expression.Accept(Me).WithoutTrivia})")
                End If
                If node.ArgumentList.Arguments.Count = 1 AndAlso Not node.ArgumentList.Arguments(0).Expression.IsKind(CS.SyntaxKind.IndexExpression) AndAlso (TypeOf node.Expression Is CSS.IdentifierNameSyntax OrElse node.Expression.IsKind(CS.SyntaxKind.StringLiteralExpression)) Then
                    ' A System.Index or System.Range held in a variable, applied to an array or a string
                    Dim receiverType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                    Dim argumentType As String = _semanticModel.GetTypeInfo(node.ArgumentList.Arguments(0).Expression).Type?.ToString()
                    If receiverType IsNot Nothing AndAlso (TypeOf receiverType Is IArrayTypeSymbol OrElse receiverType.SpecialType = SpecialType.System_String) Then
                        Dim receiver As String = node.Expression.Accept(Me).WithoutTrivia.ToString
                        Dim argument As String = node.ArgumentList.Arguments(0).Expression.Accept(Me).WithoutTrivia.ToString
                        If argumentType = "System.Index" Then
                            Return Factory.ParseExpression($"{receiver}({argument}.GetOffset({receiver}.Length))")
                        ElseIf argumentType = "System.Range" AndAlso receiverType.SpecialType = SpecialType.System_String Then
                            Return Factory.ParseExpression($"{receiver}.Substring({argument}.Start.GetOffset({receiver}.Length), {argument}.End.GetOffset({receiver}.Length) - {argument}.Start.GetOffset({receiver}.Length))")
                        End If
                    End If
                End If
                Dim argumentList As ArgumentListSyntax = DirectCast(node.ArgumentList.Accept(Me), ArgumentListSyntax)
                If TypeOf _semanticModel.GetTypeInfo(node.Expression).Type Is IArrayTypeSymbol AndAlso argumentList.Arguments.Count = node.ArgumentList.Arguments.Count Then
                    ' VB array indexes must be Integer under Option Strict
                    For i As Integer = 0 To argumentList.Arguments.Count - 1
                        Dim indexType As SpecialType = If(_semanticModel.GetTypeInfo(node.ArgumentList.Arguments(i).Expression).Type?.SpecialType, SpecialType.None)
                        Dim simpleArgument As SimpleArgumentSyntax = TryCast(argumentList.Arguments(i), SimpleArgumentSyntax)
                        If simpleArgument IsNot Nothing AndAlso (indexType = SpecialType.System_Int64 OrElse indexType = SpecialType.System_UInt32 OrElse indexType = SpecialType.System_UInt64) Then
                            Dim converted As ExpressionSyntax = Factory.PredefinedCastExpression(Factory.Token(VB.SyntaxKind.CIntKeyword), simpleArgument.Expression.WithoutTrivia).WithTriviaFrom(simpleArgument.Expression)
                            argumentList = argumentList.ReplaceNode(simpleArgument, simpleArgument.WithExpression(converted))
                        End If
                    Next
                End If
                Dim expression As ExpressionSyntax
                If node.Expression.IsKind(CS.SyntaxKind.BaseExpression) Then
                    If node.GetAncestor(Of CSS.IndexerDeclarationSyntax).IsKind(CS.SyntaxKind.IndexerDeclaration) Then
                        expression = Factory.ParseExpression($"MyBase.item")
                    ElseIf node.GetAncestor(Of CSS.PropertyDeclarationSyntax) IsNot Nothing Then
                        Return Factory.ParseExpression($"MyBase.item({argumentList.Arguments(0).WithoutTrivia}))")
                    Else
                        Return Factory.ParseName($"MyBase.{argumentList.Arguments(0)}")
                    End If
                ElseIf node.Expression.IsKind(CS.SyntaxKind.ObjectCreationExpression) Then
                    expression = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                    Dim uniqueName As String = Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers)

                    Dim asClause As AsClauseSyntax = Factory.AsNewClause(DirectCast(expression, NewExpressionSyntax))
                    Dim dimStatement As LocalDeclarationStatementSyntax = FactoryDimStatement(uniqueName, asClause, initializer:=Nothing)
                    GetStatementWithIssues(node).AddMarker(dimStatement, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    expression = Factory.IdentifierName(Factory.Identifier(uniqueName)).WithTriviaFrom(expression)
                Else
                    expression = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                End If

                Return Factory.InvocationExpression(expression, argumentList.WithoutLeadingTrivia)
            End Function

            Public Overrides Function VisitElementBindingExpression(node As CSS.ElementBindingExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim arguments As VB.VisualBasicSyntaxNode = node.ArgumentList.Arguments(0).Accept(Me)
                Dim expression As ExpressionSyntax = Factory.ParseExpression(arguments.ToString)
                Dim parenthesizedExpression As ParenthesizedExpressionSyntax = Factory.ParenthesizedExpression(expression)
                Return Factory.InvocationExpression(parenthesizedExpression)
            End Function

            ''' <summary>
            ''' C# 12 collection expression ([1, 2, 3]). The target type decides what it becomes:
            ''' an array, or a collection initializer (New List(Of T) From {...}).
            ''' </summary>
            ''' <summary>
            ''' [.. a, x, .. b] has the values of a, then x, then the values of b: the parts are joined with Concat and made into the collection that is asked for.
            ''' Nothing when the type asked for is not an array, a list or a collection that can be filled from a sequence.
            ''' </summary>
            Private Function ConvertCollectionExpressionWithSpread(node As CSS.CollectionExpressionSyntax) As ExpressionSyntax
                Dim targetType As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                If targetType Is Nothing OrElse targetType.IsErrorType Then
                    Return Nothing
                End If
                Dim elementType As ITypeSymbol = Nothing
                Dim arrayType As IArrayTypeSymbol = TryCast(targetType, IArrayTypeSymbol)
                Dim namedType As INamedTypeSymbol = TryCast(targetType, INamedTypeSymbol)
                If arrayType IsNot Nothing Then
                    elementType = arrayType.ElementType
                ElseIf namedType IsNot Nothing AndAlso namedType.TypeArguments.Length = 1 Then
                    elementType = namedType.TypeArguments(0)
                End If
                If elementType Is Nothing Then
                    Return Nothing
                End If
                Dim elementTypeText As String = elementType.ConvertToType.ToString
                Dim parts As New List(Of String)
                Dim run As New List(Of String)
                For Each element As CSS.CollectionElementSyntax In node.Elements
                    Dim spread As CSS.SpreadElementSyntax = TryCast(element, CSS.SpreadElementSyntax)
                    Dim text As String = System.Text.RegularExpressions.Regex.Replace(If(spread IsNot Nothing, spread.Expression, DirectCast(element, CSS.ExpressionElementSyntax).Expression).Accept(Me).WithoutTrivia.NormalizeWhitespaceEx(useDefaultCasing:=True, indentation:="    ").ToString, "\s*[
]+\s*", " ")
                    If spread Is Nothing Then
                        run.Add(text)
                        Continue For
                    End If
                    If run.Any Then
                        parts.Add($"New {elementTypeText}() {{{String.Join(", ", run)}}}")
                        run.Clear()
                    End If
                    parts.Add($"({text})")
                Next
                If run.Any Then
                    parts.Add($"New {elementTypeText}() {{{String.Join(", ", run)}}}")
                End If
                Dim joined As String = parts(0)
                For index As Integer = 1 To parts.Count - 1
                    joined = $"System.Linq.Enumerable.Concat(Of {elementTypeText})({joined}, {parts(index)})"
                Next
                If parts.Count = 1 Then
                    joined = $"System.Linq.Enumerable.AsEnumerable(Of {elementTypeText})({joined})"
                End If
                If arrayType IsNot Nothing OrElse (Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso IsSpanType(namedType)) Then
                    ' a Span or a ReadOnlySpan is made from an array
                    Return Factory.ParseExpression($"System.Linq.Enumerable.ToArray(Of {elementTypeText})({joined})")
                End If
                If namedType.TypeKind = TypeKind.Interface Then
                    Return Factory.ParseExpression($"New System.Collections.Generic.List(Of {elementTypeText})({joined})")
                End If
                Dim fillsFromSequence As Boolean = namedType.Constructors.Any(Function(c As IMethodSymbol) c.Parameters.Length = 1 AndAlso c.Parameters(0).Type.OriginalDefinition.SpecialType = SpecialType.System_Collections_Generic_IEnumerable_T)
                If fillsFromSequence Then
                    Return Factory.ParseExpression($"New {ConvertToType(namedType.ToMinimalDisplayString(_semanticModel, node.SpanStart))}({joined})")
                End If
                Return Nothing
            End Function

            Private Shared Function IsSpanType(type As INamedTypeSymbol) As Boolean
                Return type IsNot Nothing AndAlso type.TypeArguments.Length = 1 AndAlso (type.Name = "Span" OrElse type.Name = "ReadOnlySpan") AndAlso type.ContainingNamespace?.ToDisplayString() = "System"
            End Function

            Public Overrides Function VisitCollectionExpression(node As CSS.CollectionExpressionSyntax) As VB.VisualBasicSyntaxNode
                If node.Elements.OfType(Of CSS.SpreadElementSyntax).Any Then
                    Dim spreadResult As ExpressionSyntax = Me.ConvertCollectionExpressionWithSpread(node)
                    If spreadResult IsNot Nothing Then
                        Return spreadResult
                    End If
                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, "Collection expression spread elements", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                    Return NothingExpression
                End If
                Dim elements As New List(Of String)
                For Each element As CSS.CollectionElementSyntax In node.Elements
                    Dim expressionElement As CSS.ExpressionElementSyntax = TryCast(element, CSS.ExpressionElementSyntax)
                    ' The element text is parsed again below, so it has to be on one line
                    elements.Add(System.Text.RegularExpressions.Regex.Replace(expressionElement.Expression.Accept(Me).WithoutTrivia.NormalizeWhitespaceEx(useDefaultCasing:=True, indentation:="    ").ToString, "\s*[\r\n]+\s*", " "))
                Next
                Dim items As String = String.Join(", ", elements)

                Dim targetType As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                If targetType Is Nothing OrElse targetType.IsErrorType Then
                    Return Factory.ParseExpression($"{{{items}}}")
                End If

                Dim arrayType As IArrayTypeSymbol = TryCast(targetType, IArrayTypeSymbol)
                If arrayType IsNot Nothing Then
                    Return Factory.ParseExpression($"New {arrayType.ElementType.ConvertToType}() {{{items}}}")
                End If

                Dim namedType As INamedTypeSymbol = TryCast(targetType, INamedTypeSymbol)
                If namedType IsNot Nothing Then
                    If Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso IsSpanType(namedType) Then
                        ' Span(Of T) and ReadOnlySpan(Of T) are made from an array
                        Return Factory.ParseExpression($"New {namedType.TypeArguments(0).ConvertToType}() {{{items}}}")
                    End If
                    If namedType.TypeKind = TypeKind.Interface Then
                        ' IEnumerable(Of T), IList(Of T), IReadOnlyList(Of T) ... are all satisfied by a List(Of T)
                        If namedType.TypeArguments.Length = 1 Then
                            Return Factory.ParseExpression($"New System.Collections.Generic.List(Of {namedType.TypeArguments(0).ConvertToType}) From {{{items}}}")
                        End If
                    ElseIf namedType.GetMembers("Add").Any Then
                        Return Factory.ParseExpression($"New {ConvertToType(namedType.ToMinimalDisplayString(_semanticModel, node.SpanStart))} From {{{items}}}")
                    ElseIf elements.Count = 0 AndAlso namedType.Constructors.Any(Function(c As IMethodSymbol) c.Parameters.Length = 0 AndAlso c.DeclaredAccessibility = Accessibility.Public) Then
                        ' an empty collection expression of a type that has no Add is just a new instance
                        Return Factory.ParseExpression($"New {ConvertToType(namedType.ToMinimalDisplayString(_semanticModel, node.SpanStart))}()")
                    End If
                End If

                Dim unsupportedStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                unsupportedStatement.AddMarker(FlagUnsupportedStatements(unsupportedStatement, $"Collection expression for type {targetType.Name}", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                Return NothingExpression
            End Function

            Public Overrides Function VisitImplicitArrayCreationExpression(node As CSS.ImplicitArrayCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim expressionItems As New List(Of ExpressionSyntax)
                Dim namedFieldItems As New List(Of FieldInitializerSyntax)
                Dim separators As New List(Of SyntaxToken)
                Dim csSeparators As IEnumerable(Of SyntaxToken) = node.Initializer.Expressions.GetSeparators
                For Each e As IndexClass(Of CSS.ExpressionSyntax) In node.Initializer.Expressions.WithIndex
                    Dim itemWithTrivia As VB.VisualBasicSyntaxNode
                    Try
                        itemWithTrivia = e.Value.Accept(Me).WithConvertedTriviaFrom(e.Value).RemoveExtraLeadingEol.NormalizeWhitespaceEx(useDefaultCasing:=True, indentation:="    ")
                        Dim leadingTrivia As SyntaxTriviaList = e.Value.GetLeadingTrivia
                        If leadingTrivia.Any AndAlso leadingTrivia.Last.IsKind(CS.SyntaxKind.WhitespaceTrivia) Then
                            itemWithTrivia = itemWithTrivia.WithPrependedLeadingTrivia(Factory.Whitespace(leadingTrivia.Last.ToString))
                        End If
                        If TypeOf itemWithTrivia Is NamedFieldInitializerSyntax Then
                            namedFieldItems.Add(DirectCast(itemWithTrivia, NamedFieldInitializerSyntax))
                        ElseIf TypeOf itemWithTrivia Is AssignmentStatementSyntax Then
                            Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                            stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, $"C# Assignment Expression", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                            Return Nothing
                        Else
                            expressionItems.Add(DirectCast(itemWithTrivia, ExpressionSyntax))
                        End If
                    Catch ex As OperationCanceledException
                        Throw
                    Catch ex As Exception
                        Throw
                    End Try
                    If Not e.IsLast Then
                        separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(e.Index)))
                    End If
                Next
                Dim openBraceTokenWithTrivia As SyntaxToken = OpenBraceToken.WithConvertedTriviaFrom(node.Initializer.OpenBraceToken)
                Dim closeBraceTokenWithTrivia As SyntaxToken = CloseBraceToken.WithConvertedTrailingTriviaFrom(node.Initializer.CloseBraceToken)
                If node.Parent.IsKind(CS.SyntaxKind.ElementAccessExpression) Then
                    closeBraceTokenWithTrivia = closeBraceTokenWithTrivia.WithTrailingTrivia(SpaceTrivia)
                End If
                If expressionItems.Any Then
                    RestructureNodesAndSeparators(openBraceTokenWithTrivia, expressionItems, separators, closeBraceTokenWithTrivia)
                    Dim exprInitializers As SeparatedSyntaxList(Of ExpressionSyntax) = Factory.SeparatedList(expressionItems, separators)
                    Dim arrayInitializer As CollectionInitializerSyntax = Factory.CollectionInitializer(openBraceTokenWithTrivia, exprInitializers, closeBraceTokenWithTrivia).WithConvertedLeadingTriviaFrom(node.NewKeyword)
                    Dim createdArray As IArrayTypeSymbol = TryCast(_semanticModel.GetTypeInfo(node).Type, IArrayTypeSymbol)
                    If createdArray IsNot Nothing AndAlso createdArray.Rank = 1 AndAlso node.Parent.IsKind(CS.SyntaxKind.CollectionInitializerExpression, CS.SyntaxKind.ArrayInitializerExpression) Then
                        ' an element of a collection initializer needs the array type, a bare {..} would be an Add call with several arguments
                        Dim elementTypeSyntax As TypeSyntax = createdArray.ElementType.ConvertToType.WithoutTrivia
                        Dim rankSpecifiers As SyntaxList(Of ArrayRankSpecifierSyntax) = Factory.SingletonList(Factory.ArrayRankSpecifier())
                        Dim elementArrayType As ArrayTypeSyntax = TryCast(elementTypeSyntax, ArrayTypeSyntax)
                        If elementArrayType IsNot Nothing Then
                            ' an array of arrays: the element type is the innermost one, the ranks of the elements follow the rank of the array
                            elementTypeSyntax = elementArrayType.ElementType
                            rankSpecifiers = rankSpecifiers.AddRange(elementArrayType.RankSpecifiers)
                        End If
                        Return Factory.ArrayCreationExpression(Factory.Token(VB.SyntaxKind.NewKeyword).WithTrailingTrivia(SpaceTrivia),
                                                               Nothing,
                                                               elementTypeSyntax,
                                                               Nothing,
                                                               rankSpecifiers,
                                                               arrayInitializer.WithLeadingTrivia(SpaceTrivia))
                    End If
                    Return arrayInitializer
                Else
                    RestructureNodesAndSeparators(openBraceTokenWithTrivia, namedFieldItems, separators, closeBraceTokenWithTrivia)
                    Dim initializers As SeparatedSyntaxList(Of FieldInitializerSyntax) = Factory.SeparatedList(namedFieldItems)
                    Return Factory.AnonymousObjectCreationExpression(Factory.ObjectMemberInitializer(initializers))
                End If
            End Function

            Public Overrides Function VisitInitializerExpression(node As CSS.InitializerExpressionSyntax) As VB.VisualBasicSyntaxNode
                Try
                    Dim csSeparators As IEnumerable(Of SyntaxToken) = node.Expressions.GetSeparators
                    Dim expressions As New List(Of ExpressionSyntax)
                    Dim fields As New List(Of FieldInitializerSyntax)
                    Dim separators As New List(Of SyntaxToken)
                    Dim exprLastIndex As Integer = node.Expressions.Count - 1
                    Dim finalSeparator As Boolean = csSeparators.Any AndAlso exprLastIndex <> csSeparators.Count
                    Dim openBraceTokenWithTrivia As SyntaxToken = OpenBraceToken.WithConvertedTriviaFrom(node.OpenBraceToken)
                    Dim reportProgress As Boolean = exprLastIndex > 500

                    If reportProgress Then
                        _originalRequest.Progress?.Report(New ProgressReport(0, node.Expressions.Count))
                    End If
                    ' Figuring out this without using Accept is complicated below is safe but not fast
                    Dim itemIsField As Boolean = node.Expressions.Any AndAlso TypeOf node.Expressions(0).Accept(Me) Is FieldInitializerSyntax
                    Dim foundEof As Boolean = False
                    For expressionIndex As Integer = 0 To exprLastIndex
                        If reportProgress Then
                            _originalRequest.Progress?.Report(New ProgressReport(expressionIndex + 1, node.Expressions.Count))
                        End If

                        If _originalRequest.CancelToken.IsCancellationRequested Then
                            Exit For
                        End If
                        Dim item As VB.VisualBasicSyntaxNode = node.Expressions(expressionIndex).Accept(Me)
                        Try
                            If itemIsField Then
                                fields.Add(DirectCast(item.RemoveExtraLeadingEol, FieldInitializerSyntax))
                            Else
                                expressions.Add(DirectCast(item.RemoveExtraLeadingEol, ExpressionSyntax))
                            End If
                        Catch ex As OperationCanceledException
                            Throw
                        Catch ex As Exception
                            Throw
                        End Try

                        If exprLastIndex > expressionIndex Then
                            separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(expressionIndex)))
                        Else
                            If finalSeparator Then
                                Dim trailingTrivia As SyntaxTriviaList
                                If itemIsField Then
                                    fields(expressionIndex) = fields(expressionIndex).WithAppendedTrailingTrivia(csSeparators.Last.TrailingTrivia.ConvertTriviaList())
                                    trailingTrivia = fields(expressionIndex).GetTrailingTrivia
                                Else
                                    expressions(expressionIndex) = expressions(expressionIndex).WithAppendedTrailingTrivia(csSeparators.Last.TrailingTrivia.ConvertTriviaList())
                                    trailingTrivia = expressions(expressionIndex).GetTrailingTrivia
                                End If
                                foundEof = trailingTrivia.Any AndAlso trailingTrivia.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia)
                            End If
                        End If
                    Next
                    Dim closeBracketLeadingTrivia As SyntaxTriviaList = node.CloseBraceToken.LeadingTrivia.ConvertTriviaList()
                    If closeBracketLeadingTrivia.Any Then
                        If closeBracketLeadingTrivia.First.IsComment Then
                            closeBracketLeadingTrivia = closeBracketLeadingTrivia.Insert(1, VbEolTrivia)
                        End If
                    End If
                    If closeBracketLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        Dim foundCommentOrDirective As Boolean = False
                        Dim newCLoseBracketLeadingTrivia As SyntaxTriviaList
                        For Each e As IndexClass(Of SyntaxTrivia) In closeBracketLeadingTrivia.WithIndex
                            Dim t As SyntaxTrivia = e.Value
                            If foundCommentOrDirective OrElse t.IsDirective Or t.IsComment Then
                                If Not (foundEof OrElse foundCommentOrDirective) Then
                                    newCLoseBracketLeadingTrivia = newCLoseBracketLeadingTrivia.Add(VbEolTrivia)
                                    foundEof = False
                                End If
                                foundCommentOrDirective = True
                                newCLoseBracketLeadingTrivia = newCLoseBracketLeadingTrivia.Add(t)
                                Continue For
                            End If
                            Select Case t.RawKind
                                Case VB.SyntaxKind.WhitespaceTrivia
                                    newCLoseBracketLeadingTrivia = newCLoseBracketLeadingTrivia.Add(t)
                                Case VB.SyntaxKind.EndOfLineTrivia
                                    newCLoseBracketLeadingTrivia = newCLoseBracketLeadingTrivia.Add(VbEolTrivia)
                                    foundEof = True
                            End Select
                        Next
                        closeBracketLeadingTrivia = newCLoseBracketLeadingTrivia
                    End If

                    Dim closeBraceTokenWithTrivia As SyntaxToken = CloseBraceToken.With(closeBracketLeadingTrivia,
                                                                                        node.CloseBraceToken.TrailingTrivia.ConvertTriviaList())
                    If node.IsKind(CS.SyntaxKind.ObjectInitializerExpression) Then
                        Dim withKeywordWithTrivia As SyntaxToken = WithKeyword.WithTrailingTrivia(VbEolTrivia)
                        If fields.Any Then
                            RestructureNodesAndSeparators(openBraceTokenWithTrivia, fields, separators, closeBraceTokenWithTrivia)
                            Return Factory.ObjectMemberInitializer(withKeywordWithTrivia, openBraceTokenWithTrivia, Factory.SeparatedList(fields, separators), closeBraceTokenWithTrivia).WithConvertedTriviaFrom(node)
                        End If
                        RestructureNodesAndSeparators(openBraceTokenWithTrivia, expressions, separators, closeBraceTokenWithTrivia)
                        If expressions.Any Then
                            If Not expressions(exprLastIndex).ContainsEolTrivia Then
                                expressions(exprLastIndex) = expressions(exprLastIndex).WithAppendedEol
                                Return Factory.ObjectCollectionInitializer(Factory.CollectionInitializer(openBraceTokenWithTrivia, Factory.SeparatedList(expressions.OfType(Of ExpressionSyntax), separators), closeBraceTokenWithTrivia))
                            End If
                        Else
                            Return Factory.CollectionInitializer(openBraceTokenWithTrivia, Factory.SeparatedList(expressions.OfType(Of ExpressionSyntax), separators), closeBraceTokenWithTrivia.WithoutTrivia).WithTrailingTrivia(closeBraceTokenWithTrivia.LeadingTrivia)
                        End If
                    End If

                    RestructureNodesAndSeparators(openBraceTokenWithTrivia, expressions, separators, closeBraceTokenWithTrivia)
                    If node.IsKind(CS.SyntaxKind.ArrayInitializerExpression) OrElse node.IsKind(CS.SyntaxKind.CollectionInitializerExpression) Then
                        Dim initializers As SeparatedSyntaxList(Of ExpressionSyntax) = Factory.SeparatedList(expressions, separators)

                        Return Factory.CollectionInitializer(openBraceTokenWithTrivia, initializers, closeBraceTokenWithTrivia)
                    End If
                    Return Factory.CollectionInitializer(openBraceTokenWithTrivia.RemoveExtraEol, Factory.SeparatedList(expressions, separators), closeBraceTokenWithTrivia)
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    Throw
                End Try
            End Function

            Public Overrides Function VisitInterpolatedStringExpression(node As CSS.InterpolatedStringExpressionSyntax) As VB.VisualBasicSyntaxNode
                ' VB constants can't be interpolated strings, but they can be concatenations of other constants
                Dim declaration As CSS.MemberDeclarationSyntax = node.GetAncestor(Of CSS.FieldDeclarationSyntax)
                Dim localDeclaration As CSS.LocalDeclarationStatementSyntax = node.GetAncestor(Of CSS.LocalDeclarationStatementSyntax)
                If (TypeOf node.Parent Is CSS.EqualsValueClauseSyntax) AndAlso
                   ((declaration IsNot Nothing AndAlso declaration.Modifiers.Any(CS.SyntaxKind.ConstKeyword)) OrElse
                    (localDeclaration IsNot Nothing AndAlso localDeclaration.Modifiers.Any(CS.SyntaxKind.ConstKeyword))) Then
                    Dim parts As New List(Of String)
                    For Each interpolatedPart As CSS.InterpolatedStringContentSyntax In node.Contents
                        Dim text As CSS.InterpolatedStringTextSyntax = TryCast(interpolatedPart, CSS.InterpolatedStringTextSyntax)
                        If text IsNot Nothing Then
                            parts.Add($"{Quote}{text.TextToken.ValueText.Replace(Quote, DoubleQuote, StringComparison.Ordinal)}{Quote}")
                        Else
                            parts.Add(DirectCast(DirectCast(interpolatedPart, CSS.InterpolationSyntax).Expression.Accept(Me), ExpressionSyntax).WithoutTrivia.ToString)
                        End If
                    Next
                    Return Factory.ParseExpression(If(parts.Any, String.Join(" & ", parts), $"{Quote}{Quote}")).WithConvertedTriviaFrom(node)
                End If
                Dim content As New List(Of InterpolatedStringContentSyntax)
                For Each e As IndexClass(Of CSS.InterpolatedStringContentSyntax) In node.Contents.WithIndex
                    content.Add(DirectCast(e.Value.Accept(Me), InterpolatedStringContentSyntax))
                Next
                Return Factory.InterpolatedStringExpression(content.ToArray()).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitInterpolatedStringText(node As CSS.InterpolatedStringTextSyntax) As VB.VisualBasicSyntaxNode
                Dim csToken As SyntaxToken = node.TextToken
                Dim textToken As SyntaxToken
                Dim parentString As CSS.InterpolatedStringExpressionSyntax = TryCast(node.Parent, CSS.InterpolatedStringExpressionSyntax)
                If parentString IsNot Nothing AndAlso (parentString.StringStartToken.IsKind(CS.SyntaxKind.InterpolatedSingleLineRawStringStartToken) OrElse parentString.StringStartToken.IsKind(CS.SyntaxKind.InterpolatedMultiLineRawStringStartToken)) Then
                    ' Raw text has no escapes: only quotes and braces mean something to VB
                    Dim rawText As String = csToken.ValueText.Replace(Quote, DoubleQuote, StringComparison.Ordinal).Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal).NormalizeLineEndings
                    textToken = Factory.InterpolatedStringTextToken(rawText, rawText)
                Else
                    textToken = csToken.ConvertToInterpolatedStringTextToken
                End If
                Return Factory.InterpolatedStringText(textToken).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitInterpolation(node As CSS.InterpolationSyntax) As VB.VisualBasicSyntaxNode
                Dim alignmentClause As InterpolationAlignmentClauseSyntax = Nothing
                If node.AlignmentClause IsNot Nothing Then
                    alignmentClause = CType(node.AlignmentClause.Accept(Me), InterpolationAlignmentClauseSyntax)
                End If
                Dim formatClause As InterpolationFormatClauseSyntax = Nothing
                If node.FormatClause IsNot Nothing Then
                    formatClause = CType(node.FormatClause.Accept(Me), InterpolationFormatClauseSyntax)
                End If
                Dim interpolatedExpression As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                If node.Expression.ToString.Contains(vbLf) Then
                    ' VB 16 can't break a line inside a hole, so the expression goes on one line
                    interpolatedExpression = Factory.ParseExpression(System.Text.RegularExpressions.Regex.Replace(interpolatedExpression.WithoutTrivia.NormalizeWhitespaceEx(useDefaultCasing:=True, indentation:="    ").ToString, "\s*[\r\n]+\s*", " "))
                ElseIf interpolatedExpression.GetTrailingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)) AndAlso Not interpolatedExpression.GetTrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    interpolatedExpression = interpolatedExpression.WithoutTrailingTrivia
                End If
                Return Factory.Interpolation(OpenBraceToken, interpolatedExpression, alignmentClause, formatClause, CloseBraceToken).WithConvertedLeadingTriviaFrom(node)
            End Function

            Public Overrides Function VisitInterpolationAlignmentClause(node As CSS.InterpolationAlignmentClauseSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.InterpolationAlignmentClause(CommaToken, CType(node.Value.Accept(Me), ExpressionSyntax))
            End Function

            Public Overrides Function VisitInterpolationFormatClause(node As CSS.InterpolationFormatClauseSyntax) As VB.VisualBasicSyntaxNode
                Dim formatStringToken As SyntaxToken = Factory.InterpolatedStringTextToken(SyntaxTriviaList.Empty, node.FormatStringToken.Text, node.FormatStringToken.ValueText, SyntaxTriviaList.Empty)
                Return Factory.InterpolationFormatClause(ColonToken, formatStringToken)
            End Function

            Public Overrides Function VisitFieldExpression(node As CSS.FieldExpressionSyntax) As VB.VisualBasicSyntaxNode
                If _fieldKeywordNames.Count > 0 Then
                    ' the field of the property is a field of its own in VB
                    Return Factory.IdentifierName(_fieldKeywordNames.Peek).WithConvertedTriviaFrom(node)
                End If
                Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, "the field keyword in a property accessor", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                Return Factory.IdentifierName("field")
            End Function

            ''' <summary>
            ''' base.GetHashCode() in a structure is ValueType.GetHashCode, which VB can't call (MyBase is not valid in a structure, and a cast to ValueType
            ''' would call the override again); the hash of the instance fields combined with Xor is a hash that agrees with Equals of the fields.
            ''' </summary>
            Private Function TryBaseHashCodeInStructure(node As CSS.InvocationExpressionSyntax) As VBS.ExpressionSyntax
                If Not Me.IsRewriterOn(RewriterOptions.BaseHashCodeInStructure) Then
                    Return Nothing
                End If
                Dim access As CSS.MemberAccessExpressionSyntax = TryCast(node.Expression, CSS.MemberAccessExpressionSyntax)
                If access Is Nothing OrElse Not access.Expression.IsKind(CS.SyntaxKind.BaseExpression) OrElse Not String.Equals(access.Name.Identifier.ValueText, "GetHashCode", StringComparison.Ordinal) OrElse node.ArgumentList.Arguments.Count <> 0 Then
                    Return Nothing
                End If
                Dim owner As CSS.StructDeclarationSyntax = node.GetAncestor(Of CSS.StructDeclarationSyntax)
                If owner Is Nothing Then
                    Return Nothing
                End If
                Dim names As New List(Of String)
                For Each field As CSS.FieldDeclarationSyntax In owner.Members.OfType(Of CSS.FieldDeclarationSyntax)
                    If field.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.StaticKeyword) OrElse m.IsKind(CS.SyntaxKind.ConstKeyword)) Then
                        Continue For
                    End If
                    For Each variable As CSS.VariableDeclaratorSyntax In field.Declaration.Variables
                        names.Add("[" & variable.Identifier.ValueText & "]")
                    Next
                Next
                If names.Count = 0 Then
                    Return Factory.ParseExpression("0")
                End If
                Return Factory.ParseExpression(String.Join(" Xor ", names.Select(Function(n As String) $"Me.{n}.GetHashCode()")))
            End Function

            Public Overrides Function VisitInvocationExpression(node As CSS.InvocationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim structureHash As VBS.ExpressionSyntax = Me.TryBaseHashCodeInStructure(node)
                If structureHash IsNot Nothing Then
                    Return structureHash
                End If
                Dim converted As VB.VisualBasicSyntaxNode = Me.WithNativeIntegerConversion(node, Me.ConvertInvocationExpression(node))
                Dim sameElements As VBS.ExpressionSyntax = Me.TryAreSameElements(node)
                If sameElements IsNot Nothing Then
                    Return sameElements
                End If
                Dim spanCall As VBS.ExpressionSyntax = Me.TryCallFrameworkMethodWithSpan(node, TryCast(converted, VBS.InvocationExpressionSyntax))
                If spanCall IsNot Nothing Then
                    Return spanCall
                End If
                Dim throughHandle As VBS.ExpressionSyntax = Me.TryCallOnRefElement(node, TryCast(converted, VBS.InvocationExpressionSyntax))
                If throughHandle IsNot Nothing Then
                    Return throughHandle
                End If
                If TypeOf converted Is VBS.ExpressionSyntax AndAlso Not TypeOf node.Parent Is CSS.RefExpressionSyntax AndAlso IsRefHandleMethod(TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)) Then
                    ' what a method that returned a ref hands out is read and written through its Value
                    Return Factory.SimpleMemberAccessExpression(DirectCast(converted, VBS.ExpressionSyntax).WithoutTrivia, Factory.IdentifierName("Value")).WithTriviaFrom(converted)
                End If
                Return converted
            End Function

            ''' <summary>C# lets a generic type be tested against another instance of itself where an argument is a type parameter, VB sees them as unrelated</summary>
            Friend Function ThroughObjectWhenAnotherInstance(csExpression As CSS.ExpressionSyntax, vbExpression As ExpressionSyntax, target As ITypeSymbol) As ExpressionSyntax
                Dim source As ITypeSymbol = _semanticModel.GetTypeInfo(csExpression).Type
                If TypeOf source Is INamedTypeSymbol AndAlso TypeOf target Is INamedTypeSymbol AndAlso source.TypeKind <> TypeKind.Interface AndAlso target.TypeKind <> TypeKind.Interface AndAlso
                   Me.IsOtherInstanceOfGenericWithTypeParameter(DirectCast(source, INamedTypeSymbol), DirectCast(target, INamedTypeSymbol)) Then
                    Return Factory.ParseExpression($"CObj({vbExpression.WithoutTrivia})").WithTriviaFrom(vbExpression)
                End If
                Return vbExpression
            End Function

            Private Function IsOtherInstanceOfGenericWithTypeParameter(source As INamedTypeSymbol, target As INamedTypeSymbol) As Boolean
                If Not source.IsGenericType OrElse Not target.IsGenericType OrElse Not String.Equals(source.OriginalDefinition.ToDisplayString(), target.OriginalDefinition.ToDisplayString(), StringComparison.Ordinal) OrElse source.ToDisplayString() = target.ToDisplayString() Then
                    Return False
                End If
                Return source.TypeArguments.Concat(target.TypeArguments).Any(Function(a As ITypeSymbol) a.TypeKind = TypeKind.TypeParameter)
            End Function

            Private Function ConvertInvocationExpression(node As CSS.InvocationExpressionSyntax) As VB.VisualBasicSyntaxNode
                If Me.IsNameOfExpression(node) Then
                    ' VB can't write nameof(List<>), but the compiler already knows the name
                    If node.ArgumentList.Arguments.Single.Expression.DescendantNodesAndSelf.OfType(Of CSS.OmittedTypeArgumentSyntax).Any Then
                        Dim nameValue As Object = _semanticModel.GetConstantValue(node).Value
                        If nameValue IsNot Nothing Then
                            Dim nameText As String = nameValue.ToString
                            Return Factory.StringLiteralExpression(Factory.StringLiteralToken($"{Quote}{nameText}{Quote}", nameText)).WithConvertedTriviaFrom(node)
                        End If
                    End If
                    Try
                        Dim argument As CSS.ExpressionSyntax = node.ArgumentList.Arguments.Single.Expression
                        Dim convertedExpression As ExpressionSyntax = CType(argument.Accept(Me), ExpressionSyntax)
                        Dim ues As UnaryExpressionSyntax = If(TypeOf convertedExpression Is UnaryExpressionSyntax, CType(convertedExpression, UnaryExpressionSyntax), Nothing)
                        If ues IsNot Nothing Then
                            ' Don't wrap nameof operand in "AddressOf" if it's a method
                            convertedExpression = ues.Operand
                        End If

                        ' A member that was renamed (settings1) must still give the name that C# gives
                        Dim csName As Object = _semanticModel.GetConstantValue(node).Value
                        Dim nameOfInfo As SymbolInfo = _semanticModel.GetSymbolInfo(argument)
                        Dim nameOfSymbol As ISymbol = If(nameOfInfo.Symbol, nameOfInfo.CandidateSymbols.FirstOrDefault())
                        If csName IsNot Nothing AndAlso nameOfSymbol IsNot Nothing AndAlso nameOfSymbol.Kind <> SymbolKind.Local AndAlso nameOfSymbol.Kind <> SymbolKind.Parameter Then
                            Dim identifiers As List(Of SyntaxToken) = convertedExpression.DescendantTokens.Where(Function(t) t.IsKind(VB.SyntaxKind.IdentifierToken)).ToList()
                            Dim lastName As String = If(identifiers.Count > 0, identifiers(identifiers.Count - 1).ValueText, Nothing)
                            Dim nameText As String = csName.ToString
                            If Not String.IsNullOrEmpty(lastName) AndAlso Not String.Equals(lastName, nameText, StringComparison.OrdinalIgnoreCase) AndAlso Not TypeOf convertedExpression Is InvocationExpressionSyntax Then
                                Return Factory.StringLiteralExpression(Factory.StringLiteralToken($"{Quote}{nameText}{Quote}", nameText)).WithConvertedTriviaFrom(node)
                            End If
                        End If

                        Return Factory.NameOfExpression(convertedExpression).WithConvertedTriviaFrom(node)
                    Catch ex As OperationCanceledException
                        Throw
                    Catch
                        Throw
                    End Try
                End If
                Dim vbInvocationExpression As VB.VisualBasicSyntaxNode = Nothing
                If Me.TryCreateRaiseEventStatement(node.Expression, node.ArgumentList, vbInvocationExpression) Then
                    Return vbInvocationExpression
                End If

                Dim vbEventExpression As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                ' with System.Windows imported, Threading.Tasks.Task is read as System.Windows.Threading.Tasks.Task, so System.Threading keeps its System
                Dim keepsSystem As Boolean = node.Expression.ToString().StartsWith("System.Threading.", StringComparison.Ordinal) AndAlso
                    node.SyntaxTree.GetRoot().DescendantNodes().OfType(Of CSS.UsingDirectiveSyntax)().Any(Function(u As CSS.UsingDirectiveSyntax) u.Name IsNot Nothing AndAlso u.Name.ToString().StartsWith("System.Windows", StringComparison.Ordinal))
                If Not keepsSystem Then
                    vbEventExpression = vbEventExpression.WithoutLeadingSystemDot(_originalRequest.IsProjectConversion)
                End If
                If TypeOf node.Expression Is CSS.ObjectCreationExpressionSyntax Then
                    ' New T(a)(b) would read (b) as array bounds
                    vbEventExpression = Factory.ParenthesizedExpression(vbEventExpression.WithoutTrivia)
                End If
                Dim calledMember As ISymbol = _semanticModel.GetSymbolInfo(node.Expression).Symbol
                If TypeOf calledMember Is IPropertySymbol AndAlso DirectCast(calledMember, IPropertySymbol).Parameters.Length = 0 AndAlso DirectCast(calledMember, IPropertySymbol).Type.TypeKind = TypeKind.Delegate Then
                    ' VB reads the arguments of a property that holds a delegate as the arguments of the property
                    vbEventExpression = Factory.SimpleMemberAccessExpression(vbEventExpression.WithoutTrivia, Factory.IdentifierName("Invoke")).WithTriviaFrom(vbEventExpression)
                End If
                Dim argList As ArgumentListSyntax = DirectCast(node.ArgumentList.Accept(Me), ArgumentListSyntax)
                ' a generic local function that became a method has another name when the type already uses its own, and gets the variables it reads as arguments
                Dim calledSymbol As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If calledSymbol IsNot Nothing AndAlso calledSymbol.Name = "Create" AndAlso calledSymbol.ContainingType?.SpecialType = SpecialType.System_String AndAlso calledSymbol.Parameters.Length = 3 AndAlso
                   _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim) Then
                    ' String.Create takes a SpanAction of the framework, the stand-in of the span file has its own
                    vbEventExpression = Factory.IdentifierName("CreateString").WithTriviaFrom(vbEventExpression)
                End If
                ' C# works out T of a ReadOnlySpan<T> parameter from an array, VB can't through the conversion of the stand-in, so the type arguments are written
                If calledSymbol IsNot Nothing AndAlso calledSymbol.IsGenericMethod AndAlso Not calledSymbol.IsExtensionMethod AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso
                   TypeOf node.Expression IsNot CSS.GenericNameSyntax AndAlso Not (TypeOf node.Expression Is CSS.MemberAccessExpressionSyntax AndAlso TypeOf DirectCast(node.Expression, CSS.MemberAccessExpressionSyntax).Name Is CSS.GenericNameSyntax) AndAlso
                   calledSymbol.OriginalDefinition.Parameters.Any(Function(p As IParameterSymbol) IsSpanType(TryCast(p.Type, INamedTypeSymbol)) AndAlso DirectCast(p.Type, INamedTypeSymbol).TypeArguments.Any(Function(ta As ITypeSymbol) ta.TypeKind = TypeKind.TypeParameter)) AndAlso
                   calledSymbol.TypeArguments.All(Function(ta As ITypeSymbol) ta.TypeKind <> TypeKind.Error) Then
                    Dim typeArguments As TypeArgumentListSyntax = FactoryTypeArgumentList(calledSymbol.TypeArguments.Select(Function(ta As ITypeSymbol) ta.ConvertToType.WithoutTrivia).ToList())
                    Dim calledMemberAccess As MemberAccessExpressionSyntax = TryCast(vbEventExpression, MemberAccessExpressionSyntax)
                    If calledMemberAccess IsNot Nothing AndAlso TypeOf calledMemberAccess.Name Is IdentifierNameSyntax Then
                        vbEventExpression = calledMemberAccess.WithName(Factory.GenericName(DirectCast(calledMemberAccess.Name, IdentifierNameSyntax).Identifier, typeArguments))
                    ElseIf TypeOf vbEventExpression Is IdentifierNameSyntax Then
                        vbEventExpression = Factory.GenericName(DirectCast(vbEventExpression, IdentifierNameSyntax).Identifier, typeArguments).WithTriviaFrom(vbEventExpression)
                    End If
                End If
                Dim hoistedName As String = Me.GetHoistedNameForCall(calledSymbol)
                If hoistedName IsNot Nothing Then
                    If TypeOf vbEventExpression Is IdentifierNameSyntax AndAlso Not String.Equals(DirectCast(vbEventExpression, IdentifierNameSyntax).Identifier.ValueText, hoistedName, StringComparison.Ordinal) Then
                        vbEventExpression = DirectCast(vbEventExpression, IdentifierNameSyntax).WithIdentifier(Factory.Identifier(hoistedName).WithTriviaFrom(DirectCast(vbEventExpression, IdentifierNameSyntax).Identifier))
                    ElseIf TypeOf vbEventExpression Is GenericNameSyntax AndAlso Not String.Equals(DirectCast(vbEventExpression, GenericNameSyntax).Identifier.ValueText, hoistedName, StringComparison.Ordinal) Then
                        vbEventExpression = DirectCast(vbEventExpression, GenericNameSyntax).WithIdentifier(Factory.Identifier(hoistedName).WithTriviaFrom(DirectCast(vbEventExpression, GenericNameSyntax).Identifier))
                    End If
                End If
                Dim hoistedTypeArguments As List(Of TypeSyntax) = Me.GetHoistedTypeArgumentsForCall(calledSymbol)
                If hoistedTypeArguments IsNot Nothing Then
                    Dim calledName As SimpleNameSyntax = TryCast(vbEventExpression, SimpleNameSyntax)
                    If calledName IsNot Nothing Then
                        vbEventExpression = Factory.GenericName(calledName.Identifier, FactoryTypeArgumentList(hoistedTypeArguments))
                    End If
                End If
                Dim hoistedCaptures As List(Of HoistedCapture) = Me.GetHoistedCapturesForCall(calledSymbol)
                If hoistedCaptures IsNot Nothing AndAlso hoistedCaptures.Any Then
                    ' a method with optional parameters has the variables before them, they are passed by name
                    Dim capturesByName As Boolean = calledSymbol IsNot Nothing AndAlso calledSymbol.Parameters.Any(Function(p As IParameterSymbol) p.IsOptional)
                    If capturesByName Then
                        ' the variables are before the optional parameters, so the arguments that were given for those are passed by name too
                        Dim required As Integer = calledSymbol.Parameters.TakeWhile(Function(p As IParameterSymbol) Not p.IsOptional).Count()
                        Dim renamed As New List(Of ArgumentSyntax)
                        For argumentIndex As Integer = 0 To argList.Arguments.Count - 1
                            Dim given As ArgumentSyntax = argList.Arguments(argumentIndex)
                            Dim simple As SimpleArgumentSyntax = TryCast(given, SimpleArgumentSyntax)
                            If simple IsNot Nothing AndAlso simple.NameColonEquals Is Nothing AndAlso argumentIndex >= required AndAlso argumentIndex < calledSymbol.Parameters.Length Then
                                given = simple.WithNameColonEquals(Factory.NameColonEquals(Factory.IdentifierName(calledSymbol.Parameters(argumentIndex).Name))).WithExpression(simple.Expression.WithoutLeadingTrivia.WithLeadingTrivia(SpaceTrivia))
                            End If
                            renamed.Add(given)
                        Next
                        argList = argList.WithArguments(Factory.SeparatedList(renamed))
                    End If
                    Dim captureArguments As ArgumentSyntax() = hoistedCaptures.Select(Function(c As HoistedCapture) DirectCast(If(capturesByName,
                                                                                                                      Factory.SimpleArgument(Factory.NameColonEquals(Factory.IdentifierName(c.Name)), Factory.IdentifierName(c.Name)),
                                                                                                                      Factory.SimpleArgument(Factory.IdentifierName(c.Name))).WithLeadingTrivia(If(argList.Arguments.Any, SpaceTrivia, Factory.Whitespace(""))), ArgumentSyntax)).ToArray
                    Dim paramsIndex As Integer = If(calledSymbol Is Nothing OrElse capturesByName OrElse Not calledSymbol.Parameters.Any(Function(p As IParameterSymbol) p.IsParams), -1, calledSymbol.Parameters.Length - 1)
                    If paramsIndex >= 0 AndAlso argList.Arguments.Count >= paramsIndex Then
                        ' the variables are before the ParamArray parameter, so they go before the arguments that are collected into it
                        Dim withCaptures As New List(Of ArgumentSyntax)(argList.Arguments)
                        withCaptures.InsertRange(paramsIndex, captureArguments)
                        argList = argList.WithArguments(Factory.SeparatedList(withCaptures))
                    Else
                        argList = argList.AddArguments(captureArguments)
                    End If
                End If
                Dim invocationExpression As InvocationExpressionSyntax = Factory.InvocationExpression(vbEventExpression.AdjustExpressionTrivia(adjustLeading:=False, directiveNotAllowed:=False), argList)
                Dim hiddenExtension As InvocationExpressionSyntax = Me.CallExtensionMethodHiddenByProperty(node, vbEventExpression, argList)
                If hiddenExtension IsNot Nothing Then
                    invocationExpression = hiddenExtension
                End If
                Dim objectCreationExpression As CSS.ObjectCreationExpressionSyntax = TryCast(node.Expression.DescendantNodesAndSelf().OfType(Of CSS.MemberAccessExpressionSyntax).FirstOrDefault?.Expression, CSS.ObjectCreationExpressionSyntax)
                If objectCreationExpression IsNot Nothing Then
                    If TypeOf node.Parent Is CSS.ExpressionStatementSyntax AndAlso objectCreationExpression IsNot Nothing Then
                        Return Factory.CallStatement(invocationExpression.WithLeadingTrivia(SpaceTrivia))
                    End If
                    Return invocationExpression
                End If
                Dim newTrailingTrivia As SyntaxTriviaList = argList.GetTrailingTrivia
                newTrailingTrivia = newTrailingTrivia.AddRange(node.GetTrailingTrivia.ConvertTriviaList())
                If newTrailingTrivia.Count = 2 Then
                    Dim lastTrivia As SyntaxTrivia = newTrailingTrivia.Last
                    Select Case newTrailingTrivia.First.RawKind
                        Case VB.SyntaxKind.EndOfLineTrivia
                            If lastTrivia.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                newTrailingTrivia = newTrailingTrivia.RemoveAt(1)
                            ElseIf lastTrivia.IsKind(VB.SyntaxKind.WhitespaceTrivia) OrElse
                                lastTrivia.IsKind(VB.SyntaxKind.EndIfDirectiveTrivia) Then
                                ' Ignore, it belongs here
                            Else
                                Stop
                            End If
                        Case VB.SyntaxKind.WhitespaceTrivia
                            If lastTrivia.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                newTrailingTrivia = newTrailingTrivia.RemoveAt(1)
                            ElseIf lastTrivia.IsKind(VB.SyntaxKind.WhitespaceTrivia) Then
                                newTrailingTrivia = newTrailingTrivia.RemoveAt(1)
                            Else
                                Stop
                            End If
                        Case Else
                            Stop
                    End Select
                End If
                Dim methodInfo As TypeInfo = _semanticModel.GetTypeInfo(node.Expression)
                ' VB reads Prop() as the call of the getter, so a property that returns a delegate takes a second empty argument list to invoke it (with arguments they apply to the delegate)
                If methodInfo.Type?.Name = "Func" AndAlso node.ArgumentList.Arguments.Count = 0 AndAlso TypeOf _semanticModel.GetSymbolInfo(node.Expression).Symbol Is IPropertySymbol Then
                    Return Factory.InvocationExpression(invocationExpression.WithoutTrailingTrivia, Factory.ArgumentList()).WithTrailingTrivia(newTrailingTrivia)
                End If
                Return invocationExpression.WithTrailingTrivia(newTrailingTrivia)
            End Function

            ''' <summary>
            ''' random.NextBytes(span) fills the span in C#. VB turns the span into an array (a copy) to call NextBytes(Byte()), so the span would stay empty.
            ''' The method of the module that is written into the project fills the span itself.
            ''' </summary>
            Private Function TryCallFrameworkMethodWithSpan(node As CSS.InvocationExpressionSyntax, vbCall As VBS.InvocationExpressionSyntax) As VBS.ExpressionSyntax
                If vbCall Is Nothing OrElse Not _originalRequest.IsProjectConversion OrElse Not Me.IsRewriterOn(RewriterOptions.SpanShim) OrElse
                   Not Me.IsRewriterOn(RewriterOptions.SpanFrameworkCalls) OrElse node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim memberAccess As VBS.MemberAccessExpressionSyntax = TryCast(vbCall.Expression, VBS.MemberAccessExpressionSyntax)
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If memberAccess Is Nothing OrElse method Is Nothing OrElse method.IsStatic OrElse method.Name <> "NextBytes" OrElse method.Parameters.Length <> 1 OrElse
                   method.ContainingType.ToDisplayString() <> "System.Random" OrElse method.Parameters(0).Type.Name <> "Span" Then
                    Return Nothing
                End If
                Dim arguments As SeparatedSyntaxList(Of ArgumentSyntax) = vbCall.ArgumentList.Arguments.Insert(0, Factory.SimpleArgument(memberAccess.Expression.WithoutTrivia))
                Return Factory.InvocationExpression(Factory.ParseExpression("SpanCompatExtensions.NextBytes"), Factory.ArgumentList(arguments)).WithTriviaFrom(vbCall)
            End Function

            ''' <summary>
            ''' list.Count(predicate) is the Count extension method in C#, but VB binds list.Count to the property and then indexes it.
            ''' Calling the extension method as a static method avoids the property.
            ''' The same goes for an extension method that is called with type arguments, which VB only takes in the static call.
            ''' </summary>
            Private Function CallExtensionMethodHiddenByProperty(node As CSS.InvocationExpressionSyntax, vbExpression As ExpressionSyntax, argList As ArgumentListSyntax) As InvocationExpressionSyntax
                Dim memberAccess As MemberAccessExpressionSyntax = TryCast(vbExpression, MemberAccessExpressionSyntax)
                Dim csMemberAccess As CSS.MemberAccessExpressionSyntax = TryCast(node.Expression, CSS.MemberAccessExpressionSyntax)
                If memberAccess Is Nothing OrElse csMemberAccess Is Nothing OrElse node.ArgumentList.Arguments.Count = 0 Then
                    Return Nothing
                End If
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If method Is Nothing OrElse method.ReducedFrom Is Nothing Then
                    Return Nothing
                End If
                Dim receiverType As ITypeSymbol = _semanticModel.GetTypeInfo(csMemberAccess.Expression).Type
                If receiverType Is Nothing OrElse receiverType.IsErrorType Then
                    Return Nothing
                End If
                ' VB does not take the type arguments of an extension method the way C# does (n.GroupBy<A, B>(...)), the static call does
                Dim hasTypeArguments As Boolean = TypeOf csMemberAccess.Name Is CSS.GenericNameSyntax AndAlso TypeOf memberAccess.Name Is GenericNameSyntax
                If receiverType.TypeKind = TypeKind.Array AndAlso Not hasTypeArguments Then
                    Return Nothing
                End If
                Dim candidates As IEnumerable(Of ISymbol) = receiverType.GetMembers(method.Name)
                Dim baseType As INamedTypeSymbol = receiverType.BaseType
                While baseType IsNot Nothing
                    candidates = candidates.Concat(baseType.GetMembers(method.Name))
                    baseType = baseType.BaseType
                End While
                If receiverType.TypeKind = TypeKind.Interface Then
                    candidates = candidates.Concat(receiverType.AllInterfaces.SelectMany(Function(i As INamedTypeSymbol) i.GetMembers(method.Name)))
                End If
                If Not hasTypeArguments AndAlso Not candidates.Any(Function(m As ISymbol) m.Kind = SymbolKind.Property OrElse m.Kind = SymbolKind.Field OrElse
                                                                                                    (m.Kind = SymbolKind.Method AndAlso m.IsStatic AndAlso DirectCast(m, IMethodSymbol).Parameters.Length = node.ArgumentList.Arguments.Count)) Then
                    Return Nothing
                End If
                Dim staticContainer As String = method.ContainingType.ToDisplayString()
                ' the spans of the project are its own, and its extension module has the comparison
                If staticContainer = "System.MemoryExtensions" AndAlso method.Name = "Equals" AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim) Then
                    staticContainer = "SpanCompatExtensions"
                End If
                Dim staticName As ExpressionSyntax = Factory.ParseExpression($"{staticContainer}.{memberAccess.Name}")
                Dim arguments As SeparatedSyntaxList(Of ArgumentSyntax) = argList.Arguments.Insert(0, Factory.SimpleArgument(memberAccess.Expression.WithoutTrivia))
                Return Factory.InvocationExpression(staticName, Factory.ArgumentList(arguments))
            End Function

            Private Function IsNonEmptyStringConstant(expression As CSS.ExpressionSyntax) As Boolean
                Dim constantValue As [Optional](Of Object) = _semanticModel.GetConstantValue(expression)
                Dim text As String = TryCast(If(constantValue.HasValue, constantValue.Value, Nothing), String)
                Return Not String.IsNullOrEmpty(text)
            End Function

            Public Overrides Function VisitLiteralExpression(node As CSS.LiteralExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim converted As VB.VisualBasicSyntaxNode = Me.ConvertLiteralExpression(node)
                If node.IsKind(CS.SyntaxKind.NumericLiteralExpression) AndAlso TypeOf node.Token.Value Is Integer AndAlso TypeOf converted Is LiteralExpressionSyntax Then
                    ' an int constant that C# converts to uint or ulong stays that type, VB would widen the other operand to Long or Decimal
                    Dim convertedType As SpecialType = _semanticModel.GetTypeInfo(node).ConvertedType.SpecialType
                    If convertedType = SpecialType.System_UInt32 OrElse convertedType = SpecialType.System_UInt64 Then
                        converted = Factory.ParseExpression(converted.ToString().Trim() & If(convertedType = SpecialType.System_UInt32, "UI", "UL")).WithTriviaFrom(converted)
                    End If
                End If
                If node.IsKind(CS.SyntaxKind.CharacterLiteralExpression) AndAlso _originalRequest.IsProjectConversion AndAlso converted IsNot Nothing AndAlso Me.IsRewriterOn(RewriterOptions.ControlCharsAsChrW) Then
                    Dim controlChar As String = converted.ToString().Trim()
                    Dim prefix As String = "Microsoft.VisualBasic.ControlChars."
                    Dim codes As New Dictionary(Of String, Integer)(StringComparer.Ordinal) From {{"NullChar", 0}, {"Back", 8}, {"Tab", 9}, {"Lf", 10}, {"VerticalTab", 11}, {"FormFeed", 12}, {"Cr", 13}}
                    Dim code As Integer
                    If controlChar.StartsWith(prefix, StringComparison.Ordinal) AndAlso codes.TryGetValue(controlChar.Substring(prefix.Length), code) AndAlso
                       Not node.Ancestors().Any(Function(a As SyntaxNode) TypeOf a Is CSS.ParameterSyntax OrElse TypeOf a Is CSS.AttributeSyntax OrElse
                                                    (TypeOf a Is CSS.FieldDeclarationSyntax AndAlso DirectCast(a, CSS.FieldDeclarationSyntax).Modifiers.Any(CS.SyntaxKind.ConstKeyword)) OrElse
                                                    (TypeOf a Is CSS.LocalDeclarationStatementSyntax AndAlso DirectCast(a, CSS.LocalDeclarationStatementSyntax).IsConst)) Then
                        ' the Visual Basic runtime of a netstandard project is embedded without ControlChars
                        converted = Factory.ParseExpression($"ChrW({code})").WithTriviaFrom(converted)
                    End If
                End If
                Dim viaOperator As ExpressionSyntax = Me.NullThroughUserConversion(node)
                If viaOperator IsNot Nothing Then
                    Return viaOperator
                End If
                Return Me.WithNativeIntegerConversion(node, converted)
            End Function

            ''' <summary>
            ''' null that C# converts to a structure with an implicit operator (QName.Equals(null) takes the operator from string) is the result of the operator,
            ''' VB would make it the default value of the structure.
            ''' </summary>
            Private Function NullThroughUserConversion(node As CSS.LiteralExpressionSyntax) As ExpressionSyntax
                If Not node.IsKind(CS.SyntaxKind.NullLiteralExpression) OrElse Not Me.IsRewriterOn(RewriterOptions.NullThroughUserConversion) OrElse node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim conversion As CS.Conversion = CS.CSharpExtensions.GetConversion(_semanticModel, node)
                Dim method As IMethodSymbol = conversion.MethodSymbol
                Dim target As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                If Not conversion.IsUserDefined OrElse method Is Nothing OrElse method.Parameters.Length <> 1 OrElse target Is Nothing OrElse Not target.IsValueType OrElse
                   method.Parameters(0).Type.IsValueType OrElse target.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    Return Nothing
                End If
                Return Factory.ParseExpression($"{method.ContainingType.ConvertToType.WithoutTrivia}.{method.Name}(CType(Nothing, {method.Parameters(0).Type.ConvertToType.WithoutTrivia}))").WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' A Char is a number to C# wherever a number is expected (int i = c; c < 100), VB needs AscW for that
            ''' </summary>
            Private Function CharToNumber(csNode As CSS.ExpressionSyntax, vbExpression As ExpressionSyntax) As ExpressionSyntax
                If TypeOf csNode.Parent Is CSS.CastExpressionSyntax Then
                    Return Nothing
                End If
                Dim info As TypeInfo = _semanticModel.GetTypeInfo(csNode)
                If info.Type Is Nothing OrElse info.ConvertedType Is Nothing OrElse info.Type.SpecialType <> SpecialType.System_Char Then
                    Return Nothing
                End If
                Dim fromProject As SpecialType = SpecialType.None
                If info.ConvertedType.SpecialType = SpecialType.System_Char Then
                    ' the callee is in another file of the project, which the compilation of this file does not have
                    fromProject = Me.NumberTypeOfUnresolvedParameter(csNode)
                    If fromProject = SpecialType.None Then
                        Return Nothing
                    End If
                ElseIf info.ConvertedType.SpecialType < SpecialType.System_SByte OrElse info.ConvertedType.SpecialType > SpecialType.System_Double Then
                    Return Nothing
                End If
                Dim binary As CSS.BinaryExpressionSyntax = TryCast(csNode.Parent, CSS.BinaryExpressionSyntax)
                If binary IsNot Nothing Then
                    ' VB compares two Chars as they are
                    Dim other As CSS.ExpressionSyntax = If(binary.Left Is csNode, binary.Right, binary.Left)
                    If _semanticModel.GetTypeInfo(other).Type?.SpecialType = SpecialType.System_Char Then
                        Return Nothing
                    End If
                End If
                Dim constantChar As Object = _semanticModel.GetConstantValue(csNode).Value
                If TypeOf constantChar Is Char AndAlso AscW(CChar(constantChar)) < 32 AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.ControlCharsAsChrW) AndAlso fromProject = SpecialType.None Then
                    ' the number itself, it stays a constant and needs no ControlChars of the Visual Basic runtime
                    Return Factory.ParseExpression(AscW(CChar(constantChar)).ToString(Globalization.CultureInfo.InvariantCulture)).WithTriviaFrom(vbExpression)
                End If
                Dim number As ExpressionSyntax = FactoryAscW(vbExpression.WithoutTrivia)
                If fromProject <> SpecialType.None AndAlso Not _semanticModel.GetConstantValue(csNode).HasValue Then
                    Dim conversion As String = Nothing
                    Select Case fromProject
                        Case SpecialType.System_SByte : conversion = "CSByte"
                        Case SpecialType.System_Byte : conversion = "CByte"
                        Case SpecialType.System_Int16 : conversion = "CShort"
                        Case SpecialType.System_UInt16 : conversion = "CUShort"
                        Case SpecialType.System_UInt32 : conversion = "CUInt"
                        Case SpecialType.System_UInt64 : conversion = "CULng"
                    End Select
                    If conversion IsNot Nothing Then
                        number = Factory.ParseExpression($"{conversion}({number})")
                    End If
                End If
                Return number.WithTriviaFrom(vbExpression)
            End Function

            ''' <summary>
            ''' The number type a method of another file of the project takes where this Char is passed, found by the name and the number of arguments.
            ''' </summary>
            Private Function NumberTypeOfUnresolvedParameter(csNode As CSS.ExpressionSyntax) As SpecialType
                Dim argument As CSS.ArgumentSyntax = TryCast(csNode.Parent, CSS.ArgumentSyntax)
                Dim list As CSS.ArgumentListSyntax = TryCast(argument?.Parent, CSS.ArgumentListSyntax)
                If _originalRequest.DesignerWirings Is Nothing OrElse argument Is Nothing OrElse list Is Nothing OrElse argument.NameColon IsNot Nothing OrElse argument.RefKindKeyword.RawKind <> 0 Then
                    Return SpecialType.None
                End If
                Dim name As String = Nothing
                Dim symbol As SymbolInfo
                Dim invocation As CSS.InvocationExpressionSyntax = TryCast(list.Parent, CSS.InvocationExpressionSyntax)
                If invocation IsNot Nothing Then
                    symbol = _semanticModel.GetSymbolInfo(invocation)
                    Dim callee As CSS.ExpressionSyntax = invocation.Expression
                    If TypeOf callee Is CSS.MemberAccessExpressionSyntax Then
                        callee = DirectCast(callee, CSS.MemberAccessExpressionSyntax).Name
                    End If
                    name = TryCast(callee, CSS.SimpleNameSyntax)?.Identifier.ValueText
                Else
                    Dim creation As CSS.ObjectCreationExpressionSyntax = TryCast(list.Parent, CSS.ObjectCreationExpressionSyntax)
                    If creation Is Nothing Then
                        Return SpecialType.None
                    End If
                    symbol = _semanticModel.GetSymbolInfo(creation)
                    Dim typeName As CSS.TypeSyntax = creation.Type
                    If TypeOf typeName Is CSS.QualifiedNameSyntax Then
                        typeName = DirectCast(typeName, CSS.QualifiedNameSyntax).Right
                    End If
                    name = TryCast(typeName, CSS.SimpleNameSyntax)?.Identifier.ValueText
                End If
                If name Is Nothing OrElse symbol.Symbol IsNot Nothing OrElse Not symbol.CandidateSymbols.IsEmpty Then
                    Return SpecialType.None
                End If
                Return _originalRequest.DesignerWirings.ParameterNumberType(name, list.Arguments.Count, list.Arguments.IndexOf(argument))
            End Function

            Private Shared Function IsAscWCall(expression As ExpressionSyntax) As Boolean
                Dim invocation As InvocationExpressionSyntax = TryCast(expression, InvocationExpressionSyntax)
                Return invocation IsNot Nothing AndAlso TypeOf invocation.Expression Is IdentifierNameSyntax AndAlso DirectCast(invocation.Expression, IdentifierNameSyntax).Identifier.ValueText = "AscW"
            End Function

            ''' <summary>
            ''' IntPtr and UIntPtr convert to and from the other numbers only explicitly in VB
            ''' </summary>
            Friend Function WithNativeIntegerConversion(csNode As CSS.ExpressionSyntax, vbNode As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
                Dim vbExpression As ExpressionSyntax = TryCast(vbNode, ExpressionSyntax)
                If vbExpression Is Nothing OrElse csNode.Parent Is Nothing Then
                    Return vbNode
                End If
                Dim charAsNumber As ExpressionSyntax = Me.CharToNumber(csNode, vbExpression)
                If charAsNumber IsNot Nothing Then
                    Return charAsNumber
                End If
                Dim info As TypeInfo = _semanticModel.GetTypeInfo(csNode)
                If info.Type Is Nothing OrElse info.ConvertedType Is Nothing OrElse info.Type.IsErrorType OrElse info.ConvertedType.IsErrorType OrElse SymbolEqualityComparer.Default.Equals(info.Type, info.ConvertedType) Then
                    Return vbNode
                End If
                If info.Type.SpecialType = SpecialType.System_Object AndAlso info.ConvertedType.IsValueType AndAlso Me.IsRewriterOn(RewriterOptions.ObjectToUserConversion) Then
                    ' VB takes the conversion of an Object to a structure as a cast, C# uses the operator that the structure has for it
                    Dim conversion As CS.Conversion = CS.CSharpExtensions.GetConversion(_semanticModel, csNode)
                    If conversion.IsUserDefined AndAlso conversion.IsImplicit AndAlso conversion.MethodSymbol IsNot Nothing Then
                        Return Factory.ParseExpression($"{conversion.MethodSymbol.ContainingType.ConvertToType().ToString().Trim()}.{conversion.MethodSymbol.Name}({vbExpression.WithoutTrivia})").WithTriviaFrom(vbExpression)
                    End If
                End If
                Dim fromNative As Boolean = TypeOf info.Type Is INamedTypeSymbol AndAlso DirectCast(info.Type, INamedTypeSymbol).IsNativeIntegerType
                Dim toNative As Boolean = TypeOf info.ConvertedType Is INamedTypeSymbol AndAlso DirectCast(info.ConvertedType, INamedTypeSymbol).IsNativeIntegerType
                If (fromNative Xor toNative) AndAlso info.ConvertedType.SpecialType <> SpecialType.System_Object Then
                    Dim targetName As String = If(toNative, If(info.ConvertedType.SpecialType = SpecialType.System_UIntPtr, "UIntPtr", "IntPtr"), info.ConvertedType.ToString)
                    Return Factory.CTypeExpression(vbExpression.WithoutTrivia, If(toNative, Factory.ParseTypeName(targetName), If(info.ConvertedType.SpecialType <> SpecialType.None, Factory.ParseTypeName(info.ConvertedType.Name), info.ConvertedType.ConvertToType()))).WithTriviaFrom(vbExpression)
                End If
                Return vbNode
            End Function

            Private Function ConvertLiteralExpression(node As CSS.LiteralExpressionSyntax) As VB.VisualBasicSyntaxNode
                If node.IsKind(CS.SyntaxKind.Utf8StringLiteralExpression) Then
                    ' "text"u8 is a span of bytes, the encoder gives the same bytes
                    Dim utf8Text As String = node.Token.ValueText.Replace(Quote, DoubleQuote, StringComparison.Ordinal)
                    Return Factory.ParseExpression($"System.Text.Encoding.UTF8.GetBytes({Quote}{utf8Text}{Quote})").WithConvertedTriviaFrom(node.Token)
                End If
                ' now this looks somehow like a hack... is there a better way?
                If node.IsKind(CS.SyntaxKind.StringLiteralExpression) Then
                    ' C# 11 raw string literals ("""text""") have no escapes at all, so the value only needs its quotes doubled.
                    If node.Token.IsKind(CS.SyntaxKind.SingleLineRawStringLiteralToken) OrElse node.Token.IsKind(CS.SyntaxKind.MultiLineRawStringLiteralToken) Then
                        Dim rawText As String = node.Token.ValueText.
                                                    Replace(Quote, DoubleQuote, StringComparison.Ordinal).
                                                    Replace(UnicodeOpenQuote, UnicodeDoubleOpenQuote, StringComparison.Ordinal).
                                                    Replace(UnicodeCloseQuote, UnicodeDoubleCloseQuote, StringComparison.Ordinal).
                                                    NormalizeLineEndings
                        Return Factory.StringLiteralExpression(Factory.StringLiteralToken(text:=$"{Quote}{rawText}{Quote}", value:=rawText)).WithConvertedTriviaFrom(node.Token)
                    End If
                    ' @"" have no escapes except quotes (ASCII and Unicode)
                    If node.Token.Text.StartsWith("@", StringComparison.Ordinal) Then
                        Return Factory.StringLiteralExpression(
                                                    token:=Factory.StringLiteralToken(
                                                    text:=node.Token.Text.
                                                        Substring(startIndex:=1).
                                                        Replace(UnicodeOpenQuote, UnicodeDoubleOpenQuote, StringComparison.Ordinal).
                                                        Replace(UnicodeCloseQuote, UnicodeDoubleCloseQuote, StringComparison.Ordinal).
                                                        NormalizeLineEndings,
                                                    value:=node.Token.ValueText.
                                                        Replace(Quote, DoubleQuote, StringComparison.Ordinal).
                                                        Replace(UnicodeOpenQuote, UnicodeDoubleOpenQuote, StringComparison.Ordinal).
                                                        Replace(UnicodeCloseQuote, UnicodeDoubleCloseQuote, StringComparison.Ordinal).NormalizeLineEndings)
                                                                ).WithConvertedTriviaFrom(node.Token)
                    End If
                    If DirectCast(node.Token.Value, String) <> node.Token.ValueText Then
                        Return Factory.InterpolatedStringExpression(
                                            Factory.InterpolatedStringText(node.Token.WithoutTrivia.ConvertToInterpolatedStringTextToken)
                                                                      )
                    End If
                    Return GetLiteralExpression(node.Token.Value, node.Token, Me).WithConvertedTriviaFrom(node.Token)
                End If

                If node.IsKind(CS.SyntaxKind.DefaultLiteralExpression) Then
                    Select Case node.Parent.RawKind
                        Case CS.SyntaxKind.ReturnStatement
                            Dim parentMethod As CSS.MethodDeclarationSyntax = node.Parent.GetAncestor(Of CSS.MethodDeclarationSyntax)
                            If parentMethod IsNot Nothing Then
                                Return Factory.CTypeExpression(
                                                    NothingExpression,
                                                    CType(parentMethod.ReturnType.Accept(Me), TypeSyntax)
                                                    )
                            End If
                        Case CS.SyntaxKind.EqualsValueClause
                            Dim localDecStmt As CSS.LocalDeclarationStatementSyntax = node.Parent.GetAncestor(Of CSS.LocalDeclarationStatementSyntax)
                            If localDecStmt IsNot Nothing Then
                                If localDecStmt.Declaration.Type IsNot Nothing Then
                                    Return Factory.CTypeExpression(
                                                        NothingExpression,
                                                        CType(localDecStmt.Declaration.Type.Accept(Me).WithoutLeadingTrivia, TypeSyntax)
                                                        )
                                End If
                            End If
                            Dim varDeclaration As CSS.VariableDeclarationSyntax = node.Parent.GetAncestor(Of CSS.VariableDeclarationSyntax)
                            If varDeclaration IsNot Nothing Then
                                If varDeclaration.Type IsNot Nothing Then
                                    Return Factory.CTypeExpression(
                                                        NothingExpression,
                                                        CType(varDeclaration.Type.Accept(Me), TypeSyntax)
                                                        )
                                End If
                            ElseIf node.Parent.Parent.RawKind = CS.SyntaxKind.Parameter Then
                                Dim parameter As CSS.ParameterSyntax = CType(node.Parent.Parent, CSS.ParameterSyntax)
                                If parameter.Type IsNot Nothing Then
                                    Return Factory.CTypeExpression(
                                                        NothingExpression,
                                                        CType(parameter.Type.Accept(Me), TypeSyntax)
                                                        )
                                End If
                            Else
                                Stop
                            End If
                        Case CS.SyntaxKind.SimpleAssignmentExpression
                            Dim leftTypeInfo As TypeInfo = _semanticModel.GetTypeInfo(DirectCast(node.Parent, CSS.AssignmentExpressionSyntax).Left)
                            If leftTypeInfo.Type Is Nothing OrElse leftTypeInfo.Type.IsErrorType Then
                                Return NothingExpression
                            End If
                            If leftTypeInfo.Type?.IsTupleType Then
                                Return Factory.CTypeExpression(
                                    NothingExpression,
                                    Factory.ParseTypeName($"({String.Join(", ", leftTypeInfo.Type.ToString.ConvertTypeTupleToTypeStrings(True))})"))
                            Else
                                Return If(leftTypeInfo.Type.Name Is "", NothingExpression, CType(Factory.CTypeExpression(NothingExpression, leftTypeInfo.Type.ConvertToType.WithoutTrivia), ExpressionSyntax))
                            End If
                        Case CS.SyntaxKind.ConditionalExpression
                            Dim leftNodeTypeInfo As TypeInfo = _semanticModel.GetTypeInfo(DirectCast(node.Parent, CSS.ConditionalExpressionSyntax).WhenTrue)
                            If leftNodeTypeInfo.Type Is Nothing OrElse leftNodeTypeInfo.Type.IsErrorType Then
                                Return NothingExpression
                            End If
                            Dim type As TypeSyntax = If(leftNodeTypeInfo.Type.IsTupleType, leftNodeTypeInfo.Type.ToString.ConvertCsStringToName, If(TypeOf leftNodeTypeInfo.Type Is INamedTypeSymbol AndAlso (leftNodeTypeInfo.Type.ContainingType IsNot Nothing OrElse DirectCast(leftNodeTypeInfo.Type, INamedTypeSymbol).IsGenericType), leftNodeTypeInfo.Type.ConvertToType.WithoutTrivia, ConvertToType(leftNodeTypeInfo.Type.Name)))
                            Return Factory.CTypeExpression(
                                                      NothingExpression,
                                                      type
                                                      )
                        Case CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression
                            ' default takes the type of the other operand
                            Dim comparedType As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                            If comparedType IsNot Nothing AndAlso Not comparedType.IsErrorType AndAlso Not comparedType.IsTupleType AndAlso comparedType.SpecialType <> SpecialType.System_Object Then
                                Return Factory.CTypeExpression(NothingExpression, ConvertToType(comparedType))
                            End If
                            Return Factory.CTypeExpression(
                                                      NothingExpression,
                                                      Factory.PredefinedType(BooleanKeyword)
                                                      )
                        Case CS.SyntaxKind.Argument, CS.SyntaxKind.SimpleLambdaExpression
                            Return NothingExpression
                        Case CS.SyntaxKind.ArrowExpressionClause, CS.SyntaxKind.CoalesceExpression, CS.SyntaxKind.ParenthesizedLambdaExpression, CS.SyntaxKind.SwitchExpressionArm
                            ' TODO Handle better
                            Return NothingExpression
                        Case CS.SyntaxKind.SuppressNullableWarningExpression
                            ' TODO Handle better
                            Return NothingExpression
                        Case CS.SyntaxKind.ArrayInitializerExpression
                            Return NothingExpression
                        Case CS.SyntaxKind.CastExpression
                            Return NothingExpression
                        Case Else
                            Stop
                    End Select
                    ' TODO Handle better
                    Return NothingExpression
                End If

                If node.IsKind(CS.SyntaxKind.CharacterLiteralExpression) Then
                    If node.Token.Text.RemoveAll("'").Length <= 2 Then
                        Return GetLiteralExpression(node.Token.Value, node.Token, Me).WithConvertedTriviaFrom(node.Token)
                    End If
                End If
                If node.Token.ValueText.Contains("\"c, StringComparison.Ordinal) Then
                    Stop
                End If

                Return GetLiteralExpression(node.Token.Value, node.Token, Me).WithConvertedTriviaFrom(node.Token)
            End Function

            Public Overrides Function VisitMemberAccessExpression(node As CSS.MemberAccessExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim qualifiedStatic As VB.VisualBasicSyntaxNode = Nothing
                If Me.TryQualifyInterfaceStatic(node, qualifiedStatic) Then
                    Return qualifiedStatic
                End If
                Return Me.WrapVolatileRead(node, Me.WithNativeIntegerConversion(node, Me.ConvertMemberAccessAsValue(node)))
            End Function

            Private Shared Function IsMethodGroupSymbol(info As SymbolInfo) As Boolean
                Return TypeOf info.Symbol Is IMethodSymbol OrElse (info.Symbol Is Nothing AndAlso info.CandidateSymbols.Length > 0 AndAlso info.CandidateSymbols.All(Function(c As ISymbol) TypeOf c Is IMethodSymbol))
            End Function

            ''' <summary>The type of an element of a tuple that is assigned to, for the temporary that holds the right side.</summary>
            Private Function TupleElementTypeText(expression As CSS.ExpressionSyntax) As String
                Dim elementType As ITypeSymbol = _semanticModel.GetTypeInfo(expression).Type
                If elementType Is Nothing OrElse elementType.IsErrorType Then
                    Return "Object"
                End If
                Return elementType.ConvertToType.ToString
            End Function

            Private Function ConvertMemberAccessAsValue(node As CSS.MemberAccessExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim converted As VB.VisualBasicSyntaxNode = Me.ConvertMemberAccessExpression(node)
                ' var f = Console.ReadLine; is a method group, which VB only converts to a delegate with AddressOf
                Dim assignedMethodGroup As Boolean = TypeOf node.Parent Is CSS.AssignmentExpressionSyntax AndAlso DirectCast(node.Parent, CSS.AssignmentExpressionSyntax).Right Is node
                ' obj.Method given as an argument, returned or otherwise used where a delegate is expected is a method group too
                Dim usedType As ITypeSymbol = _semanticModel.GetTypeInfo(node).ConvertedType
                ' when the overloads can't be resolved (a missing reference elsewhere in the call), the type is unknown, but a method that is an argument is still a method group
                Dim convertedToDelegate As Boolean = usedType Is Nothing OrElse usedType.TypeKind = TypeKind.Delegate OrElse usedType.TypeKind = TypeKind.Error
                Dim usedAsDelegate As Boolean = convertedToDelegate AndAlso (TypeOf node.Parent Is CSS.ArgumentSyntax OrElse TypeOf node.Parent Is CSS.ReturnStatementSyntax OrElse
                                                                              TypeOf node.Parent Is CSS.ArrowExpressionClauseSyntax OrElse TypeOf node.Parent Is CSS.ConditionalExpressionSyntax)
                ' an element of a tuple that is given where a tuple of delegates is expected is converted to its delegate
                If Not usedAsDelegate AndAlso TypeOf node.Parent Is CSS.ArgumentSyntax AndAlso TypeOf node.Parent.Parent Is CSS.TupleExpressionSyntax AndAlso IsMethodGroupSymbol(_semanticModel.GetSymbolInfo(node)) Then
                    usedAsDelegate = True
                End If
                ' x => x.Method: the body of a lambda that returns a delegate
                Dim isLambdaBody As Boolean = convertedToDelegate AndAlso usedType IsNot Nothing AndAlso usedType.TypeKind = TypeKind.Delegate AndAlso TypeOf node.Parent Is CSS.AnonymousFunctionExpressionSyntax AndAlso DirectCast(node.Parent, CSS.AnonymousFunctionExpressionSyntax).Body Is node
                If isLambdaBody AndAlso TypeOf converted Is ExpressionSyntax AndAlso IsMethodGroupSymbol(_semanticModel.GetSymbolInfo(node)) Then
                    Return Factory.ParseExpression($"New {usedType.ConvertToType.WithoutTrivia}(AddressOf {DirectCast(converted, ExpressionSyntax).WithoutTrivia})").WithConvertedTriviaFrom(node)
                End If
                If (TypeOf node.Parent Is CSS.EqualsValueClauseSyntax OrElse assignedMethodGroup OrElse usedAsDelegate) AndAlso TypeOf converted Is ExpressionSyntax AndAlso
                   IsMethodGroupSymbol(_semanticModel.GetSymbolInfo(node)) Then
                    Dim addressOfMethod As ExpressionSyntax = Factory.AddressOfExpression(DirectCast(converted, ExpressionSyntax).WithoutTrivia).WithConvertedTriviaFrom(node)
                    ' overloads that take delegates of other kinds (a Comparison and a comparer with in parameters) are both fine to VB, the delegate that C# chose is named
                    Dim argumentOf As CSS.ArgumentSyntax = TryCast(node.Parent, CSS.ArgumentSyntax)
                    Dim calledOverload As IMethodSymbol = If(TypeOf argumentOf?.Parent?.Parent Is CSS.InvocationExpressionSyntax, TryCast(_semanticModel.GetSymbolInfo(argumentOf.Parent.Parent).Symbol, IMethodSymbol), Nothing)
                    ' a generic method can't work out its type arguments from the address of a method
                    Dim inferredFromGroup As Boolean = calledOverload IsNot Nothing AndAlso calledOverload.IsGenericMethod AndAlso calledOverload.ContainingNamespace IsNot Nothing AndAlso Not calledOverload.ContainingNamespace.ToDisplayString().StartsWith("System", StringComparison.Ordinal) AndAlso usedType IsNot Nothing AndAlso usedType.TypeKind = TypeKind.Delegate AndAlso
                                                       calledOverload.OriginalDefinition.Parameters.Any(Function(p As IParameterSymbol) p.Type.TypeKind = TypeKind.Delegate AndAlso DirectCast(p.Type, INamedTypeSymbol).TypeArguments.Any(Function(ta As ITypeSymbol) ta.TypeKind = TypeKind.TypeParameter))
                    If inferredFromGroup OrElse (calledOverload IsNot Nothing AndAlso usedType IsNot Nothing AndAlso usedType.TypeKind = TypeKind.Delegate AndAlso usedType.ContainingNamespace IsNot Nothing AndAlso Not usedType.ContainingNamespace.ToDisplayString().StartsWith("System", StringComparison.Ordinal) AndAlso calledOverload.ContainingType IsNot Nothing AndAlso
                       calledOverload.ContainingType.GetMembers(calledOverload.Name).OfType(Of IMethodSymbol).Count(Function(o As IMethodSymbol) o.Parameters.Length = calledOverload.Parameters.Length AndAlso o.Parameters.Any(Function(p As IParameterSymbol) p.Type.TypeKind = TypeKind.Delegate)) > 1) Then
                        Return Factory.ParseExpression($"New {usedType.ConvertToType.WithoutTrivia}(AddressOf {DirectCast(converted, ExpressionSyntax).WithoutTrivia})").WithConvertedTriviaFrom(node)
                    End If
                    Return addressOfMethod
                End If
                Return converted
            End Function

            Private Function ConvertMemberAccessExpression(node As CSS.MemberAccessExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim groupIdentifier As CSS.IdentifierNameSyntax = TryCast(node.Expression, CSS.IdentifierNameSyntax)
                If groupIdentifier IsNot Nothing AndAlso node.Name.Identifier.ValueText = "Key" AndAlso _groupContinuationNames.Contains(groupIdentifier.Identifier.ValueText) AndAlso _semanticModel.GetSymbolInfo(groupIdentifier).Symbol?.Kind = SymbolKind.RangeVariable Then
                    Return Factory.IdentifierName("Key").WithConvertedTriviaFrom(node)
                End If
                ' T.Zero on a static abstract interface member has no VB form
                Dim accessedSymbol As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                If accessedSymbol IsNot Nothing AndAlso accessedSymbol.IsStatic AndAlso accessedSymbol.ContainingType?.TypeKind = TypeKind.Interface AndAlso (accessedSymbol.IsAbstract OrElse accessedSymbol.IsVirtual) Then
                    Dim staticInterfaceStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    staticInterfaceStatement.AddMarker(FlagUnsupportedStatements(staticInterfaceStatement, "Access to a static abstract interface member", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                    Return Factory.IdentifierName(node.Name.Identifier.ValueText)
                End If
                If node.IsKind(CS.SyntaxKind.PointerMemberAccessExpression) Then
                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, $"Pointer Member Access Expressions", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                End If

                Dim expression As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)

                Dim expressionTrailingTrivia As SyntaxTriviaList = expression.GetTrailingTrivia
                If TypeOf expression Is NewExpressionSyntax AndAlso TypeOf expression IsNot ArrayCreationExpressionSyntax Then
                    Dim expressionWithTrivia As ExpressionSyntax = CType(node.Expression.Accept(Me), ExpressionSyntax)
                    Dim newName As SimpleNameSyntax = CType(node.Name.Accept(Me), SimpleNameSyntax)
                    ' a comment between the creation and the next call is above the statement, where it is kept
                    If Me.TryMoveCommentsAboveStatement(node, node.Expression.GetTrailingTrivia.ConvertTriviaList(), node.OperatorToken.LeadingTrivia.ConvertTriviaList(), node.OperatorToken.TrailingTrivia.ConvertTriviaList(), node.Name.GetLeadingTrivia.ConvertTriviaList()) Then
                        expressionWithTrivia = expressionWithTrivia.WithoutTrailingTrivia
                        newName = newName.WithoutLeadingTrivia
                    End If
                    Return Me.WrapTypedNameIfNecessary(Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression,
                                                                                        expressionWithTrivia.AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False),
                                                                                        DotToken,
                                                                                        newName
                                                                                        ),
                                                       node).WithConvertedTriviaFrom(node)
                ElseIf TypeOf expression Is CollectionInitializerSyntax Then
                    Dim uniqueName As String = Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers)
                    Dim uniqueIdentifier As IdentifierNameSyntax = Factory.IdentifierName(Factory.Identifier(uniqueName))
                    Dim initializer As EqualsValueSyntax = Factory.EqualsValue(expression)
                    Dim dimStatement As LocalDeclarationStatementSyntax =
                            FactoryDimStatement(uniqueName, asClause:=Nothing, initializer).WithLeadingTrivia(expression.GetLeadingTrivia).WithTrailingEol
                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    stmtWithIssues.AddMarker(dimStatement, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    expression = uniqueIdentifier.WithTriviaFrom(expression)
                End If

                Dim needOperatorEol As Boolean = False
                Dim newNameLeadingTrivia As New SyntaxTriviaList
                Dim operatorTrailingTrivia As New SyntaxTriviaList
                Dim oldNameLeadingTrivia As SyntaxTriviaList = node.Name.GetLeadingTrivia.ConvertTriviaList()
                ' Inside parentheses a line cannot begin with the dot of the next call, and a comment line cannot be between the calls,
                ' so the calls are on one line and the comments are above the statement
                Dim csTrailingTrivia As SyntaxTriviaList = node.Expression.GetTrailingTrivia.ConvertTriviaList()
                Dim commentCount As Integer = 0
                For Each list As SyntaxTriviaList In {csTrailingTrivia, node.OperatorToken.LeadingTrivia.ConvertTriviaList(), node.OperatorToken.TrailingTrivia.ConvertTriviaList(), oldNameLeadingTrivia}
                    For Each t As SyntaxTrivia In list
                        If t.IsKind(VB.SyntaxKind.CommentTrivia) Then
                            commentCount += 1
                        End If
                    Next
                Next
                ' a second comment line cannot follow the first between the calls either
                Dim commentsMoved As Boolean = (IsInsideParentheses(node) OrElse commentCount > 1) AndAlso Me.TryMoveCommentsAboveStatement(node, csTrailingTrivia, node.OperatorToken.LeadingTrivia.ConvertTriviaList(), node.OperatorToken.TrailingTrivia.ConvertTriviaList(), oldNameLeadingTrivia)
                If commentsMoved Then
                    expression = expression.WithoutTrailingTrivia
                    expressionTrailingTrivia = New SyntaxTriviaList
                    oldNameLeadingTrivia = New SyntaxTriviaList
                End If
                If commentsMoved Then
                    ' nothing between the calls
                ElseIf oldNameLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    Dim initialTrailingTrivia As SyntaxTriviaList = node.OperatorToken.TrailingTrivia.ConvertTriviaList()

                    For Each t As SyntaxTrivia In initialTrailingTrivia
                        Select Case t.RawKind
                            Case VB.SyntaxKind.WhitespaceTrivia
                                operatorTrailingTrivia = operatorTrailingTrivia.Add(t)
                            Case VB.SyntaxKind.EndOfLineTrivia
                                needOperatorEol = True
                            Case Else
                                Stop
                        End Select
                    Next
                    For Each e As IndexClass(Of SyntaxTrivia) In oldNameLeadingTrivia.WithIndex
                        Dim t As SyntaxTrivia = e.Value
                        Select Case t.RawKind
                            Case VB.SyntaxKind.WhitespaceTrivia
                                newNameLeadingTrivia = newNameLeadingTrivia.Add(t)
                            Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                                operatorTrailingTrivia = operatorTrailingTrivia.Add(t)
                            Case VB.SyntaxKind.EndOfLineTrivia
                                ' Ignore
                            Case Else
                                Stop
                        End Select
                    Next
                Else
                    operatorTrailingTrivia = node.Name.GetLeadingTrivia.ConvertTriviaList()
                End If
                If needOperatorEol Then
                    operatorTrailingTrivia = operatorTrailingTrivia.Add(VbEolTrivia)
                End If
                Dim operatorToken As SyntaxToken = DotToken.With(If(commentsMoved, New SyntaxTriviaList, node.OperatorToken.LeadingTrivia.ConvertTriviaList()), operatorTrailingTrivia)
                Dim name As SimpleNameSyntax = DirectCast(node.Name.Accept(Me).With(newNameLeadingTrivia, node.Name.GetTrailingTrivia.ConvertTriviaList()), SimpleNameSyntax)
                Dim keywordKind As VB.SyntaxKind = VB.SyntaxFacts.GetKeywordKind(name.Identifier.ValueText)
                If VB.SyntaxFacts.IsKeywordKind(keywordKind) Then
                    Dim nameSyntax As IdentifierNameSyntax = Factory.IdentifierName($"[{name.Identifier.ValueText}]")
                    name = name.WithIdentifier(nameSyntax.Identifier)
                End If
                operatorTrailingTrivia = New SyntaxTriviaList

                If expressionTrailingTrivia.LastOrDefault.IsKind(VB.SyntaxKind.EndOfLineTrivia) AndAlso Not expressionTrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                    expressionTrailingTrivia = expressionTrailingTrivia.InsertRange(expressionTrailingTrivia.Count - 1, SpaceLineContinue)
                    expression = expression.WithTrailingTrivia(expressionTrailingTrivia)
                    operatorToken = operatorToken.AdjustTokenLeadingTrivia()
                ElseIf expression.GetLastToken.ContainsEolTrivia Then
                    Dim foundEol As Boolean = False
                    foundEol = RestructureMemberAccessExpressionTrivia(node,
                                                                       Factory.TriviaList(expressionTrailingTrivia),
                                                                       foundEol,
                                                                       operatorTrailingTrivia)
                    foundEol = RestructureMemberAccessExpressionTrivia(node,
                                                                       operatorToken.LeadingTrivia,
                                                                       foundEol,
                                                                       operatorTrailingTrivia)

                    If foundEol Then
                        operatorTrailingTrivia = operatorTrailingTrivia.Add(VbEolTrivia)
                    End If
                    expression = expression.WithoutTrailingTrivia
                    operatorToken = operatorToken.WithoutTrivia.WithTrailingTrivia(operatorTrailingTrivia)
                    name = name.WithLeadingTrivia(SpaceTrivia)
                End If
                ' 5.Times() reads as a line label or a floating point number in VB
                If expression.IsKind(VB.SyntaxKind.NumericLiteralExpression) Then
                    expression = Factory.ParenthesizedExpression(expression.WithoutTrivia).WithTriviaFrom(expression)
                End If
                Dim expressionName As MemberAccessExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, expression, operatorToken, name)
                Return expressionName.WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' A comment before the operator, or a comment on a line of its own after it, cannot be kept in a Visual Basic expression;
            ''' one after the operator, on the same line, can.
            ''' </summary>
            Private Shared Function CommentsBreakTheExpression(leftTrailing As SyntaxTriviaList, operatorLeading As SyntaxTriviaList, operatorTrailing As SyntaxTriviaList, rightLeading As SyntaxTriviaList) As Boolean
                If leftTrailing.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia)) OrElse operatorLeading.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia)) Then
                    Return True
                End If
                Dim seenEol As Boolean = False
                For Each t As SyntaxTrivia In operatorTrailing.Concat(rightLeading)
                    If t.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                        seenEol = True
                    ElseIf t.IsKind(VB.SyntaxKind.CommentTrivia) AndAlso seenEol Then
                        Return True
                    End If
                Next
                Return False
            End Function

            Private Shared Function IsInsideParentheses(node As CS.CSharpSyntaxNode) As Boolean
                Dim parent As SyntaxNode = node.Parent
                While parent IsNot Nothing AndAlso Not TypeOf parent Is CSS.StatementSyntax AndAlso Not TypeOf parent Is CSS.MemberDeclarationSyntax
                    If TypeOf parent Is CSS.ArgumentListSyntax OrElse TypeOf parent Is CSS.BracketedArgumentListSyntax OrElse TypeOf parent Is CSS.ParenthesizedExpressionSyntax OrElse TypeOf parent Is CSS.TupleExpressionSyntax Then
                        Return True
                    End If
                    parent = parent.Parent
                End While
                Return False
            End Function

            ''' <summary>
            ''' Visual Basic does not keep a comment line in the middle of an expression of several lines, so the comments of the trivia
            ''' are written above the statement. False, and nothing moved, when there are no comments, or there are directives with them.
            ''' </summary>
            Private Function TryMoveCommentsAboveStatement(node As CS.CSharpSyntaxNode, ParamArray trivia As SyntaxTriviaList()) As Boolean
                Dim comments As New List(Of SyntaxTrivia)
                For Each list As SyntaxTriviaList In trivia
                    For Each t As SyntaxTrivia In list
                        If t.IsDirective Then
                            Return False
                        End If
                        If t.IsKind(VB.SyntaxKind.CommentTrivia) Then
                            comments.Add(t)
                        End If
                    Next
                Next
                If comments.Count = 0 Then
                    Return False
                End If
                Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node, reportErrors:=False)
                If stmtWithIssues Is Nothing Then
                    Return False
                End If
                ' each comment is a line of its own, which has the indentation of the statement
                For Each comment As SyntaxTrivia In comments
                    stmtWithIssues.AddMarker(Factory.EmptyStatement.WithLeadingTrivia(comment).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                Next
                Return True
            End Function

            Public Overrides Function VisitMemberBindingExpression(node As CSS.MemberBindingExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim name As SimpleNameSyntax = DirectCast(node.Name.Accept(Me), SimpleNameSyntax)
                Return Factory.SimpleMemberAccessExpression(name:=name)
            End Function

            Public Overrides Function VisitObjectCreationExpression(node As CSS.ObjectCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim creation As VB.VisualBasicSyntaxNode = Me.ConvertObjectCreation(node)
                Dim constructor As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If constructor IsNot Nothing AndAlso node.Initializer Is Nothing AndAlso constructor.Parameters.Length = 0 AndAlso constructor.ContainingType.TypeKind = TypeKind.Struct AndAlso TypeOf creation Is ExpressionSyntax AndAlso
                   constructor.DeclaringSyntaxReferences.Any(Function(r As SyntaxReference) TypeOf r.GetSyntax() Is CSS.ConstructorDeclarationSyntax AndAlso IsParameterlessStructInitializer(DirectCast(r.GetSyntax(), CSS.ConstructorDeclarationSyntax))) Then
                    ' the constructor of a structure without parameters is a function of the structure
                    Dim created As ExpressionSyntax = DirectCast(creation, ExpressionSyntax)
                    Return Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(Factory.ParenthesizedExpression(created.WithoutTrivia), Factory.IdentifierName(If(_originalRequest.DesignerWirings IsNot Nothing AndAlso TypeOf constructor.ContainingType.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() Is CSS.StructDeclarationSyntax, DesignerWirings.InitializerFunctionName(DirectCast(constructor.ContainingType.DeclaringSyntaxReferences.First().GetSyntax(), CSS.StructDeclarationSyntax)), ParameterlessStructInitializerName(constructor.ContainingType)))),
                                                        Factory.ArgumentList()).WithTriviaFrom(created)
                End If
                ' the structure is in another file of the project
                If constructor Is Nothing AndAlso node.Initializer Is Nothing AndAlso (node.ArgumentList Is Nothing OrElse node.ArgumentList.Arguments.Count = 0) AndAlso
                   _originalRequest.DesignerWirings IsNot Nothing AndAlso TypeOf creation Is ExpressionSyntax Then
                    Dim functionName As String = _originalRequest.DesignerWirings.StructInitializerName(node.Type, node)
                    If functionName IsNot Nothing Then
                        Dim created As ExpressionSyntax = DirectCast(creation, ExpressionSyntax)
                        Return Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(Factory.ParenthesizedExpression(created.WithoutTrivia), Factory.IdentifierName(functionName)),
                                                            Factory.ArgumentList()).WithTriviaFrom(created)
                    End If
                End If
                Return creation
            End Function

            Private Function ConvertObjectCreation(node As CSS.ObjectCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim type1 As TypeSyntax = GetTypeSyntaxFromPossibleAddressOf(node.Type.Accept(Me))
                ' the type of a New can't be broken over lines in VB
                type1 = type1.ReplaceTrivia(type1.DescendantTrivia().Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)), Function(t As SyntaxTrivia, __ As SyntaxTrivia) SpaceTrivia)

                Dim createdType As INamedTypeSymbol = TryCast(_semanticModel.GetTypeInfo(node).Type, INamedTypeSymbol)
                If createdType IsNot Nothing AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso
                   createdType.OriginalDefinition.ToString().Equals("System.Buffers.SpanAction<T, TArg>", StringComparison.Ordinal) Then
                    ' the delegate of the framework takes the span of the framework, the span file has its own
                    type1 = Factory.ParseTypeName($"SpanCompatAction(Of {createdType.TypeArguments(0).ConvertToType}, {createdType.TypeArguments(1).ConvertToType})").WithTriviaFrom(type1)
                End If
                Dim argumentList As ArgumentListSyntax = DirectCast(node.ArgumentList?.Accept(Me), ArgumentListSyntax)
                If argumentList IsNot Nothing Then
                    If type1.ToString.EndsWith("EventHandler", StringComparison.Ordinal) AndAlso
                        argumentList.Arguments.Count = 1 AndAlso Not DirectCast(argumentList.Arguments(0), SimpleArgumentSyntax).Expression.IsKind(VB.SyntaxKind.AddressOfExpression) Then
                        argumentList = Factory.ArgumentList(Factory.SingletonSeparatedList(Of ArgumentSyntax)(Factory.SimpleArgument(Factory.AddressOfExpression(DirectCast(argumentList.Arguments(0), SimpleArgumentSyntax).Expression))))
                    End If
                    type1 = type1.WithTrailingTrivia(SpaceTrivia)
                End If
                If node.Initializer IsNot Nothing AndAlso node.Initializer.IsKind(CS.SyntaxKind.ObjectInitializerExpression) AndAlso (HasNestedInitializer(node.Initializer) OrElse Me.NeedsIndexerExpansion(node)) Then
                    Dim expanded As ExpressionSyntax = Me.TryExpandNestedInitializers(node, type1, argumentList)
                    If expanded IsNot Nothing Then
                        Return expanded.WithConvertedTriviaFrom(node)
                    End If
                End If
                ' an empty initializer adds nothing, and From {} is not valid for a type that is not a collection
                ' (and so does an object initializer that has nothing but empty nested ones, Items = { })
                Dim possibleInitializer As VB.VisualBasicSyntaxNode = If(node.Initializer IsNot Nothing AndAlso (node.Initializer.Expressions.Count = 0 OrElse (node.Initializer.IsKind(CS.SyntaxKind.ObjectInitializerExpression) AndAlso node.Initializer.Expressions.All(AddressOf IsEmptyNestedMember))), Nothing, node.Initializer?.Accept(Me))
                Dim initializer As ObjectCollectionInitializerSyntax = Nothing
                If possibleInitializer IsNot Nothing Then
                    type1 = type1.WithTrailingTrivia(SpaceTrivia)
                    Select Case possibleInitializer.Kind
                        Case VB.SyntaxKind.CollectionInitializer
                            initializer = Factory.ObjectCollectionInitializer(initializer:=DirectCast(possibleInitializer, CollectionInitializerSyntax))
                        Case VB.SyntaxKind.ObjectCollectionInitializer
                            initializer = DirectCast(possibleInitializer, ObjectCollectionInitializerSyntax)
                        Case VB.SyntaxKind.ObjectMemberInitializer
                            ' Remove trailing trivia before with
                            If argumentList IsNot Nothing Then
                                argumentList = argumentList.WithCloseParenToken(CloseParenToken)
                            End If
                            Dim memberInitializer As ObjectMemberInitializerSyntax = DirectCast(possibleInitializer, ObjectMemberInitializerSyntax)
                            Return Factory.ObjectCreationExpression(NewKeyword, Factory.List(Of AttributeListSyntax)(), type1.WithTrailingTrivia(SpaceTrivia), argumentList, memberInitializer)

                        Case Else
                            _reportException?.Invoke(UnexpectedValue(NameOf(possibleInitializer)))
                    End Select
                End If
                If argumentList IsNot Nothing AndAlso initializer?.GetFirstToken.IsKind(VB.SyntaxKind.FromKeyword) Then
                    argumentList = argumentList.WithTrailingTrivia(SpaceTrivia)
                End If
                If argumentList?.ContainsDirectives Then
                    Dim newArgList As New List(Of ArgumentSyntax)
                    Dim newSeparatorList As New List(Of SyntaxToken)
                    Dim foundEol As Boolean = False

                    For index As Integer = 0 To argumentList.Arguments.Count - 2
                        newArgList.Add(argumentList.Arguments(index))
                        newSeparatorList.Add(argumentList.Arguments.GetSeparator(index).RemoveDirectiveTrivia(foundEol))
                    Next
                    newArgList.Add(argumentList.Arguments(argumentList.Arguments.Count - 1))
                    argumentList = argumentList.WithArguments(Factory.SeparatedList(newArgList, newSeparatorList))
                End If
                Dim isQualifier As Boolean = (TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax AndAlso DirectCast(node.Parent, CSS.MemberAccessExpressionSyntax).Expression Is node) OrElse
                                             (TypeOf node.Parent Is CSS.ElementAccessExpressionSyntax AndAlso DirectCast(node.Parent, CSS.ElementAccessExpressionSyntax).Expression Is node) OrElse
                                             (TypeOf node.Parent Is CSS.ConditionalAccessExpressionSyntax AndAlso DirectCast(node.Parent, CSS.ConditionalAccessExpressionSyntax).Expression Is node)
                If initializer Is Nothing AndAlso isQualifier Then
                    ' Without the parentheses the member name would be parsed as part of the type
                    If argumentList Is Nothing Then
                        argumentList = Factory.ArgumentList()
                    End If
                ElseIf argumentList?.Arguments.Count = 0 Then
                    argumentList = Nothing
                End If
                Dim newToken As SyntaxToken = NewKeyword.WithConvertedTriviaFrom(node.NewKeyword).AdjustTokenTrailingTrivia(removeTrailingLineContinuation:=False)
                If newToken.TrailingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)) Then
                    newToken = newToken.WithTrailingTrivia(SpaceTrivia)
                End If
                Return Factory.ObjectCreationExpression(newToken, Factory.List(Of AttributeListSyntax)(), type1, argumentList, initializer)
            End Function

            ''' <summary>Member = { } adds nothing (a nested initializer works on the object the member already holds), so there is nothing to write for it.</summary>
            Private Shared Function IsEmptyNestedMember(expression As CSS.ExpressionSyntax) As Boolean
                Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(expression, CSS.AssignmentExpressionSyntax)
                Dim nested As CSS.InitializerExpressionSyntax = TryCast(assignment?.Right, CSS.InitializerExpressionSyntax)
                Return nested IsNot Nothing AndAlso nested.Expressions.Count = 0 AndAlso assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) AndAlso
                       nested.IsKind(CS.SyntaxKind.ObjectInitializerExpression, CS.SyntaxKind.CollectionInitializerExpression)
            End Function

            ''' <summary>
            ''' new T { [key] = value }: the elements are set through the indexer. A type with an Add method is written as a collection initializer, one without is expanded.
            ''' </summary>
            Private Function NeedsIndexerExpansion(node As CSS.ObjectCreationExpressionSyntax) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.IndexInitializerExpansion) Then
                    Return False
                End If
                If Not node.Initializer.Expressions.OfType(Of CSS.AssignmentExpressionSyntax).Any(Function(a As CSS.AssignmentExpressionSyntax) TypeOf a.Left Is CSS.ImplicitElementAccessSyntax) Then
                    Return False
                End If
                Dim createdType As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                If createdType Is Nothing OrElse createdType.TypeKind = TypeKind.Error Then
                    Return False
                End If
                Return Not createdType.GetMembers("Add").OfType(Of IMethodSymbol).Any(Function(m As IMethodSymbol) m.Parameters.Length > 0)
            End Function

            Private Shared Function HasNestedInitializer(initializer As CSS.InitializerExpressionSyntax) As Boolean
                Dim hasNonEmptyNested As Boolean = initializer.Expressions.OfType(Of CSS.AssignmentExpressionSyntax).Any(
                    Function(a As CSS.AssignmentExpressionSyntax) TypeOf a.Right Is CSS.InitializerExpressionSyntax AndAlso DirectCast(a.Right, CSS.InitializerExpressionSyntax).Expressions.Count > 0 AndAlso
                                                                  a.Right.IsKind(CS.SyntaxKind.ObjectInitializerExpression, CS.SyntaxKind.CollectionInitializerExpression))
                ' empty ones next to other members: written as setters, the empty ones are left out
                Return hasNonEmptyNested OrElse (initializer.Expressions.Any(AddressOf IsEmptyNestedMember) AndAlso Not initializer.Expressions.All(AddressOf IsEmptyNestedMember))
            End Function

            ''' <summary>
            ''' new T { Inner = { A = 1 } } sets members of the object Inner already refers to, which VB's With {} can't say.
            ''' It is written as a function that makes the object, sets its members in the order of the C#, and returns it.
            ''' </summary>
            Private Function TryExpandNestedInitializers(node As CSS.ObjectCreationExpressionSyntax, type1 As TypeSyntax, argumentList As ArgumentListSyntax) As ExpressionSyntax
                Dim name As String = Me.GetUniqueVariableNameInScope(node, "created", _usedIdentifiers)
                Dim body As New System.Text.StringBuilder
                If Not Me.AppendMemberSetters(name, node.Initializer, body) Then
                    Return Nothing
                End If
                Dim arguments As String = If(argumentList Is Nothing OrElse argumentList.Arguments.Count = 0, "", argumentList.WithoutTrivia.ToString())
                Dim text As String = $"(Function(){vbCrLf}Dim {name} As New {type1.WithoutTrivia.ToString().Trim()}{arguments}{vbCrLf}{body}Return {name}{vbCrLf}End Function)()"
                Return Factory.ParseExpression(text)
            End Function

            Private Function AppendMemberSetters(prefix As String, initializer As CSS.InitializerExpressionSyntax, body As System.Text.StringBuilder) As Boolean
                For Each item As CSS.ExpressionSyntax In initializer.Expressions
                    Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(item, CSS.AssignmentExpressionSyntax)
                    If prefix <> "" AndAlso assignment IsNot Nothing AndAlso assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) AndAlso TypeOf assignment.Left Is CSS.ImplicitElementAccessSyntax AndAlso Not TypeOf assignment.Right Is CSS.InitializerExpressionSyntax AndAlso Not DirectCast(assignment.Left, CSS.ImplicitElementAccessSyntax).ArgumentList.Arguments.Any(Function(a As CSS.ArgumentSyntax) a.Expression.IsKind(CS.SyntaxKind.IndexExpression)) Then
                        ' [key] = value
                        Dim keys As String = String.Join(", ", DirectCast(assignment.Left, CSS.ImplicitElementAccessSyntax).ArgumentList.Arguments.Select(Function(a As CSS.ArgumentSyntax) DirectCast(a.Expression.Accept(Me), ExpressionSyntax).WithoutTrivia.ToString()))
                        Dim elementValue As ExpressionSyntax = TryCast(assignment.Right.Accept(Me), ExpressionSyntax)
                        If elementValue Is Nothing Then
                            Return False
                        End If
                        body.Append(prefix).Append("(").Append(keys).Append(") = ").Append(elementValue.WithoutTrivia.ToString()).Append(vbCrLf)
                        Continue For
                    End If
                    If assignment Is Nothing OrElse Not assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) OrElse TypeOf assignment.Left IsNot CSS.IdentifierNameSyntax Then
                        Return False
                    End If
                    Dim member As ExpressionSyntax = TryCast(assignment.Left.Accept(Me), ExpressionSyntax)
                    If member Is Nothing Then
                        Return False
                    End If
                    Dim access As String = $"{prefix}.{member.WithoutTrivia.ToString()}"
                    Dim nested As CSS.InitializerExpressionSyntax = TryCast(assignment.Right, CSS.InitializerExpressionSyntax)
                    If IsEmptyNestedMember(assignment) Then
                        Continue For
                    End If
                    If nested Is Nothing Then
                        Dim value As ExpressionSyntax = TryCast(assignment.Right.Accept(Me), ExpressionSyntax)
                        If value Is Nothing Then
                            Return False
                        End If
                        body.Append(access).Append(" = ").Append(value.WithoutTrivia.ToString()).Append(vbCrLf)
                    ElseIf nested.IsKind(CS.SyntaxKind.ObjectInitializerExpression) Then
                        body.Append("With ").Append(access).Append(vbCrLf)
                        If Not Me.AppendMemberSetters("", nested, body) Then
                            Return False
                        End If
                        body.Append("End With").Append(vbCrLf)
                    ElseIf nested.IsKind(CS.SyntaxKind.CollectionInitializerExpression) Then
                        For Each element As CSS.ExpressionSyntax In nested.Expressions
                            Dim arguments As String
                            Dim complex As CSS.InitializerExpressionSyntax = TryCast(element, CSS.InitializerExpressionSyntax)
                            If complex IsNot Nothing Then
                                arguments = String.Join(", ", complex.Expressions.Select(Function(e As CSS.ExpressionSyntax) DirectCast(e.Accept(Me), ExpressionSyntax).WithoutTrivia.ToString()))
                            Else
                                arguments = DirectCast(element.Accept(Me), ExpressionSyntax).WithoutTrivia.ToString()
                            End If
                            body.Append(access).Append(".Add(").Append(arguments).Append(")").Append(vbCrLf)
                        Next
                    Else
                        Return False
                    End If
                Next
                Return True
            End Function

            Public Overrides Function VisitParenthesizedExpression(node As CSS.ParenthesizedExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Me.WithNativeIntegerConversion(node, Me.ConvertParenthesizedExpression(node))
            End Function

            Private Function ConvertParenthesizedExpression(node As CSS.ParenthesizedExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim expr As ExpressionSyntax = DirectCast(node.Expression.Accept(Me), ExpressionSyntax)
                If TypeOf expr Is CTypeExpressionSyntax OrElse
                   TypeOf expr Is IdentifierNameSyntax OrElse
                   TypeOf expr Is InvocationExpressionSyntax OrElse
                   (TypeOf expr Is QueryExpressionSyntax AndAlso Not (TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax OrElse TypeOf node.Parent Is CSS.ElementAccessExpressionSyntax OrElse TypeOf node.Parent Is CSS.ConditionalAccessExpressionSyntax)) OrElse
                   TypeOf expr Is TryCastExpressionSyntax OrElse
                   TypeOf expr Is LiteralExpressionSyntax Then
                    Return expr.WithTrailingTrivia(SpaceTrivia)
                End If
                Dim declarationToBeAdded As LocalDeclarationStatementSyntax
                ' A temporary hoisted out of an expression bodied lambda would lose the lambda parameters
                Dim insideExpressionLambda As Boolean = node.Ancestors().TakeWhile(Function(a As SyntaxNode) Not TypeOf a Is CSS.StatementSyntax).OfType(Of CSS.AnonymousFunctionExpressionSyntax).Any
                If Not insideExpressionLambda AndAlso (TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax OrElse
                    TypeOf node.Parent Is CSS.ElementAccessExpressionSyntax OrElse
                    TypeOf node.Parent Is CSS.ConditionalAccessExpressionSyntax) Then
                    ' statement with issues points to "statement" Probably an Expression statement. If this is part of a single Line If we need to go higher
                    Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    ' statement with issues points to "statement" Probably an Expression statement. If this is part of an ElseIf we need to go higher
                    Dim initializer As EqualsValueSyntax = Factory.EqualsValue(expr)
                    If TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax OrElse TypeOf node.Parent Is CSS.ElementAccessExpressionSyntax Then
                        If node.Expression.IsKind(CS.SyntaxKind.AddExpression, CS.SyntaxKind.MultiplyExpression, CS.SyntaxKind.DivideExpression, CS.SyntaxKind.SubtractExpression) OrElse TypeOf expr Is QueryExpressionSyntax Then
                            Return Factory.ParenthesizedExpression(openParenToken.WithConvertedTriviaFrom(node.OpenParenToken), expr, CloseParenToken.WithConvertedTriviaFrom(node.CloseParenToken))
                        End If
                        Dim uniqueName As String = Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers)
                        Dim uniqueIdentifier As IdentifierNameSyntax = Factory.IdentifierName(Factory.Identifier(uniqueName))
                        If TypeOf expr Is TernaryConditionalExpressionSyntax Then
                            Dim tenaryExp As TernaryConditionalExpressionSyntax = DirectCast(expr, TernaryConditionalExpressionSyntax)
                            If tenaryExp.Condition.IsKind(VB.SyntaxKind.IdentifierName) Then
                                Dim ifStatement As IfStatementSyntax =
                                   Factory.IfStatement(IfKeyword, tenaryExp.Condition, ThenKeyword).WithConvertedLeadingTriviaFrom(node)
                                Dim ifBlockStatements As New SyntaxList(Of StatementSyntax)
                                ifBlockStatements = ifBlockStatements.Add(Factory.SimpleAssignmentStatement(left:=uniqueIdentifier, right:=tenaryExp.WhenTrue).WithoutLastLineContinuation)
                                Dim elseBlockStatements As New SyntaxList(Of StatementSyntax)
                                elseBlockStatements = elseBlockStatements.Add(Factory.SimpleAssignmentStatement(left:=uniqueIdentifier, right:=tenaryExp.WhenFalse).WithoutLastLineContinuation)
                                Dim elseBlock As ElseBlockSyntax = Factory.ElseBlock(elseBlockStatements)
                                Dim ifBlockToBeAdded As StatementSyntax = Factory.MultiLineIfBlock(
                                                                    ifStatement,
                                                                    ifBlockStatements,
                                                                    Nothing,
                                                                    elseBlock,
                                                                    Factory.EndIfStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), IfKeyword).
                                                                                                    WithConvertedTrailingTriviaFrom(node).
                                                                                                    WithTrailingEol)

                                declarationToBeAdded = FactoryDimStatement(uniqueName, asClause:=Nothing, initializer:=Nothing).WithTrailingEol

                                statementWithIssue.AddMarker(declarationToBeAdded, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                                statementWithIssue.AddMarker(ifBlockToBeAdded, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                                Return uniqueIdentifier
                            End If
                        ElseIf TypeOf expr Is BinaryConditionalExpressionSyntax Then
                            Dim binExpr As BinaryConditionalExpressionSyntax = DirectCast(expr, BinaryConditionalExpressionSyntax)
                            If binExpr.FirstExpression.IsKind(VB.SyntaxKind.IdentifierName) Then
                                Dim firstIdentifier As IdentifierNameSyntax = DirectCast(binExpr.FirstExpression, IdentifierNameSyntax)
                                ' the value is kept in a temporary, so the variable that is read is not changed, and the name that is returned is declared
                                Dim ifStatement As IfStatementSyntax =
                                   Factory.IfStatement(IfKeyword, Factory.IsExpression(left:=uniqueIdentifier, right:=NothingExpression), ThenKeyword).WithConvertedLeadingTriviaFrom(node)
                                Dim statements As New SyntaxList(Of StatementSyntax)
                                statements = statements.Add(Factory.SimpleAssignmentStatement(left:=uniqueIdentifier, right:=binExpr.SecondExpression))
                                statementWithIssue.AddMarker(FactoryDimStatement(uniqueName, asClause:=Nothing, Factory.EqualsValue(firstIdentifier)).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)

                                Dim ifBlockToBeAdded As StatementSyntax = Factory.MultiLineIfBlock(
                                                                    ifStatement:=ifStatement,
                                                                    statements:=statements,
                                                                    elseIfBlocks:=Nothing,
                                                                    elseBlock:=Nothing,
                                                                    Factory.EndIfStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), IfKeyword).WithConvertedTrailingTriviaFrom(node).WithTrailingEol).
                                 WithTrailingEol
                                statementWithIssue.AddMarker(ifBlockToBeAdded, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                                Return uniqueIdentifier
                            End If
                        End If
                        Dim awaitNotSupported As String = ""
                        If initializer.Value.IsKind(VB.SyntaxKind.AwaitExpression) AndAlso Not IsDecedentOfAsyncMethod(node) Then
                            initializer = Factory.EqualsValue(CType(initializer.Value, AwaitExpressionSyntax).Expression)
                            awaitNotSupported = " Await removed, in non Async Function,"
                        End If
                        declarationToBeAdded = FactoryDimStatement(uniqueName, asClause:=Nothing, initializer).WithTrailingEol
                        If awaitNotSupported.Length > 0 Then
                            declarationToBeAdded = declarationToBeAdded.WithPrependedLeadingTrivia(Factory.CommentTrivia($" ' TODO: Check,{awaitNotSupported} VB does not directly support MemberAccess off a Conditional If Expression"))
                        End If
                        statementWithIssue.AddMarker(declarationToBeAdded, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                        Return uniqueIdentifier
                    ElseIf TypeOf node.Parent Is CSS.ConditionalAccessExpressionSyntax Then
                        Dim uniqueName As String = Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers)
                        declarationToBeAdded = FactoryDimStatement(uniqueName, asClause:=Nothing, initializer).WithConvertedTriviaFrom(node).WithTrailingEol
                        statementWithIssue.AddMarker(declarationToBeAdded, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                        Return Factory.IdentifierName(Factory.Identifier(uniqueName))
                    End If
                End If

                Return Factory.ParenthesizedExpression(expr.WithoutTrailingTrivia).WithTrailingTrivia(expr.GetTrailingTrivia)
            End Function

            Public Overrides Function VisitParenthesizedLambdaExpression(node As CSS.ParenthesizedLambdaExpressionSyntax) As VB.VisualBasicSyntaxNode
                If node.ParameterList.Parameters.Any(Function(p As CSS.ParameterSyntax) p.Default IsNot Nothing OrElse p.Modifiers.Any(CS.SyntaxKind.ParamsKeyword)) Then
                    Dim lambdaStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    lambdaStatement.AddMarker(FlagUnsupportedStatements(lambdaStatement, "lambda parameters with default values or params", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                End If
                Return Me.ExpandAsyncTaskLambda(node, Me.ConvertLambdaExpression(node, node.Body, node.ParameterList.Parameters, Factory.TokenList(node.AsyncKeyword)))
            End Function

            ''' <summary>
            ''' The assignment a loop condition starts with, while ((line = Read()) != null): the first thing the condition does, to a
            ''' local, a parameter or a field. Nothing when the condition does not start like that.
            ''' </summary>
            Friend Function LoopConditionAssignment(condition As CSS.ExpressionSyntax) As CSS.AssignmentExpressionSyntax
                Dim current As CSS.ExpressionSyntax = condition
                Do
                    Dim parenthesized As CSS.ParenthesizedExpressionSyntax = TryCast(current, CSS.ParenthesizedExpressionSyntax)
                    If parenthesized IsNot Nothing Then
                        current = parenthesized.Expression
                        Continue Do
                    End If
                    Dim binary As CSS.BinaryExpressionSyntax = TryCast(current, CSS.BinaryExpressionSyntax)
                    If binary IsNot Nothing Then
                        ' the left operand is the first one evaluated, whatever the operator
                        current = binary.Left
                        Continue Do
                    End If
                    If current.IsKind(CS.SyntaxKind.LogicalNotExpression) Then
                        current = DirectCast(current, CSS.PrefixUnaryExpressionSyntax).Operand
                        Continue Do
                    End If
                    Exit Do
                Loop
                Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(current, CSS.AssignmentExpressionSyntax)
                If assignment Is Nothing OrElse Not assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                    Return Nothing
                End If
                Dim target As CSS.ExpressionSyntax = assignment.Left
                If Not (TypeOf target Is CSS.IdentifierNameSyntax OrElse (TypeOf target Is CSS.MemberAccessExpressionSyntax AndAlso TypeOf DirectCast(target, CSS.MemberAccessExpressionSyntax).Expression Is CSS.ThisExpressionSyntax)) Then
                    Return Nothing
                End If
                Dim symbol As ISymbol = _semanticModel.GetSymbolInfo(target).Symbol
                If Not (TypeOf symbol Is ILocalSymbol OrElse TypeOf symbol Is IFieldSymbol OrElse (TypeOf symbol Is IParameterSymbol AndAlso DirectCast(symbol, IParameterSymbol).RefKind = RefKind.None)) Then
                    Return Nothing
                End If
                Return assignment
            End Function

            ''' <summary>
            ''' The assignment of a loop condition as a statement of its own, and the condition that is left once x stands for (x = value).
            ''' </summary>
            Friend Function TryHoistLoopCondition(condition As CSS.ExpressionSyntax, ByRef assignment As StatementSyntax, ByRef remaining As ExpressionSyntax) As Boolean
                assignment = Nothing
                remaining = Nothing
                Dim node As CSS.AssignmentExpressionSyntax = Me.LoopConditionAssignment(condition)
                If node Is Nothing Then
                    Return False
                End If
                Dim left As ExpressionSyntax = TryCast(node.Left.Accept(Me), ExpressionSyntax)
                Dim right As ExpressionSyntax = TryCast(node.Right.Accept(Me), ExpressionSyntax)
                If left Is Nothing OrElse right Is Nothing Then
                    Return False
                End If
                assignment = Me.MakeAssignmentStatement(node, left.WithoutTrivia, right).WithTrailingEol
                ' converting the condition now gives x where the assignment was
                _hoistedIncrements(node) = left.WithoutTrivia
                remaining = TryCast(condition.Accept(Me), ExpressionSyntax)
                Return remaining IsNot Nothing
            End Function

            ''' <summary>
            ''' x++ or ++x used as a value, in a statement where its increment can simply come first, becomes statements of its own
            ''' (Dim temp = x, x += 1, then temp is used) instead of an Interlocked call.
            ''' </summary>
            Private ReadOnly _hoistedIncrements As New Dictionary(Of CSS.ExpressionSyntax, ExpressionSyntax)

            Private Function TryHoistIncrement(node As CSS.ExpressionSyntax, operand As CSS.ExpressionSyntax, vbOperand As ExpressionSyntax, isPostfix As Boolean, isIncrement As Boolean, ByRef result As ExpressionSyntax, Optional userOperator As IMethodSymbol = Nothing, Optional checkOnly As Boolean = False, Optional compound As CSS.AssignmentExpressionSyntax = Nothing) As Boolean
                result = Nothing
                ' a node can be converted more than once, its increment must only come once, and the value it had before must not be read again
                If _hoistedIncrements.TryGetValue(node, result) Then
                    Return True
                End If
                Dim operandType As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                If userOperator Is Nothing AndAlso compound Is Nothing AndAlso (operandType Is Nothing OrElse Not (operandType.SpecialType >= SpecialType.System_SByte AndAlso operandType.SpecialType <= SpecialType.System_Double) OrElse
                   operandType.SpecialType = SpecialType.System_Char OrElse operandType.SpecialType = SpecialType.System_Boolean) Then
                    Return False
                End If
                Dim operandSymbol As ISymbol = _semanticModel.GetSymbolInfo(operand).Symbol
                If operandSymbol Is Nothing Then
                    Return False
                End If
                Dim simpleOperand As Boolean = TypeOf operand Is CSS.IdentifierNameSyntax OrElse
                    (TypeOf operand Is CSS.MemberAccessExpressionSyntax AndAlso TypeOf DirectCast(operand, CSS.MemberAccessExpressionSyntax).Expression Is CSS.ThisExpressionSyntax)
                If Not simpleOperand OrElse Not (TypeOf operandSymbol Is ILocalSymbol OrElse TypeOf operandSymbol Is IParameterSymbol OrElse TypeOf operandSymbol Is IFieldSymbol) Then
                    Return False
                End If
                If TypeOf operandSymbol Is IParameterSymbol AndAlso DirectCast(operandSymbol, IParameterSymbol).RefKind <> RefKind.None Then
                    Return False
                End If
                ' It has to be evaluated once, first: not under a lambda, a condition or short circuit, or in a loop
                Dim current As SyntaxNode = node.Parent
                Do While current IsNot Nothing AndAlso Not TypeOf current Is CSS.StatementSyntax
                    If TypeOf current Is CSS.AnonymousFunctionExpressionSyntax OrElse TypeOf current Is CSS.ConditionalExpressionSyntax OrElse TypeOf current Is CSS.ConditionalAccessExpressionSyntax OrElse
                       TypeOf current Is CSS.SwitchExpressionArmSyntax OrElse TypeOf current Is CSS.ArrowExpressionClauseSyntax OrElse TypeOf current Is CSS.EqualsValueClauseSyntax AndAlso Not TypeOf current.Parent Is CSS.VariableDeclaratorSyntax OrElse
                       current.IsKind(CS.SyntaxKind.LogicalAndExpression, CS.SyntaxKind.LogicalOrExpression, CS.SyntaxKind.CoalesceExpression) Then
                        Return False
                    End If
                    current = current.Parent
                Loop
                Dim statement As CSS.StatementSyntax = TryCast(current, CSS.StatementSyntax)
                If statement Is Nothing OrElse Not (TypeOf statement Is CSS.ExpressionStatementSyntax OrElse TypeOf statement Is CSS.LocalDeclarationStatementSyntax OrElse
                                                    TypeOf statement Is CSS.ReturnStatementSyntax OrElse TypeOf statement Is CSS.IfStatementSyntax) Then
                    Return False
                End If
                If Not (TypeOf statement.Parent Is CSS.BlockSyntax OrElse TypeOf statement.Parent Is CSS.SwitchSectionSyntax OrElse TypeOf statement.Parent Is CSS.GlobalStatementSyntax) Then
                    Return False
                End If
                ' Nothing else in the statement may use the variable, or run code that might
                Dim ancestors As HashSet(Of SyntaxNode) = node.Ancestors().ToHashSet()
                ' of an if only the condition counts, its statements run after what comes first
                Dim usedIn As SyntaxNode = If(TypeOf statement Is CSS.IfStatementSyntax, CType(DirectCast(statement, CSS.IfStatementSyntax).Condition, SyntaxNode), statement)
                For Each other As SyntaxNode In usedIn.DescendantNodes()
                    If other Is node OrElse other Is operand OrElse ancestors.Contains(other) OrElse node.Contains(other) Then
                        Continue For
                    End If
                    If TypeOf other Is CSS.IdentifierNameSyntax AndAlso SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(other).Symbol, operandSymbol) Then
                        Return False
                    End If
                    If TypeOf operandSymbol Is IFieldSymbol AndAlso (TypeOf other Is CSS.InvocationExpressionSyntax OrElse TypeOf other Is CSS.ObjectCreationExpressionSyntax OrElse
                                                                    TypeOf other Is CSS.AssignmentExpressionSyntax OrElse TypeOf other Is CSS.PostfixUnaryExpressionSyntax OrElse TypeOf other Is CSS.PrefixUnaryExpressionSyntax) Then
                        Return False
                    End If
                Next
                If checkOnly Then
                    Return True
                End If
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                Dim operandText As ExpressionSyntax = vbOperand.WithoutTrivia
                Dim incrementStatement As StatementSyntax = Factory.AssignmentStatement(If(isIncrement, VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.SubtractAssignmentStatement),
                                                                                       operandText, If(isIncrement, VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.SubtractAssignmentStatement).GetOperatorToken(isReferenceType:=False),
                                                                                       OneExpression).WithTrailingEol
                If compound IsNot Nothing Then
                    ' x += y used as a value: the assignment comes first, then x is the value
                    Dim compoundRight As ExpressionSyntax = DirectCast(compound.Right.Accept(Me), ExpressionSyntax)
                    incrementStatement = If(Me.TryWrapUncheckedCompound(compound, operandText, compoundRight), Me.MakeAssignmentStatement(compound, operandText, compoundRight)).WithTrailingEol
                    statementWithIssue.AddMarker(incrementStatement, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    result = operandText
                    _hoistedIncrements(node) = result
                    Return True
                End If
                If userOperator IsNot Nothing Then
                    incrementStatement = Factory.SimpleAssignmentStatement(operandText, Me.UserDefinedIncrementCall(userOperator, operandText)).WithTrailingEol
                Else
                    Dim wrappedIncrement As StatementSyntax = Me.TryWrapUncheckedIncrement(node, operand, operandText, isIncrement, valueUsed:=True)
                    If wrappedIncrement IsNot Nothing Then
                        incrementStatement = wrappedIncrement.WithTrailingEol
                    Else
                        Dim sizedIncrement As StatementSyntax = Me.TrySizedIncrement(operand, operandText, isIncrement)
                        If sizedIncrement IsNot Nothing Then
                            incrementStatement = sizedIncrement.WithTrailingEol
                        End If
                    End If
                End If
                If isPostfix Then
                    Dim tempName As String = Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers)
                    statementWithIssue.AddMarker(FactoryDimStatement(tempName, asClause:=Nothing, Factory.EqualsValue(operandText)).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    statementWithIssue.AddMarker(incrementStatement, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    result = Factory.IdentifierName(tempName)
                Else
                    statementWithIssue.AddMarker(incrementStatement, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    result = operandText
                End If
                _hoistedIncrements(node) = result
                Return True
            End Function

            ''' <summary>
            ''' VB has no ++ or --, a user defined one becomes a Shared function called op_Increment or op_Decrement.
            ''' </summary>
            Private Function GetUserDefinedIncrement(node As CSS.ExpressionSyntax) As IMethodSymbol
                If Not node.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
                    Return Nothing
                End If
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                Return If(method IsNot Nothing AndAlso method.MethodKind = MethodKind.UserDefinedOperator, method, Nothing)
            End Function

            Private Function UserDefinedIncrementCall(userOperator As IMethodSymbol, operand As ExpressionSyntax) As ExpressionSyntax
                Return Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(userOperator.ContainingType.ConvertToType.WithoutTrivia, Factory.IdentifierName(userOperator.Name)),
                                                    Factory.ArgumentList(Factory.SingletonSeparatedList(Of ArgumentSyntax)(Factory.SimpleArgument(operand.WithoutTrivia))))
            End Function

            Private Function ConvertUserDefinedIncrement(node As CSS.ExpressionSyntax, operand As CSS.ExpressionSyntax, vbOperand As ExpressionSyntax, isPostfix As Boolean, userOperator As IMethodSymbol) As VB.VisualBasicSyntaxNode
                Dim isIncrement As Boolean = node.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PreIncrementExpression)
                If TypeOf node.Parent Is CSS.ExpressionStatementSyntax OrElse TypeOf node.Parent Is CSS.ForStatementSyntax Then
                    Return Factory.SimpleAssignmentStatement(vbOperand.WithoutTrivia, Me.UserDefinedIncrementCall(userOperator, vbOperand)).WithConvertedTriviaFrom(node)
                End If
                Dim hoisted As ExpressionSyntax = Nothing
                If Me.TryHoistIncrement(node, operand, vbOperand, isPostfix, isIncrement, hoisted, userOperator) Then
                    Return hoisted.WithConvertedTriviaFrom(node)
                End If
                ' the value is right, storing it back is not possible in an expression
                Return Me.UserDefinedIncrementCall(userOperator, vbOperand).WithConvertedTriviaFrom(node).WithPrependedLeadingTrivia(Factory.CommentTrivia("' TODO: the result of the user defined ++ or -- is not stored back in the operand "))
            End Function

            ''' <summary>
            ''' Stores into what a ref returning method returns, which VB does by calling the Sub made for it. Nothing when the target isn't such a csCall.
            ''' </summary>
            Friend Function TryStoreIntoRefCall(target As CSS.ExpressionSyntax, vbTarget As ExpressionSyntax, vbOperator As String, vbValue As String) As StatementSyntax
                If Not Me.IsRewriterOn(RewriterOptions.RefHandles) Then
                    Return Nothing
                End If
                Dim aliasedTarget As CSS.ExpressionSyntax = Nothing
                Dim targetSymbol As ISymbol = If(TypeOf target Is CSS.IdentifierNameSyntax, _semanticModel.GetSymbolInfo(target).Symbol, Nothing)
                If targetSymbol IsNot Nothing AndAlso _refLocalAliases.TryGetValue(targetSymbol, aliasedTarget) Then
                    ' a ref local that refers to a call
                    target = aliasedTarget
                    vbTarget = TryCast(Me.ConvertRefAlias(targetSymbol, aliasedTarget), ExpressionSyntax)
                End If
                Dim csCall As CSS.InvocationExpressionSyntax = TryCast(target, CSS.InvocationExpressionSyntax)
                Dim vbCall As InvocationExpressionSyntax = TryCast(vbTarget, InvocationExpressionSyntax)
                If csCall Is Nothing OrElse vbCall Is Nothing Then
                    Return Nothing
                End If
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(csCall).Symbol, IMethodSymbol)
                If method Is Nothing OrElse method.RefKind <> RefKind.Ref OrElse Not method.ReturnsByRef Then
                    Return Nothing
                End If
                Dim declaration As CSS.MethodDeclarationSyntax = method.OriginalDefinition.DeclaringSyntaxReferences.Select(Function(r As SyntaxReference) TryCast(r.GetSyntax, CSS.MethodDeclarationSyntax)).FirstOrDefault(Function(m As CSS.MethodDeclarationSyntax) m IsNot Nothing)
                If declaration Is Nothing OrElse GetRefReturnTarget(declaration) Is Nothing OrElse DirectCast(declaration.ReturnType, CSS.RefTypeSyntax).ReadOnlyKeyword.IsKind(CS.SyntaxKind.ReadOnlyKeyword) Then
                    Return Nothing
                End If
                Dim setterName As IdentifierNameSyntax = Factory.IdentifierName(RefReturnSetterName(method.Name))
                Dim setter As ExpressionSyntax = setterName
                Dim access As MemberAccessExpressionSyntax = TryCast(vbCall.Expression, MemberAccessExpressionSyntax)
                If access IsNot Nothing Then
                    setter = access.WithName(setterName)
                End If
                Dim value As String = vbValue
                If vbOperator <> "" Then
                    ' the arguments are evaluated twice, they have to be plain
                    If Not csCall.ArgumentList.Arguments.All(Function(a As CSS.ArgumentSyntax) TypeOf a.Expression Is CSS.LiteralExpressionSyntax OrElse TypeOf a.Expression Is CSS.IdentifierNameSyntax) Then
                        Return Nothing
                    End If
                    value = $"{vbCall.WithoutTrivia} {vbOperator} {vbValue}"
                End If
                Dim arguments As String = String.Join(", ", vbCall.ArgumentList.Arguments.Select(Function(a As ArgumentSyntax) a.WithoutTrivia.ToString))
                Return Factory.ExpressionStatement(Factory.ParseExpression($"{setter.WithoutTrivia}({arguments}{If(arguments = "", "", ", ")}{value})"))
            End Function

            Private Shared Function RefCompoundOperator(kind As CS.SyntaxKind) As String
                Select Case kind
                    Case CS.SyntaxKind.AddAssignmentExpression
                        Return "+"
                    Case CS.SyntaxKind.SubtractAssignmentExpression
                        Return "-"
                    Case CS.SyntaxKind.MultiplyAssignmentExpression
                        Return "*"
                    Case CS.SyntaxKind.DivideAssignmentExpression
                        Return "/"
                    Case CS.SyntaxKind.AndAssignmentExpression
                        Return "And"
                    Case CS.SyntaxKind.OrAssignmentExpression
                        Return "Or"
                    Case CS.SyntaxKind.ExclusiveOrAssignmentExpression
                        Return "Xor"
                End Select
                Return Nothing
            End Function

            ''' <summary>
            ''' x += 1 for a Byte, SByte, Short or UShort is Integer math that has to be converted back, and an unsigned x takes an unsigned 1.
            ''' </summary>
            Private Function TrySizedIncrement(operand As CSS.ExpressionSyntax, vbOperand As ExpressionSyntax, isIncrement As Boolean) As StatementSyntax
                If operand.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim operatorText As String = If(isIncrement, "+", "-")
                Dim operandText As ExpressionSyntax = vbOperand.WithoutTrivia
                Select Case _semanticModel.GetTypeInfo(operand).Type?.SpecialType
                    Case SpecialType.System_SByte
                        Return Factory.SimpleAssignmentStatement(operandText, Factory.ParseExpression($"CSByte({operandText} {operatorText} 1)"))
                    Case SpecialType.System_Byte
                        Return Factory.SimpleAssignmentStatement(operandText, Factory.ParseExpression($"CByte({operandText} {operatorText} 1)"))
                    Case SpecialType.System_Int16
                        Return Factory.SimpleAssignmentStatement(operandText, Factory.ParseExpression($"CShort({operandText} {operatorText} 1)"))
                    Case SpecialType.System_UInt16
                        Return Factory.SimpleAssignmentStatement(operandText, Factory.ParseExpression($"CUShort({operandText} {operatorText} 1)"))
                    Case SpecialType.System_UInt32
                        Return Factory.SimpleAssignmentStatement(operandText, Factory.ParseExpression($"{operandText} {operatorText} 1UI"))
                    Case SpecialType.System_UInt64
                        Return Factory.SimpleAssignmentStatement(operandText, Factory.ParseExpression($"{operandText} {operatorText} 1UL"))
                    Case Else
                        Return Nothing
                End Select
            End Function

            Public Overrides Function VisitPostfixUnaryExpression(node As CSS.PostfixUnaryExpressionSyntax) As VB.VisualBasicSyntaxNode
                If node.IsReturnValueDiscarded AndAlso node.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression) Then
                    Dim stored As StatementSyntax = Me.TryStoreIntoRefCall(node.Operand, TryCast(node.Operand.Accept(Me), ExpressionSyntax), If(node.IsKind(CS.SyntaxKind.PostIncrementExpression), "+", "-"), "1")
                    If stored IsNot Nothing Then
                        Return stored
                    End If
                End If
                Dim csExprKind As CS.SyntaxKind = CS.CSharpExtensions.Kind(node)
                Dim leftExpr As ExpressionSyntax = DirectCast(node.Operand.Accept(Me), ExpressionSyntax)
                If csExprKind = CS.SyntaxKind.SuppressNullableWarningExpression Then
                    Return leftExpr
                End If
                Dim postfixOperator As IMethodSymbol = Me.GetUserDefinedIncrement(node)
                If postfixOperator IsNot Nothing Then
                    Return Me.ConvertUserDefinedIncrement(node, node.Operand, leftExpr, True, postfixOperator)
                End If
                Dim kind As VB.SyntaxKind = csExprKind.GetExpressionKind()
                If TypeOf node.Parent Is CSS.ExpressionStatementSyntax OrElse TypeOf node.Parent Is CSS.ForStatementSyntax Then
                    Dim wrappedPostfix As StatementSyntax = Me.TryWrapUncheckedIncrement(node, node.Operand, leftExpr, kind = VB.SyntaxKind.AddAssignmentStatement)
                    If wrappedPostfix IsNot Nothing Then
                        Return wrappedPostfix.WithConvertedTriviaFrom(node)
                    End If
                    Try
                        Dim operandTypeInfo As TypeInfo = _semanticModel.GetTypeInfo(node.Operand)
                        If operandTypeInfo.ConvertedType.ToString = "char" Then
                            kind = If(kind = VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.AddExpression, VB.SyntaxKind.SubtractExpression)
                            ' the next character is ChrW(AscW(c) + 1)
                            Dim codePoint As ExpressionSyntax = Factory.BinaryExpression(kind, FactoryAscW(leftExpr.WithoutTrivia), kind.GetOperatorToken(isReferenceType:=False), OneExpression)
                            Dim mathExpression As ExpressionSyntax = Factory.ParseExpression(Me.ChrWText(node, codePoint.ToString)).WithTriviaFrom(leftExpr)
                            Return Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement,
                                                               leftExpr,
                                                               EqualsToken,
                                                               mathExpression)

                        End If
                    Catch ex As OperationCanceledException
                        Throw
                    Catch ex As Exception
                        Stop
                        ' ignore
                    End Try

                    Dim sizedPostfix As StatementSyntax = Me.TrySizedIncrement(node.Operand, leftExpr, kind = VB.SyntaxKind.AddAssignmentStatement)
                    If sizedPostfix IsNot Nothing Then
                        Return sizedPostfix
                    End If
                    Return Factory.AssignmentStatement(CS.CSharpExtensions.Kind(node).GetExpressionKind(),
                                                       leftExpr, kind.GetOperatorToken(isReferenceType:=False),
                                                       OneExpression)
                Else
                    Dim hoistedPostfix As ExpressionSyntax = Nothing
                    If Me.TryHoistIncrement(node, node.Operand, leftExpr, isPostfix:=True, isIncrement:=kind = VB.SyntaxKind.AddAssignmentStatement, hoistedPostfix) Then
                        Return hoistedPostfix.WithConvertedTriviaFrom(node)
                    End If
                    Dim wrappedPostfixValue As ExpressionSyntax = Me.TryWrapUncheckedIncrementValue(node, node.Operand, leftExpr, kind = VB.SyntaxKind.AddAssignmentStatement, isPostfix:=True)
                    If wrappedPostfixValue IsNot Nothing Then
                        Return wrappedPostfixValue.WithConvertedTriviaFrom(node)
                    End If
                    Dim operatorName As IdentifierNameSyntax
                    Dim minMax As IdentifierNameSyntax
                    Dim op As VB.SyntaxKind
                    If kind = VB.SyntaxKind.AddAssignmentStatement Then
                        operatorName = IncrementIdentifier
                        minMax = MinIdentifier
                        op = VB.SyntaxKind.SubtractExpression
                    Else
                        operatorName = DecrementIdentifier
                        minMax = MaxIdentifier
                        op = VB.SyntaxKind.AddExpression
                    End If
                    Dim vbMathExpression As MemberAccessExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, MathIdentifier, DotToken, minMax)
                    Dim vbInterlockedExpressionName As MemberAccessExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, SytemInterlockedExpression, DotToken, operatorName)

                    Dim vbOperandArgument As SimpleArgumentSyntax = Factory.SimpleArgument(leftExpr)

                    Dim vbOperandArgumentList As ArgumentListSyntax = Factory.ArgumentList(Factory.SingletonSeparatedList(Of ArgumentSyntax)(vbOperandArgument))
                    Dim vbArgumentInvocationExpression As InvocationExpressionSyntax = Factory.InvocationExpression(vbInterlockedExpressionName, vbOperandArgumentList)
                    If _originalRequest.IsProjectConversion Then
                        ' the project is built without overflow checks, as C# is: the old value is the new one less one, which wraps at the end of the range where Math.Min gives the wrong one
                        Return Factory.BinaryExpression(op, vbArgumentInvocationExpression, op.GetOperatorToken(isReferenceType:=False), OneExpression).WithConvertedTriviaFrom(node)
                    End If
                    Dim vbSecondArgumentSyntax As SimpleArgumentSyntax = Factory.SimpleArgument(Factory.BinaryExpression(op,
                                                                                                                         leftExpr, op.GetOperatorToken(isReferenceType:=False),
                                                                                                                         OneExpression)
                                                                                                                        )
                    Return Factory.InvocationExpression(
                        vbMathExpression,
                        Factory.ArgumentList(Factory.SeparatedList(New ArgumentSyntax() {Factory.SimpleArgument(vbArgumentInvocationExpression),
                                                                                                      vbSecondArgumentSyntax}))).WithConvertedTriviaFrom(node)
                End If
            End Function

            Public Overrides Function VisitPrefixUnaryExpression(node As CSS.PrefixUnaryExpressionSyntax) As VB.VisualBasicSyntaxNode
                If node.IsReturnValueDiscarded AndAlso node.IsKind(CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
                    Dim stored As StatementSyntax = Me.TryStoreIntoRefCall(node.Operand, TryCast(node.Operand.Accept(Me), ExpressionSyntax), If(node.IsKind(CS.SyntaxKind.PreIncrementExpression), "+", "-"), "1")
                    If stored IsNot Nothing Then
                        Return stored
                    End If
                End If
                Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                If kind = CS.SyntaxKind.PointerIndirectionExpression AndAlso ConvertsPointers(_semanticModel, node) Then
                    Dim indirectionElement As PointerElement = ElementOfPointer(_semanticModel, node.Operand)
                    If indirectionElement IsNot Nothing Then
                        Return Factory.ParseExpression(ReadText(node.Operand.Accept(Me).WithoutTrivia.ToString, "0", indirectionElement)).WithConvertedTriviaFrom(node)
                    End If
                End If
                If kind = CS.SyntaxKind.PointerIndirectionExpression Then
                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    stmtWithIssues.AddMarker(FlagUnsupportedStatements(stmtWithIssues, "IndirectPointer Expressions", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                    Return NothingExpression
                End If
                If kind = CS.SyntaxKind.IndexExpression Then
                    Dim operand As VB.VisualBasicSyntaxNode = node.Operand.Accept(Me)
                    If Not (TypeOf node.Parent Is CSS.ArgumentSyntax AndAlso TypeOf node.Parent.Parent Is CSS.BracketedArgumentListSyntax) Then
                        ' Used as a value (System.Index), not directly as an indexer argument
                        Return Factory.ParseExpression($"New Index({operand.WithoutTrivia}, True)").WithConvertedTriviaFrom(node)
                    End If
                    Return Factory.ParseExpression($"-{operand}")
                End If
                Dim negated As ExpressionSyntax = Me.TryWrapUncheckedNegation(node)
                If negated IsNot Nothing Then
                    Return negated.WithConvertedTriviaFrom(node)
                End If
                Dim vbOperandExpression As ExpressionSyntax = DirectCast(node.Operand.Accept(Me), ExpressionSyntax)
                If node.IsKind(CS.SyntaxKind.LogicalNotExpression) Then
                    vbOperandExpression = DirectCast(Me.AsBooleanOperand(node.Operand, vbOperandExpression), ExpressionSyntax)
                End If
                Dim prefixOperator As IMethodSymbol = Me.GetUserDefinedIncrement(node)
                If prefixOperator IsNot Nothing Then
                    Return Me.ConvertUserDefinedIncrement(node, node.Operand, vbOperandExpression, False, prefixOperator)
                End If
                If (kind = VB.SyntaxKind.AddAssignmentStatement OrElse kind = VB.SyntaxKind.SubtractAssignmentStatement) AndAlso
                   (TypeOf node.Parent Is CSS.ExpressionStatementSyntax OrElse TypeOf node.Parent Is CSS.ForStatementSyntax) Then
                    Dim wrappedPrefix As StatementSyntax = Me.TryWrapUncheckedIncrement(node, node.Operand, vbOperandExpression, kind = VB.SyntaxKind.AddAssignmentStatement)
                    If wrappedPrefix IsNot Nothing Then
                        Return wrappedPrefix.WithConvertedTriviaFrom(node)
                    End If
                End If
                If (kind = VB.SyntaxKind.AddAssignmentStatement OrElse kind = VB.SyntaxKind.SubtractAssignmentStatement) AndAlso
                   (TypeOf node.Parent Is CSS.ExpressionStatementSyntax OrElse TypeOf node.Parent Is CSS.ForStatementSyntax) AndAlso
                   _semanticModel.GetTypeInfo(node.Operand).Type?.SpecialType = SpecialType.System_Char Then
                    ' ++c on a Char: the next character is ChrW(AscW(c) + 1)
                    Dim stepKind As VB.SyntaxKind = If(kind = VB.SyntaxKind.AddAssignmentStatement, VB.SyntaxKind.AddExpression, VB.SyntaxKind.SubtractExpression)
                    Dim codePoint As ExpressionSyntax = Factory.BinaryExpression(stepKind, FactoryAscW(vbOperandExpression.WithoutTrivia), stepKind.GetOperatorToken(isReferenceType:=False), OneExpression)
                    Return Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement,
                                                       vbOperandExpression.WithoutTrivia, EqualsToken,
                                                       Factory.ParseExpression(Me.ChrWText(node, codePoint.ToString))).WithConvertedTriviaFrom(node)
                End If
                If TypeOf node.Parent Is CSS.ExpressionStatementSyntax Then
                    Dim sizedPrefix As StatementSyntax = Me.TrySizedIncrement(node.Operand, vbOperandExpression, kind = VB.SyntaxKind.AddAssignmentStatement)
                    If sizedPrefix IsNot Nothing Then
                        Return sizedPrefix.WithConvertedTriviaFrom(node)
                    End If
                    Return Factory.AssignmentStatement(kind,
                                                       vbOperandExpression, kind.GetOperatorToken(isReferenceType:=False),
                                                       OneExpression).WithConvertedTriviaFrom(node)
                End If
                If kind = VB.SyntaxKind.AddAssignmentStatement OrElse kind = VB.SyntaxKind.SubtractAssignmentStatement Then
                    If node.Parent.IsKind(CS.SyntaxKind.ForStatement) Then
                        If kind = VB.SyntaxKind.AddAssignmentStatement Then
                            Return Factory.AddAssignmentStatement(vbOperandExpression.WithTrailingTrivia(SpaceTrivia),
                                                                  kind.GetOperatorToken(isReferenceType:=False),
                                                                  OneExpression).WithConvertedTriviaFrom(node)
                        Else
                            Return Factory.SubtractAssignmentStatement(vbOperandExpression.WithTrailingTrivia(SpaceTrivia),
                                                                       kind.GetOperatorToken(isReferenceType:=False),
                                                                       OneExpression).WithConvertedTriviaFrom(node)
                        End If
                    Else
                        Dim hoistedPrefix As ExpressionSyntax = Nothing
                        If Me.TryHoistIncrement(node, node.Operand, vbOperandExpression, isPostfix:=False, isIncrement:=kind = VB.SyntaxKind.AddAssignmentStatement, hoistedPrefix) Then
                            Return hoistedPrefix.WithConvertedTriviaFrom(node)
                        End If
                        Dim wrappedPrefixValue As ExpressionSyntax = Me.TryWrapUncheckedIncrementValue(node, node.Operand, vbOperandExpression, kind = VB.SyntaxKind.AddAssignmentStatement, isPostfix:=False)
                        If wrappedPrefixValue IsNot Nothing Then
                            Return wrappedPrefixValue.WithConvertedTriviaFrom(node)
                        End If
                        Dim operatorName As IdentifierNameSyntax = If(kind = VB.SyntaxKind.AddAssignmentStatement, IncrementIdentifier, DecrementIdentifier)
                        Dim mathExpr As MemberAccessExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, SytemInterlockedExpression, DotToken, operatorName)
                        Return Factory.InvocationExpression(mathExpr,
                                                              Factory.ArgumentList(Factory.SeparatedList(
                                                                                        New ArgumentSyntax() {Factory.SimpleArgument(vbOperandExpression)})
                                                                                    )
                                                             )
                    End If
                End If
                If kind = VB.SyntaxKind.AddressOfExpression Then
                    Dim spaceTriviaList As SyntaxTriviaList
                    spaceTriviaList = spaceTriviaList.Add(SpaceTrivia)
                    Dim addressOfToken As SyntaxToken = AddressOfKeyword.With(spaceTriviaList, spaceTriviaList)
                    Return Factory.AddressOfExpression(addressOfToken, vbOperandExpression).WithConvertedTriviaFrom(node)
                End If
                If kind = VB.SyntaxKind.NotExpression AndAlso node.IsKind(CS.SyntaxKind.BitwiseNotExpression) Then
                    Select Case _semanticModel.GetTypeInfo(node.Operand).Type?.SpecialType
                        Case SpecialType.System_Byte, SpecialType.System_SByte, SpecialType.System_Int16, SpecialType.System_UInt16
                            ' C# complements these as Integer, VB would keep the small type
                            vbOperandExpression = Factory.ParseExpression($"CInt({vbOperandExpression.WithoutTrivia})")
                    End Select
                End If
                Return Factory.UnaryExpression(kind,
                                               kind.GetOperatorToken(isReferenceType:=False),
                                               vbOperandExpression.WithLeadingTrivia(SpaceTrivia)
                                              ).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitSimpleLambdaExpression(node As CSS.SimpleLambdaExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Me.ExpandAsyncTaskLambda(node, Me.ConvertLambdaExpression(node, node.Body, Factory.SingletonSeparatedList(node.Parameter), Factory.TokenList(node.AsyncKeyword))).WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' Maps sizeof to Len(New {Type})
            ''' </summary>
            ''' <param name="node"></param>
            ''' <returns></returns>ThrowExpressionSyntax
            ''' <remarks>Added by PC</remarks>
            Public Overrides Function VisitSizeOfExpression(node As CSS.SizeOfExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim knownSize As Object = _semanticModel.GetConstantValue(node).Value
                If knownSize IsNot Nothing Then
                    ' the size of int, long and the like is a constant
                    Return Factory.ParseExpression(Convert.ToString(knownSize, Globalization.CultureInfo.InvariantCulture)).WithConvertedTriviaFrom(node)
                End If
                Return Factory.ParseExpression($"System.Runtime.InteropServices.Marshal.SizeOf(GetType({node.Type.Accept(Me).WithoutTrivia}))").WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitThisExpression(node As CSS.ThisExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return MeExpression.WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitThrowExpression(node As CSS.ThrowExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.ThrowStatement(DirectCast(node.Expression.Accept(Me), ExpressionSyntax)).WithTrailingEol
            End Function

            Public Overrides Function VisitTupleElement(node As CSS.TupleElementSyntax) As VB.VisualBasicSyntaxNode
                Try
                    If String.IsNullOrWhiteSpace(node.Identifier.ValueText) Then
                        Dim typedTupleElementSyntax1 As TypedTupleElementSyntax = Factory.TypedTupleElement(DirectCast(node.Type.Accept(Me), TypeSyntax))
                        Return typedTupleElementSyntax1
                    End If
                    ' the name of a tuple element is a member name, it is not renamed like a local
                    Return Factory.NamedTupleElement(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=False).WithConvertedTriviaFrom(node.Type), Factory.SimpleAsClause(AsKeyword.WithTrailingTrivia(SpaceTrivia), attributeLists:=New SyntaxList(Of AttributeListSyntax), DirectCast(node.Type.Accept(Me).WithConvertedTriviaFrom(node.Identifier), TypeSyntax)))
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    Throw
                End Try
            End Function

            ''' <summary>
            ''' This only returns for Names VB
            ''' </summary>
            ''' <param name="node"></param>
            ''' <returns></returns>
            Public Overrides Function VisitTupleExpression(node As CSS.TupleExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim lArgumentSyntax As New List(Of SimpleArgumentSyntax)
                ' the target of a deconstruction names variables, not elements
                Dim isAssignmentTarget As Boolean = TypeOf node.Parent Is CSS.AssignmentExpressionSyntax AndAlso DirectCast(node.Parent, CSS.AssignmentExpressionSyntax).Left Is node
                If TypeOf node.Arguments(0).Expression IsNot CSS.DeclarationExpressionSyntax Then
                    For Each e As IndexClass(Of CSS.ArgumentSyntax) In node.Arguments.WithIndex
                        Dim argument As SimpleArgumentSyntax = DirectCast(e.Value.Accept(Me), SimpleArgumentSyntax)
                        If TypeOf argument.Expression Is SingleLineLambdaExpressionSyntax Then
                            ' a one line lambda in front of a comma would read the rest as more statements of it
                            argument = argument.WithExpression(Factory.ParenthesizedExpression(argument.Expression.WithoutTrivia).WithTriviaFrom(argument.Expression))
                        End If
                        Dim afterWhiteSpace As Boolean = False
                        Dim initialTriviaList As SyntaxTriviaList = argument.GetLeadingTrivia
                        Dim finalLeadingTrivia As New SyntaxTriviaList
                        For j As Integer = 0 To initialTriviaList.Count - 1
                            Dim trivia As SyntaxTrivia = initialTriviaList(j)
                            Select Case trivia.RawKind
                                Case VB.SyntaxKind.WhitespaceTrivia
                                    afterWhiteSpace = True
                                    finalLeadingTrivia = finalLeadingTrivia.Add(trivia)
                                Case VB.SyntaxKind.EndOfLineTrivia
                                    finalLeadingTrivia = finalLeadingTrivia.Add(trivia)
                                    afterWhiteSpace = False
                                    If j < initialTriviaList.Count - 1 Then
                                        If finalLeadingTrivia.Count = 0 Then
                                            finalLeadingTrivia = finalLeadingTrivia.Add(SpaceTrivia)
                                            finalLeadingTrivia = finalLeadingTrivia.Add(LineContinuation)
                                        End If
                                    End If
                                Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                                    If Not finalLeadingTrivia.Last.IsKind(VB.SyntaxKind.LineContinuationTrivia) Then
                                        If Not afterWhiteSpace Then
                                            finalLeadingTrivia = finalLeadingTrivia.Add(SpaceTrivia)
                                        End If
                                        finalLeadingTrivia = finalLeadingTrivia.Add(LineContinuation)
                                    End If

                                    finalLeadingTrivia = finalLeadingTrivia.Add(trivia)
                                    If j < initialTriviaList.Count - 1 AndAlso Not initialTriviaList(j + 1).IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                        finalLeadingTrivia = finalLeadingTrivia.Add(VbEolTrivia)
                                    End If
                                Case VB.SyntaxKind.DisableWarningDirectiveTrivia
                                    GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                                Case VB.SyntaxKind.EnableWarningDirectiveTrivia
                                    GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=True)
                                Case VB.SyntaxKind.LineContinuationTrivia
                                    If finalLeadingTrivia.Last.IsKind(VB.SyntaxKind.LineContinuationTrivia) Then
                                        Continue For
                                    End If
                                    afterWhiteSpace = False
                                    finalLeadingTrivia = finalLeadingTrivia.Add(LineContinuation)
                                Case Else
                                    Stop
                            End Select
                        Next
                        argument = argument.WithLeadingTrivia(finalLeadingTrivia)
                        Dim csName As CSS.IdentifierNameSyntax = TryCast(e.Value.Expression, CSS.IdentifierNameSyntax)
                        Dim vbName As IdentifierNameSyntax = TryCast(argument.Expression, IdentifierNameSyntax)
                        If Not isAssignmentTarget AndAlso e.Value.NameColon Is Nothing AndAlso csName IsNot Nothing AndAlso vbName IsNot Nothing AndAlso argument.NameColonEquals Is Nothing AndAlso
                           Not String.Equals(csName.Identifier.ValueText, vbName.Identifier.ValueText.TrimStart("["c).TrimEnd("]"c), StringComparison.Ordinal) AndAlso
                           Not VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(csName.Identifier.ValueText)) AndAlso
                           TargetElementIsNamed(node, e.Index, csName.Identifier.ValueText) Then
                            ' C# names the element after the variable, and the variable was renamed
                            argument = Factory.SimpleArgument(Factory.NameColonEquals(Factory.IdentifierName(csName.Identifier.ValueText)), argument.Expression.WithoutLeadingTrivia.WithLeadingTrivia(SpaceTrivia)).WithLeadingTrivia(finalLeadingTrivia).WithTrailingTrivia(argument.GetTrailingTrivia)
                        End If
                        If Not isAssignmentTarget AndAlso e.Value.NameColon IsNot Nothing AndAlso argument.NameColonEquals IsNot Nothing AndAlso
                           Not TargetElementIsNamed(node, e.Index, e.Value.NameColon.Name.Identifier.ValueText) Then
                            ' the type the tuple converts to has other names, VB would warn that the name is ignored
                            argument = Factory.SimpleArgument(argument.Expression.WithLeadingTrivia(argument.GetLeadingTrivia)).WithTrailingTrivia(argument.GetTrailingTrivia)
                        End If
                        lArgumentSyntax.Add(argument)
                    Next
                    Return Factory.TupleExpression(Factory.SeparatedList(lArgumentSyntax))
                End If
                For Each a As CSS.ArgumentSyntax In node.Arguments
                    Dim identifier As IdentifierNameSyntax
                    If a.Expression.IsKind(CS.SyntaxKind.IdentifierName) Then
                        identifier = DirectCast(DirectCast(a.Expression, CSS.IdentifierNameSyntax).Accept(Me), IdentifierNameSyntax)
                    Else
                        Dim d As CSS.DeclarationExpressionSyntax = DirectCast(a.Expression, CSS.DeclarationExpressionSyntax)
                        identifier = DirectCast(d.Designation.Accept(Me), IdentifierNameSyntax)
                    End If
                    lArgumentSyntax.Add(Factory.SimpleArgument(identifier))
                Next
                Return Factory.TupleExpression(Factory.SeparatedList(lArgumentSyntax))
            End Function

            ''' <summary>False when the type the tuple converts to has no element of that name there, naming it would only draw the warning that the name is ignored.</summary>
            Private Function TargetElementIsNamed(node As CSS.TupleExpressionSyntax, index As Integer, name As String) As Boolean
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return True
                End If
                Dim target As INamedTypeSymbol = TryCast(_semanticModel.GetTypeInfo(node).ConvertedType, INamedTypeSymbol)
                If target Is Nothing OrElse Not target.IsTupleType OrElse index >= target.TupleElements.Length Then
                    Return True
                End If
                Return String.Equals(target.TupleElements(index).Name, name, StringComparison.OrdinalIgnoreCase)
            End Function

            Public Overrides Function VisitTupleType(node As CSS.TupleTypeSyntax) As VB.VisualBasicSyntaxNode
                Dim tupleElementList As New List(Of TupleElementSyntax)
                tupleElementList.AddRange(node.Elements.Select(Function(a As CSS.TupleElementSyntax) DirectCast(a.Accept(Me), TupleElementSyntax)))
                Return Factory.TupleType(tupleElementList.ToArray)
            End Function

            Public Overrides Function VisitTypeOfExpression(node As CSS.TypeOfExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim nodeType As CSS.GenericNameSyntax = TryCast(node.Type, CSS.GenericNameSyntax)
                If nodeType IsNot Nothing Then
                    Dim argumentList As CSS.TypeArgumentListSyntax = nodeType.TypeArgumentList
                    If argumentList.Arguments.All(Function(a) a.IsKind(CS.SyntaxKind.OmittedTypeArgument)) Then
                        ' typeof(List<>) is GetType(List(Of )), one comma per extra type argument
                        Return Factory.GetTypeExpression(Factory.ParseTypeName($"{nodeType.Identifier.ValueText}(Of {New String(","c, argumentList.Arguments.Count - 1)})"))
                    End If
                End If
                If TypeOf node.Type Is CSS.PredefinedTypeSyntax AndAlso DirectCast(node.Type, CSS.PredefinedTypeSyntax).Keyword.IsKind(CS.SyntaxKind.VoidKeyword) Then
                    ' void has no name in VB, the type is System.Void
                    Return Factory.GetTypeExpression(Factory.ParseTypeName("System.Void")).WithConvertedTriviaFrom(node)
                End If
                Return Factory.GetTypeExpression(GetTypeSyntaxFromPossibleAddressOf(node.Type.Accept(Me)))
            End Function

        End Class

    End Class

End Namespace
