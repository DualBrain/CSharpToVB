' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Operations
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public Class CSharpConverter

        Partial Friend Class NodesVisitor
            Inherits CS.CSharpSyntaxVisitor(Of VB.VisualBasicSyntaxNode)

            ''' <summary>
            ''' A variable a pattern declares, with the expression that gets its value and the condition under which that expression can be evaluated.
            ''' </summary>
            Friend NotInheritable Class PatternBinding
                Friend ReadOnly Name As SyntaxToken
                Friend ReadOnly VbType As VBS.TypeSyntax
                Friend ReadOnly Access As String
                Friend ReadOnly Guard As String

                Friend Sub New(name As SyntaxToken, vbType As VBS.TypeSyntax, access As String, guard As String)
                    Me.Name = name
                    Me.VbType = vbType
                    Me.Access = access
                    Me.Guard = guard
                End Sub

                Friend Function Declaration() As VBS.LocalDeclarationStatementSyntax
                    Dim initializer As String = If(Guard = "", Access, $"If({Guard}, {Access}, Nothing)")
                    Return FactoryDimStatement(Name, Factory.SimpleAsClause(VbType.WithoutTrivia), Factory.EqualsValue(Factory.ParseExpression(initializer))).WithTrailingEol
                End Function

                ''' <summary>
                ''' The declaration for a place where the pattern is known to have matched.
                ''' </summary>
                Friend Function MatchedDeclaration() As VBS.LocalDeclarationStatementSyntax
                    Return FactoryDimStatement(Name, Factory.SimpleAsClause(VbType.WithoutTrivia), Factory.EqualsValue(Factory.ParseExpression(Access))).WithTrailingEol
                End Function
            End Class

            ''' <summary>
            ''' Collects the variables of the pattern being converted, Nothing when the caller can't declare them.
            ''' </summary>
            Private _patternBindings As List(Of PatternBinding)
            Private _patternGuard As String = ""
            ' the pattern of a switch expression arm whose variable the arm declares itself
            Private _designatedPattern As CSS.RecursivePatternSyntax

            Private Shared Function JoinGuard(first As String, second As String) As String
                Return If(first = "", second, $"{first} AndAlso {second}")
            End Function

            ''' <summary>
            ''' The condition of a pattern tested against subject, and the variables it declares.
            ''' </summary>
            Friend Function TryGetCaseCondition(subject As String, pattern As CSS.PatternSyntax, ByRef condition As String, bindings As List(Of PatternBinding)) As Boolean
                Dim savedBindings As List(Of PatternBinding) = _patternBindings
                Dim savedGuard As String = _patternGuard
                _patternBindings = bindings
                _patternGuard = ""
                _deconstructPrelude = New List(Of VBS.StatementSyntax)
                Try
                    Return Me.TryGetPatternCondition(subject, pattern, condition)
                Finally
                    _patternBindings = savedBindings
                    _patternGuard = savedGuard
                End Try
            End Function

            Private Function TryAddBinding(designation As CSS.VariableDesignationSyntax, vbType As VBS.TypeSyntax, access As String, extraGuard As String) As Boolean
                Dim singleVar As CSS.SingleVariableDesignationSyntax = TryCast(designation, CSS.SingleVariableDesignationSyntax)
                If singleVar Is Nothing Then
                    Return designation.IsKind(CS.SyntaxKind.DiscardDesignation)
                End If
                If _patternBindings Is Nothing Then
                    Return False
                End If
                If vbType Is Nothing Then
                    Dim local As ILocalSymbol = TryCast(_semanticModel.GetDeclaredSymbol(singleVar), ILocalSymbol)
                    If local Is Nothing OrElse local.Type.IsErrorType() Then
                        Return False
                    End If
                    vbType = If(local.Type.IsReferenceType, local.Type.WithNullableAnnotation(NullableAnnotation.None), local.Type).ConvertToType
                End If
                Dim guard As String = If(extraGuard = "", _patternGuard, JoinGuard(_patternGuard, extraGuard))
                _patternBindings.Add(New PatternBinding(Me.GenerateSafeVbToken(singleVar.Identifier, singleVar), vbType, access, guard))
                Return True
            End Function

            Public Overrides Function VisitBinaryPattern(node As CSS.BinaryPatternSyntax) As VB.VisualBasicSyntaxNode
                Dim left As VBS.ExpressionSyntax = CType(node.Left.Accept(Me), VBS.ExpressionSyntax)
                Dim right As VBS.ExpressionSyntax = CType(node.Right.Accept(Me), VBS.ExpressionSyntax)
                Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(node).GetExpressionKind()
                Dim operatorToken As SyntaxToken = kind.GetOperatorToken(isReferenceType:=False)
                Return Factory.BinaryExpression(kind, left, operatorToken.With(SpaceTrivia, SpaceTrivia), right).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitConstantPattern(node As CSS.ConstantPatternSyntax) As VB.VisualBasicSyntaxNode
                Return node.Expression.Accept(Me)
            End Function

            Public Overrides Function VisitDeclarationPattern(node As CSS.DeclarationPatternSyntax) As VB.VisualBasicSyntaxNode
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                Dim designation As CSS.SingleVariableDesignationSyntax = DirectCast(node.Designation, CSS.SingleVariableDesignationSyntax)

                Dim expr As VBS.ExpressionSyntax = Factory.ParseExpression($"TryCast({node.Designation.Accept(Me).NormalizeWhitespace.ToFullString}, {node.Type.Accept(Me).NormalizeWhitespace.ToFullString})")

                Dim variableType As VBS.TypeSyntax = DirectCast(node.Type.Accept(Me), VBS.TypeSyntax)

                Dim declarationToBeAdded As VBS.LocalDeclarationStatementSyntax =
                    FactoryDimStatement(Me.GenerateSafeVbToken(designation.Identifier, node),
                                   Factory.SimpleAsClause(variableType),
                                   Factory.EqualsValue(NothingExpression)
                                  )

                Me.AddHoistedDeclaration(statementWithIssue, declarationToBeAdded)
                Return expr
            End Function

            ''' <summary>
            ''' Declares the variable introduced by a pattern (Dim name As type = initializer) ahead of the statement that uses it.
            ''' </summary>
            ''' <summary>
            ''' While a catch filter is converted, the variables it declares are collected here, since there is no statement to put them before.
            ''' </summary>
            Friend _catchFilterDeclarations As List(Of VBS.LocalDeclarationStatementSyntax)

            Private Sub AddHoistedDeclaration(statementWithIssue As CS.CSharpSyntaxNode, declaration As VBS.LocalDeclarationStatementSyntax)
                If _catchFilterDeclarations IsNot Nothing Then
                    _catchFilterDeclarations.Add(declaration)
                Else
                    statementWithIssue.AddMarker(declaration, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                End If
            End Sub

            ''' <summary>
            ''' The variables of reference types that the patterns of a statement declare, in the order they are declared.
            ''' </summary>
            Private ReadOnly _referencePatternVariables As New Dictionary(Of CS.CSharpSyntaxNode, List(Of String))

            Private Sub NotePatternVariableOfReferenceType(statement As CS.CSharpSyntaxNode, name As String)
                Dim names As List(Of String) = Nothing
                If Not _referencePatternVariables.TryGetValue(statement, names) Then
                    names = New List(Of String)
                    _referencePatternVariables(statement) = names
                End If
                names.Add(name)
            End Sub

            ''' <summary>
            ''' All the variables of the patterns of a statement are declared ahead of it, so the test of one pattern that reads a variable of an earlier pattern
            ''' (a is X x and x.Value is Y y) is made only where that variable is not Nothing.
            ''' </summary>
            Private Function GuardedByEarlierPatternVariables(statement As CS.CSharpSyntaxNode, subject As VBS.ExpressionSyntax, initializer As VBS.ExpressionSyntax) As VBS.ExpressionSyntax
                Dim names As List(Of String) = Nothing
                If Not _referencePatternVariables.TryGetValue(statement, names) Then
                    Return initializer
                End If
                Dim used As List(Of String) = names.Where(Function(n As String) subject.DescendantNodesAndSelf().OfType(Of VBS.IdentifierNameSyntax)().Any(Function(i As VBS.IdentifierNameSyntax) String.Equals(i.Identifier.ValueText, n, StringComparison.OrdinalIgnoreCase))).Distinct().ToList()
                If used.Count = 0 Then
                    Return initializer
                End If
                Dim test As String = String.Join(" AndAlso ", used.Select(Function(n As String) $"{n} IsNot Nothing"))
                Return Factory.ParseExpression($"If({test}, {initializer.WithoutTrivia}, Nothing)")
            End Function

            Private Function AddPatternVariable(statementWithIssue As CS.CSharpSyntaxNode, name As SyntaxToken, variableType As VBS.TypeSyntax, initializer As VBS.ExpressionSyntax, condition As VBS.ExpressionSyntax) As VBS.ExpressionSyntax
                Dim dimToBeAdded As VBS.LocalDeclarationStatementSyntax = FactoryDimStatement(name, Factory.SimpleAsClause(variableType), Factory.EqualsValue(initializer)).WithTrailingTrivia(VbEolTrivia)
                If statementWithIssue.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    dimToBeAdded = dimToBeAdded.WithPrependedLeadingTrivia(statementWithIssue.GetLeadingTrivia.ConvertTriviaList())
                End If
                Me.AddHoistedDeclaration(statementWithIssue, dimToBeAdded)
                Return condition
            End Function

            ''' <summary>
            ''' Turns a pattern tested against subject into a VB boolean expression (relational, and/or/not, property, positional, constant).
            ''' Returns False for patterns that declare variables or can't be expressed, so the caller can fall back.
            ''' </summary>
            Private Function TryGetPatternCondition(subject As String, pattern As CSS.PatternSyntax, ByRef condition As String) As Boolean
                Select Case True
                    Case TypeOf pattern Is CSS.ParenthesizedPatternSyntax
                        Dim inner As String = Nothing
                        If Not Me.TryGetPatternCondition(subject, DirectCast(pattern, CSS.ParenthesizedPatternSyntax).Pattern, inner) Then
                            Return False
                        End If
                        condition = $"({inner})"
                        Return True

                    Case TypeOf pattern Is CSS.BinaryPatternSyntax
                        Dim binary As CSS.BinaryPatternSyntax = DirectCast(pattern, CSS.BinaryPatternSyntax)
                        Dim left As String = Nothing
                        Dim right As String = Nothing
                        If Not (Me.TryGetPatternCondition(subject, binary.Left, left) AndAlso Me.TryGetPatternCondition(subject, binary.Right, right)) Then
                            Return False
                        End If
                        condition = $"{left} {If(binary.IsKind(CS.SyntaxKind.AndPattern), "AndAlso", "OrElse")} {right}"
                        Return True

                    Case TypeOf pattern Is CSS.UnaryPatternSyntax
                        Dim innerPattern As CSS.PatternSyntax = DirectCast(pattern, CSS.UnaryPatternSyntax).Pattern
                        Dim constant As CSS.ConstantPatternSyntax = TryCast(innerPattern, CSS.ConstantPatternSyntax)
                        If constant IsNot Nothing AndAlso constant.Expression.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                            condition = $"{subject} IsNot Nothing"
                            Return True
                        End If
                        Dim inner As String = Nothing
                        If Not Me.TryGetPatternCondition(subject, innerPattern, inner) Then
                            Return False
                        End If
                        condition = If(TypeOf innerPattern Is CSS.ParenthesizedPatternSyntax, $"Not {inner}", $"Not ({inner})")
                        Return True

                    Case TypeOf pattern Is CSS.RelationalPatternSyntax
                        Dim relational As CSS.RelationalPatternSyntax = DirectCast(pattern, CSS.RelationalPatternSyntax)
                        condition = $"{subject} {relational.OperatorToken.Text} {relational.Expression.Accept(Me).WithoutTrivia}"
                        Return True

                    Case TypeOf pattern Is CSS.ConstantPatternSyntax
                        Dim constantExpression As CSS.ExpressionSyntax = DirectCast(pattern, CSS.ConstantPatternSyntax).Expression
                        If constantExpression.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                            condition = $"{subject} Is Nothing"
                        ElseIf TypeOf constantExpression IsNot CSS.LiteralExpressionSyntax AndAlso Not _semanticModel.GetConstantValue(constantExpression).HasValue AndAlso
                               (TypeOf _semanticModel.GetSymbolInfo(constantExpression).Symbol Is ITypeSymbol) Then
                            ' a bare type, as in Action => ..., is a type test
                            condition = $"TypeOf {subject} Is {constantExpression.Accept(Me).WithoutTrivia}"
                        Else
                            condition = Me.ConstantPatternCondition(constantExpression, subject, constantExpression.Accept(Me).WithoutTrivia.ToString)
                        End If
                        Return True

                    Case TypeOf pattern Is CSS.DiscardPatternSyntax
                        condition = "True"
                        Return True

                    Case TypeOf pattern Is CSS.VarPatternSyntax AndAlso Not TypeOf pattern.Parent Is CSS.SwitchExpressionArmSyntax
                        ' var x inside a list or property pattern matches anything, the variable gets the element
                        If Not Me.TryAddBinding(DirectCast(pattern, CSS.VarPatternSyntax).Designation, Nothing, subject, "") Then
                            Return False
                        End If
                        condition = "True"
                        Return True

                    Case TypeOf pattern Is CSS.DeclarationPatternSyntax AndAlso Not TypeOf pattern.Parent Is CSS.SwitchExpressionArmSyntax AndAlso _patternBindings IsNot Nothing
                        Dim declaration As CSS.DeclarationPatternSyntax = DirectCast(pattern, CSS.DeclarationPatternSyntax)
                        Dim declaredType As VBS.TypeSyntax = DirectCast(declaration.Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia
                        Dim declarationOperation As IDeclarationPatternOperation = TryCast(_semanticModel.GetOperation(declaration), IDeclarationPatternOperation)
                        If declarationOperation IsNot Nothing AndAlso declarationOperation.InputType IsNot Nothing AndAlso declarationOperation.InputType.IsValueType AndAlso
                           SymbolEqualityComparer.Default.Equals(declarationOperation.InputType, declarationOperation.MatchedType) Then
                            ' a value of exactly this type always matches
                            condition = "True"
                            Return Me.TryAddBinding(declaration.Designation, declaredType, subject, "")
                        End If
                        condition = $"TypeOf {subject} Is {declaredType}"
                        Return Me.TryAddBinding(declaration.Designation, declaredType, $"DirectCast({subject}, {declaredType})", condition)

                    Case TypeOf pattern Is CSS.DeclarationPatternSyntax AndAlso TypeOf pattern.Parent Is CSS.SwitchExpressionArmSyntax AndAlso TypeOf DirectCast(pattern, CSS.DeclarationPatternSyntax).Designation Is CSS.SingleVariableDesignationSyntax
                        ' the variable is declared in the case block of the arm
                        condition = $"TypeOf {subject} Is {DirectCast(pattern, CSS.DeclarationPatternSyntax).Type.Accept(Me).WithoutTrivia}"
                        Return True

                    Case TypeOf pattern Is CSS.TypePatternSyntax
                        condition = $"TypeOf {subject} Is {DirectCast(pattern, CSS.TypePatternSyntax).Type.Accept(Me).WithoutTrivia}"
                        Return True

                    Case TypeOf pattern Is CSS.RecursivePatternSyntax
                        Return Me.TryGetRecursivePatternCondition(subject, DirectCast(pattern, CSS.RecursivePatternSyntax), condition)

                    Case TypeOf pattern Is CSS.ListPatternSyntax
                        Return Me.TryGetListPatternCondition(subject, DirectCast(pattern, CSS.ListPatternSyntax), condition)
                End Select
                Return False
            End Function

            ''' <summary>
            ''' A switch expression whose arms are relational, type, not or parenthesized patterns can't use Select Case on the value,
            ''' so it becomes Select Case True with one condition per arm. Returns Nothing when the arms can't all be expressed that way.
            ''' </summary>
            Private Function TryConvertSwitchExpressionToConditions(node As CSS.SwitchExpressionSyntax) As VBS.ExpressionSyntax
                Dim needsConditions As Boolean = node.Arms.Any(Function(a As CSS.SwitchExpressionArmSyntax)
                                                                    Return a.Pattern.DescendantNodesAndSelf.Any(Function(n As SyntaxNode) TypeOf n Is CSS.RelationalPatternSyntax OrElse TypeOf n Is CSS.TypePatternSyntax OrElse
                                                                                                                  TypeOf n Is CSS.UnaryPatternSyntax OrElse TypeOf n Is CSS.ParenthesizedPatternSyntax OrElse
                                                                                                                  TypeOf n Is CSS.BinaryPatternSyntax OrElse TypeOf n Is CSS.RecursivePatternSyntax OrElse TypeOf n Is CSS.ListPatternSyntax OrElse
                                                                                                                  (TypeOf n Is CSS.DeclarationPatternSyntax AndAlso TypeOf n.Parent Is CSS.SwitchExpressionArmSyntax AndAlso DirectCast(n.Parent, CSS.SwitchExpressionArmSyntax).WhenClause IsNot Nothing AndAlso TypeOf DirectCast(n, CSS.DeclarationPatternSyntax).Designation Is CSS.SingleVariableDesignationSyntax) OrElse
                                                                                                                  (TypeOf n Is CSS.VarPatternSyntax AndAlso TypeOf DirectCast(n, CSS.VarPatternSyntax).Designation Is CSS.SingleVariableDesignationSyntax))
                                                                End Function)
                If Not needsConditions Then
                    Return Nothing
                End If
                Dim governing As VBS.ExpressionSyntax = CType(node.GoverningExpression.Accept(Me), VBS.ExpressionSyntax)
                Dim subject As String = governing.WithoutTrivia.ToString
                Dim subjectName As String = Nothing
                If Not IsRepeatableSubject(governing) Then
                    subjectName = Me.GetUniqueVariableNameInScope(node, "patternSubject", _usedIdentifiers)
                    subject = subjectName
                End If
                Dim conditions As New List(Of String)
                Dim armVariables As New Dictionary(Of CSS.SwitchExpressionArmSyntax, SyntaxToken)
                Dim armTypes As New Dictionary(Of CSS.SwitchExpressionArmSyntax, VBS.TypeSyntax)
                Dim armBindings As New Dictionary(Of CSS.SwitchExpressionArmSyntax, List(Of PatternBinding))
                Dim preludes As New List(Of VBS.StatementSyntax)
                For Each arm As CSS.SwitchExpressionArmSyntax In node.Arms
                    Dim condition As String = Nothing
                    Dim varPattern As CSS.VarPatternSyntax = TryCast(arm.Pattern, CSS.VarPatternSyntax)
                    Dim varDesignation As CSS.SingleVariableDesignationSyntax = TryCast(varPattern?.Designation, CSS.SingleVariableDesignationSyntax)
                    If varDesignation IsNot Nothing Then
                        ' var x matches anything, the variable is declared inside the case block
                        condition = "True"
                        armVariables.Add(arm, Me.GenerateSafeVbToken(varDesignation.Identifier, node))
                    Else
                        Dim bindings As New List(Of PatternBinding)
                        Dim recursiveArm As CSS.RecursivePatternSyntax = TryCast(arm.Pattern, CSS.RecursivePatternSyntax)
                        If TypeOf recursiveArm?.Designation Is CSS.SingleVariableDesignationSyntax Then
                            _designatedPattern = recursiveArm
                        End If
                        Dim matched As Boolean = Me.TryGetCaseCondition(subject, arm.Pattern, condition, bindings)
                        _designatedPattern = Nothing
                        If Not matched Then
                            Return Nothing
                        End If
                        armBindings.Add(arm, bindings)
                        preludes.AddRange(Me.TakeDeconstructPrelude())
                    End If
                    Dim declarationPattern As CSS.DeclarationPatternSyntax = TryCast(arm.Pattern, CSS.DeclarationPatternSyntax)
                    Dim declaredDesignation As CSS.SingleVariableDesignationSyntax = TryCast(declarationPattern?.Designation, CSS.SingleVariableDesignationSyntax)
                    If declaredDesignation IsNot Nothing Then
                        armVariables.Add(arm, Me.GenerateSafeVbToken(declaredDesignation.Identifier, node))
                        armTypes.Add(arm, DirectCast(declarationPattern.Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia)
                    Else
                        ' { Length: 2 } list, the variable has the type that was matched
                        Dim recursivePattern As CSS.RecursivePatternSyntax = TryCast(arm.Pattern, CSS.RecursivePatternSyntax)
                        declaredDesignation = TryCast(recursivePattern?.Designation, CSS.SingleVariableDesignationSyntax)
                        If declaredDesignation IsNot Nothing Then
                            armVariables.Add(arm, Me.GenerateSafeVbToken(declaredDesignation.Identifier, node))
                            If recursivePattern.Type IsNot Nothing Then
                                armTypes.Add(arm, DirectCast(recursivePattern.Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia)
                            Else
                                Dim matchedType As ITypeSymbol = TryCast(_semanticModel.GetOperation(recursivePattern), IRecursivePatternOperation)?.MatchedType
                                If matchedType IsNot Nothing Then
                                    armTypes.Add(arm, matchedType.ConvertToType.WithoutTrivia)
                                End If
                            End If
                        End If
                    End If
                    If arm.WhenClause IsNot Nothing Then
                        Dim whenText As String = arm.WhenClause.Accept(Me).WithoutTrivia.ToString
                        If declaredDesignation IsNot Nothing Then
                            ' The variable isn't declared yet where the condition is evaluated
                            whenText = System.Text.RegularExpressions.Regex.Replace(whenText, $"\b{System.Text.RegularExpressions.Regex.Escape(armVariables(arm).ValueText)}\b", $"DirectCast({subject}, {armTypes(arm)})")
                        End If
                        If varDesignation IsNot Nothing Then
                            ' The variable isn't declared yet where the condition is evaluated
                            whenText = System.Text.RegularExpressions.Regex.Replace(whenText, $"\b{System.Text.RegularExpressions.Regex.Escape(armVariables(arm).ValueText)}\b", subject)
                        End If
                        If armBindings.ContainsKey(arm) Then
                            For Each binding As PatternBinding In armBindings(arm)
                                whenText = System.Text.RegularExpressions.Regex.Replace(whenText, $"\b{System.Text.RegularExpressions.Regex.Escape(binding.Name.ValueText)}\b", $"({binding.Access})")
                            Next
                        End If
                        condition = If(condition = "True", whenText, $"{condition} AndAlso {whenText}")
                    End If
                    conditions.Add(condition)
                Next

                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                Dim resultNameToken As SyntaxToken = Factory.Identifier(Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers))
                Dim resultIdentifier As VBS.IdentifierNameSyntax = Factory.IdentifierName(resultNameToken)
                Dim typeInf As TypeInfo = _semanticModel.GetTypeInfo(node.Arms(0).Expression)
                Dim asClause As VBS.AsClauseSyntax = Nothing
                If typeInf.Type IsNot Nothing AndAlso Not typeInf.Type.IsErrorType Then
                    If TypeOf typeInf.Type Is INamedTypeSymbol AndAlso typeInf.Type.IsTupleType Then
                        asClause = Factory.SimpleAsClause(typeInf.Type.ToString.ConvertCsStringToName.WithLeadingTrivia(SpaceTrivia))
                    Else
                        asClause = Factory.SimpleAsClause(typeInf.Type.ConvertToType.WithLeadingTrivia(SpaceTrivia))
                    End If
                End If

                Dim blocks As New SyntaxList(Of VBS.CaseBlockSyntax)
                For Each e As IndexClass(Of CSS.SwitchExpressionArmSyntax) In node.Arms.WithIndex
                    Dim statements As SyntaxList(Of VBS.StatementSyntax)
                    Dim armConditional As CSS.ConditionalExpressionSyntax = TryCast(e.Value.Expression, CSS.ConditionalExpressionSyntax)
                    Dim vbNode As VB.VisualBasicSyntaxNode = Nothing
                    If armConditional IsNot Nothing AndAlso Me.IsRewriterOn(RewriterOptions.ThrowInSwitchArm) AndAlso
                       (armConditional.WhenTrue.IsKind(CS.SyntaxKind.ThrowExpression) <> armConditional.WhenFalse.IsKind(CS.SyntaxKind.ThrowExpression)) Then
                        ' c ? x : throw ..., the throw is for this arm only, so it stays in the arm
                        Dim throwsWhenTrue As Boolean = armConditional.WhenTrue.IsKind(CS.SyntaxKind.ThrowExpression)
                        Dim armValue As CSS.ExpressionSyntax = If(throwsWhenTrue, armConditional.WhenFalse, armConditional.WhenTrue)
                        Dim armThrow As CSS.ExpressionSyntax = If(throwsWhenTrue, armConditional.WhenTrue, armConditional.WhenFalse)
                        Dim armCondition As String = armConditional.Condition.Accept(Me).WithoutTrivia.NormalizeWhitespace().ToString
                        Dim valueText As String = armValue.Accept(Me).WithoutTrivia.NormalizeWhitespace().ToString
                        Dim throwText As String = armThrow.Accept(Me).WithoutTrivia.NormalizeWhitespace().ToString
                        If throwsWhenTrue Then
                            armCondition = $"Not ({armCondition})"
                        End If
                        statements = Factory.SingletonList(Factory.ParseExecutableStatement($"If {armCondition} Then{vbCrLf}{resultNameToken.ValueText} = {valueText}{vbCrLf}Else{vbCrLf}{throwText}{vbCrLf}End If{vbCrLf}").WithTrailingEol)
                    Else
                        vbNode = e.Value.Expression.Accept(Me)
                    End If
                    If vbNode Is Nothing Then
                    ElseIf vbNode.IsKind(VB.SyntaxKind.ThrowStatement) Then
                        statements = Factory.SingletonList(DirectCast(vbNode, VBS.StatementSyntax))
                    Else
                        Dim expr As VBS.ExpressionSyntax = CType(vbNode, VBS.ExpressionSyntax)
                        Dim savedLeadingTrivia As SyntaxTriviaList = expr.GetLeadingTrivia
                        statements = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(resultIdentifier,
                                                                                                                     expr.WithLeadingTrivia(SpaceTrivia).WithTrailingEol
                                                                                                                    ).WithLeadingTrivia(savedLeadingTrivia))
                    End If
                    If armBindings.ContainsKey(e.Value) Then
                        For Each binding As PatternBinding In Enumerable.Reverse(armBindings(e.Value))
                            statements = statements.Insert(0, binding.MatchedDeclaration())
                        Next
                    End If
                    If armVariables.ContainsKey(e.Value) Then
                        If armTypes.ContainsKey(e.Value) Then
                            statements = statements.Insert(0, FactoryDimStatement(armVariables(e.Value), Factory.SimpleAsClause(armTypes(e.Value).WithLeadingTrivia(SpaceTrivia)), Factory.EqualsValue(Factory.ParseExpression($"DirectCast({subject}, {armTypes(e.Value)})").WithLeadingTrivia(SpaceTrivia))).WithTrailingEol)
                        Else
                            statements = statements.Insert(0, FactoryDimStatement(armVariables(e.Value), asClause:=Nothing, Factory.EqualsValue(Factory.ParseExpression(subject).WithLeadingTrivia(SpaceTrivia))).WithTrailingEol)
                        End If
                    End If
                    If e.IsLast AndAlso conditions(e.Index) = "True" Then
                        blocks = blocks.Add(Factory.CaseElseBlock(Factory.CaseElseStatement(Factory.ElseCaseClause).WithConvertedLeadingTriviaFrom(e.Value).WithTrailingEol, statements))
                    Else
                        Dim caseStatement As VBS.CaseStatementSyntax = Factory.CaseStatement(Factory.SimpleCaseClause(Factory.ParseExpression(conditions(e.Index)).WithLeadingTrivia(SpaceTrivia)))
                        blocks = blocks.Add(Factory.CaseBlock(caseStatement.WithTrailingEol, statements))
                    End If
                Next
                If blocks.Count > 0 AndAlso Not blocks.Last().IsKind(VB.SyntaxKind.CaseElseBlock) Then
                    ' C# throws when no arm matches, and the result is not left without a value
                    blocks = blocks.Add(Factory.CaseElseBlock(Factory.CaseElseStatement(Factory.ElseCaseClause).WithTrailingEol,
                                                              Factory.SingletonList(Factory.ParseExecutableStatement("Throw New System.InvalidOperationException()").WithTrailingEol)))
                End If
                Dim selectCaseStatement As VBS.SelectStatementSyntax = Factory.SelectStatement(SelectKeyword, CaseKeyword.WithTrailingTrivia(SpaceTrivia), Factory.TrueLiteralExpression(TrueKeyword))
                Dim endSelectStmt As VBS.EndBlockStatementSyntax = Factory.EndBlockStatement(VB.SyntaxKind.EndSelectStatement, EndKeyword, SelectKeyword).WithConvertedTriviaFrom(node.CloseBraceToken)
                If subjectName IsNot Nothing Then
                    statementWithIssue.AddMarker(FactoryDimStatement(subjectName, asClause:=Nothing, Factory.EqualsValue(governing)).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                End If
                For Each prelude As VBS.StatementSyntax In preludes
                    statementWithIssue.AddMarker(prelude, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                Next
                statementWithIssue.AddMarker(FactoryDimStatement(resultNameToken, asClause, initializer:=Nothing).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                statementWithIssue.AddMarker(Factory.SelectBlock(selectCaseStatement, blocks, endSelectStmt), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                Return resultIdentifier
            End Function

            Private Function TryGetListPatternCondition(subject As String, pattern As CSS.ListPatternSyntax, ByRef condition As String) As Boolean
                If pattern.Designation IsNot Nothing Then
                    Return False
                End If
                Dim listOperation As IListPatternOperation = TryCast(_semanticModel.GetOperation(pattern), IListPatternOperation)
                If listOperation Is Nothing OrElse listOperation.LengthSymbol Is Nothing Then
                    Return False
                End If
                Dim lengthName As String = listOperation.LengthSymbol.Name
                Dim items As SeparatedSyntaxList(Of CSS.PatternSyntax) = pattern.Patterns
                Dim sliceIndex As Integer = -1
                For i As Integer = 0 To items.Count - 1
                    If TypeOf items(i) Is CSS.SlicePatternSyntax Then
                        sliceIndex = i
                    End If
                Next

                Dim parts As New List(Of String)
                If listOperation.InputType IsNot Nothing AndAlso listOperation.InputType.IsReferenceType Then
                    parts.Add($"{subject} IsNot Nothing")
                End If
                Dim fixedCount As Integer = If(sliceIndex >= 0, items.Count - 1, items.Count)
                parts.Add($"{subject}.{lengthName} {If(sliceIndex >= 0, ">=", "=")} {fixedCount}")

                ' what has to hold before an element can be read
                Dim savedGuard As String = _patternGuard
                _patternGuard = JoinGuard(_patternGuard, String.Join(" AndAlso ", parts))
                Try
                    Return Me.AddListElementConditions(subject, items, sliceIndex, lengthName, parts, condition)
                Finally
                    _patternGuard = savedGuard
                End Try
            End Function

            Private Function AddListElementConditions(subject As String, items As SeparatedSyntaxList(Of CSS.PatternSyntax), sliceIndex As Integer, lengthName As String, parts As List(Of String), ByRef condition As String) As Boolean
                For i As Integer = 0 To items.Count - 1
                    If i = sliceIndex Then
                        Dim slicePattern As CSS.SlicePatternSyntax = DirectCast(items(i), CSS.SlicePatternSyntax)
                        If slicePattern.Pattern IsNot Nothing Then
                            ' ..var x or ..[1, 2] is about the elements the slice leaves over
                            Dim sliceOperation As ISlicePatternOperation = TryCast(_semanticModel.GetOperation(slicePattern), ISlicePatternOperation)
                            If sliceOperation Is Nothing Then
                                Return False
                            End If
                            Dim fixedCount As Integer = items.Count - 1
                            Dim sliceLength As String = $"{subject}.{lengthName} - {fixedCount}"
                            Dim slice As String
                            If sliceOperation.SliceSymbol IsNot Nothing Then
                                slice = $"{subject}.{sliceOperation.SliceSymbol.Name}({i}, {sliceLength})"
                            ElseIf TypeOf sliceOperation.InputType Is IArrayTypeSymbol Then
                                slice = $"System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray({subject}, New System.Range(New System.Index({i}), New System.Index({items.Count - i - 1}, True)))"
                            Else
                                Return False
                            End If
                            Dim sliceCondition As String = Nothing
                            If Not Me.TryGetPatternCondition(slice, slicePattern.Pattern, sliceCondition) Then
                                Return False
                            End If
                            If sliceCondition <> "True" Then
                                parts.Add(sliceCondition)
                            End If
                        End If
                        Continue For
                    End If
                    Dim element As String
                    If sliceIndex >= 0 AndAlso i > sliceIndex Then
                        element = $"{subject}({subject}.{lengthName} - {items.Count - i})"
                    Else
                        element = $"{subject}({i})"
                    End If
                    Dim subCondition As String = Nothing
                    If Not Me.TryGetPatternCondition(element, items(i), subCondition) Then
                        Return False
                    End If
                    If subCondition <> "True" Then
                        parts.Add(subCondition)
                    End If
                Next
                condition = String.Join(" AndAlso ", parts)
                Return True
            End Function

            ''' <summary>
            ''' The condition of a pattern inside another one, variables it declares can only be read once what came before it holds.
            ''' </summary>
            Private Function TryGetSubpatternCondition(subject As String, pattern As CSS.PatternSyntax, before As List(Of String), ByRef condition As String) As Boolean
                Dim savedGuard As String = _patternGuard
                If before.Count > 0 Then
                    _patternGuard = JoinGuard(_patternGuard, String.Join(" AndAlso ", before))
                End If
                Try
                    Return Me.TryGetPatternCondition(subject, pattern, condition)
                Finally
                    _patternGuard = savedGuard
                End Try
            End Function

            ''' <summary>
            ''' Statements that have to run before the statement with the pattern, they fill the variables a Deconstruct method gives
            ''' </summary>
            Private _deconstructPrelude As List(Of VBS.StatementSyntax)

            ''' <summary>
            ''' The statements to put before the statement that has the pattern last given to TryGetCaseCondition, after the declaration of its subject
            ''' </summary>
            Friend Function TakeDeconstructPrelude() As List(Of VBS.StatementSyntax)
                Dim prelude As List(Of VBS.StatementSyntax) = _deconstructPrelude
                _deconstructPrelude = Nothing
                Return If(prelude, New List(Of VBS.StatementSyntax))
            End Function

            ''' <summary>
            ''' Records and the like name the parameters of Deconstruct after their properties, so the properties are the values
            ''' </summary>
            Private Shared Function IsRecordLike(deconstructMethod As IMethodSymbol, matchedType As ITypeSymbol, count As Integer) As Boolean
                If deconstructMethod.Parameters.Length < count Then
                    Return False
                End If
                Return deconstructMethod.Parameters.Take(count).All(Function(p As IParameterSymbol) matchedType.GetMembers().Any(Function(m As ISymbol) m.Kind <> SymbolKind.Method AndAlso String.Equals(m.Name, p.Name, StringComparison.Ordinal)))
            End Function

            ''' <summary>
            ''' Declares a variable per out parameter of the Deconstruct method and calls it when the pattern so far holds,
            ''' returns the names of the variables, Nothing when that can't be done.
            ''' </summary>
            Private Function TryAddDeconstructCall(subject As String, deconstructMethod As IMethodSymbol, matchedType As ITypeSymbol, count As Integer, guard As String, node As CS.CSharpSyntaxNode) As List(Of String)
                If _deconstructPrelude Is Nothing OrElse _catchFilterDeclarations IsNot Nothing OrElse matchedType Is Nothing OrElse matchedType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    Return Nothing
                End If
                Dim outParameters As List(Of IParameterSymbol) = deconstructMethod.Parameters.Where(Function(p As IParameterSymbol) p.RefKind = RefKind.Out).ToList
                If outParameters.Count <> count Then
                    Return Nothing
                End If
                Dim names As New List(Of String)
                For Each parameter As IParameterSymbol In outParameters
                    If parameter.Type.IsErrorType Then
                        Return Nothing
                    End If
                    Dim parameterName As String = parameter.Name
                    Dim name As String = Me.GetUniqueVariableNameInScope(node, $"deconstructed{Char.ToUpperInvariant(parameterName(0))}{parameterName.Substring(1)}", _usedIdentifiers)
                    Dim typeName As String = If(TypeOf parameter.Type Is INamedTypeSymbol AndAlso parameter.Type.IsTupleType,
                                                parameter.Type.ToString.ConvertCsStringToName.ToString,
                                                parameter.Type.ConvertToType.ToString)
                    _deconstructPrelude.Add(Factory.ParseExecutableStatement($"Dim {name} As {typeName.Trim}").WithTrailingEol)
                    names.Add(name)
                Next
                Dim callStatement As String = $"{subject}.Deconstruct({String.Join(", ", names)})"
                _deconstructPrelude.Add(Factory.ParseExecutableStatement(If(guard = "", callStatement, $"If {guard} Then {callStatement}")).WithTrailingEol)
                Return names
            End Function

            Private Function TryGetRecursivePatternCondition(subject As String, pattern As CSS.RecursivePatternSyntax, ByRef condition As String) As Boolean
                ' { X: 1 } p declares a variable, leave that to the caller
                If pattern.Designation IsNot Nothing AndAlso pattern IsNot _designatedPattern Then
                    Return False
                End If
                Dim patternOperation As IRecursivePatternOperation = TryCast(_semanticModel.GetOperation(pattern), IRecursivePatternOperation)
                If patternOperation Is Nothing Then
                    Return False
                End If

                Dim inputType As ITypeSymbol = patternOperation.InputType
                Dim parts As New List(Of String)
                If pattern.Type IsNot Nothing Then
                    parts.Add($"TypeOf {subject} Is {pattern.Type.Accept(Me).WithoutTrivia}")
                ElseIf inputType IsNot Nothing AndAlso (inputType.IsReferenceType OrElse inputType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T) Then
                    parts.Add($"{subject} IsNot Nothing")
                End If

                If pattern.Type IsNot Nothing AndAlso inputType IsNot Nothing AndAlso Not SymbolEqualityComparer.Default.Equals(inputType, patternOperation.MatchedType) Then
                    ' the members belong to the type that was tested for, not to what was given
                    subject = $"DirectCast({subject}, {pattern.Type.Accept(Me).WithoutTrivia})"
                End If

                If pattern.PositionalPatternClause IsNot Nothing Then
                    Dim positional As SeparatedSyntaxList(Of CSS.SubpatternSyntax) = pattern.PositionalPatternClause.Subpatterns
                    Dim matchedType As ITypeSymbol = If(patternOperation.MatchedType, inputType)
                    Dim tupleType As INamedTypeSymbol = TryCast(matchedType, INamedTypeSymbol)
                    Dim deconstructed As List(Of String) = Nothing
                    Dim deconstructSymbol As IMethodSymbol = TryCast(patternOperation.DeconstructSymbol, IMethodSymbol)
                    If patternOperation.DeconstructSymbol IsNot Nothing AndAlso deconstructSymbol Is Nothing Then
                        Return False
                    End If
                    If deconstructSymbol IsNot Nothing AndAlso Not Me.IsRecordLike(deconstructSymbol, matchedType, positional.Count) Then
                        ' the Deconstruct method fills variables through its out parameters, which an expression can't do
                        deconstructed = Me.TryAddDeconstructCall(subject, deconstructSymbol, matchedType, positional.Count, JoinGuard(_patternGuard, String.Join(" AndAlso ", parts)), pattern)
                        If deconstructed Is Nothing Then
                            Return False
                        End If
                    End If
                    For Each e As IndexClass(Of CSS.SubpatternSyntax) In positional.WithIndex
                        Dim memberAccess As String = Nothing
                        If deconstructed IsNot Nothing Then
                            memberAccess = deconstructed(e.Index)
                        ElseIf deconstructSymbol IsNot Nothing Then
                            memberAccess = $"{subject}.{deconstructSymbol.Parameters.ElementAtOrDefault(e.Index)?.Name}"
                        ElseIf tupleType IsNot Nothing AndAlso tupleType.IsTupleType Then
                            Dim memberName As String = tupleType.TupleElements.ElementAtOrDefault(e.Index)?.Name
                            If memberName IsNot Nothing Then
                                memberAccess = $"{subject}.{memberName}"
                            End If
                        End If
                        If memberAccess Is Nothing Then
                            Return False
                        End If
                        Dim subCondition As String = Nothing
                        If Not Me.TryGetSubpatternCondition(memberAccess, e.Value.Pattern, parts, subCondition) Then
                            Return False
                        End If
                        If subCondition <> "True" Then
                            parts.Add(subCondition)
                        End If
                    Next
                End If

                If pattern.PropertyPatternClause IsNot Nothing Then
                    For Each subpattern As CSS.SubpatternSyntax In pattern.PropertyPatternClause.Subpatterns
                        If subpattern.ExpressionColon Is Nothing Then
                            Return False
                        End If
                        Dim subCondition As String = Nothing
                        If Not Me.TryGetSubpatternCondition($"{subject}.{subpattern.ExpressionColon.Expression}", subpattern.Pattern, parts, subCondition) Then
                            Return False
                        End If
                        If subCondition <> "True" Then
                            parts.Add(subCondition)
                        End If
                    Next
                End If

                condition = If(parts.Any, String.Join(" AndAlso ", parts), "True")
                Return True
            End Function

            ''' <summary>
            ''' True when the subject can be repeated in the generated condition without re-evaluating anything.
            ''' </summary>
            Friend Shared Function IsRepeatableSubject(expression As VBS.ExpressionSyntax) As Boolean
                Select Case True
                    Case TypeOf expression Is VBS.IdentifierNameSyntax, TypeOf expression Is VBS.MeExpressionSyntax
                        Return True
                    Case TypeOf expression Is VBS.MemberAccessExpressionSyntax
                        Return IsRepeatableSubject(DirectCast(expression, VBS.MemberAccessExpressionSyntax).Expression)
                End Select
                Return False
            End Function

            Public Overrides Function VisitIsPatternExpression(node As CSS.IsPatternExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim pattern As CSS.PatternSyntax = node.Pattern
                Dim vbExpr As VBS.ExpressionSyntax = DirectCast(node.Expression.Accept(Me), VBS.ExpressionSyntax)
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                ' A span can't be compared with = to a string, SequenceEqual compares the characters
                Dim constantStringPattern As CSS.ConstantPatternSyntax = TryCast(pattern, CSS.ConstantPatternSyntax)
                If constantStringPattern IsNot Nothing AndAlso constantStringPattern.Expression.IsKind(CS.SyntaxKind.StringLiteralExpression) Then
                    Dim subjectType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                    If subjectType IsNot Nothing AndAlso (subjectType.Name = "Span" OrElse subjectType.Name = "ReadOnlySpan") Then
                        Return Factory.ParseExpression($"System.MemoryExtensions.SequenceEqual({vbExpr.WithoutTrivia}, {constantStringPattern.Expression.Accept(Me).WithoutTrivia}.AsSpan())")
                    End If
                End If
                ' Patterns that are really just conditions: relational, and/or/not, property and positional
                Dim needsCondition As Boolean = TypeOf pattern Is CSS.RecursivePatternSyntax OrElse TypeOf pattern Is CSS.BinaryPatternSyntax OrElse
                                                TypeOf pattern Is CSS.RelationalPatternSyntax OrElse TypeOf pattern Is CSS.ParenthesizedPatternSyntax OrElse
                                                TypeOf pattern Is CSS.ListPatternSyntax
                Dim negatedPattern As CSS.UnaryPatternSyntax = TryCast(pattern, CSS.UnaryPatternSyntax)
                If negatedPattern IsNot Nothing AndAlso (TypeOf negatedPattern.Pattern Is CSS.RecursivePatternSyntax OrElse TypeOf negatedPattern.Pattern Is CSS.BinaryPatternSyntax OrElse
                                                         TypeOf negatedPattern.Pattern Is CSS.RelationalPatternSyntax OrElse TypeOf negatedPattern.Pattern Is CSS.ParenthesizedPatternSyntax OrElse TypeOf negatedPattern.Pattern Is CSS.ListPatternSyntax) Then
                    needsCondition = True
                End If
                If needsCondition Then
                    Dim subject As String = vbExpr.WithoutTrivia.ToString
                    Dim tempName As String = Nothing
                    If Not IsRepeatableSubject(vbExpr) Then
                        ' Evaluate a complex subject once
                        tempName = Me.GetUniqueVariableNameInScope(node, "patternSubject", _usedIdentifiers)
                        subject = tempName
                    End If
                    Dim condition As String = Nothing
                    Dim isBindings As New List(Of PatternBinding)
                    If Me.TryGetCaseCondition(subject, pattern, condition, isBindings) Then
                        If tempName IsNot Nothing Then
                            statementWithIssue.AddMarker(FactoryDimStatement(tempName, asClause:=Nothing, Factory.EqualsValue(vbExpr)).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                        End If
                        For Each prelude As VBS.StatementSyntax In Me.TakeDeconstructPrelude()
                            statementWithIssue.AddMarker(prelude, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                        Next
                        For Each binding As PatternBinding In isBindings
                            Me.AddHoistedDeclaration(statementWithIssue, binding.Declaration())
                        Next
                        Dim conditionExpression As VBS.ExpressionSyntax = Factory.ParseExpression(condition)
                        If TypeOf node.Parent Is CSS.BinaryExpressionSyntax OrElse TypeOf node.Parent Is CSS.PrefixUnaryExpressionSyntax Then
                            conditionExpression = Factory.ParenthesizedExpression(conditionExpression)
                        End If
                        Return conditionExpression
                    End If
                End If

                Dim reportCheckCorrectness As Boolean
                Dim expr As VBS.ExpressionSyntax
                Dim varType As VBS.TypeSyntax
                Select Case True
                    Case TypeOf pattern Is CSS.DeclarationPatternSyntax
                        Dim declarationPattern As CSS.DeclarationPatternSyntax = DirectCast(pattern, CSS.DeclarationPatternSyntax)
                        Dim designationNameToken As SyntaxToken
                        If TypeOf declarationPattern.Designation Is CSS.SingleVariableDesignationSyntax Then
                            Dim designation As CSS.SingleVariableDesignationSyntax = DirectCast(declarationPattern.Designation, CSS.SingleVariableDesignationSyntax)
                            designationNameToken = Me.GenerateSafeVbToken(designation.Identifier, node)
                            Me.RecordDeclaredLocalName(designation, designationNameToken)
                        ElseIf TypeOf declarationPattern.Designation Is CSS.DiscardDesignationSyntax Then
                            designationNameToken = Factory.Identifier(Me.GetUniqueVariableNameInScope(node, "_1", _usedIdentifiers))
                        End If

                        varType = CType(declarationPattern.Type.Accept(Me), VBS.TypeSyntax)

                        ' o is T (discard): nothing to assign
                        If TypeOf declarationPattern.Designation Is CSS.DiscardDesignationSyntax Then
                            Return Me.TypeTestExpression(node.Expression, vbExpr, varType, declarationPattern.Type)
                        End If

                        ' o is T t: declare t before the statement, assigned from o, and test the result.
                        Dim patternType As ITypeSymbol = _semanticModel.GetTypeInfo(declarationPattern.Type).Type
                        Dim initializer As VBS.ExpressionSyntax
                        If patternType IsNot Nothing AndAlso patternType.IsReferenceType Then
                            ' TryCast only works on reference types
                            expr = Factory.IdentifierName(designationNameToken).WithoutTrivia
                            initializer = Me.GuardedByEarlierPatternVariables(statementWithIssue, vbExpr, Factory.TryCastExpression(Me.ThroughObjectWhenAnotherInstance(node.Expression, vbExpr, patternType), varType))
                            Me.NotePatternVariableOfReferenceType(statementWithIssue, designationNameToken.ValueText)
                            Return AddPatternVariable(statementWithIssue, designationNameToken, varType, initializer, Factory.IsNotExpression(expr, NothingExpression))
                        End If
                        ' Value types (and unconstrained generics) can't be TryCast: test first, then convert.
                        Dim subjectSymbol As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                        Dim subjectIsNullable As Boolean = subjectSymbol IsNot Nothing AndAlso subjectSymbol.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T
                        If subjectIsNullable Then
                            initializer = Factory.ParseExpression($"If({vbExpr.WithoutTrivia.ToString}.HasValue, {vbExpr.WithoutTrivia.ToString}.Value, Nothing)")
                        Else
                            Dim testedType As String = If(TypeOf varType Is VBS.NullableTypeSyntax, DirectCast(varType, VBS.NullableTypeSyntax).ElementType.WithoutTrivia.ToString, varType.WithoutTrivia.ToString)
                            initializer = Factory.ParseExpression($"If(TypeOf {vbExpr.WithoutTrivia.ToString} Is {testedType}, DirectCast({vbExpr.WithoutTrivia.ToString}, {varType.WithoutTrivia.ToString}), Nothing)")
                        End If
                        initializer = Me.GuardedByEarlierPatternVariables(statementWithIssue, vbExpr, initializer)
                        Return AddPatternVariable(statementWithIssue, designationNameToken, varType, initializer, Me.TypeTestExpression(node.Expression, vbExpr, varType, declarationPattern.Type))
                    Case TypeOf pattern Is CSS.ConstantPatternSyntax
                        Dim constantOfPattern As CSS.ExpressionSyntax = DirectCast(pattern, CSS.ConstantPatternSyntax).Expression
                        If Not constantOfPattern.IsKind(CS.SyntaxKind.NullLiteralExpression) AndAlso _semanticModel.GetConstantValue(constantOfPattern).HasValue Then
                            ' a value is compared with the value, not as a reference
                            Return Factory.ParseExpression(Me.ConstantPatternCondition(constantOfPattern, vbExpr.WithoutTrivia.ToString, constantOfPattern.Accept(Me).WithoutTrivia.ToString))
                        End If
                        Return Factory.IsExpression(vbExpr, DirectCast(node.Pattern.Accept(Me), VBS.ExpressionSyntax))
                    Case TypeOf pattern Is CSS.UnaryPatternSyntax
                        Dim unaryPattern As CSS.UnaryPatternSyntax = DirectCast(node.Pattern, CSS.UnaryPatternSyntax)
                        If pattern.IsKind(CS.SyntaxKind.NotPattern) Then
                            Select Case True
                                Case TypeOf unaryPattern.Pattern Is CSS.ConstantPatternSyntax AndAlso Not DirectCast(unaryPattern.Pattern, CSS.ConstantPatternSyntax).Expression.IsKind(CS.SyntaxKind.NullLiteralExpression) AndAlso
                                     _semanticModel.GetConstantValue(DirectCast(unaryPattern.Pattern, CSS.ConstantPatternSyntax).Expression).HasValue
                                    Dim negatedConstant As CSS.ExpressionSyntax = DirectCast(unaryPattern.Pattern, CSS.ConstantPatternSyntax).Expression
                                    Return Factory.ParseExpression($"Not ({Me.ConstantPatternCondition(negatedConstant, vbExpr.WithoutTrivia.ToString, negatedConstant.Accept(Me).WithoutTrivia.ToString)})")
                                Case TypeOf unaryPattern.Pattern Is CSS.ConstantPatternSyntax AndAlso
                                     TypeOf _semanticModel.GetSymbolInfo(DirectCast(unaryPattern.Pattern, CSS.ConstantPatternSyntax).Expression).Symbol Is ITypeSymbol
                                    ' x is not T, where T parses as a constant, is a type test
                                    Dim notTypeName As VBS.ExpressionSyntax = DirectCast(DirectCast(unaryPattern.Pattern, CSS.ConstantPatternSyntax).Expression.Accept(Me), VBS.ExpressionSyntax)
                                    Return Factory.ParseExpression($"Not TypeOf {vbExpr.WithoutTrivia} Is {notTypeName.WithoutTrivia}")
                                Case TypeOf unaryPattern.Pattern Is CSS.ConstantPatternSyntax
                                    Return Factory.IsNotExpression(left:=vbExpr, right:=DirectCast(unaryPattern.Pattern.Accept(Me), VBS.ExpressionSyntax))
                                Case TypeOf unaryPattern.Pattern Is CSS.ParenthesizedPatternSyntax
                                    Dim bExpr As CSS.BinaryPatternSyntax = TryCast(CType(unaryPattern.Pattern, CSS.ParenthesizedPatternSyntax).Pattern, CSS.BinaryPatternSyntax)
                                    If bExpr IsNot Nothing Then
                                        Dim kind As VB.SyntaxKind = CS.CSharpExtensions.Kind(bExpr).GetExpressionKind()
                                        Dim operatorToken As SyntaxToken = kind.GetOperatorToken(isReferenceType:=False)
                                        Return Factory.BinaryExpression(kind, Factory.NotEqualsExpression(vbExpr, CType(bExpr.Left.Accept(Me), VBS.ExpressionSyntax)), operatorToken, Factory.NotEqualsExpression(vbExpr, CType(bExpr.Right.Accept(Me), VBS.ExpressionSyntax)))
                                    End If
                                Case TypeOf unaryPattern.Pattern Is CSS.TypePatternSyntax
                                    Dim notType As VBS.TypeSyntax = CType(DirectCast(unaryPattern.Pattern, CSS.TypePatternSyntax).Type.Accept(Me), VBS.TypeSyntax)
                                    Return Factory.ParseExpression($"Not TypeOf {vbExpr.WithoutTrivia} Is {notType.WithoutTrivia}")
                                Case TypeOf unaryPattern.Pattern Is CSS.DeclarationPatternSyntax
                                    Dim notDeclaration As CSS.DeclarationPatternSyntax = DirectCast(unaryPattern.Pattern, CSS.DeclarationPatternSyntax)
                                    Dim notType As VBS.TypeSyntax = CType(notDeclaration.Type.Accept(Me), VBS.TypeSyntax)
                                    Dim notDesignation As CSS.SingleVariableDesignationSyntax = TryCast(notDeclaration.Designation, CSS.SingleVariableDesignationSyntax)
                                    If notDesignation Is Nothing Then
                                        Return Factory.ParseExpression($"Not TypeOf {vbExpr.WithoutTrivia} Is {notType.WithoutTrivia}")
                                    End If
                                    Dim notName As SyntaxToken = Me.GenerateSafeVbToken(notDesignation.Identifier, node)
                                    Me.RecordDeclaredLocalName(notDesignation, notName)
                                    Dim notPatternType As ITypeSymbol = _semanticModel.GetTypeInfo(notDeclaration.Type).Type
                                    If notPatternType IsNot Nothing AndAlso notPatternType.IsReferenceType Then
                                        Return AddPatternVariable(statementWithIssue, notName, notType, Factory.TryCastExpression(Me.ThroughObjectWhenAnotherInstance(node.Expression, vbExpr, notPatternType), notType), Factory.IsExpression(Factory.IdentifierName(notName).WithoutTrivia, NothingExpression))
                                    End If
                                    Dim notInitializer As VBS.ExpressionSyntax = Factory.ParseExpression($"If(TypeOf {vbExpr.WithoutTrivia} Is {notType.WithoutTrivia}, DirectCast({vbExpr.WithoutTrivia}, {notType.WithoutTrivia}), Nothing)")
                                    Return AddPatternVariable(statementWithIssue, notName, notType, notInitializer, Factory.ParseExpression($"Not TypeOf {vbExpr.WithoutTrivia} Is {notType.WithoutTrivia}"))
                                Case TypeOf unaryPattern.Pattern Is CSS.RecursivePatternSyntax
                                    Dim emptyStatementWithError As VBS.EmptyStatementSyntax = FlagUnsupportedStatements(statementWithIssue,
                                                                                                                        "Recursive Pattern Syntax",
                                                                                                                        True)
                                    statementWithIssue.AddMarker(statement:=emptyStatementWithError,
                                                     StatementHandlingOption.ReplaceStatement,
                                                     allowDuplicates:=True)
                                    Return Factory.IdentifierName("DoNotCare")
                                Case Else
                                    Stop
                            End Select
                        End If
                        Throw UnreachableException(NameOf(pattern))
                    Case TypeOf pattern Is CSS.VarPatternSyntax
                        Dim designationIdent As VBS.IdentifierNameSyntax = CType(pattern.Accept(Me), VBS.IdentifierNameSyntax)
                        Dim declarationToBeAdded As VBS.LocalDeclarationStatementSyntax =
                                FactoryDimStatement(designationIdent.Identifier,
                                               asClause:=Nothing,
                                               Factory.EqualsValue(vbExpr)
                                              ).WithTrailingEol
                        If reportCheckCorrectness Then
                            declarationToBeAdded = declarationToBeAdded.WithPrependedLeadingTrivia(statementWithIssue.CheckCorrectnessLeadingTrivia(attemptToPortMade:=True, "VB has no direct equivalent To C# var pattern expressions")).WithTrailingEol
                        End If

                        Me.AddHoistedDeclaration(statementWithIssue, declarationToBeAdded)

                        ' A var pattern matches everything, the variable is only declared
                        Return Factory.TrueLiteralExpression(TrueKeyword)
                    Case TypeOf pattern Is CSS.RecursivePatternSyntax
                        Dim emptyStatementWithError As VBS.EmptyStatementSyntax = FlagUnsupportedStatements(statementWithIssue,
                                                                                        "Recursive Pattern Syntax",
                                                                                        commentOutOriginalStatements:=True)
                        statementWithIssue.AddMarker(statement:=emptyStatementWithError,
                                                 StatementHandlingOption.ReplaceStatement,
                                                 allowDuplicates:=True)
                        Return Factory.IdentifierName("DoNotCare")
                    Case TypeOf pattern Is CSS.BinaryPatternSyntax
                        Dim emptyStatementWithError As VBS.EmptyStatementSyntax = FlagUnsupportedStatements(statementWithIssue,
                                                                                        "Binary Pattern Syntax",
                                                                                        commentOutOriginalStatements:=True)
                        statementWithIssue.AddMarker(statement:=emptyStatementWithError,
                                                 StatementHandlingOption.ReplaceStatement,
                                                 allowDuplicates:=True)
                        Return Factory.IdentifierName("DoNotCare")
                    Case TypeOf pattern Is CSS.ListPatternSyntax
                        Dim emptyStatementWithError As VBS.EmptyStatementSyntax = FlagUnsupportedStatements(statementWithIssue,
                                                                                                        "List Pattern with a declared variable",
                                                                                                        commentOutOriginalStatements:=True)
                        statementWithIssue.AddMarker(statement:=emptyStatementWithError,
                                                 StatementHandlingOption.ReplaceStatement,
                                                 allowDuplicates:=True)
                        Return Factory.IdentifierName("DoNotCare")
                    Case TypeOf pattern Is CSS.ParenthesizedPatternSyntax
                        Dim emptyStatementWithError As VBS.EmptyStatementSyntax = FlagUnsupportedStatements(statementWithIssue,
                                                                                                        "Parenthesized Pattern Syntax",
                                                                                                        commentOutOriginalStatements:=True)
                        statementWithIssue.AddMarker(statement:=emptyStatementWithError,
                                                 StatementHandlingOption.ReplaceStatement,
                                                 allowDuplicates:=True)

                        Return Factory.IdentifierName("DoNotCare")
                End Select
                Throw UnreachableException
            End Function

            Public Overrides Function VisitParenthesizedPattern(node As CSS.ParenthesizedPatternSyntax) As VB.VisualBasicSyntaxNode
                Dim expression As VBS.ExpressionSyntax = CType(node.Pattern.Accept(Me), VBS.ExpressionSyntax)
                Return Factory.ParenthesizedExpression(expression)
            End Function

            Public Overrides Function VisitRecursivePattern(node As CSS.RecursivePatternSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.IdentifierName(Me.GetUniqueVariableNameInScope(node, $"RecursivePattern_{node.ToString.GetSafeVbName}", _usedIdentifiers))
            End Function

            Public Overrides Function VisitVarPattern(node As CSS.VarPatternSyntax) As VB.VisualBasicSyntaxNode
                Dim designationIdentifier As String

                If TypeOf node.Designation Is CSS.SingleVariableDesignationSyntax Then
                    designationIdentifier = DirectCast(node.Designation, CSS.SingleVariableDesignationSyntax).Identifier.ToString
                ElseIf TypeOf node.Designation Is CSS.ParenthesizedVariableDesignationSyntax Then
                    Dim designation As CSS.ParenthesizedVariableDesignationSyntax = DirectCast(node.Designation, CSS.ParenthesizedVariableDesignationSyntax)
                    Dim variableNames As New List(Of String)
                    For Each e As IndexClass(Of CSS.VariableDesignationSyntax) In designation.Variables.WithIndex
                        If e.Value.RawKind = CS.SyntaxKind.ParenthesizedVariableDesignation Then
                            Dim sBuilder As New StringBuilder
                            CreateDesignationName(ProcessVariableDesignation(CType(e.Value, CSS.ParenthesizedVariableDesignationSyntax)), sBuilder)
                            variableNames.Add(sBuilder.ToString)
                        Else
                            If e.Value.IsKind(CS.SyntaxKind.DiscardDesignation) Then
                                variableNames.Add("__DiscardDesignation__")
                            Else
                                variableNames.Add(e.Value.Accept(Me).ToString)
                            End If
                        End If
                    Next
                    designationIdentifier = Me.GetUniqueVariableNameInScope(node, "TempVar", _usedIdentifiers)
                Else
                    Throw UnreachableException
                End If
                Return Factory.IdentifierName(Me.GenerateSafeVbToken(CS.SyntaxFactory.Identifier(designationIdentifier),
                    node))
            End Function

        End Class

    End Class

End Namespace
