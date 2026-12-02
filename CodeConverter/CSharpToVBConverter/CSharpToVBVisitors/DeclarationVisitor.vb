' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Runtime.InteropServices
Imports System.Text.RegularExpressions
Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public Class CSharpConverter

        Partial Friend Class NodesVisitor
            Inherits CS.CSharpSyntaxVisitor(Of VB.VisualBasicSyntaxNode)

            Private Shared Function CreateImplementsClauseSyntax(implementors As IEnumerable(Of ISymbol), id As SyntaxToken) As VBS.ImplementsClauseSyntax
                Return Factory.ImplementsClause(implementors.Select(Function(x)
                                                                        Dim fullyQualifiedName As VBS.NameSyntax = TryCast(x.ContainingSymbol, INamedTypeSymbol).GetFullyQualifiedNameSyntax()
                                                                        Dim qualifiedNameSyntax As VBS.QualifiedNameSyntax = TryCast(fullyQualifiedName, VBS.QualifiedNameSyntax)
                                                                        If qualifiedNameSyntax IsNot Nothing Then
                                                                            Dim left As String = qualifiedNameSyntax.Left.ToString
                                                                            If left.StartsWith("System.", StringComparison.Ordinal) Then
                                                                                left = left.WithoutLeadingSystemDot
                                                                                If left.Any Then
                                                                                    fullyQualifiedName = Factory.QualifiedName(Factory.IdentifierName(left), qualifiedNameSyntax.Right)
                                                                                End If
                                                                            End If
                                                                        End If
                                                                        ' the member of the interface is named by its own name, whatever the one that implements it has been renamed to
                                                                        Return Factory.QualifiedName(fullyQualifiedName, Factory.IdentifierName(If(String.Equals(MemberNameWithoutDots(x.Name), id.ValueText.TrimStart("["c).TrimEnd("]"c), StringComparison.Ordinal) OrElse TypeOf x IsNot IMethodSymbol, id, Factory.Identifier(MakeVbSafeName(MemberNameWithoutDots(x.Name))))))
                                                                    End Function).ToArray())
            End Function

            Private Shared Function GetEventLookupExpr(eventNameToken As SyntaxToken) As VBS.InvocationExpressionSyntax
                Dim argList As VBS.ArgumentListSyntax = Factory.ParseArgumentList($"(""{eventNameToken.Text}"")")
                Dim eventName As VBS.IdentifierNameSyntax = Factory.IdentifierName($"_{Char.ToLowerInvariant(eventNameToken.Text(0))}{eventNameToken.Text.Substring(1)}")
                ' _buttonClicked("ButtonClicked")
                Return Factory.InvocationExpression(eventName, argList)
            End Function

            Private Shared Function GetEventLookupExpr(eventName As String) As VBS.InvocationExpressionSyntax
                Dim argList As VBS.ArgumentListSyntax = Factory.ParseArgumentList($"(""{Char.ToUpperInvariant(eventName(1))}{eventName.Substring(2)}"")")
                ' _buttonClicked("ButtonClicked")
                Return Factory.InvocationExpression(Factory.IdentifierName(eventName), argList)
            End Function

            Private Shared Function MemberNameWithoutDots(n As String) As String
                Return n.Split("."c).Last().RemoveBrackets
            End Function

            Private Function ConvertAccessor(node As CSS.AccessorDeclarationSyntax, localIsModule As Boolean, ByRef isIterator As Boolean) As VBS.AccessorBlockSyntax
                Dim blockKind As VB.SyntaxKind
                Dim stmt As VBS.AccessorStatementSyntax
                Dim statements As SyntaxList(Of VBS.StatementSyntax) = Factory.List(Of VBS.StatementSyntax)()
                isIterator = False
                If node.Body IsNot Nothing Then
                    Dim methodBodyVisitor As New MethodBodyVisitor(_semanticModel, Me)
                    statements = node.Body.GetBodyStatements(methodBodyVisitor)
                    isIterator = methodBodyVisitor.IsIterator
                ElseIf node.ExpressionBody IsNot Nothing Then
                    statements = node.ExpressionBody.GetExpressionBodyStatements(False, Me)
                ElseIf _fieldKeywordNames.Count > 0 Then
                    ' get; or set; next to an accessor that uses the field keyword is the field itself
                    Dim backingField As VBS.IdentifierNameSyntax = Factory.IdentifierName(_fieldKeywordNames.Peek)
                    statements = Factory.SingletonList(Of VBS.StatementSyntax)(If(node.IsKind(CS.SyntaxKind.GetAccessorDeclaration),
                                                                                  DirectCast(Factory.ReturnStatement(backingField), VBS.StatementSyntax),
                                                                                  Factory.SimpleAssignmentStatement(backingField, Factory.IdentifierName("value"))).WithTrailingEol)
                End If
                Dim attributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, localIsModule, TokenContext.Local).ToList
                Dim parent As CSS.BasePropertyDeclarationSyntax = DirectCast(node.Parent.Parent, CSS.BasePropertyDeclarationSyntax)
                Dim valueParam As VBS.ParameterSyntax
                Dim endStmt As VBS.EndBlockStatementSyntax
                Select Case CS.CSharpExtensions.Kind(node)
                    Case CS.SyntaxKind.GetAccessorDeclaration
                        blockKind = VB.SyntaxKind.GetAccessorBlock
                        stmt = Factory.GetAccessorStatement(attributes, Factory.TokenList(modifiers), parameterList:=Nothing)
                        endStmt = Factory.EndGetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), GetKeyword)
                    Case CS.SyntaxKind.SetAccessorDeclaration, CS.SyntaxKind.InitAccessorDeclaration
                        blockKind = VB.SyntaxKind.SetAccessorBlock

                        valueParam = Factory.Parameter(ValueModifiedIdentifier).
                        WithAsClause(Factory.SimpleAsClause(DirectCast(parent.Type.Accept(Me), VBS.TypeSyntax).
                        WithLeadingTrivia(SpaceTrivia)))
                        stmt = Factory.SetAccessorStatement(attributes, Factory.TokenList(modifiers), Factory.ParameterList(Factory.SingletonSeparatedList(valueParam)))
                        endStmt = Factory.EndSetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SetKeyword)
                    Case Else
                        Throw New NotSupportedException()
                End Select
                If node.Body Is Nothing Then
                    Return Factory.AccessorBlock(blockKind, stmt.WithTrailingEol, statements, endStmt.WithTrailingEol).WithConvertedTriviaFrom(node)
                End If
                Return Factory.AccessorBlock(blockKind,
                stmt.WithConvertedTriviaFrom(node.Body.GetBraces.Item1).WithTrailingEol,
                Me.AdjustUsingIfNeeded(statements),
                endStmt.WithConvertedTriviaFrom(node.Body.GetBraces.Item2)
                ).WithConvertedTriviaFrom(node)
            End Function

            Private Function ConvertEventAccessor(node As CSS.AccessorDeclarationSyntax, localIsModule As Boolean, eventLoopupExpr As VBS.InvocationExpressionSyntax, eventType As VBS.TypeSyntax) As VBS.AccessorBlockSyntax
                Dim blockKind As VB.SyntaxKind
                Dim stmt As VBS.AccessorStatementSyntax
                Dim statements As SyntaxList(Of VBS.StatementSyntax) = Factory.List(Of VBS.StatementSyntax)()
                If node.Body IsNot Nothing Then
                    statements = node.Body.GetEventBodyStatements(Me, New MethodBodyVisitor(_semanticModel, Me), eventLoopupExpr, eventType)
                ElseIf node.ExpressionBody IsNot Nothing Then
                    statements = node.ExpressionBody.GetExpressionBodyStatements(True, Me)
                End If
                Dim attributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, localIsModule, TokenContext.Local).ToList
                Dim parent As CSS.BasePropertyDeclarationSyntax = DirectCast(node.Parent.Parent, CSS.BasePropertyDeclarationSyntax)
                Dim valueParam As VBS.ParameterSyntax
                Dim endStmt As VBS.EndBlockStatementSyntax
                Select Case CS.CSharpExtensions.Kind(node)
                    Case CS.SyntaxKind.AddAccessorDeclaration
                        blockKind = VB.SyntaxKind.AddHandlerAccessorBlock
                        valueParam = Factory.Parameter(ValueModifiedIdentifier).
                        WithAsClause(Factory.SimpleAsClause(DirectCast(parent.Type.Accept(Me), VBS.TypeSyntax)))
                        stmt = Factory.AddHandlerAccessorStatement(attributes, Factory.TokenList(modifiers), Factory.ParameterList(Factory.SingletonSeparatedList(valueParam)))
                        endStmt = Factory.EndAddHandlerStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), AddHandlerKeyword)
                    Case CS.SyntaxKind.RemoveAccessorDeclaration
                        blockKind = VB.SyntaxKind.RemoveHandlerAccessorBlock
                        valueParam = Factory.Parameter(ValueModifiedIdentifier).
                        WithAsClause(Factory.SimpleAsClause(DirectCast(parent.Type.Accept(Me), VBS.TypeSyntax)))
                        stmt = Factory.RemoveHandlerAccessorStatement(attributes, Factory.TokenList(modifiers), Factory.ParameterList(Factory.SingletonSeparatedList(valueParam)))
                        endStmt = Factory.EndRemoveHandlerStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), RemoveHandlerKeyword)
                    Case Else
                        Throw New NotSupportedException()
                End Select
                Return Factory.AccessorBlock(blockKind,
                stmt.WithConvertedTriviaFrom(node.Body.GetBraces.Item1).WithTrailingEol,
                Me.AdjustUsingIfNeeded(statements),
                endStmt.WithConvertedTriviaFrom(node.Body.GetBraces.Item2)
                ).WithConvertedTriviaFrom(node)
            End Function

            Private Function CreateImplementsClauseSyntaxOrNull(memberInfo As ISymbol, ByRef id As SyntaxToken) As VBS.ImplementsClauseSyntax
                Dim originalId As SyntaxToken = id
                Dim explicitImplementors As ImmutableArray(Of ISymbol) = memberInfo.ExplicitInterfaceImplementations()
                If explicitImplementors.Any() Then
                    Dim memberNames As ILookup(Of String, ISymbol) = memberInfo.ContainingType.GetMembers().ToLookup(Function(s) MemberNameWithoutDots(s.Name), StringComparer.OrdinalIgnoreCase)
                    Dim explicitMemberName As String = MemberNameWithoutDots(memberInfo.Name)
                    Dim hasDuplicateNames As Boolean = memberNames(explicitMemberName).Count() > 1
                    If hasDuplicateNames Then
                        id = Factory.Identifier(GenerateUniqueName(explicitMemberName, Function(n) Not memberNames.Contains(n) AndAlso _addedNames.Add(n)))
                    End If
                Else
                    Dim containingType As INamedTypeSymbol = memberInfo.ContainingType
                    Dim baseClassesAndInterfaces As IEnumerable(Of INamedTypeSymbol) = containingType.GetAllBaseClassesAndInterfaces(True)
                    explicitImplementors = baseClassesAndInterfaces.Except({containingType}) _
                    .SelectMany(Function(t) t.GetMembers().Where(Function(m) memberInfo.Name.EndsWith(m.Name, StringComparison.Ordinal))) _
                    .Where(Function(m As ISymbol) As Boolean
                               Dim bool? As Boolean = containingType.FindImplementationForInterfaceMember(m)?.Equals(memberInfo, SymbolEqualityComparer.Default) = True
                               Return bool.HasValue AndAlso CBool(bool)
                           End Function) _
                    .ToImmutableArray()
                End If
                ' static interface members can't be implemented through Implements in VB
                ' and a default interface member that is not public is not converted, so there is nothing to implement
                explicitImplementors = explicitImplementors.Where(Function(m As ISymbol) Not m.IsStatic AndAlso (m.ContainingType.TypeKind <> TypeKind.Interface OrElse m.IsAbstract OrElse (m.DeclaredAccessibility = Accessibility.Public AndAlso m.DeclaringSyntaxReferences.Any))).ToImmutableArray()
                Return If(Not explicitImplementors.Any(), Nothing, CreateImplementsClauseSyntax(explicitImplementors, originalId))
            End Function

            Private Function NeedEventHandlerList(node As CSS.EventFieldDeclarationSyntax) As Boolean
                Dim result As Boolean = False
                Dim eventDeclarations As List(Of CSS.EventDeclarationSyntax) = node.Parent.DescendantNodes().OfType(Of CSS.EventDeclarationSyntax)().ToList()
                For Each eventDecl As CSS.EventDeclarationSyntax In eventDeclarations
                    If eventDecl.Type.ToString() = node.Declaration.Type.ToString() Then
                        For Each accessor As CSS.AccessorDeclarationSyntax In eventDecl.AccessorList.Accessors
                            For Each stmt As CSS.StatementSyntax In accessor.Body.Statements
                                Dim cssExpr As CSS.ExpressionStatementSyntax = TryCast(stmt, CSS.ExpressionStatementSyntax)
                                If cssExpr IsNot Nothing Then
                                    Dim assignStmt As CSS.AssignmentExpressionSyntax = TryCast(cssExpr.Expression, CSS.AssignmentExpressionSyntax)
                                    If assignStmt IsNot Nothing Then
                                        If assignStmt.Kind = CS.SyntaxKind.SimpleAssignmentExpression AndAlso
                                               assignStmt.Right.Kind() = CS.SyntaxKind.NullLiteralExpression Then
                                            Dim left As CSS.MemberAccessExpressionSyntax = TryCast(assignStmt.Left, CSS.MemberAccessExpressionSyntax)
                                            If left IsNot Nothing Then
                                                _eventList.TryAdd(GetEventLookupExpr(left.Name.Identifier.Text).ToString(), True)
                                            Else
                                                Stop
                                            End If
                                            result = True
                                            Exit For
                                        ElseIf assignStmt.Kind = CS.SyntaxKind.AddAssignmentExpression Then
                                            Continue For
                                        ElseIf assignStmt.Kind = CS.SyntaxKind.SubtractAssignmentExpression Then
                                            Continue For
                                        End If
                                    End If
                                End If
                            Next
                        Next
                    End If
                Next
                Return result
            End Function

            Friend Function ConvertAndSplitAttributes(csAttributeLists As SyntaxList(Of CSS.AttributeListSyntax), <Out> ByRef returnAttributes As SyntaxList(Of VBS.AttributeListSyntax), ByRef finalDirectiveTrivia As SyntaxTriviaList) As List(Of VBS.AttributeListSyntax)
                Dim attributeLists As New List(Of VBS.AttributeListSyntax)
                Dim retAttr As New List(Of VBS.AttributeListSyntax)()
                Dim firstAttribute As Boolean = True
                For Each e As IndexClass(Of CSS.AttributeListSyntax) In csAttributeLists.WithIndex
                    Dim attrList As CSS.AttributeListSyntax = e.Value
                    If attrList.Target Is Nothing OrElse Not attrList.Target.Identifier.IsKind(CS.SyntaxKind.ReturnKeyword) Then
                        Dim item As VBS.AttributeListSyntax = DirectCast(attrList.Accept(Me), VBS.AttributeListSyntax).RemoveExtraLeadingEol
                        If firstAttribute Then
                            firstAttribute = False
                            If Not e.IsLast Then
                                item = item.WithTrailingTrivia(item.GetTrailingTrivia.WithLastLineContinuation)
                            End If
                        Else
                            Dim itemLeadingTrivia As SyntaxTriviaList = item.GetLeadingTrivia
                            If itemLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                Dim newLeadingTrivia As New SyntaxTriviaList
                                Dim firstComment As Boolean = True
                                Dim needWhiteSpace As Boolean = True
                                Dim needLineContinuation As Boolean = True
                                Dim leadingIndex As Integer = 0
                                For Each vbSyntaxTrivia As SyntaxTrivia In itemLeadingTrivia
                                    Dim nextTrivia As SyntaxTrivia = itemLeadingTrivia.GetForwardTriviaOrDefault(leadingIndex, lookaheadCount:=1)
                                    Select Case vbSyntaxTrivia.RawKind
                                        Case VB.SyntaxKind.WhitespaceTrivia
                                            If nextTrivia.IsKind(VB.SyntaxKind.CommentTrivia) Then
                                                newLeadingTrivia = newLeadingTrivia.AddRange(SpaceLineContinue)
                                                firstComment = False
                                            End If
                                            newLeadingTrivia = newLeadingTrivia.Add(vbSyntaxTrivia)
                                            needWhiteSpace = False
                                        Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                                            If firstComment Then
                                                firstComment = False
                                                If needWhiteSpace Then
                                                    needWhiteSpace = False
                                                    newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                End If
                                                newLeadingTrivia = newLeadingTrivia.Add(LineContinuation)
                                                newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                needLineContinuation = False
                                            End If
                                            newLeadingTrivia = newLeadingTrivia.Add(vbSyntaxTrivia)
                                        Case VB.SyntaxKind.IfDirectiveTrivia
                                            If firstComment Then
                                                firstComment = False
                                                If needWhiteSpace Then
                                                    needWhiteSpace = False
                                                    newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                End If
                                                newLeadingTrivia = newLeadingTrivia.Add(LineContinuation)
                                                newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                needLineContinuation = False
                                            End If
                                            newLeadingTrivia = newLeadingTrivia.Add(Factory.CommentTrivia($"Directive not allowed here {vbSyntaxTrivia}"))
                                        Case VB.SyntaxKind.ElseDirectiveTrivia
                                            If firstComment Then
                                                firstComment = False
                                                If needWhiteSpace Then
                                                    needWhiteSpace = False
                                                    newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                End If
                                                newLeadingTrivia = newLeadingTrivia.Add(LineContinuation)
                                                newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                needLineContinuation = False
                                            End If
                                            newLeadingTrivia = newLeadingTrivia.Add(Factory.CommentTrivia($"Directive not allowed here {vbSyntaxTrivia}"))
                                        Case VB.SyntaxKind.ElseIfDirectiveTrivia
                                            If firstComment Then
                                                firstComment = False
                                                If needWhiteSpace Then
                                                    needWhiteSpace = False
                                                    newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                End If
                                                newLeadingTrivia = newLeadingTrivia.Add(LineContinuation)
                                                newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                                needLineContinuation = False
                                            End If
                                            newLeadingTrivia = newLeadingTrivia.Add(Factory.CommentTrivia($"Directive not allowed here {vbSyntaxTrivia}"))
                                        Case VB.SyntaxKind.EndIfDirectiveTrivia
                                            finalDirectiveTrivia = finalDirectiveTrivia.Add(vbSyntaxTrivia)
                                        Case VB.SyntaxKind.EndOfLineTrivia
                                            If needWhiteSpace Then
                                                needWhiteSpace = False
                                                newLeadingTrivia = newLeadingTrivia.Add(SpaceTrivia)
                                            End If
                                            If needLineContinuation Then
                                                newLeadingTrivia = newLeadingTrivia.Add(LineContinuation)
                                                needLineContinuation = False
                                                needWhiteSpace = True
                                            End If
                                            newLeadingTrivia = newLeadingTrivia.Add(vbSyntaxTrivia)
                                        Case Else
                                            needWhiteSpace = True
                                    End Select
                                    leadingIndex += 1
                                Next
                                item = item.WithLeadingTrivia(newLeadingTrivia)
                            End If
                        End If
                        attributeLists.Add(item)
                    Else
                        ' Remove trailing CrLf from return attributes
                        retAttr.Add(DirectCast(attrList.Accept(Me).With({SpaceTrivia}, {SpaceTrivia}), VBS.AttributeListSyntax))
                    End If
                Next
                returnAttributes = Factory.List(retAttr)
                Return attributeLists
            End Function

            Public Function AdjustUsingIfNeeded(blockStatements As SyntaxList(Of VBS.StatementSyntax)) As SyntaxList(Of VBS.StatementSyntax)
                If _neededEndUsingCount > 0 Then
                    ' ReSharper disable once RedundantAssignment
                    For i As Integer = 1 To _neededEndUsingCount
                        blockStatements = blockStatements.Add(Factory.EndUsingStatement)
                    Next
                    _neededEndUsingCount = 0
                End If
                If _awaitUsings.Count > 0 Then
                    blockStatements = Me.ApplyAwaitUsingMarkers(blockStatements)
                End If
                Return blockStatements
            End Function

            Public Overrides Function VisitAnonymousObjectMemberDeclarator(node As CSS.AnonymousObjectMemberDeclaratorSyntax) As VB.VisualBasicSyntaxNode
                If node?.NameEquals Is Nothing Then
                    Dim inferredExpression As VBS.ExpressionSyntax = DirectCast(node.Expression.Accept(Me), VBS.ExpressionSyntax)
                    If TypeOf inferredExpression Is VBS.IdentifierNameSyntax AndAlso inferredExpression.WithoutTrivia.ToString = "Key" AndAlso TypeOf node.Expression Is CSS.MemberAccessExpressionSyntax Then
                        ' g.Key of a group by, which is only Key in VB, can't be inferred
                        Return Factory.NamedFieldInitializer(KeyKeyword, DotToken, Factory.IdentifierName("Key"), EqualsToken, inferredExpression.WithoutTrivia).WithConvertedTriviaFrom(node)
                    End If
                    Dim csIdentifier As CSS.IdentifierNameSyntax = TryCast(node.Expression, CSS.IdentifierNameSyntax)
                    Dim vbIdentifier As VBS.IdentifierNameSyntax = TryCast(inferredExpression, VBS.IdentifierNameSyntax)
                    If csIdentifier IsNot Nothing AndAlso vbIdentifier IsNot Nothing AndAlso vbIdentifier.Identifier.ValueText <> csIdentifier.Identifier.ValueText Then
                        ' the variable was renamed, the member keeps the name it has in C#
                        Return Factory.NamedFieldInitializer(KeyKeyword, DotToken, Factory.IdentifierName(csIdentifier.Identifier.ValueText), EqualsToken, inferredExpression.WithoutTrivia).WithConvertedTriviaFrom(node)
                    End If
                    Return Factory.InferredFieldInitializer(inferredExpression).WithConvertedTriviaFrom(node)
                Else
                    Dim nameWithTrivia As VBS.IdentifierNameSyntax = DirectCast(node.NameEquals.Name.Accept(Me), VBS.IdentifierNameSyntax)
                    Return Factory.NamedFieldInitializer(KeyKeyword,
                    DotToken,
                    name:=nameWithTrivia.WithoutLeadingTrivia,
                    EqualsToken,
                    expression:=DirectCast(node.Expression.Accept(Me), VBS.ExpressionSyntax)
                    ).WithConvertedTriviaFrom(node).WithPrependedLeadingTrivia(nameWithTrivia.GetLeadingTrivia)
                End If
            End Function

            Public Overrides Function VisitArrowExpressionClause(node As CSS.ArrowExpressionClauseSyntax) As VB.VisualBasicSyntaxNode
                Return node?.Expression.Accept(Me)
            End Function

            Public Overrides Function VisitConstructorDeclaration(node As CSS.ConstructorDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim parameterlessStruct As Boolean = node.ParameterList.Parameters.Count = 0 AndAlso Not node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso
                   (TypeOf node.Parent Is CSS.StructDeclarationSyntax OrElse node.Parent.IsKind(CS.SyntaxKind.RecordStructDeclaration))
                If parameterlessStruct AndAlso Not IsParameterlessStructInitializer(node) Then
                    Return FlagUnsupportedStatements(node, "parameterless structure constructors", commentOutOriginalStatements:=True)
                End If
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) Then
                    Return FlagUnsupportedStatements(node, "partial constructors", commentOutOriginalStatements:=True)
                End If
                Dim attrs As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(
                                        node?.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim initializer As VBS.ExpressionStatementSyntax = Nothing
                If node.Initializer IsNot Nothing Then
                    initializer = DirectCast(node.Initializer.Accept(Me), VBS.ExpressionStatementSyntax)
                End If
                Dim inPlaceLocalFunctions As New Dictionary(Of CSS.LocalFunctionStatementSyntax, VBS.StatementSyntax)
                Dim beforeStatement As New Dictionary(Of CSS.StatementSyntax, List(Of VBS.StatementSyntax))
                Dim beforeSources As New Dictionary(Of CSS.StatementSyntax, List(Of CSS.LocalFunctionStatementSyntax))
                Dim leadingLocalFunctions As New List(Of VBS.StatementSyntax)
                Dim leadingSources As New List(Of CSS.LocalFunctionStatementSyntax)
                Dim methodBodyVisitor As New MethodBodyVisitor(_semanticModel, Me)
                For Each localFunction As CSS.LocalFunctionStatementSyntax In node.DescendantNodes().OfType(Of CSS.LocalFunctionStatementSyntax).Where(Function(lf As CSS.LocalFunctionStatementSyntax) Not lf.Ancestors().OfType(Of CSS.LocalFunctionStatementSyntax).Any).ToList()
                    Dim replacementStatement As VBS.StatementSyntax = localFunction.Accept(methodBodyVisitor)(0)
                    If TypeOf replacementStatement IsNot VBS.EmptyStatementSyntax OrElse replacementStatement.ContainsCommentOrDirectiveTrivia Then
                        If Not TypeOf localFunction.Parent Is CSS.BlockSyntax OrElse Not localFunction.Parent.Equals(node.Body) Then
                            ' one in a block inside the constructor is written where it is by the statement that has it
                            If localFunction.TypeParameterList IsNot Nothing Then
                                leadingLocalFunctions.Add(replacementStatement)
                                leadingSources.Add(localFunction)
                            End If
                        ElseIf IsDeclaredBeforeFirstUse(localFunction, node) Then
                            inPlaceLocalFunctions(localFunction) = replacementStatement
                        Else
                            Dim firstUseStatement As CSS.StatementSyntax = Me.StatementToPutLocalFunctionBefore(localFunction, node)
                            If firstUseStatement Is Nothing Then
                                leadingLocalFunctions.Add(replacementStatement)
                                leadingSources.Add(localFunction)
                            Else
                                If Not beforeStatement.ContainsKey(firstUseStatement) Then
                                    beforeStatement(firstUseStatement) = New List(Of VBS.StatementSyntax)
                                    beforeSources(firstUseStatement) = New List(Of CSS.LocalFunctionStatementSyntax)
                                End If
                                beforeStatement(firstUseStatement).Add(replacementStatement)
                                beforeSources(firstUseStatement).Add(localFunction)
                            End If
                        End If
                    End If
                Next
                leadingLocalFunctions = Me.OrderByDependencies(leadingSources, leadingLocalFunctions)
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.New).ToList

                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax)
                Dim subNewStatement As VBS.StatementSyntax =
                    Factory.SubNewStatement(attrs,
                                            Factory.TokenList(modifiers),
                                            parameterList
                                           ).WithTrailingEol _
                                            .RestructureAttributesAndModifiers(attrs.Any, modifiers.Any)
                ' the static constructor of a module is a Sub New of its own, it takes no access modifier
                If Not node.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.PublicKeyword, CS.SyntaxKind.PrivateKeyword, CS.SyntaxKind.ProtectedKeyword, CS.SyntaxKind.InternalKeyword, CS.SyntaxKind.StaticKeyword)) Then
                    subNewStatement = subNewStatement.WithAdditionalAnnotations(NestedTypeAccessRewriter.PrivateByDefault)
                End If

                Dim endSubStmt As VBS.EndBlockStatementSyntax = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword).WithTrailingEol
                Dim statements As New SyntaxList(Of VBS.StatementSyntax)
                Dim csCloseBrace As SyntaxToken
                If node.Body IsNot Nothing Then
                    csCloseBrace = node.Body.CloseBraceToken
                    statements = statements.AddRange(leadingLocalFunctions)
                    For Each e As IndexClass(Of CSS.StatementSyntax) In node.Body.Statements.WithIndex
                        Dim movedUp As List(Of VBS.StatementSyntax) = Nothing
                        If beforeStatement.TryGetValue(e.Value, movedUp) Then
                            movedUp = Me.OrderByDependencies(beforeSources(e.Value), movedUp)
                            statements = statements.AddRange(movedUp)
                        End If
                        Dim inPlace As VBS.StatementSyntax = Nothing
                        If TypeOf e.Value Is CSS.LocalFunctionStatementSyntax AndAlso inPlaceLocalFunctions.TryGetValue(DirectCast(e.Value, CSS.LocalFunctionStatementSyntax), inPlace) Then
                            statements = statements.Add(inPlace)
                        ElseIf TypeOf e.Value Is CSS.LocalFunctionStatementSyntax Then
                            statements = statements.AddRange(ReplaceOneStatementWithMarkedStatements(e.Value, Factory.EmptyStatement(), removeStatement:=True))
                        Else
                            statements = statements.AddRange(e.Value.Accept(methodBodyVisitor))
                        End If
                    Next
                    statements = Me.AdjustUsingIfNeeded(statements)
                    endSubStmt = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword).WithConvertedTriviaFrom(csCloseBrace)
                    If node.Body.OpenBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        Dim trivia As SyntaxTriviaList = node.Body.OpenBraceToken.LeadingTrivia.ConvertTriviaList()
                        If Not statements.Any Then
                            endSubStmt = endSubStmt.WithPrependedLeadingTrivia(trivia)
                        End If
                    End If
                ElseIf node.ExpressionBody IsNot Nothing Then
                    ' a constructor has no value to return
                    statements = node.ExpressionBody.GetExpressionBodyStatements(True, Me)
                End If
                If initializer IsNot Nothing Then
                    statements = statements.InsertRange(0, ReplaceOneStatementWithMarkedStatements(node, initializer))
                    If Me.IsRewriterOn(RewriterOptions.ConstructorInitializerInlining) Then
                        statements = Me.InlineVariablesOfInitializer(statements)
                    End If
                Else
                    statements = ReplaceStatementsWithMarkedStatements(node, statements)
                End If
                statements = statements.InsertRange(0, Me.StructFieldInitializerStatements(node))
                If parameterlessStruct Then
                    ' Visual Basic has no constructor of a structure without parameters: the statements are in a function of the structure
                    ' that returns the structure, which is what a New of it is replaced by
                    Dim owner As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node.Parent), INamedTypeSymbol)
                    Dim functionStatement As VBS.StatementSyntax = Factory.FunctionStatement(attrs, Factory.TokenList(modifiers), FunctionKeyword.WithTrailingTrivia(SpaceTrivia),
                                                                                                   Factory.Identifier(If(_originalRequest.DesignerWirings IsNot Nothing AndAlso TypeOf node.Parent Is CSS.StructDeclarationSyntax, DesignerWirings.InitializerFunctionName(DirectCast(node.Parent, CSS.StructDeclarationSyntax)), ParameterlessStructInitializerName(owner))), Nothing, Factory.ParameterList(),
                                                                                                   Factory.SimpleAsClause(owner.ConvertToType.WithoutTrivia.WithLeadingTrivia(SpaceTrivia)), Nothing, Nothing).
                                                                                               WithTrailingEol.RestructureAttributesAndModifiers(attrs.Any, modifiers.Any)
                    If Not node.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.PublicKeyword, CS.SyntaxKind.PrivateKeyword, CS.SyntaxKind.ProtectedKeyword, CS.SyntaxKind.InternalKeyword)) Then
                        functionStatement = functionStatement.WithAdditionalAnnotations(NestedTypeAccessRewriter.PrivateByDefault)
                    End If
                    statements = statements.Add(Factory.ReturnStatement(MeExpression.WithLeadingTrivia(SpaceTrivia)).WithTrailingEol)
                    Return Factory.FunctionBlock(DirectCast(functionStatement, VBS.MethodStatementSyntax), statements,
                                                 Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword).WithTriviaFrom(endSubStmt)).WithConvertedTriviaFrom(node)
                End If
                Return Factory.ConstructorBlock(CType(subNewStatement, VBS.SubNewStatementSyntax),
                                                statements,
                                                endSubStmt).WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' A constructor of a structure without parameters that is a body of statements, which is what Visual Basic can have as a function.
            ''' </summary>
            Friend Shared Function IsParameterlessStructInitializer(node As CSS.ConstructorDeclarationSyntax) As Boolean
                Return node.Body IsNot Nothing AndAlso node.Initializer Is Nothing AndAlso Not node.Body.DescendantNodes().OfType(Of CSS.ReturnStatementSyntax).Any
            End Function

            ''' <summary>
            ''' The name of the function that is the constructor of a structure without parameters.
            ''' </summary>
            Friend Shared Function ParameterlessStructInitializerName(owner As INamedTypeSymbol) As String
                Dim members As HashSet(Of String) = owner.MemberNames.ToHashSet(StringComparer.OrdinalIgnoreCase)
                Dim name As String = "CreateDefault"
                Dim number As Integer = 1
                Do While members.Contains(name)
                    name = $"CreateDefault{number}"
                    number += 1
                Loop
                Return name
            End Function

            ''' <summary>
            ''' A variable that a pattern declares in the arguments of : this(...) is declared by a statement before the call, which VB does not allow before Me.New.
            ''' The variable is what it is set to, written where it is used.
            ''' </summary>
            Private Function InlineVariablesOfInitializer(statements As SyntaxList(Of VBS.StatementSyntax)) As SyntaxList(Of VBS.StatementSyntax)
                Dim callIndex As Integer = -1
                For index As Integer = 0 To statements.Count - 1
                    Dim text As String = statements(index).WithoutTrivia.ToString.TrimStart
                    If text.StartsWith("Me.New(", StringComparison.Ordinal) OrElse text.StartsWith("MyBase.New(", StringComparison.Ordinal) Then
                        callIndex = index
                        Exit For
                    End If
                Next
                If callIndex <= 0 Then
                    Return statements
                End If
                Dim values As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
                For index As Integer = 0 To callIndex - 1
                    Dim declaration As VBS.LocalDeclarationStatementSyntax = TryCast(statements(index), VBS.LocalDeclarationStatementSyntax)
                    If declaration Is Nothing OrElse declaration.Declarators.Count <> 1 OrElse declaration.Declarators(0).Names.Count <> 1 OrElse declaration.Declarators(0).Initializer Is Nothing Then
                        Return statements
                    End If
                    values(declaration.Declarators(0).Names(0).Identifier.ValueText) = declaration.Declarators(0).Initializer.Value.WithoutTrivia.ToString
                Next
                Dim callText As String = statements(callIndex).WithoutTrivia.NormalizeWhitespace().ToString
                For Each pair As KeyValuePair(Of String, String) In values
                    callText = System.Text.RegularExpressions.Regex.Replace(callText, $"(?<![\w.]){System.Text.RegularExpressions.Regex.Escape(pair.Key)}(?!\w)", "(" & pair.Value.Replace("$", "$$") & ")", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                Next
                Dim replaced As VBS.StatementSyntax = Factory.ParseExecutableStatement(callText.TrimEnd & vbCrLf).WithLeadingTrivia(statements(0).GetLeadingTrivia).WithTrailingTrivia(statements(callIndex).GetTrailingTrivia)
                Dim result As SyntaxList(Of VBS.StatementSyntax) = statements
                For index As Integer = callIndex To 0 Step -1
                    result = result.RemoveAt(index)
                Next
                Return result.Insert(0, replaced)
            End Function

            Public Overrides Function VisitConstructorInitializer(node As CSS.ConstructorInitializerSyntax) As VB.VisualBasicSyntaxNode
                Dim argumentList As VBS.ArgumentListSyntax = DirectCast(node?.ArgumentList.Accept(Me), VBS.ArgumentListSyntax)
                Dim simpleMemberAccessExpr As VBS.MemberAccessExpressionSyntax
                Dim parent As SyntaxNode = node.Parent.Parent
                Dim meOrMyBaseExpr As VBS.ExpressionSyntax = If(TypeOf parent Is CSS.StructDeclarationSyntax OrElse node.ThisOrBaseKeyword.IsKind(CS.SyntaxKind.ThisKeyword),
                                                                DirectCast(MeExpression, VBS.ExpressionSyntax),
                                                                MyBaseExpression).WithConvertedLeadingTriviaFrom(node.ColonToken)

                simpleMemberAccessExpr = Factory.SimpleMemberAccessExpression(meOrMyBaseExpr, Factory.IdentifierName("New"))
                Return Factory.ExpressionStatement(Factory.InvocationExpression(simpleMemberAccessExpr, argumentList)).
                                             RestructureArguments(node.ArgumentList).WithConvertedTrailingTriviaFrom(node).WithTrailingEol
            End Function

            ''' <summary>
            ''' Creates a new object initialized to a meaningful value.
            ''' </summary>
            ''' <param name="node"></param>
            ''' <returns></returns>
            ''' <summary>
            ''' A readonly accessor of a struct has no VB equivalent.
            ''' </summary>
            Private Shared Function RemoveReadOnly(modifiers As SyntaxTokenList) As SyntaxTokenList
                Return CS.SyntaxFactory.TokenList(modifiers.Where(Function(m As SyntaxToken) Not m.IsKind(CS.SyntaxKind.ReadOnlyKeyword)))
            End Function

            Public Overrides Function VisitConversionOperatorDeclaration(node As CSS.ConversionOperatorDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If Not node.CheckedKeyword.IsKind(CS.SyntaxKind.None) Then
                    Return FlagUnsupportedStatements(node, "checked conversion operators", commentOutOriginalStatements:=True)
                End If
                Dim returnAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                Dim finalTrailingDirective As New SyntaxTriviaList
                Dim attributeLists As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, finalTrailingDirective)
                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax).
                                                                    WithRestructuredEolTrivia
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Member).ToList
                modifiers.Add(If(node.ImplicitOrExplicitKeyword.ValueText = "explicit", NarrowingKeyword, WideningKeyword))
                Dim type As VBS.TypeSyntax = DirectCast(node.Type.Accept(Me), VBS.TypeSyntax).With({SpaceTrivia}, {SpaceTrivia})
                Dim asClause As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(Nothing, type)
                Dim operatorStatement As VBS.OperatorStatementSyntax = Factory.OperatorStatement(Factory.List(attributeLists), Factory.TokenList(modifiers), CTypeKeyword, parameterList, asClause).WithTrailingEol
                If finalTrailingDirective.Any Then
                    operatorStatement = operatorStatement.WithAppendedTrailingTrivia(finalTrailingDirective)
                End If

                Dim body As New SyntaxList(Of VBS.StatementSyntax)
                If node.Body IsNot Nothing Then
                    body = node.Body.GetBodyStatements(New MethodBodyVisitor(_semanticModel, Me))
                ElseIf node.ExpressionBody IsNot Nothing Then
                    body = node.ExpressionBody.GetExpressionBodyStatements(False, Me)
                End If
                Return PrependStatementWithMarkedStatementTrivia(
                    node,
                    Factory.OperatorBlock(operatorStatement,
                                                  body,
                                                  FactoryEndBlockStatement(VB.SyntaxKind.EndOperatorStatement,
                                                                          OperatorKeyword,
                                                                          node.Body.GetBraces.Item2.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                                                 ).WithConvertedTriviaFrom(node))
            End Function

            Public Overrides Function VisitDestructorDeclaration(node As CSS.DestructorDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim attributeLists As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax)
                Dim body As SyntaxList(Of VBS.StatementSyntax)
                If node.Body IsNot Nothing Then
                    body = node.Body.GetBodyStatements(New MethodBodyVisitor(_semanticModel, Me))
                Else
                    body = node.ExpressionBody.GetExpressionBodyStatements(True, Me)
                End If
                Return Factory.SubBlock(subOrFunctionStatement:=Factory.SubStatement(
                                              attributeLists,
                                              ProtectedModifier.Add(OverridesKeyword),
                                              FinalizeToken,
                                              typeParameterList:=Nothing,
                                              parameterList,
                                              asClause:=Nothing,
                                              handlesClause:=Nothing,
                                              implementsClause:=Nothing),
                                              Factory.List(body)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitEventDeclaration(node As CSS.EventDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) Then
                    Return FlagUnsupportedStatements(node, "partial events", commentOutOriginalStatements:=True)
                End If
                Dim returnAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                Dim finalTrailingDirective As New SyntaxTriviaList
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Member).ToList
                modifiers.Add(CustomKeyword)
                Dim declaredSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(node)
                Dim eventNameToken As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node).WithTrailingTrivia(SpaceTrivia)
                Dim typeSyntaxNode As VBS.TypeSyntax = DirectCast(node.Type.Accept(Me), VBS.TypeSyntax)
                Dim asClause As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(attributeLists:=returnAttributes, typeSyntaxNode)
                Dim implementsClauseOrNothing As VBS.ImplementsClauseSyntax = If(declaredSymbol Is Nothing, Nothing, Me.CreateImplementsClauseSyntaxOrNull(declaredSymbol, eventNameToken))
                Dim attributeLists As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, finalTrailingDirective)
                Dim eventStmt As VBS.EventStatementSyntax = Factory.EventStatement(attributeLists:=Factory.List(attributeLists),
                                                                              Factory.TokenList(modifiers),
                                                                                   eventNameToken,
                                                                                   parameterList:=Nothing,
                                                                                   asClause,
                                                                                   implementsClauseOrNothing).WithConvertedLeadingTriviaFrom(node).WithTrailingEol
                If finalTrailingDirective.Any Then
                    eventStmt = eventStmt.WithAppendedTrailingTrivia(finalTrailingDirective)
                End If
                Dim accessors As New List(Of VBS.AccessorBlockSyntax)
                For Each e As IndexClass(Of CSS.AccessorDeclarationSyntax) In node.AccessorList.Accessors.WithIndex
                    If e.Value.Body IsNot Nothing OrElse e.Value.ExpressionBody IsNot Nothing Then
                        accessors.Add(Me.ConvertEventAccessor(e.Value, Me.IsModule, GetEventLookupExpr(eventNameToken), typeSyntaxNode))
                    End If
                Next
                If Not accessors.Any Then
                    Throw UnreachableException(NameOf(VisitEventDeclaration), 488)
                End If

                Dim parameterList As VBS.ParameterListSyntax = Factory.ParseParameterList("()")
                Dim eventArgumentList As VBS.ArgumentListSyntax = Factory.ParseArgumentList("()")
                Dim eventSymbol As IEventSymbol = CType(declaredSymbol, IEventSymbol)
                If eventSymbol IsNot Nothing Then
                    Dim namedType As INamedTypeSymbol = CType(eventSymbol.Type, INamedTypeSymbol)
                    Dim parameters As ImmutableArray(Of IParameterSymbol) = namedType.GetParameters
                    ' ToDo correctly fill in parameter list
                    If parameters.Length = 2 Then
                        parameterList = Factory.ParseParameterList("(sender As Object, e As EventArgs)")
                        eventArgumentList = Factory.ParseArgumentList("(sender, e)")
                    End If
                    Dim invokeMethod As IMethodSymbol = namedType?.DelegateInvokeMethod
                    If invokeMethod IsNot Nothing AndAlso invokeMethod.Parameters.Any Then
                        parameterList = Factory.ParseParameterList("(" & String.Join(", ", invokeMethod.Parameters.Select(Function(p As IParameterSymbol) $"{MakeVbSafeName(p.Name)} As {ConvertToType(p.Type).ToString.WithoutLeadingSystemDot}")) & ")")
                        eventArgumentList = Factory.ParseArgumentList("(" & String.Join(", ", invokeMethod.Parameters.Select(Function(p As IParameterSymbol) MakeVbSafeName(p.Name))) & ")")
                    End If
                End If
                ' A delegate field behind the accessors is what raises the event
                Dim backingField As String = Nothing
                Dim backingEvent As String = Nothing
                For Each accessor As CSS.AccessorDeclarationSyntax In node.AccessorList.Accessors
                    For Each assignment As CSS.AssignmentExpressionSyntax In accessor.DescendantNodes().OfType(Of CSS.AssignmentExpressionSyntax)
                        Dim backingSymbol As ISymbol = _semanticModel.GetSymbolInfo(assignment.Left).Symbol
                        If backingSymbol IsNot Nothing AndAlso backingSymbol.Kind = SymbolKind.Event AndAlso Not SymbolEqualityComparer.Default.Equals(backingSymbol, declaredSymbol) AndAlso backingEvent Is Nothing Then
                            backingEvent = DirectCast(assignment.Left.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia.ToString
                        ElseIf backingSymbol IsNot Nothing AndAlso backingSymbol.Kind <> SymbolKind.Event AndAlso Not TypeOf backingSymbol Is IParameterSymbol AndAlso Not TypeOf backingSymbol Is ILocalSymbol Then
                            backingField = DirectCast(assignment.Left.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia.ToString
                            Exit For
                        End If
                    Next
                    If backingField IsNot Nothing Then
                        Exit For
                    End If
                Next
                Dim eventExists As Boolean = False
                Dim statementSyntaxes As New SyntaxList(Of VBS.StatementSyntax)
                If backingField IsNot Nothing Then
                    statementSyntaxes = statementSyntaxes.Add(Factory.ParseExecutableStatement($"{backingField}?.Invoke{eventArgumentList}").WithTrailingEol)
                ElseIf backingEvent IsNot Nothing AndAlso Not backingEvent.All(Function(c As Char) Char.IsLetterOrDigit(c) OrElse c = "_"c OrElse c = "["c OrElse c = "]"c) Then
                    ' an event of another object is raised by that object, there is nothing to raise here
                ElseIf backingEvent IsNot Nothing AndAlso Not _eventList.ContainsKey(GetEventLookupExpr(eventNameToken).ToString()) Then
                    statementSyntaxes = statementSyntaxes.Add(Factory.ParseExecutableStatement($"RaiseEvent {backingEvent}{eventArgumentList}").WithTrailingEol)
                ElseIf _eventList.TryGetValue(GetEventLookupExpr(eventNameToken).ToString(), eventExists) Then

                    '    Dim tempVar As SmallBasicCallback = TryCast(_buttonClicked("ButtonClicked"), SmallBasicCallback)
                    Dim tempVar As VBS.IdentifierNameSyntax = Factory.IdentifierName(Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers))
                    Dim tryCastExpression As VBS.EqualsValueSyntax = Factory.EqualsValue(Factory.TryCastExpression(GetEventLookupExpr(eventNameToken), typeSyntaxNode))
                    Dim tryCastEventName As VBS.StatementSyntax = FactoryDimStatement(tempVar.ToString(), asClause:=Nothing, tryCastExpression).WithTrailingEol()
                    statementSyntaxes = statementSyntaxes.Add(tryCastEventName)
                    '    If tempVar IsNot Nothing Then tempVar2.Invoke()
                    Dim raiseEventStatement As VBS.StatementSyntax =
                            Factory.ExpressionStatement(
                                Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(tempVar, InvokeName),
                                                             eventArgumentList).WithTrailingEol())
                    Dim condition As VBS.ExpressionSyntax = Factory.IsNotExpression(tempVar, NothingExpression)
                    Dim ifStatement As VBS.StatementSyntax = Factory.SingleLineIfStatement(condition, Factory.SingletonList(raiseEventStatement), elseClause:=Nothing)
                    statementSyntaxes = statementSyntaxes.Add(ifStatement)
                End If
                ' With nothing behind the accessors there is nothing to raise (raising the event itself would never end)
                Dim accessorStatement As VBS.AccessorStatementSyntax = Factory.RaiseEventAccessorStatement(Nothing, Nothing, parameterList)
                accessors.Add(Factory.RaiseEventAccessorBlock(accessorStatement, statementSyntaxes))
                Return Factory.EventBlock(eventStmt, Factory.List(accessors)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitEventFieldDeclaration(node As CSS.EventFieldDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) Then
                    Return FlagUnsupportedStatements(node, "partial events", commentOutOriginalStatements:=True)
                End If
                Dim variables As SeparatedSyntaxList(Of CSS.VariableDeclaratorSyntax) = node.Declaration.Variables
                If variables.Count > 1 Then
                    ' event EventHandler A, B; is one event each, the last one is returned and the others come before it
                    Dim eventStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                    For index As Integer = 0 To variables.Count - 2
                        eventStatement.AddMarker(DirectCast(Me.ConvertEventField(node, variables(index)), VBS.StatementSyntax), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                    Next
                End If
                Return Me.ConvertEventField(node, variables.Last)
            End Function

            Private Function ConvertEventField(node As CSS.EventFieldDeclarationSyntax, decl As CSS.VariableDeclaratorSyntax) As VB.VisualBasicSyntaxNode
                Dim id As SyntaxToken = Factory.Identifier(MakeVbSafeName(decl.Identifier.ValueText))
                Dim declaredSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(decl)
                Dim implementsClauseOrNothing As VBS.ImplementsClauseSyntax = If(declaredSymbol Is Nothing, Nothing, Me.CreateImplementsClauseSyntaxOrNull(declaredSymbol, id))
                If implementsClauseOrNothing Is Nothing AndAlso Me.NeedEventHandlerList(node) Then
                    Dim asNewClause As VBS.AsNewClauseSyntax = Factory.AsNewClause(DirectCast(NewEventHandlerListExpression, VBS.NewExpressionSyntax))
                    Dim modifiedIdentifier As VBS.ModifiedIdentifierSyntax = Factory.ModifiedIdentifier(id).WithTrailingTrivia(SpaceTrivia)
                    Dim names As SeparatedSyntaxList(Of VBS.ModifiedIdentifierSyntax) = Factory.SingletonSeparatedList(modifiedIdentifier)
                    Dim declarator As VBS.VariableDeclaratorSyntax = Factory.VariableDeclarator(names, asNewClause, initializer:=Nothing)
                    Dim declarators As SeparatedSyntaxList(Of VBS.VariableDeclaratorSyntax) = Factory.SingletonSeparatedList(declarator)
                    Dim fieldModifiers As New List(Of SyntaxToken) From {
                        PrivateKeyword,
                        SharedKeyword
                    }
                    Return Factory.FieldDeclaration(attributeLists:=Nothing,
                                                    Factory.TokenList(fieldModifiers),
                                                    declarators
                                                   ).WithTrailingEol
                Else
                    Dim returnAttributes As New SyntaxList(Of VBS.AttributeListSyntax)
                    Dim finalTrailingDirective As New SyntaxTriviaList
                    Dim attributeList As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, finalTrailingDirective)
                    If finalTrailingDirective.Any Then
                        Stop
                    End If
                    Return Factory.EventStatement(Factory.List(attributeList),
                                         Factory.TokenList(ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Member)),
                                                        id,
                                                        parameterList:=Nothing,
                                                        If(implementsClauseOrNothing Is Nothing, Factory.SimpleAsClause(attributeLists:=Nothing, DirectCast(node.Declaration.Type.Accept(Me), VBS.TypeSyntax)).WithTrailingEol, Factory.SimpleAsClause(attributeLists:=Nothing, DirectCast(node.Declaration.Type.Accept(Me), VBS.TypeSyntax)).WithTrailingTrivia(SpaceTrivia)),
                                                        implementsClauseOrNothing).WithConvertedTriviaFrom(node).WithTrailingEol
                End If
            End Function

            Public Overrides Function VisitFieldDeclaration(node As CSS.FieldDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If node.Modifiers.Any(CS.SyntaxKind.FixedKeyword) Then
                    Return FlagUnsupportedStatements(node, "fixed-size buffers", commentOutOriginalStatements:=True)
                End If
                Dim typeInf As TypeInfo = _semanticModel.GetTypeInfo(node.Declaration.Type)
                Dim variableOrConstOrReadonly As TokenContext = TokenContext.VariableOrConst
                If typeInf.ConvertedType IsNot Nothing AndAlso typeInf.ConvertedType.TypeKind = TypeKind.Class Then
                    For Each e As IndexClass(Of CSS.VariableDeclaratorSyntax) In node.Declaration.Variables.WithIndex
                        If e.Value.Initializer IsNot Nothing AndAlso e.Value.Initializer.Value.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                            variableOrConstOrReadonly = TokenContext.Readonly
                        End If
                    Next
                End If
                Dim modifierList As New List(Of SyntaxToken)
                modifierList.AddRange(ConvertModifiers(node.Modifiers, Me.IsModule, variableOrConstOrReadonly))
                ' An init accessor is a plain Set in VB, which can't assign a ReadOnly field
                If node.Modifiers.Any(CS.SyntaxKind.ReadOnlyKeyword) AndAlso node.Parent IsNot Nothing AndAlso
                   node.Parent.DescendantNodes().OfType(Of CSS.AccessorDeclarationSyntax).Any(
                       Function(acc As CSS.AccessorDeclarationSyntax) acc.IsKind(CS.SyntaxKind.InitAccessorDeclaration) AndAlso
                           acc.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax).Any(
                               Function(i As CSS.IdentifierNameSyntax) node.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) v.Identifier.ValueText = i.Identifier.ValueText))) Then
                    modifierList.RemoveAll(Function(m As SyntaxToken) m.IsKind(VB.SyntaxKind.ReadOnlyKeyword))
                End If
                If modifierList.Count = 0 Then
                    modifierList.Add(PrivateKeyword.WithLeadingTrivia(node.Declaration.Type.GetLeadingTrivia.ConvertTriviaList()))
                End If
                ' C# tells layout and Layout apart, VB warns that the field hides the member of the base type that only differs by case
                If Me.IsRewriterOn(RewriterOptions.FieldNamedLikeInheritedMember) AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso Not node.Modifiers.Any(CS.SyntaxKind.ConstKeyword) Then
                    Dim fieldType As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node.Declaration.Variables(0))?.ContainingType, INamedTypeSymbol)
                    Dim fieldNames As New HashSet(Of String)(node.Declaration.Variables.Select(Function(v As CSS.VariableDeclaratorSyntax) v.Identifier.ValueText), StringComparer.OrdinalIgnoreCase)
                    Dim inheritedFrom As INamedTypeSymbol = fieldType?.BaseType
                    Dim clashes As Boolean = False
                    Do While inheritedFrom IsNot Nothing AndAlso Not clashes
                        clashes = inheritedFrom.GetMembers().Any(Function(m As ISymbol) m.DeclaredAccessibility <> Accessibility.Private AndAlso Not m.IsImplicitlyDeclared AndAlso fieldNames.Contains(m.Name) AndAlso
                                                                   node.Declaration.Variables.All(Function(v As CSS.VariableDeclaratorSyntax) Not String.Equals(v.Identifier.ValueText, m.Name, StringComparison.Ordinal)))
                        inheritedFrom = inheritedFrom.BaseType
                    Loop
                    If clashes Then
                        modifierList.Add(ShadowsKeyword.WithTrailingTrivia(SpaceTrivia))
                    End If
                End If
                ' a field whose events are handled by a method of the form (the designer hooks them up) is WithEvents
                If _originalRequest.DesignerWirings IsNot Nothing AndAlso
                   node.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) _originalRequest.DesignerWirings.IsWithEventsField(DesignerWirings.TypeKey(node), v.Identifier.ValueText)) Then
                    modifierList.Add(Factory.Token(VB.SyntaxKind.WithEventsKeyword).WithTrailingTrivia(SpaceTrivia))
                End If
                Dim newLeadingTrivia As New SyntaxTriviaList
                Dim attributes As New SyntaxList(Of VBS.AttributeListSyntax)
                If node.Modifiers.Contains(CS.SyntaxKind.VolatileKeyword) AndAlso Not Me.IsRewriterOn(RewriterOptions.VolatileAccess) Then
                    ' There is no Volatile attribute in .NET to substitute, so the field is left as it is with a reminder
                    newLeadingTrivia = newLeadingTrivia.Add(Factory.CommentTrivia("' TODO TASK: VB has no equivalent to the C# volatile modifier, use System.Threading.Volatile.Read and Write to access this field.")).Add(VbEolTrivia)
                End If
                If node.AttributeLists.Any Then
                    newLeadingTrivia = newLeadingTrivia.AddRange(node.AttributeLists(0).GetLeadingTrivia.ConvertTriviaList())
                Else
                    If node.Modifiers.Any Then
                        newLeadingTrivia = newLeadingTrivia.AddRange(node.Modifiers(0).LeadingTrivia.ConvertTriviaList())
                    ElseIf modifierList.Any Then
                        newLeadingTrivia = newLeadingTrivia.AddRange(modifierList(0).LeadingTrivia)
                    End If
                    If modifierList(0).HasLeadingTrivia Then
                        modifierList(0) = modifierList(0).WithLeadingTrivia(modifierList(0).LeadingTrivia.Last)
                    End If
                End If

                For Each a As CSS.AttributeListSyntax In node.AttributeLists
                    attributes = attributes.Add(DirectCast(a.Accept(Me), VBS.AttributeListSyntax))
                Next
                If attributes.Any Then
                    attributes = attributes.Replace(attributes(0), attributes(0).WithLeadingTrivia(newLeadingTrivia))
                Else
                    modifierList(0) = modifierList(0).WithLeadingTrivia(newLeadingTrivia)
                End If
                Dim declarators As SeparatedSyntaxList(Of VBS.VariableDeclaratorSyntax) = node.Declaration.RemodelVariableDeclaration(Me, _semanticModel, isFieldDeclaration:=True, newLeadingTrivia)
                If (TypeOf node.Parent Is CSS.StructDeclarationSyntax OrElse node.Parent.IsKind(CS.SyntaxKind.RecordStructDeclaration)) AndAlso
                   Not node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not node.Modifiers.Any(CS.SyntaxKind.ConstKeyword) AndAlso
                   declarators.Any(Function(d As VBS.VariableDeclaratorSyntax) d.Initializer IsNot Nothing) Then
                    ' VB only allows initializers on shared structure members
                    declarators = Factory.SeparatedList(declarators.Select(Function(d As VBS.VariableDeclaratorSyntax) d.WithInitializer(Nothing)))
                    If Not Me.StructInitializersMoveToConstructors(TryCast(node.Parent, CSS.StructDeclarationSyntax)) Then
                        newLeadingTrivia = newLeadingTrivia.AddRange({Factory.CommentTrivia("' TODO: Visual Basic does not allow initializers on structure fields, set the value in a constructor"), VbEolTrivia})
                    End If
                End If
                ' an initializer that uses a primary constructor parameter is assigned in the constructor, where the parameter is in scope
                If TypeOf node.Parent Is CSS.TypeDeclarationSyntax AndAlso DirectCast(node.Parent, CSS.TypeDeclarationSyntax).ParameterList IsNot Nothing AndAlso
                   Not node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not node.Modifiers.Any(CS.SyntaxKind.ConstKeyword) AndAlso declarators.Count = node.Declaration.Variables.Count Then
                    declarators = Factory.SeparatedList(declarators.Select(Function(d As VBS.VariableDeclaratorSyntax, index As Integer) If(Me.InitializerUsesPrimaryConstructorParameter(node.Declaration.Variables(index).Initializer), d.WithInitializer(Nothing), d)))
                End If
                Dim fieldDeclaration As VBS.FieldDeclarationSyntax
                Dim modifiers As SyntaxTokenList = Factory.TokenList(modifierList)
                fieldDeclaration = Factory.FieldDeclaration(attributes, modifiers, declarators).WithLeadingTrivia(newLeadingTrivia)
                fieldDeclaration = AddSpecialCommentToField(node, fieldDeclaration)
                Return fieldDeclaration.RestructureAttributesAndModifiers(attributes.Any, modifiers.Any).
                    WithMergedTrailingTrivia(node.SemicolonToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)).WithTrailingEol
            End Function

            ''' <summary>The variable that a ref indexer hands out when its getter does nothing else, Nothing when it can't be assigned through.</summary>
            Private Shared Function GetRefIndexerTarget(node As CSS.IndexerDeclarationSyntax) As CSS.ExpressionSyntax
                Dim refType As CSS.RefTypeSyntax = TryCast(node.Type, CSS.RefTypeSyntax)
                If refType Is Nothing OrElse refType.ReadOnlyKeyword.IsKind(CS.SyntaxKind.ReadOnlyKeyword) OrElse node.AccessorList Is Nothing Then
                    Return Nothing
                End If
                Dim getter As CSS.AccessorDeclarationSyntax = node.AccessorList.Accessors.FirstOrDefault(Function(a As CSS.AccessorDeclarationSyntax) a.IsKind(CS.SyntaxKind.GetAccessorDeclaration))
                If getter Is Nothing OrElse node.AccessorList.Accessors.Count <> 1 Then
                    Return Nothing
                End If
                Dim refExpression As CSS.RefExpressionSyntax = Nothing
                If getter.ExpressionBody IsNot Nothing Then
                    refExpression = TryCast(getter.ExpressionBody.Expression, CSS.RefExpressionSyntax)
                ElseIf getter.Body IsNot Nothing Then
                    ' statements before the return (a Debug.Assert) don't change what is handed out
                    Dim last As CSS.ReturnStatementSyntax = TryCast(getter.Body.Statements.LastOrDefault, CSS.ReturnStatementSyntax)
                    refExpression = TryCast(last?.Expression, CSS.RefExpressionSyntax)
                    If refExpression IsNot Nothing AndAlso getter.Body.Statements.Take(getter.Body.Statements.Count - 1).Any(Function(st As CSS.StatementSyntax) Not (TypeOf st Is CSS.ExpressionStatementSyntax)) Then
                        Return Nothing
                    End If
                End If
                Dim target As CSS.ExpressionSyntax = refExpression?.Expression
                Do While TypeOf target Is CSS.PostfixUnaryExpressionSyntax AndAlso target.IsKind(CS.SyntaxKind.SuppressNullableWarningExpression)
                    target = DirectCast(target, CSS.PostfixUnaryExpressionSyntax).Operand
                Loop
                If TypeOf target Is CSS.IdentifierNameSyntax OrElse TypeOf target Is CSS.MemberAccessExpressionSyntax OrElse TypeOf target Is CSS.ElementAccessExpressionSyntax Then
                    Return refExpression.Expression
                End If
                Return Nothing
            End Function

            Public Overrides Function VisitIndexerDeclaration(node As CSS.IndexerDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) Then
                    Return FlagUnsupportedStatements(node, "partial indexers", commentOutOriginalStatements:=True)
                End If
                Dim declaredSymbol As IPropertySymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IPropertySymbol)
                Dim id As SyntaxToken = Factory.Identifier("item")
                Dim returnAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                Dim finalTrailingDirective As New SyntaxTriviaList
                Dim attributeLists As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, finalTrailingDirective)
                Dim accessors As New List(Of VBS.AccessorBlockSyntax)()
                Dim isIterator As Boolean = False
                If node.AccessorList IsNot Nothing Then
                    For Each a As CSS.AccessorDeclarationSyntax In node.AccessorList.Accessors
                        Dim foundIterator As Boolean
                        accessors.Add(Me.ConvertAccessor(a, Me.IsModule, foundIterator))
                        isIterator = isIterator Or foundIterator
                    Next
                End If

                ' ref T this[int i] { get { return ref items[i]; } } can be assigned through, so the VB indexer also gets a Set
                Dim refIndexerTarget As CSS.ExpressionSyntax = GetRefIndexerTarget(node)
                If refIndexerTarget IsNot Nothing AndAlso accessors.Count = 1 AndAlso accessors(0).AccessorStatement.IsKind(VB.SyntaxKind.GetAccessorStatement) Then
                    Dim assignedTarget As VBS.ExpressionSyntax = DirectCast(refIndexerTarget.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia
                    Dim valueName As String = If(node.ParameterList.Parameters.Any(Function(p As CSS.ParameterSyntax) String.Equals(p.Identifier.ValueText, "value", StringComparison.OrdinalIgnoreCase)), "newValue", "value")
                    Dim valueType As VBS.TypeSyntax = DirectCast(DirectCast(node.Type, CSS.RefTypeSyntax).Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia
                    Dim valueParameter As VBS.ParameterSyntax = Factory.Parameter(Factory.ModifiedIdentifier(valueName)).WithAsClause(Factory.SimpleAsClause(valueType.WithLeadingTrivia(SpaceTrivia)))
                    accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.SetAccessorBlock,
                                                        Factory.SetAccessorStatement(Factory.List(Of VBS.AttributeListSyntax)(), Factory.TokenList(), Factory.ParameterList(Factory.SingletonSeparatedList(valueParameter))).WithTrailingEol,
                                                        Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(assignedTarget, Factory.IdentifierName(valueName)).WithTrailingEol),
                                                        Factory.EndSetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SetKeyword).WithTrailingEol))
                End If
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Member).ToList
                ' only the indexer of the type is the Default one, one that implements an interface member is not
                If modifiers.Any AndAlso node.ExplicitInterfaceSpecifier Is Nothing Then
                    modifiers.Insert(0, DefaultKeyword.WithLeadingTrivia(modifiers(0).LeadingTrivia))
                    modifiers(1) = modifiers(1).WithLeadingTrivia(SpaceTrivia)
                End If
                Select Case accessors.Count
                    Case 0
                        Dim lastTrailingTrivia As SyntaxTriviaList = lastTrailingTrivia.AddRange(modifiers.Last.TrailingTrivia)
                        modifiers(modifiers.Count - 1) = modifiers.Last.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(SpaceTrivia)
                        modifiers.Add(ReadOnlyKeyword.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(lastTrailingTrivia))

                        Dim accessorStatement As VBS.AccessorStatementSyntax = Factory.GetAccessorStatement()
                        Dim body As SyntaxList(Of VBS.StatementSyntax) = node.ExpressionBody.GetExpressionBodyStatements(False, Me)
                        Dim endStmt As VBS.EndBlockStatementSyntax = FactoryEndBlockStatement(VB.SyntaxKind.EndGetStatement, GetKeyword, New SyntaxTriviaList)
                        accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.GetAccessorBlock, accessorStatement, body, endStmt))
                    Case 1
                        Dim needKeyword As Boolean = True
                        If accessors(0).AccessorStatement.Kind() = VB.SyntaxKind.GetAccessorStatement Then
                            For Each keyword As SyntaxToken In modifiers
                                If keyword.ValueText = "ReadOnly" Then
                                    needKeyword = False
                                    Exit For
                                End If
                            Next
                            If needKeyword Then
                                modifiers.Add(ReadOnlyKeyword)
                            End If
                        Else
                            For Each keyword As SyntaxToken In modifiers
                                If keyword.ValueText = "WriteOnly" Then
                                    needKeyword = False
                                    Exit For
                                End If
                            Next
                            If needKeyword Then
                                modifiers.Add(WriteOnlyKeyword)
                            End If
                        End If
                    Case 2
                        ' Ignore
                    Case Else
                        _reportException?.Invoke(UnreachableException)
                End Select
                If isIterator Then
                    modifiers.Add(IteratorKeyword)
                End If
                Dim implementsClauseOrNothing As VBS.ImplementsClauseSyntax = If(declaredSymbol Is Nothing, Nothing, Me.CreateImplementsClauseSyntaxOrNull(declaredSymbol, id))
                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax).WithRestructuredEolTrivia
                Dim nodeType As VBS.TypeSyntax = DirectCast(node.Type.Accept(Me), VBS.TypeSyntax)
                Dim asClause As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(returnAttributes, nodeType.WithLeadingTrivia(SpaceTrivia))
                ' A comment after the ] belongs at the end of the header line, after the type and any Implements clause
                Dim headerComments As New SyntaxTriviaList
                headerComments = headerComments.Add(SpaceTrivia)
                If parameterList IsNot Nothing Then
                    headerComments = headerComments.AddRange(parameterList.GetTrailingTrivia.Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia)))
                    parameterList = parameterList.WithTrailingTrivia(SpaceTrivia)
                End If
                If implementsClauseOrNothing Is Nothing Then
                    asClause = asClause.WithTrailingTrivia(headerComments).WithTrailingEol
                Else
                    asClause = asClause.WithTrailingTrivia(SpaceTrivia)
                    implementsClauseOrNothing = implementsClauseOrNothing.WithTrailingTrivia(headerComments)
                End If
                Dim stmt As VBS.PropertyStatementSyntax = Factory.PropertyStatement(Factory.List(attributeLists),
                                                                                    Factory.TokenList(modifiers),
                                                                                    id,
                                                                                    parameterList,
                                                                                    asClause,
                                                                                    initializer:=Nothing,
                                                                                    implementsClauseOrNothing).WithTrailingEol
                If finalTrailingDirective.Any Then
                    stmt = stmt.WithAppendedTrailingTrivia(finalTrailingDirective)
                End If
                Dim accessorList As CSS.AccessorListSyntax = node.AccessorList
                Dim emptyAccessorListBodies As Boolean = True
                If accessorList IsNot Nothing Then
                    For Each a As CSS.AccessorDeclarationSyntax In accessorList.Accessors
                        If a.Body IsNot Nothing OrElse a.ExpressionBody IsNot Nothing Then
                            emptyAccessorListBodies = False
                            Exit For
                        End If
                    Next
                End If

                If emptyAccessorListBodies AndAlso node.ExpressionBody Is Nothing Then
                    Return stmt
                End If
                Return Factory.PropertyBlock(stmt,
                                               Factory.List(accessors),
                                               Factory.EndPropertyStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), PropertyKeyword).
                                                                                WithConvertedTriviaFrom(node.AccessorList.GetBraces.Item2)).
                                                                                WithConvertedLeadingTriviaFrom(node.Type)
            End Function

            ''' <summary>
            ''' The statement that a local function that is written after its first use goes before, when it uses a local of the method: a lambda can't
            ''' be above the declaration of what it uses. Nothing when it uses none, it goes to the top.
            ''' </summary>
            Private Function StatementToPutLocalFunctionBefore(localFunction As CSS.LocalFunctionStatementSyntax, method As CSS.BaseMethodDeclarationSyntax) As CSS.StatementSyntax
                If Not Me.IsRewriterOn(RewriterOptions.LocalFunctionPlacement) Then
                    Return Nothing
                End If
                Dim block As CSS.BlockSyntax = TryCast(localFunction.Parent, CSS.BlockSyntax)
                If block Is Nothing OrElse Not block.Equals(method.Body) OrElse localFunction.TypeParameterList IsNot Nothing Then
                    Return Nothing
                End If
                Dim symbol As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(localFunction), IMethodSymbol)
                If symbol Is Nothing Then
                    Return Nothing
                End If
                Dim statements As List(Of CSS.StatementSyntax) = block.Statements.ToList()
                ' a local function that another one uses is used where that one is, so the statements that are local functions are not the first use
                Dim users As List(Of IMethodSymbol) = Me.LocalFunctionsThatUse(block, symbol)
                Dim firstUse As Integer = statements.TakeWhile(Function(s As CSS.StatementSyntax) TypeOf s Is CSS.LocalFunctionStatementSyntax OrElse
                                                                   Not (MethodBodyVisitor.ContainsLocalFunctionReference(s, symbol, _semanticModel) OrElse users.Any(Function(u As IMethodSymbol) MethodBodyVisitor.ContainsLocalFunctionReference(s, u, _semanticModel)))).Count()
                If firstUse >= statements.Count OrElse statements(firstUse) Is localFunction Then
                    Return Nothing
                End If
                Dim names As New HashSet(Of String)(localFunction.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)().Select(Function(n As CSS.IdentifierNameSyntax) n.Identifier.ValueText))
                Try
                    ' only what it takes from the method counts, not its own parameters and locals that have the name of one of the method
                    Dim flow As DataFlowAnalysis = _semanticModel.AnalyzeDataFlow(localFunction)
                    If flow IsNot Nothing AndAlso flow.Succeeded Then
                        names = New HashSet(Of String)(flow.CapturedInside.Select(Function(c As ISymbol) c.Name))
                    End If
                Catch ex As Exception When Not TypeOf ex Is OperationCanceledException
                    ' the names that are used are the ones to look at
                End Try
                Dim lastDeclaration As Integer = -1
                For index As Integer = 0 To statements.Count - 1
                    Dim declaration As CSS.LocalDeclarationStatementSyntax = TryCast(statements(index), CSS.LocalDeclarationStatementSyntax)
                    If declaration IsNot Nothing AndAlso declaration.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) names.Contains(v.Identifier.ValueText)) Then
                        lastDeclaration = index
                    End If
                Next
                If lastDeclaration < 0 OrElse lastDeclaration >= firstUse Then
                    Return Nothing
                End If
                Return statements(firstUse)
            End Function

            ''' <summary>The local functions of the block that use the one of the symbol, directly or through others that use it.</summary>
            Private Function LocalFunctionsThatUse(block As CSS.BlockSyntax, symbol As IMethodSymbol) As List(Of IMethodSymbol)
                Dim users As New List(Of IMethodSymbol)
                Dim functions As List(Of CSS.LocalFunctionStatementSyntax) = block.Statements.OfType(Of CSS.LocalFunctionStatementSyntax).ToList()
                Dim changed As Boolean = True
                Do While changed
                    changed = False
                    For Each f As CSS.LocalFunctionStatementSyntax In functions
                        Dim fSymbol As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(f), IMethodSymbol)
                        If fSymbol Is Nothing OrElse SymbolEqualityComparer.Default.Equals(fSymbol, symbol) OrElse users.Any(Function(u As IMethodSymbol) SymbolEqualityComparer.Default.Equals(u, fSymbol)) Then
                            Continue For
                        End If
                        If MethodBodyVisitor.ContainsLocalFunctionReference(f, symbol, _semanticModel) OrElse users.Any(Function(u As IMethodSymbol) MethodBodyVisitor.ContainsLocalFunctionReference(f, u, _semanticModel)) Then
                            users.Add(fSymbol)
                            changed = True
                        End If
                    Next
                Loop
                Return users
            End Function

            ''' <summary>
            ''' The local functions that are written at the top, a lambda can only use the ones above it: the one that another uses goes first.
            ''' Functions that use each other stay in the order they were written.
            ''' </summary>
            Private Function OrderByDependencies(sources As List(Of CSS.LocalFunctionStatementSyntax), statements As List(Of VBS.StatementSyntax)) As List(Of VBS.StatementSyntax)
                If sources.Count < 2 OrElse sources.Count <> statements.Count OrElse Not Me.IsRewriterOn(RewriterOptions.LocalFunctionPlacement) Then
                    Return statements
                End If
                Dim symbols As New List(Of IMethodSymbol)
                For Each source As CSS.LocalFunctionStatementSyntax In sources
                    symbols.Add(TryCast(_semanticModel.GetDeclaredSymbol(source), IMethodSymbol))
                Next
                If symbols.Any(Function(m As IMethodSymbol) m Is Nothing) Then
                    Return statements
                End If
                Dim result As New List(Of VBS.StatementSyntax)
                Dim placed As New HashSet(Of Integer)
                Do While placed.Count < sources.Count
                    Dim progressed As Boolean = False
                    For index As Integer = 0 To sources.Count - 1
                        If placed.Contains(index) Then
                            Continue For
                        End If
                        ' it can go when everything of the others that it uses is already written
                        Dim waitsFor As Boolean = False
                        For other As Integer = 0 To sources.Count - 1
                            If other <> index AndAlso Not placed.Contains(other) AndAlso MethodBodyVisitor.ContainsLocalFunctionReference(sources(index), symbols(other), _semanticModel) Then
                                waitsFor = True
                                Exit For
                            End If
                        Next
                        If Not waitsFor Then
                            result.Add(statements(index))
                            placed.Add(index)
                            progressed = True
                            Exit For
                        End If
                    Next
                    If Not progressed Then
                        ' they use each other, the rest stays as it was
                        For index As Integer = 0 To sources.Count - 1
                            If placed.Add(index) Then
                                result.Add(statements(index))
                            End If
                        Next
                    End If
                Loop
                Return result
            End Function

            Private Function IsDeclaredBeforeFirstUse(localFunction As CSS.LocalFunctionStatementSyntax, method As CSS.BaseMethodDeclarationSyntax) As Boolean
                Dim block As CSS.BlockSyntax = TryCast(localFunction.Parent, CSS.BlockSyntax)
                If block Is Nothing OrElse Not block.Equals(method.Body) OrElse localFunction.TypeParameterList IsNot Nothing Then
                    Return False
                End If
                Dim symbol As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(localFunction), IMethodSymbol)
                If symbol Is Nothing Then
                    Return False
                End If
                Return Not block.Statements.TakeWhile(Function(s As CSS.StatementSyntax) s IsNot localFunction).Any(Function(s As CSS.StatementSyntax) MethodBodyVisitor.ContainsLocalFunctionReference(s, symbol, _semanticModel))
            End Function

            ''' <summary>
            ''' Name of the channel an async iterator writes its yielded values to, while its body is converted.
            ''' </summary>
            Friend _asyncIteratorChannel As String

            ''' <summary>
            ''' The IAsyncEnumerable or IAsyncEnumerator type an async method yields into, Nothing for any other return type.
            ''' </summary>
            Friend Shared Function GetAsyncStreamType(returnType As ITypeSymbol) As INamedTypeSymbol
                Dim named As INamedTypeSymbol = TryCast(returnType, INamedTypeSymbol)
                If named IsNot Nothing AndAlso (named.Name = "IAsyncEnumerable" OrElse named.Name = "IAsyncEnumerator") AndAlso named.TypeArguments.Length = 1 Then
                    Return named
                End If
                Return Nothing
            End Function

            Private Function IsAsyncStreamIterator(node As CSS.MethodDeclarationSyntax) As Boolean
                If Not node.Modifiers.Any(CS.SyntaxKind.AsyncKeyword) OrElse node.Body Is Nothing Then
                    Return False
                End If
                If Not node.DescendantNodes(Function(n As Microsoft.CodeAnalysis.SyntaxNode) Not TypeOf n Is CSS.LocalFunctionStatementSyntax AndAlso Not TypeOf n Is CSS.AnonymousFunctionExpressionSyntax).OfType(Of CSS.YieldStatementSyntax).Any Then
                    Return False
                End If
                Return GetAsyncStreamType(TryCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)?.ReturnType) IsNot Nothing
            End Function

            ''' <summary>
            ''' VB can't combine Async and Iterator. The body runs as an async function that hands every yielded value to an enumerator,
            ''' the method returns that enumerator. Like in C# the body runs when the enumerator is asked for a value, one value at a time.
            ''' </summary>
            Private Function WrapAsyncStreamIterator(node As CSS.MethodDeclarationSyntax, methodBlock As VBS.MethodBlockSyntax, channelName As String) As VBS.MethodBlockSyntax
                Dim wrapped As SyntaxList(Of VBS.StatementSyntax) = Me.WrapAsyncStreamBody(node, GetAsyncStreamType(DirectCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol).ReturnType), methodBlock.Statements, channelName, AsyncStreamTokenName(channelName))
                Dim modifiers As SyntaxTokenList = Factory.TokenList(methodBlock.SubOrFunctionStatement.Modifiers.Where(Function(m As SyntaxToken) Not m.IsKind(VB.SyntaxKind.AsyncKeyword)))
                Return methodBlock.WithSubOrFunctionStatement(methodBlock.SubOrFunctionStatement.WithModifiers(modifiers)).WithStatements(wrapped)
            End Function

            ''' <summary>
            ''' The name of the token an enumeration of an async iterator is given, next to the enumerator it hands its values to.
            ''' </summary>
            Friend Shared Function AsyncStreamTokenName(channelName As String) As String
                Return channelName & "Token"
            End Function

            Private ReadOnly _asyncStreamCopies As New Dictionary(Of CS.CSharpSyntaxNode, List(Of String))

            ''' <summary>
            ''' The parameters an async iterator changes (and the one that takes the token of the enumerator) are copied into locals each time it is enumerated, C# gives every enumeration its own.
            ''' The copies are declared by the wrapper, the body uses them by their new names.
            ''' </summary>
            Friend Sub PrepareAsyncStreamParameters(node As CS.CSharpSyntaxNode, body As CSS.BlockSyntax, enumeratorToken As String)
                Dim copies As New List(Of String)
                Dim owner As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)
                If owner IsNot Nothing AndAlso body IsNot Nothing Then
                    Dim written As ImmutableArray(Of ISymbol) = Nothing
                    Dim flow As DataFlowAnalysis = _semanticModel.AnalyzeDataFlow(body)
                    If flow IsNot Nothing AndAlso flow.Succeeded Then
                        written = flow.WrittenInside
                    End If
                    For Each parameter As IParameterSymbol In owner.Parameters
                        Dim isToken As Boolean = parameter.Type.Name = "CancellationToken" AndAlso parameter.GetAttributes().Any(Function(at As AttributeData) at.AttributeClass?.Name = "EnumeratorCancellationAttribute")
                        If parameter.RefKind <> RefKind.None OrElse Not (isToken OrElse (Not written.IsDefault AndAlso written.Contains(parameter, SymbolEqualityComparer.Default))) Then
                            Continue For
                        End If
                        Dim copyName As String = Me.GetUniqueVariableNameInScope(node, parameter.Name & "Copy", _usedIdentifiers)
                        Dim parameterName As String = If(VB.SyntaxFacts.GetKeywordKind(parameter.Name) <> VB.SyntaxKind.None OrElse VB.SyntaxFacts.GetContextualKeywordKind(parameter.Name) = VB.SyntaxKind.AwaitKeyword, $"[{parameter.Name}]", parameter.Name)
                        Dim initializer As String = If(isToken, $"System.Threading.CancellationTokenSource.CreateLinkedTokenSource({parameterName}, {enumeratorToken}).Token", parameterName)
                        copies.Add($"Dim {copyName} As {parameter.Type.ConvertToType.WithoutTrivia} = {initializer}")
                        _parameterRenames(parameter) = copyName
                    Next
                End If
                _asyncStreamCopies(node) = copies
            End Sub

            ''' <summary>
            ''' The statements of a method or local function that yields asynchronously, run as an async function that hands its values to the enumerator the function returns.
            ''' The body runs as the enumerator is asked for the next value, like a C# async iterator, and Disposing the enumerator before the end unwinds it so its Finally blocks run.
            ''' </summary>
            Friend Function WrapAsyncStreamBody(node As CS.CSharpSyntaxNode, streamType As INamedTypeSymbol, statements As IEnumerable(Of VBS.StatementSyntax), channelName As String, enumeratorToken As String) As SyntaxList(Of VBS.StatementSyntax)
                Dim elementType As String = streamType.TypeArguments(0).ConvertToType.ToString
                Dim returnsEnumerator As Boolean = streamType.Name = "IAsyncEnumerator"
                Dim enclosingType As CSS.BaseTypeDeclarationSyntax = node.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault()
                Dim copies As List(Of String) = Nothing
                If Not _asyncStreamCopies.TryGetValue(node, copies) Then
                    copies = New List(Of String)
                End If
                _asyncStreamCopies.Remove(node)
                Dim owner As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)
                If owner IsNot Nothing Then
                    For Each parameter As IParameterSymbol In owner.Parameters
                        _parameterRenames.Remove(parameter)
                    Next
                End If
                Dim template As String = $"Sub T(){vbCrLf}" &
                    $"Return New {AsyncStreamHelperName}(Of {elementType})(Function({enumeratorToken} As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of {elementType}){vbCrLf}" &
                    String.Concat(copies.Select(Function(c As String) c & vbCrLf)) &
                    $"Dim {channelName} As New {AsyncStreamHelperName}Enumerator(Of {elementType})(){vbCrLf}" &
                    $"{channelName}.Start(Async Function() As Task{vbCrLf}Placeholder(){vbCrLf}End Function){vbCrLf}" &
                    $"Return {channelName}{vbCrLf}" &
                    $"End Function){If(returnsEnumerator, ".GetAsyncEnumerator()", "")}{vbCrLf}End Sub{vbCrLf}"
                If enclosingType Is Nothing Then
                    ' top-level statements have no type to hold the helper classes, the module around them does
                    _asyncStreamTopLevelHelpers = True
                Else
                    _asyncStreamHelperMarkers.Add(enclosingType)
                End If
                Dim templateMethod As VBS.MethodBlockSyntax = DirectCast(Factory.ParseCompilationUnit(template).DescendantNodes().First(Function(n As Microsoft.CodeAnalysis.SyntaxNode) TypeOf n Is VBS.MethodBlockSyntax), VBS.MethodBlockSyntax)
                Dim placeholder As VBS.StatementSyntax = templateMethod.DescendantNodes().OfType(Of VBS.ExpressionStatementSyntax).First(Function(st As VBS.ExpressionStatementSyntax) st.ToString.Trim = "Placeholder()")
                Return templateMethod.ReplaceNode(placeholder, statements.Select(Function(st As VBS.StatementSyntax) st.WithTrailingEol)).Statements
            End Function

            ''' <summary>
            ''' The variable a ref returning method hands out, when that is all the method does. VB has no ref returns, the method becomes a function and a Sub that assigns the variable.
            ''' </summary>
            Friend Shared Function GetRefReturnTarget(node As CSS.MethodDeclarationSyntax) As CSS.ExpressionSyntax
                If Not TypeOf node.ReturnType Is CSS.RefTypeSyntax OrElse node.TypeParameterList IsNot Nothing Then
                    Return Nothing
                End If
                Dim refExpression As CSS.RefExpressionSyntax = Nothing
                If node.ExpressionBody IsNot Nothing Then
                    refExpression = TryCast(node.ExpressionBody.Expression, CSS.RefExpressionSyntax)
                ElseIf node.Body IsNot Nothing AndAlso node.Body.Statements.Count = 1 Then
                    refExpression = TryCast(TryCast(node.Body.Statements(0), CSS.ReturnStatementSyntax)?.Expression, CSS.RefExpressionSyntax)
                End If
                If refExpression Is Nothing Then
                    Return Nothing
                End If
                Dim target As CSS.ExpressionSyntax = refExpression.Expression
                If TypeOf target Is CSS.IdentifierNameSyntax OrElse TypeOf target Is CSS.MemberAccessExpressionSyntax OrElse TypeOf target Is CSS.ElementAccessExpressionSyntax Then
                    Return target
                End If
                Return Nothing
            End Function

            ''' <summary>
            ''' The name of the Sub that stores a value in what the ref returning method returns.
            ''' </summary>
            Friend Shared Function RefReturnSetterName(methodName As String) As String
                Return methodName & "_Set"
            End Function

            Private Sub AddRefReturnSetter(node As CSS.MethodDeclarationSyntax, converted As VB.VisualBasicSyntaxNode)
                Dim methodBlock As VBS.MethodBlockSyntax = TryCast(converted, VBS.MethodBlockSyntax)
                Dim target As CSS.ExpressionSyntax = GetRefReturnTarget(node)
                If methodBlock Is Nothing OrElse target Is Nothing OrElse DirectCast(node.ReturnType, CSS.RefTypeSyntax).ReadOnlyKeyword.IsKind(CS.SyntaxKind.ReadOnlyKeyword) Then
                    Return
                End If
                Dim statement As VBS.MethodStatementSyntax = DirectCast(methodBlock.SubOrFunctionStatement, VBS.MethodStatementSyntax)
                Dim valueName As String = "value"
                If statement.ParameterList.Parameters.Any(Function(p As VBS.ParameterSyntax) String.Equals(p.Identifier.Identifier.ValueText, valueName, StringComparison.OrdinalIgnoreCase)) Then
                    valueName = "newValue"
                End If
                Dim parameters As String = String.Join(", ", statement.ParameterList.Parameters.Select(Function(p As VBS.ParameterSyntax) p.WithoutTrivia.ToString))
                Dim valueType As String = DirectCast(statement.AsClause, VBS.SimpleAsClauseSyntax).Type.WithoutTrivia.ToString
                Dim modifiers As String = String.Join(" ", statement.Modifiers.Where(Function(m As SyntaxToken) Not m.IsKind(VB.SyntaxKind.OverridesKeyword, VB.SyntaxKind.OverridableKeyword, VB.SyntaxKind.MustOverrideKeyword, VB.SyntaxKind.NotOverridableKeyword, VB.SyntaxKind.ShadowsKeyword)).Select(Function(m As SyntaxToken) m.ValueText))
                Dim targetText As String = target.Accept(Me).WithoutTrivia.ToString
                Dim setter As String = $"{modifiers} Sub {RefReturnSetterName(statement.Identifier.ValueText)}({parameters}{If(parameters = "", "", ", ")}{valueName} As {valueType}){vbCrLf}{targetText} = {valueName}{vbCrLf}End Sub{vbCrLf}"
                Dim block As VBS.StatementSyntax = DirectCast(Factory.ParseCompilationUnit($"Class X{vbCrLf}{setter}End Class{vbCrLf}").Members(0), VBS.ClassBlockSyntax).Members(0)
                node.GetAncestor(Of CSS.TypeDeclarationSyntax)().AddMarker(block, StatementHandlingOption.AddMethod, True)
            End Sub

            ''' <summary>
            ''' An async method that overrides or implements a member has to keep its ValueTask return type.
            ''' </summary>
            Private Function MustKeepValueTask(node As CSS.MethodDeclarationSyntax) As Boolean
                Dim symbol As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)
                If symbol Is Nothing Then
                    Return False
                End If
                If symbol.IsOverride OrElse symbol.ExplicitInterfaceImplementations.Any Then
                    Return True
                End If
                Return symbol.ContainingType.AllInterfaces.SelectMany(Function(i As INamedTypeSymbol) i.GetMembers()).Any(
                    Function(m As ISymbol) SymbolEqualityComparer.Default.Equals(symbol.ContainingType.FindImplementationForInterfaceMember(m), symbol))
            End Function

            ''' <summary>
            ''' VB can't make a method that returns a ValueTask Async. The method hands out the ValueTask of a private Async function that holds the body.
            ''' </summary>
            Private Function WrapValueTaskMethod(node As CSS.MethodDeclarationSyntax, methodBlock As VBS.MethodBlockSyntax) As VBS.MethodBlockSyntax
                Dim header As VBS.MethodStatementSyntax = DirectCast(methodBlock.SubOrFunctionStatement, VBS.MethodStatementSyntax)
                Dim asClause As VBS.SimpleAsClauseSyntax = DirectCast(header.AsClause, VBS.SimpleAsClauseSyntax)
                Dim returnTypeText As String = asClause.Type.WithoutTrivia.ToString
                Dim coreName As String = header.Identifier.ValueText & "Core"
                Dim kept As SyntaxTokenList = Factory.TokenList(header.Modifiers.Where(Function(m As SyntaxToken) m.IsKind(VB.SyntaxKind.SharedKeyword, VB.SyntaxKind.AsyncKeyword)))
                kept = kept.Insert(0, Factory.Token(VB.SyntaxKind.PrivateKeyword).WithTrailingTrivia(SpaceTrivia))
                Dim coreType As VBS.TypeSyntax = Factory.ParseTypeName(Regex.Replace(returnTypeText, "(^|\.)ValueTask(\(|$)", "$1Task$2")).WithTriviaFrom(asClause.Type)
                Dim coreHeader As VBS.MethodStatementSyntax = header.WithModifiers(kept).WithIdentifier(Factory.Identifier(coreName)).WithAsClause(asClause.WithType(coreType)).
                    WithImplementsClause(Nothing).WithHandlesClause(Nothing).WithAttributeLists(Nothing).WithoutLeadingTrivia
                Dim coreBlock As VBS.MethodBlockSyntax = methodBlock.WithSubOrFunctionStatement(coreHeader)
                Dim typeArguments As String = If(header.TypeParameterList Is Nothing, "", "(Of " & String.Join(", ", header.TypeParameterList.Parameters.Select(Function(t As VBS.TypeParameterSyntax) t.Identifier.ValueText)) & ")")
                Dim arguments As String = String.Join(", ", header.ParameterList.Parameters.Select(Function(pr As VBS.ParameterSyntax) pr.Identifier.Identifier.ValueText))
                Dim wrapperType As String = If(returnTypeText.Contains("(Of "), "New " & returnTypeText.Substring(returnTypeText.IndexOf("ValueTask", StringComparison.Ordinal)), "New ValueTask")
                Dim wrapperHeader As VBS.MethodStatementSyntax = header.WithModifiers(Factory.TokenList(header.Modifiers.Where(Function(m As SyntaxToken) Not m.IsKind(VB.SyntaxKind.AsyncKeyword))))
                Dim wrapper As VBS.MethodBlockSyntax = methodBlock.WithSubOrFunctionStatement(wrapperHeader).WithStatements(
                    Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ParseExecutableStatement($"Return {wrapperType}({coreName}{typeArguments}({arguments})){vbCrLf}")))
                node.GetAncestor(Of CSS.TypeDeclarationSyntax)().AddMarker(coreBlock.WithLeadingTrivia(Factory.TriviaList(VbEolTrivia)), StatementHandlingOption.AddMethod, True)
                Return wrapper
            End Function

            ''' <summary>
            ''' An Async Main becomes MainAsync, and a Main that waits for it is the entry point.
            ''' </summary>
            Private Function WrapAsyncMain(node As CSS.MethodDeclarationSyntax, methodBlock As VBS.MethodBlockSyntax) As VBS.MethodBlockSyntax
                Dim header As VBS.MethodStatementSyntax = DirectCast(methodBlock.SubOrFunctionStatement, VBS.MethodStatementSyntax)
                Dim asClause As VBS.SimpleAsClauseSyntax = TryCast(header.AsClause, VBS.SimpleAsClauseSyntax)
                Dim returnTypeText As String = asClause?.Type.WithoutTrivia.ToString
                If returnTypeText Is Nothing OrElse header.ParameterList.Parameters.Count > 1 Then
                    Return methodBlock
                End If
                Dim coreName As String = Me.GetUniqueVariableNameInScope(node, "MainAsync", _usedIdentifiers)
                Dim arguments As String = String.Join(", ", header.ParameterList.Parameters.Select(Function(pr As VBS.ParameterSyntax) pr.Identifier.Identifier.ValueText))
                Dim parameters As String = String.Join(", ", header.ParameterList.Parameters.Select(Function(pr As VBS.ParameterSyntax) pr.WithoutTrivia.ToString))
                Dim returnsExitCode As Boolean = returnTypeText.Contains("(Of ")
                Dim kept As SyntaxTokenList = Factory.TokenList(header.Modifiers.Where(Function(m As SyntaxToken) m.IsKind(VB.SyntaxKind.SharedKeyword, VB.SyntaxKind.AsyncKeyword)))
                kept = kept.Insert(0, Factory.Token(VB.SyntaxKind.PrivateKeyword).WithTrailingTrivia(SpaceTrivia))
                Dim coreHeader As VBS.MethodStatementSyntax = header.WithModifiers(kept).WithIdentifier(Factory.Identifier(coreName)).WithAttributeLists(Nothing).WithoutLeadingTrivia
                Dim coreBlock As VBS.MethodBlockSyntax = methodBlock.WithSubOrFunctionStatement(coreHeader)
                Dim sharedText As String = If(Me.IsModule, "", "Shared ")
                Dim wrapperText As String = If(returnsExitCode,
                    $"Class X{vbCrLf}Public {sharedText}Function Main({parameters}) As Integer{vbCrLf}Return {coreName}({arguments}).GetAwaiter().GetResult(){vbCrLf}End Function{vbCrLf}End Class{vbCrLf}",
                    $"Class X{vbCrLf}Public {sharedText}Sub Main({parameters}){vbCrLf}{coreName}({arguments}).GetAwaiter().GetResult(){vbCrLf}End Sub{vbCrLf}End Class{vbCrLf}")
                Dim wrapper As VBS.MethodBlockSyntax = DirectCast(DirectCast(Factory.ParseCompilationUnit(wrapperText).Members(0), VBS.ClassBlockSyntax).Members(0), VBS.MethodBlockSyntax)
                wrapper = wrapper.WithLeadingTrivia(methodBlock.GetLeadingTrivia).WithTrailingTrivia(methodBlock.GetTrailingTrivia)
                node.GetAncestor(Of CSS.TypeDeclarationSyntax)().AddMarker(coreBlock.WithLeadingTrivia(Factory.TriviaList(VbEolTrivia)), StatementHandlingOption.AddMethod, True)
                Return wrapper
            End Function

            ''' <summary>A method that takes a parameter with in where another method of the type takes it by value, with the same name and types. VB can't tell them apart.</summary>
            Private Shared Function IsInOverloadOfByValueMethod(node As CSS.MethodDeclarationSyntax) As Boolean
                Dim parentType As CSS.TypeDeclarationSyntax = TryCast(node.Parent, CSS.TypeDeclarationSyntax)
                If parentType Is Nothing OrElse node.ExplicitInterfaceSpecifier IsNot Nothing Then
                    Return False
                End If
                Dim parameters As SeparatedSyntaxList(Of CSS.ParameterSyntax) = node.ParameterList.Parameters
                If Not parameters.Any(Function(p As CSS.ParameterSyntax) p.Modifiers.Any(CS.SyntaxKind.InKeyword)) Then
                    Return False
                End If
                Return parentType.Members.OfType(Of CSS.MethodDeclarationSyntax).Any(
                    Function(other As CSS.MethodDeclarationSyntax)
                        If other Is node OrElse other.Identifier.ValueText <> node.Identifier.ValueText OrElse other.ExplicitInterfaceSpecifier IsNot Nothing Then
                            Return False
                        End If
                        If (other.TypeParameterList?.Parameters.Count).GetValueOrDefault <> (node.TypeParameterList?.Parameters.Count).GetValueOrDefault OrElse other.ParameterList.Parameters.Count <> parameters.Count Then
                            Return False
                        End If
                        For index As Integer = 0 To parameters.Count - 1
                            Dim mine As CSS.ParameterSyntax = parameters(index)
                            Dim theirs As CSS.ParameterSyntax = other.ParameterList.Parameters(index)
                            If mine.Type?.ToString <> theirs.Type?.ToString Then
                                Return False
                            End If
                            If theirs.Modifiers.Any(CS.SyntaxKind.InKeyword) OrElse theirs.Modifiers.Any(CS.SyntaxKind.RefKeyword) OrElse theirs.Modifiers.Any(CS.SyntaxKind.OutKeyword) Then
                                Return False
                            End If
                        Next
                        Return True
                    End Function)
            End Function

            Public Overrides Function VisitMethodDeclaration(node As CSS.MethodDeclarationSyntax) As VB.VisualBasicSyntaxNode
                ' VB has no in parameters, so this overload would have the signature of the one that takes the value: calls reach that one
                If IsInOverloadOfByValueMethod(node) Then
                    Dim note As SyntaxTriviaList = Factory.TriviaList(Factory.CommentTrivia("' Check: omitted, in VB it would have the same signature as the overload that takes the value: " & node.Identifier.ValueText), VbEolTrivia)
                    Return Factory.EmptyStatement.WithConvertedTriviaFrom(node).WithPrependedLeadingTrivia(note)
                End If
                Dim savedChannel As String = _asyncIteratorChannel
                Dim channelName As String = If(Me.IsAsyncStreamIterator(node), Me.GetUniqueVariableNameInScope(node, "channel", _usedIdentifiers), Nothing)
                _asyncIteratorChannel = channelName
                If channelName IsNot Nothing Then
                    Me.PrepareAsyncStreamParameters(node, node.Body, AsyncStreamTokenName(channelName))
                End If
                Dim convertedMethod As VB.VisualBasicSyntaxNode
                Try
                    convertedMethod = Me.ConvertMethodDeclaration(node)
                Finally
                    _asyncIteratorChannel = savedChannel
                End Try
                Me.AddRefReturnSetter(node, convertedMethod)
                If channelName IsNot Nothing AndAlso TypeOf convertedMethod Is VBS.MethodBlockSyntax Then
                    convertedMethod = Me.WrapAsyncStreamIterator(node, DirectCast(convertedMethod, VBS.MethodBlockSyntax), channelName)
                End If
                ' VB only allows Async on Subs and on Functions that return Task, so ValueTask becomes Task
                Dim methodBlock As VBS.MethodBlockSyntax = TryCast(convertedMethod, VBS.MethodBlockSyntax)
                If methodBlock IsNot Nothing AndAlso node.Modifiers.Any(CS.SyntaxKind.AsyncKeyword) Then
                    Dim asClause As VBS.SimpleAsClauseSyntax = TryCast(methodBlock.SubOrFunctionStatement.AsClause, VBS.SimpleAsClauseSyntax)
                    Dim returnTypeText As String = asClause?.Type.ToString
                    If returnTypeText IsNot Nothing AndAlso Regex.IsMatch(returnTypeText, "(^|\.)ValueTask(\(|$)") AndAlso Me.MustKeepValueTask(node) Then
                        convertedMethod = Me.WrapValueTaskMethod(node, methodBlock)
                        methodBlock = DirectCast(convertedMethod, VBS.MethodBlockSyntax)
                    ElseIf returnTypeText IsNot Nothing AndAlso Regex.IsMatch(returnTypeText, "(^|\.)ValueTask(\(|$)") Then
                        Dim newType As VBS.TypeSyntax = Factory.ParseTypeName(Regex.Replace(returnTypeText, "(^|\.)ValueTask(\(|$)", "$1Task$2")).WithTriviaFrom(asClause.Type)
                        methodBlock = methodBlock.ReplaceNode(asClause, asClause.WithType(newType))
                        convertedMethod = methodBlock.WithPrependedLeadingTrivia(Factory.TriviaList(Factory.CommentTrivia("' TODO: Visual Basic can't make a ValueTask method Async, the return type was changed to Task."), VbEolTrivia))
                    End If
                End If
                ' VB does not accept an Async Main as the entry point, so Main waits for the Async method that holds the statements
                If methodBlock IsNot Nothing AndAlso node.Modifiers.Any(CS.SyntaxKind.AsyncKeyword) AndAlso node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso node.Identifier.ValueText = "Main" AndAlso node.TypeParameterList Is Nothing Then
                    convertedMethod = Me.WrapAsyncMain(node, methodBlock)
                    methodBlock = DirectCast(convertedMethod, VBS.MethodBlockSyntax)
                End If
                ' params List(Of T) can't be a ParamArray, so the method takes an array and builds the collection first
                If methodBlock IsNot Nothing Then
                    For Each csParameter As IndexClass(Of CSS.ParameterSyntax) In node.ParameterList.Parameters.WithIndex
                        If Not csParameter.Value.Modifiers.Any(CS.SyntaxKind.ParamsKeyword) OrElse csParameter.Value.Type Is Nothing Then
                            Continue For
                        End If
                        Dim collectionType As INamedTypeSymbol = TryCast(_semanticModel.GetTypeInfo(csParameter.Value.Type).Type, INamedTypeSymbol)
                        If collectionType Is Nothing OrElse collectionType.TypeArguments.Length <> 1 OrElse
                           {"Span", "ReadOnlySpan", "IEnumerable", "IReadOnlyCollection", "IReadOnlyList", "ICollection", "IList"}.Contains(collectionType.Name) Then
                            Continue For
                        End If
                        Dim vbParameter As VBS.ParameterSyntax = methodBlock.SubOrFunctionStatement.ParameterList.Parameters(csParameter.Index)
                        Dim originalName As String = vbParameter.Identifier.Identifier.ValueText
                        Dim itemsName As String = originalName & "Items"
                        Dim arrayType As VBS.TypeSyntax = Factory.ParseTypeName($"{collectionType.TypeArguments(0).ConvertToType}()")
                        Dim newParameter As VBS.ParameterSyntax = vbParameter.WithIdentifier(Factory.ModifiedIdentifier(itemsName)).WithAsClause(Factory.SimpleAsClause(arrayType.WithLeadingTrivia(SpaceTrivia)))
                        Dim buildStatement As VBS.StatementSyntax = Factory.ParseExecutableStatement($"Dim {originalName} As New {collectionType.ConvertToType}({itemsName}){vbCrLf}")
                        methodBlock = methodBlock.ReplaceNode(vbParameter, newParameter)
                        methodBlock = methodBlock.WithStatements(methodBlock.Statements.Insert(0, buildStatement))
                        convertedMethod = methodBlock
                    Next
                End If
                Dim droppedConstraints As List(Of String) = node.ConstraintClauses.SelectMany(
                    Function(c As CSS.TypeParameterConstraintClauseSyntax) c.Constraints.OfType(Of CSS.TypeConstraintSyntax).Where(AddressOf IsDelegateOrEnumConstraint).Select(
                        Function(t As CSS.TypeConstraintSyntax) $"{c.Name}: {t.Type}")).ToList
                If convertedMethod Is Nothing OrElse Not droppedConstraints.Any Then
                    Return convertedMethod
                End If
                Dim todo As SyntaxTriviaList = Factory.TriviaList(Factory.CommentTrivia($"' Visual Basic can't express the constraint {String.Join(", ", droppedConstraints)}, so it was left out."), VbEolTrivia)
                Return convertedMethod.WithPrependedLeadingTrivia(todo)
            End Function

            ''' <summary>Handles Button1.Click for a method that the designer hooks up to the events of fields, Nothing for any other method.</summary>
            Private Function HandlesClauseFor(node As CSS.MethodDeclarationSyntax) As VBS.HandlesClauseSyntax
                Dim wirings As DesignerWirings = _originalRequest.DesignerWirings
                If wirings Is Nothing Then
                    Return Nothing
                End If
                Dim events As IReadOnlyList(Of (Field As String, [Event] As String)) = wirings.HandledEvents(DesignerWirings.TypeKey(node), node.Identifier.ValueText)
                If events.Count = 0 Then
                    Return Nothing
                End If
                Dim items As IEnumerable(Of VBS.HandlesClauseItemSyntax) = events.Select(
                    Function(e As (Field As String, [Event] As String)) Factory.HandlesClauseItem(
                        Factory.WithEventsEventContainer(Factory.Identifier(EscapeIfKeyword(e.Field))),
                        Factory.IdentifierName(EscapeIfKeyword(e.Event))))
                Return Factory.HandlesClause(Factory.SeparatedList(items)).WithLeadingTrivia(SpaceTrivia)
            End Function

            Private Shared Function EscapeIfKeyword(name As String) As String
                Return If(VB.SyntaxFacts.GetKeywordKind(name) <> VB.SyntaxKind.None OrElse VB.SyntaxFacts.GetContextualKeywordKind(name) <> VB.SyntaxKind.None, $"[{name}]", name)
            End Function

            Private Function ConvertMethodDeclaration(node As CSS.MethodDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If node.Modifiers.Contains(CS.SyntaxKind.UnsafeKeyword) AndAlso Not ConvertsPointers(_semanticModel, node) Then
                    Return FlagUnsupportedStatements(node, "unsafe Functions", commentOutOriginalStatements:=True)
                End If

                ' VB partial methods have to be private Subs
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) AndAlso
                   (Not (TypeOf node.ReturnType Is CSS.PredefinedTypeSyntax AndAlso node.ReturnType.IsKind(CS.SyntaxKind.PredefinedType) AndAlso DirectCast(node.ReturnType, CSS.PredefinedTypeSyntax).Keyword.IsKind(CS.SyntaxKind.VoidKeyword)) OrElse
                    node.Modifiers.Any(CS.SyntaxKind.PublicKeyword) OrElse node.Modifiers.Any(CS.SyntaxKind.InternalKeyword) OrElse node.Modifiers.Any(CS.SyntaxKind.ProtectedKeyword)) Then
                    Return FlagUnsupportedStatements(node, "partial methods that return a value or aren't private", commentOutOriginalStatements:=True)
                End If
                If TypeOf node.Parent Is CSS.InterfaceDeclarationSyntax AndAlso node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso
                   (node.Modifiers.Any(CS.SyntaxKind.AbstractKeyword) OrElse node.Modifiers.Any(CS.SyntaxKind.VirtualKeyword)) Then
                    Return FlagUnsupportedStatements(node, "static abstract and static virtual interface members", commentOutOriginalStatements:=True)
                End If

                If _asyncIteratorChannel Is Nothing AndAlso node.Modifiers.Any(CS.SyntaxKind.AsyncKeyword) AndAlso node.DescendantNodes(Function(n As Microsoft.CodeAnalysis.SyntaxNode) Not TypeOf n Is CSS.LocalFunctionStatementSyntax AndAlso Not TypeOf n Is CSS.AnonymousFunctionExpressionSyntax).OfType(Of CSS.YieldStatementSyntax).Any Then
                    ' VB can't combine Async and Iterator
                    Return FlagUnsupportedStatements(node, "async iterators (async methods that yield)", commentOutOriginalStatements:=True)
                End If
                _originalRequest.UsedStacks.Push(_usedIdentifiers)

                Dim methodNameToken As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node)

                Dim methodInfo As ISymbol = _semanticModel.GetDeclaredSymbol(node)
                Dim possibleReturnVoid As Boolean? = methodInfo?.GetReturnType()?.SpecialType = SpecialType.System_Void
                Dim isReturnVoid As Boolean = If(possibleReturnVoid, False)
                Dim containingType As INamedTypeSymbol = methodInfo?.ContainingType
                Dim returnAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                Dim functionStmtTrailingTrivia As New SyntaxTriviaList
                Dim attributeLists As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, functionStmtTrailingTrivia)
                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax)

                Dim functionStmtLeadingTrivia As SyntaxTriviaList
                Dim inPlaceLocalFunctions As New Dictionary(Of CSS.LocalFunctionStatementSyntax, VBS.StatementSyntax)
                ' a local function that uses a local of the method goes just before its first use, below the declaration of what it uses
                Dim beforeStatement As New Dictionary(Of CSS.StatementSyntax, List(Of VBS.StatementSyntax))
                Dim beforeSources As New Dictionary(Of CSS.StatementSyntax, List(Of CSS.LocalFunctionStatementSyntax))
                Dim vbStatements As New List(Of VBS.StatementSyntax)
                Dim vbSources As New List(Of CSS.LocalFunctionStatementSyntax)
                Dim finalLeadingTrivia As New SyntaxTriviaList
                If node.Body IsNot Nothing Then
                    finalLeadingTrivia = node.Body.CloseBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False)
                End If
                Dim methodBodyVisitor As New MethodBodyVisitor(_semanticModel, Me)
                For Each e As IndexClass(Of CSS.LocalFunctionStatementSyntax) In node.DescendantNodes().OfType(Of CSS.LocalFunctionStatementSyntax).Where(Function(lf As CSS.LocalFunctionStatementSyntax) Not lf.Ancestors().OfType(Of CSS.LocalFunctionStatementSyntax).Any).WithIndex
                    Dim localFunction As CSS.LocalFunctionStatementSyntax = e.Value
                    Dim replacementStatement As VBS.StatementSyntax = localFunction.Accept(methodBodyVisitor)(0)
                    If e.IsLast And finalLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        finalLeadingTrivia = New SyntaxTriviaList
                    End If
                    If TypeOf replacementStatement IsNot VBS.EmptyStatementSyntax OrElse replacementStatement.ContainsCommentOrDirectiveTrivia OrElse replacementStatement.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        If Not TypeOf localFunction.Parent Is CSS.BlockSyntax OrElse Not localFunction.Parent.Equals(node.Body) Then
                            ' one in a block inside the method is written where it is by the statement that has it, a copy here would declare it twice
                            If localFunction.TypeParameterList IsNot Nothing Then
                                vbStatements.Add(replacementStatement)
                                vbSources.Add(localFunction)
                            End If
                        ElseIf IsDeclaredBeforeFirstUse(localFunction, node) Then
                            ' a lambda can only use the locals declared before it, so it stays where it was written
                            inPlaceLocalFunctions(localFunction) = replacementStatement
                        Else
                            Dim firstUseStatement As CSS.StatementSyntax = Me.StatementToPutLocalFunctionBefore(localFunction, node)
                            If firstUseStatement Is Nothing Then
                                vbStatements.Add(replacementStatement)
                                vbSources.Add(localFunction)
                            Else
                                If Not beforeStatement.ContainsKey(firstUseStatement) Then
                                    beforeStatement(firstUseStatement) = New List(Of VBS.StatementSyntax)
                                    beforeSources(firstUseStatement) = New List(Of CSS.LocalFunctionStatementSyntax)
                                End If
                                beforeStatement(firstUseStatement).Add(replacementStatement)
                                beforeSources(firstUseStatement).Add(localFunction)
                            End If
                        End If
                    End If
                Next

                vbStatements = Me.OrderByDependencies(vbSources, vbStatements)
                Dim body As SyntaxList(Of VBS.StatementSyntax)? = Nothing
                If node.Body IsNot Nothing Then
                    Dim vbStatementCollection As SyntaxList(Of VBS.StatementSyntax)
                    For Each e As IndexClass(Of CSS.StatementSyntax) In node.Body.Statements.WithIndex
                        Dim inPlace As VBS.StatementSyntax = Nothing
                        Dim movedUp As List(Of VBS.StatementSyntax) = Nothing
                        If beforeStatement.TryGetValue(e.Value, movedUp) Then
                            movedUp = Me.OrderByDependencies(beforeSources(e.Value), movedUp)
                            vbStatements.AddRange(movedUp)
                        End If
                        If e.Value.IsKind(CS.SyntaxKind.LocalFunctionStatement) AndAlso inPlaceLocalFunctions.TryGetValue(DirectCast(e.Value, CSS.LocalFunctionStatementSyntax), inPlace) Then
                            vbStatementCollection = Factory.SingletonList(inPlace)
                        ElseIf e.Value.IsKind(CS.SyntaxKind.LocalFunctionStatement) Then
                            vbStatementCollection = ReplaceOneStatementWithMarkedStatements(e.Value, Factory.EmptyStatement, True)
                        Else
                            vbStatementCollection = e.Value.Accept(methodBodyVisitor)
                            vbStatementCollection = ReplaceStatementsWithMarkedStatements(e.Value, vbStatementCollection)
                        End If
                        If e.IsFirst Then
                            If node.Body.OpenBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                vbStatementCollection = vbStatementCollection.Replace(vbStatementCollection(0), vbStatementCollection(0).WithPrependedLeadingTrivia(node.Body.OpenBraceToken.LeadingTrivia.ConvertTriviaList()))
                            End If
                        End If
                        vbStatements.AddRange(ReplaceStatementsWithMarkedStatements(e.Value, vbStatementCollection))
                    Next
                    body = Factory.List(vbStatements)
                ElseIf node.ExpressionBody IsNot Nothing Then
                    If node.ExpressionBody.Expression Is Nothing Then
                        Return PrependStatementWithMarkedStatementTrivia(node, Factory.EmptyStatement.WithConvertedTriviaFrom(node))
                    End If
                    If node.ExpressionBody.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        functionStmtLeadingTrivia = functionStmtLeadingTrivia.AddRange(node.ExpressionBody.GetLeadingTrivia.ConvertTriviaList())
                        body = node.ExpressionBody.GetExpressionBodyStatements(isReturnVoid, Me)
                        If body.HasValue Then
                            body = body.Value.Replace(body.Value(0), body.Value(0).WithoutLeadingTrivia)
                        End If
                    Else
                        body = node.ExpressionBody.GetExpressionBodyStatements(isReturnVoid, Me)
                    End If
                    body = ReplaceStatementsWithMarkedStatements(node, body.Value)
                End If
                If node.Modifiers.Contains(CS.SyntaxKind.ExternKeyword) Then
                    body = Factory.List(Of VBS.StatementSyntax)()
                End If
                Dim modifiers As List(Of SyntaxToken)
                If methodNameToken.ValueText = "Main" AndAlso
                            node.Modifiers.Count = 1 AndAlso
                            node.Modifiers(0).IsKind(CS.SyntaxKind.StaticKeyword) Then
                    If Me.IsModule Then
                        modifiers = PublicModifier.ToList
                    Else
                        modifiers = PublicModifier.ToList
                        modifiers.AddRange(ConvertModifiers(node.Modifiers, Me.IsModule, If(containingType?.IsInterfaceType() = True, TokenContext.Local, TokenContext.Member)).ToList)
                        'modifiers.Remove(PrivateKeyword)
                        Dim index As Integer = modifiers.IndexOf(VB.SyntaxKind.PrivateKeyword)
                        If index > -1 Then
                            modifiers.RemoveAt(index)
                        End If
                    End If
                Else
                    modifiers = ConvertModifiers(node.Modifiers, Me.IsModule, If(containingType?.IsInterfaceType() = True, TokenContext.Local, TokenContext.Member)).ToList
                End If
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) AndAlso (node.Body IsNot Nothing OrElse node.ExpressionBody IsNot Nothing) Then
                    ' only the declaration of a partial method is Partial in VB, its implementation is a plain method
                    modifiers.RemoveAll(Function(t As SyntaxToken) t.IsKind(VB.SyntaxKind.PartialKeyword))
                End If
                If methodBodyVisitor.IsIterator And Not isReturnVoid Then
                    modifiers.Add(IteratorKeyword)
                End If
                ' VB requires Overloads on a method when another method with the same name in the type is Overrides.
                Dim containingTypeDeclaration As CSS.TypeDeclarationSyntax = TryCast(node.Parent, CSS.TypeDeclarationSyntax)
                If containingTypeDeclaration IsNot Nothing AndAlso Not node.Modifiers.Any(CS.SyntaxKind.OverrideKeyword) Then
                    If containingTypeDeclaration.Members.OfType(Of CSS.MethodDeclarationSyntax).Any(
                        Function(m As CSS.MethodDeclarationSyntax) m IsNot node AndAlso
                                                                    m.Identifier.ValueText = node.Identifier.ValueText AndAlso
                                                                    m.Modifiers.Any(CS.SyntaxKind.OverrideKeyword)) Then
                        modifiers.Add(OverloadsKeyword)
                    End If
                End If
                ' A method hides the methods of the base type that have its name in VB, unless it says Overloads, which C# does not do
                If containingTypeDeclaration IsNot Nothing AndAlso Not Me.IsModule AndAlso Not node.Modifiers.Any(CS.SyntaxKind.OverrideKeyword) AndAlso Not node.Modifiers.Any(CS.SyntaxKind.NewKeyword) AndAlso
                   Not modifiers.Any(Function(t As SyntaxToken) t.IsKind(VB.SyntaxKind.OverloadsKeyword, VB.SyntaxKind.ShadowsKeyword)) AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso node.ExplicitInterfaceSpecifier Is Nothing Then
                    Dim declared As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)
                    Dim baseType As INamedTypeSymbol = declared?.ContainingType?.BaseType
                    While baseType IsNot Nothing AndAlso declared IsNot Nothing
                        If baseType.GetMembers().OfType(Of IMethodSymbol).Any(Function(m As IMethodSymbol) m.MethodKind = MethodKind.Ordinary AndAlso m.DeclaredAccessibility <> Accessibility.Private AndAlso String.Equals(m.Name, declared.Name, StringComparison.OrdinalIgnoreCase)) Then
                            ' VB wants Shadows on all the methods of a name when one has it
                            Dim siblingShadows As Boolean = containingTypeDeclaration.Members.OfType(Of CSS.MethodDeclarationSyntax).Any(
                                Function(m As CSS.MethodDeclarationSyntax) m IsNot node AndAlso m.Identifier.ValueText = node.Identifier.ValueText AndAlso m.Modifiers.Any(CS.SyntaxKind.NewKeyword))
                            modifiers.Add(If(siblingShadows, ShadowsKeyword, OverloadsKeyword))
                            Exit While
                        End If
                        baseType = baseType.BaseType
                    End While
                End If
                If node.ParameterList.Parameters.Any AndAlso node.ParameterList.Parameters(0).Modifiers.Any(CS.SyntaxKind.ThisKeyword) Then
                    Dim newLeadingTrivia As SyntaxTriviaList
                    If attributeLists.Any AndAlso attributeLists(0).HasLeadingTrivia Then
                        newLeadingTrivia = newLeadingTrivia.AddRange(attributeLists(0).GetLeadingTrivia)
                        attributeLists(0) = attributeLists(0).WithLeadingTrivia(newLeadingTrivia.Last)
                    End If
                    If attributeLists.Count = 0 AndAlso modifiers.Any Then
                        newLeadingTrivia = newLeadingTrivia.AddRange(modifiers(0).LeadingTrivia)
                        modifiers(0) = modifiers(0).WithLeadingTrivia(SpaceTrivia)
                    End If
                    attributeLists.Insert(0, Factory.AttributeList(Factory.SingletonSeparatedList(ExtensionAttribute)).WithPrependedLeadingTrivia(newLeadingTrivia))
                    If Not DirectCast(node.SyntaxTree, CS.CSharpSyntaxTree).HasUsingDirective(s_compilerServices) Then
                        If Not _allImports.ContainsName(s_compilerServices) Then
                            _allImports.Add(FactoryImportCompilerServices)
                        End If
                    End If
                End If
                If containingType?.IsStatic = True Then
                    Dim tokenList As New List(Of SyntaxToken)
                    Dim newLeadingTrivia As New SyntaxTriviaList
                    For Each e As IndexClass(Of SyntaxToken) In modifiers.WithIndex
                        Dim t As SyntaxToken = e.Value
                        If t.IsKind(VB.SyntaxKind.SharedKeyword) Then
                            If t.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                newLeadingTrivia = newLeadingTrivia.AddRange(t.LeadingTrivia)
                            End If
                        Else
                            tokenList.Add(t)
                        End If
                    Next
                    If tokenList.Count = 0 Then
                        modifiers.Clear()
                        modifiers.Add(EmptyToken.WithLeadingTrivia(newLeadingTrivia))
                    Else
                        If Not EndsWithSimilarTrivia(newLeadingTrivia, modifiers(0).LeadingTrivia) Then
                            newLeadingTrivia = newLeadingTrivia.InsertRange(0, modifiers(0).LeadingTrivia)
                            modifiers(0) = modifiers(0).WithLeadingTrivia(newLeadingTrivia)
                        End If
                    End If
                End If

                If attributeLists.Any Then
                    functionStmtLeadingTrivia = functionStmtLeadingTrivia.AddRange(attributeLists(0).GetLeadingTrivia)
                    attributeLists(0) = attributeLists(0).WithLeadingTrivia(SpaceTrivia)
                End If
                If node.ReturnType IsNot Nothing Then
                    If modifiers.Count = 0 Then
                        functionStmtLeadingTrivia = functionStmtLeadingTrivia.AddRange(node.ReturnType.GetLeadingTrivia.ConvertTriviaList())
                    Else
                        Dim newModifierLeadingTrivia As New SyntaxTriviaList
                        Dim csNodeLeadingTrivia As SyntaxTriviaList = node.ReturnType.GetLeadingTrivia
                        If csNodeLeadingTrivia.Any Then
                            newModifierLeadingTrivia = newModifierLeadingTrivia.AddRange(modifiers(0).LeadingTrivia)
                            newModifierLeadingTrivia = newModifierLeadingTrivia.AddRange(csNodeLeadingTrivia.ConvertTriviaList())

                            If Not newModifierLeadingTrivia.FirstOrDefault.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                newModifierLeadingTrivia = newModifierLeadingTrivia.Insert(0, VbEolTrivia)
                            End If
                            modifiers(0) = modifiers(0).WithLeadingTrivia(newModifierLeadingTrivia)
                        End If
                        If attributeLists.Count = 0 AndAlso modifiers(0).LeadingTrivia.Any Then
                            functionStmtLeadingTrivia = functionStmtLeadingTrivia.AddRange(modifiers(0).LeadingTrivia)
                            modifiers(0) = modifiers(0).WithLeadingTrivia(modifiers(0).LeadingTrivia.Last)
                        End If
                    End If
                End If
                If node.Body Is Nothing Then
                    functionStmtTrailingTrivia = functionStmtTrailingTrivia.AddRange(node.GetTrailingTrivia.ConvertTriviaList())
                Else
                    If node.Body.OpenBraceToken.HasTrailingTrivia Then
                        functionStmtTrailingTrivia = functionStmtTrailingTrivia.AddRange(node.Body.OpenBraceToken.TrailingTrivia.ConvertTriviaList())
                    Else
                        functionStmtTrailingTrivia = functionStmtTrailingTrivia.AddRange(node.GetTrailingTrivia.ConvertTriviaList())
                    End If
                End If

                Dim subOrFunctionStatement As VBS.MethodStatementSyntax
                Dim typeParameterList As VBS.TypeParameterListSyntax = DirectCast(node.TypeParameterList?.Accept(Me), VBS.TypeParameterListSyntax)
                If typeParameterList IsNot Nothing Then
                    typeParameterList = typeParameterList.WithTrailingTrivia(SpaceTrivia)
                End If
                Dim implementsClauseOrNothing As VBS.ImplementsClauseSyntax = If(methodInfo Is Nothing, Nothing, Me.CreateImplementsClauseSyntaxOrNull(methodInfo, methodNameToken))

                If methodNameToken.ToString = "Dispose" AndAlso TypeOf node.Parent Is CSS.ClassDeclarationSyntax Then
                    Dim parentClass As CSS.ClassDeclarationSyntax = DirectCast(node.Parent, CSS.ClassDeclarationSyntax)
                    If parentClass.BaseList IsNot Nothing Then
                        For Each t As CSS.SimpleBaseTypeSyntax In parentClass.BaseList.Types
                            Dim identifierName As CSS.IdentifierNameSyntax = TryCast(t.Type, CSS.IdentifierNameSyntax)
                            If identifierName IsNot Nothing AndAlso identifierName.Identifier.ValueText = "IDisposable" Then
                                Dim interfaceMembers As VBS.QualifiedNameSyntax = Factory.QualifiedName(
                                                                                Factory.IdentifierName("IDisposable"),
                                                                                Factory.IdentifierName("Dispose")
                                                                                )
                                If parameterList Is Nothing OrElse parameterList.Parameters.Any Then
                                    Exit For
                                End If
                                implementsClauseOrNothing = Factory.ImplementsClause(interfaceMembers).WithTrailingTrivia(parameterList.GetTrailingTrivia)
                                parameterList = parameterList.WithTrailingTrivia(SpaceTrivia)
                            End If
                        Next
                    End If
                End If
                Dim endSubOrFunction As VBS.EndBlockStatementSyntax
                Dim blockStatements As SyntaxList(Of VBS.StatementSyntax)

                If isReturnVoid Then
                    If node.Body IsNot Nothing Then
                        endSubOrFunction = FactoryEndBlockStatement(VB.SyntaxKind.EndSubStatement, SubKeyword, node.Body.CloseBraceToken.CollectConvertedTokenTrivia(getLeading:=False, getTrailing:=True))
                    ElseIf node.ExpressionBody IsNot Nothing Then
                        endSubOrFunction = FactoryEndBlockStatement(VB.SyntaxKind.EndSubStatement, SubKeyword, node.ExpressionBody.GetBraces.Item2.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                    Else
                        endSubOrFunction = Factory.EndSubStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SubKeyword)
                    End If

                    If implementsClauseOrNothing IsNot Nothing AndAlso parameterList IsNot Nothing AndAlso parameterList.GetTrailingTrivia.ContainsEolTrivia Then
                        ' The brace on the next line left a line end before Implements, which has to follow on the same line
                        Dim keptTrivia As New SyntaxTriviaList
                        keptTrivia = keptTrivia.Add(SpaceTrivia)
                        keptTrivia = keptTrivia.AddRange(parameterList.GetTrailingTrivia.Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia)))
                        parameterList = parameterList.WithTrailingTrivia(SpaceTrivia)
                        implementsClauseOrNothing = implementsClauseOrNothing.WithTrailingTrivia(keptTrivia)
                    End If
                    Dim handlesClauseOrNothing As VBS.HandlesClauseSyntax = Me.HandlesClauseFor(node)
                    If handlesClauseOrNothing IsNot Nothing AndAlso parameterList IsNot Nothing AndAlso parameterList.GetTrailingTrivia.ContainsEolTrivia Then
                        ' the same for Handles: the brace on the next line left a line end before it
                        Dim keptHandlesTrivia As New SyntaxTriviaList
                        keptHandlesTrivia = keptHandlesTrivia.Add(SpaceTrivia)
                        keptHandlesTrivia = keptHandlesTrivia.AddRange(parameterList.GetTrailingTrivia.Where(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.CommentTrivia)))
                        parameterList = parameterList.WithTrailingTrivia(SpaceTrivia)
                        handlesClauseOrNothing = handlesClauseOrNothing.WithTrailingTrivia(keptHandlesTrivia)
                    End If
                    If typeParameterList IsNot Nothing OrElse parameterList IsNot Nothing Then
                        methodNameToken = methodNameToken.WithTrailingTrivia(SpaceTrivia)
                    End If
                    If attributeLists.Any AndAlso attributeLists.Last.GetTrailingTrivia.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                        If modifiers.Any AndAlso modifiers(0).LeadingTrivia.ContainsEolTrivia Then
                            If modifiers(0).LeadingTrivia(0).IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                modifiers(0) = modifiers(0).WithLeadingTrivia(modifiers(0).LeadingTrivia.RemoveAt(0))
                            End If
                        End If
                    End If
                    Dim methodStmt As VBS.MethodStatementSyntax = Factory.SubStatement(
                                                                        Factory.List(attributeLists),
                                                                        Factory.TokenList(modifiers),
                                                                        methodNameToken,
                                                                        typeParameterList,
                                                                        parameterList,
                                                                        asClause:=Nothing,
                                                                        handlesClause:=handlesClauseOrNothing,
                                                                        implementsClauseOrNothing)
                    subOrFunctionStatement = DirectCast(methodStmt.
                                                    With(functionStmtLeadingTrivia, functionStmtTrailingTrivia).
                                                    WithTrailingEol.
                                                    RestructureAttributesAndModifiers(attributeLists.Any, modifiers.Any), VBS.MethodStatementSyntax)
                    SyncLock _originalRequest.UsedStacks
                        If _originalRequest.UsedStacks.Count > 0 Then
                            _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                        End If
                    End SyncLock
                    subOrFunctionStatement = DirectCast(PrependStatementWithMarkedStatementTrivia(node, subOrFunctionStatement), VBS.MethodStatementSyntax)
                    If body Is Nothing Then
                        If modifiers.Contains(Function(t As SyntaxToken) t.IsKind(VB.SyntaxKind.PartialKeyword)) Then
                            Return Factory.SubBlock(subOrFunctionStatement,
                                                    statements:=Nothing,
                                                    endSubOrFunction.With(functionStmtLeadingTrivia, functionStmtTrailingTrivia).WithPrependedLeadingTrivia(finalLeadingTrivia).RemoveExtraLeadingEol.WithTrailingEol.WithTrailingEol)
                        End If
                        Return subOrFunctionStatement
                    End If
                    blockStatements = Me.CopyByRefParametersUsedInLambdas(subOrFunctionStatement, Me.AdjustUsingIfNeeded(body.Value))
                    Return Factory.SubBlock(subOrFunctionStatement,
                                            blockStatements,
                                            endSubOrFunction.WithPrependedLeadingTrivia(finalLeadingTrivia).RemoveExtraLeadingEol.WithTrailingEol)
                End If
                If node.Body IsNot Nothing Then
                    endSubOrFunction = FactoryEndBlockStatement(VB.SyntaxKind.EndFunctionStatement, FunctionKeyword, node.Body.CloseBraceToken.CollectConvertedTokenTrivia(getLeading:=False, getTrailing:=True)).WithPrependedLeadingTrivia(finalLeadingTrivia)
                Else
                    endSubOrFunction = FactoryEndBlockStatement(VB.SyntaxKind.EndFunctionStatement, FunctionKeyword, New SyntaxTriviaList)
                End If
                Dim type As VBS.TypeSyntax = DirectCast(node.ReturnType.Accept(Me), VBS.TypeSyntax).WithLeadingTrivia(SpaceTrivia)
                ' VB overrides have to repeat the return type of the method they override
                Dim declaredMethod As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IMethodSymbol)
                Dim overriddenReturnType As ITypeSymbol = declaredMethod?.OverriddenMethod?.ReturnType
                If declaredMethod?.OverriddenMethod IsNot Nothing AndAlso declaredMethod.OverriddenMethod.IsGenericMethod AndAlso
                   declaredMethod.OverriddenMethod.TypeParameters.Length = declaredMethod.TypeParameters.Length Then
                    ' the type parameters may be named differently, Accept(Of R) overridden by Accept(Of T)
                    overriddenReturnType = declaredMethod.OverriddenMethod.OriginalDefinition.Construct(declaredMethod.TypeParameters.Cast(Of ITypeSymbol).ToArray).ReturnType
                End If
                If declaredMethod?.OverriddenMethod IsNot Nothing AndAlso Not SymbolEqualityComparer.Default.Equals(declaredMethod.ReturnType, overriddenReturnType) Then
                    type = declaredMethod.OverriddenMethod.ReturnType.ConvertToType.WithLeadingTrivia(SpaceTrivia)
                    functionStmtLeadingTrivia = functionStmtLeadingTrivia.AddRange({Factory.CommentTrivia("' TODO: Visual Basic does not support covariant return types, the return type of the overridden method is used"), VbEolTrivia})
                End If

                If type Is Nothing Then
                    ' Handle ref return
                    type = Factory.ParseTypeName("HandleRef")
                Else
                    If type.ToString = "[Delegate]" Then
                        type = Factory.ParseTypeName("System.Delegate")
                    ElseIf type.ToString = "[Enum]" Then
                        type = Factory.ParseTypeName("System.Enum")
                    ElseIf type.ToString.StartsWith("[", StringComparison.Ordinal) Then
                        Dim typeSplit As String() = type.ToString.Split({"["c, "]"c}, StringSplitOptions.RemoveEmptyEntries)
                        If Not (IsSpecialReservedWord(typeSplit(0)) OrElse
                                VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(typeSplit(0)))) Then
                            type = Factory.ParseTypeName(type.ToString().RemoveBrackets)
                        End If
                    End If
                End If
                If IsRefHandleDeclaration(node) Then
                    ' VB has no ref returns: the method hands out what reads and writes the variable
                    type = Factory.ParseTypeName($"RefCompat(Of {type.WithoutTrivia.ToString})").WithLeadingTrivia(SpaceTrivia)
                End If

                Dim asClause As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(returnAttributes, type.WithLeadingTrivia(SpaceTrivia))
                Dim paramListTrailingTrivia As SyntaxTriviaList = parameterList.GetTrailingTrivia
                parameterList = parameterList.WithTrailingTrivia(SpaceTrivia)
                asClause = asClause.WithTrailingTrivia(paramListTrailingTrivia)

                If typeParameterList IsNot Nothing OrElse parameterList IsNot Nothing Then
                    methodNameToken = methodNameToken.WithTrailingTrivia(SpaceTrivia)
                End If
                If asClause.GetTrailingTrivia.ContainsCommentTrivia Then
                    functionStmtTrailingTrivia = functionStmtTrailingTrivia.InsertRange(0, asClause.GetTrailingTrivia.ToList)
                    asClause = asClause.WithTrailingTrivia(SpaceTrivia)
                End If
                If implementsClauseOrNothing IsNot Nothing AndAlso asClause.GetTrailingTrivia.ContainsEolTrivia Then
                    ' Implements has to follow on the same line as the signature
                    asClause = asClause.WithTrailingTrivia(SpaceTrivia)
                End If
                Dim initialTriviaList As SyntaxTriviaList = If(modifiers.Any, modifiers(0).LeadingTrivia, Nothing)

                Dim movedModifierLeadingTrivia As New SyntaxTriviaList
                If attributeLists.Any AndAlso modifiers.Any AndAlso initialTriviaList.ContainsCommentOrDirectiveTrivia Then
                    Dim fixedModifierLeadingTrivia As SyntaxTriviaList
                    For Each e As IndexClass(Of SyntaxTrivia) In initialTriviaList.WithIndex
                        Dim t As SyntaxTrivia = e.Value
                        Dim nextTrivia As SyntaxTrivia = initialTriviaList.GetForwardTriviaOrDefault(e.Index, lookaheadCount:=1)
                        Select Case t.RawKind
                            Case VB.SyntaxKind.WhitespaceTrivia
                                If nextTrivia.IsComment Then
                                    fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(SpaceTrivia)
                                    fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(LineContinuation)
                                    fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(t)
                                    fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(nextTrivia)
                                    e.MoveNext()
                                Else
                                    fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(t)
                                End If
                            Case VB.SyntaxKind.EndOfLineTrivia
                                fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(t)
                            Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                                fixedModifierLeadingTrivia = fixedModifierLeadingTrivia.Add(t)
                            Case Else
                                If t.IsDirective Then
                                    If attributeLists.Any And node.AttributeLists(0).GetLeadingTrivia.ContainsDirectiveTrivia Then
                                        movedModifierLeadingTrivia = movedModifierLeadingTrivia.Add(t)
                                    End If
                                End If
                        End Select
                    Next
                    modifiers(0) = modifiers(0).WithLeadingTrivia(fixedModifierLeadingTrivia)
                End If
                If attributeLists.Any AndAlso attributeLists.Last.GetTrailingTrivia.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                    If modifiers.Any AndAlso modifiers(0).LeadingTrivia.ContainsEolTrivia Then
                        If modifiers(0).LeadingTrivia(0).IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                            modifiers(0) = modifiers(0).WithLeadingTrivia(modifiers(0).LeadingTrivia.RemoveAt(0))
                        End If
                    End If
                End If
                subOrFunctionStatement = Factory.FunctionStatement(
                                            Factory.List(attributeLists),
                                            Factory.TokenList(modifiers),
                                            methodNameToken,
                                            typeParameterList,
                                            parameterList,
                                            asClause,
                                            handlesClause:=Nothing,
                                            implementsClauseOrNothing).
                                            With(functionStmtLeadingTrivia, functionStmtTrailingTrivia).WithTrailingEol
                If returnAttributes.Any AndAlso
                   (attributeLists.Count = 0 OrElse attributeLists(0).Attributes(0).Name.ToString = "Extension") AndAlso
                   node.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    subOrFunctionStatement = subOrFunctionStatement.WithPrependedLeadingTrivia(node.GetLeadingTrivia.ConvertTriviaList())
                End If
                subOrFunctionStatement = DirectCast(PrependStatementWithMarkedStatementTrivia(node, subOrFunctionStatement), VBS.MethodStatementSyntax)
                If _originalRequest.UsedStacks.Count > 0 Then
                    _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                End If

                If body Is Nothing Then
                    Return subOrFunctionStatement
                End If

                Dim blockValue As List(Of VBS.StatementSyntax) = body.Value.ToList
                If blockValue.Any AndAlso movedModifierLeadingTrivia.Any Then
                    blockValue(0) = blockValue(0).WithPrependedLeadingTrivia(movedModifierLeadingTrivia)
                End If
                blockStatements = Me.CopyByRefParametersUsedInLambdas(subOrFunctionStatement, Me.AdjustUsingIfNeeded(body.Value))
                Return Factory.FunctionBlock(subOrFunctionStatement,
                                             blockStatements,
                                             endSubOrFunction.RemoveExtraLeadingEol.WithTrailingEol)
            End Function

            Public Overrides Function VisitExtensionBlockDeclaration(node As CSS.ExtensionBlockDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Return FlagUnsupportedStatements(node, "extension blocks", commentOutOriginalStatements:=True)
            End Function

            Public Overrides Function VisitOperatorDeclaration(node As CSS.OperatorDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If Not node.CheckedKeyword.IsKind(CS.SyntaxKind.None) Then
                    Return FlagUnsupportedStatements(node, "checked operators", commentOutOriginalStatements:=True)
                End If
                If node.OperatorToken.IsKind(CS.SyntaxKind.ExclamationToken) AndAlso TypeOf node.Parent Is CSS.TypeDeclarationSyntax Then
                    ' ! and ~ are both Not in VB, which allows only one of them
                    Dim sameParameterType As String = node.ParameterList.Parameters.FirstOrDefault()?.Type?.ToString()
                    If DirectCast(node.Parent, CSS.TypeDeclarationSyntax).Members.OfType(Of CSS.OperatorDeclarationSyntax).Any(
                            Function(o As CSS.OperatorDeclarationSyntax) o.OperatorToken.IsKind(CS.SyntaxKind.TildeToken) AndAlso o.ParameterList.Parameters.FirstOrDefault()?.Type?.ToString() = sameParameterType) Then
                        Return FlagUnsupportedStatements(node, "the ! operator next to the ~ operator", commentOutOriginalStatements:=True)
                    End If
                End If
                If node.OperatorToken.Text.EndsWith("=", StringComparison.Ordinal) AndAlso Not {"==", "!=", "<=", ">="}.Contains(node.OperatorToken.Text) Then
                    Return FlagUnsupportedStatements(node, "compound assignment operators", commentOutOriginalStatements:=True)
                End If
                If TypeOf node.Parent Is CSS.InterfaceDeclarationSyntax AndAlso node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso
                   (node.Modifiers.Any(CS.SyntaxKind.AbstractKeyword) OrElse node.Modifiers.Any(CS.SyntaxKind.VirtualKeyword)) Then
                    Return FlagUnsupportedStatements(node, "static abstract and static virtual interface members", commentOutOriginalStatements:=True)
                End If
                Dim returnAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                Dim finalTrailingDirective As New SyntaxTriviaList
                Dim attributeLists As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, finalTrailingDirective)
                Dim body As SyntaxList(Of VBS.StatementSyntax)
                If node.Body IsNot Nothing Then
                    Dim methodBodyVisitor As New MethodBodyVisitor(_semanticModel, Me)
                    body = Factory.List(node.Body.Statements.SelectMany(Function(s As CSS.StatementSyntax) s.Accept(methodBodyVisitor)))
                ElseIf node.ExpressionBody IsNot Nothing Then
                    body = node.ExpressionBody.GetExpressionBodyStatements(False, Me)
                Else
                    Throw UnreachableException
                End If
                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax).WithRestructuredEolTrivia
                Dim modifiers As SyntaxTokenList = Factory.TokenList(ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Member))
                Dim lSyntaxKind As CS.SyntaxKind = CS.CSharpExtensions.Kind(node.OperatorToken)

                If node.ParameterList?.Parameters.FirstOrDefault() Is Nothing Then
                    Throw New NotSupportedException("Operator overloads with no parameters aren't supported")
                End If
                Dim firstParam As CSS.ParameterSyntax = node.ParameterList?.Parameters.FirstOrDefault()
                Dim firstParameterIsString As Boolean = _semanticModel.GetTypeInfo(firstParam.Type).ConvertedType.SpecialType = SpecialType.System_String
                Select Case lSyntaxKind
                    Case CS.SyntaxKind.MinusMinusToken, CS.SyntaxKind.PlusPlusToken
                        ' VB has no ++ or --, the code that used them calls this function instead
                        Dim incrementName As String = If(lSyntaxKind = CS.SyntaxKind.PlusPlusToken, "op_Increment", "op_Decrement")
                        Dim incrementStatement As VBS.MethodStatementSyntax = Factory.FunctionStatement(Factory.List(attributeLists), modifiers, FunctionKeyword.WithTrailingTrivia(SpaceTrivia), Factory.Identifier(incrementName), Nothing, parameterList,
                                                                                                         Factory.SimpleAsClause(returnAttributes, DirectCast(node.ReturnType.Accept(Me), VBS.TypeSyntax)), Nothing, Nothing)
                        Return Factory.FunctionBlock(incrementStatement.WithTrailingEol(), body, Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword).WithTrailingEol()).WithConvertedTriviaFrom(node).WithTrailingEol()
                    Case CS.SyntaxKind.PercentToken
                        Dim stmt As VBS.OperatorStatementSyntax = Factory.OperatorStatement(Factory.List(attributeLists), modifiers, ModKeyword, parameterList, Factory.SimpleAsClause(returnAttributes, DirectCast(node.ReturnType.Accept(Me), VBS.TypeSyntax)))
                        Return Factory.OperatorBlock(stmt.WithTrailingEol(), body).WithConvertedTriviaFrom(node).WithTrailingEol()
                    Case Else
                        Dim operatorToken As SyntaxToken = lSyntaxKind.GetComparisonOperatorToken(firstParameterIsString)
                        Dim stmt As VBS.OperatorStatementSyntax = Factory.OperatorStatement(Factory.List(attributeLists), Factory.TokenList(modifiers), operatorToken, parameterList, Factory.SimpleAsClause(returnAttributes, DirectCast(node.ReturnType.Accept(Me), VBS.TypeSyntax)))
                        If finalTrailingDirective.Any Then
                            stmt = stmt.WithAppendedTrailingTrivia(finalTrailingDirective)
                        End If
                        Return Factory.OperatorBlock(stmt.WithTrailingEol(), body).WithConvertedTriviaFrom(node).WithTrailingEol()
                End Select
            End Function

            Public Overrides Function VisitPropertyDeclaration(node As CSS.PropertyDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim convertedProperty As VB.VisualBasicSyntaxNode = Me.ConvertPropertyDeclaration(node)
                If convertedProperty IsNot Nothing AndAlso Me.IsStructInstanceInitializer(node) AndAlso Not Me.StructInitializersMoveToConstructors(TryCast(node.Parent, CSS.StructDeclarationSyntax)) Then
                    Return convertedProperty.WithPrependedLeadingTrivia(Factory.TriviaList(Factory.CommentTrivia("' TODO: Visual Basic does not allow initializers on structure properties, set the value in a constructor"), VbEolTrivia))
                End If
                Return convertedProperty
            End Function

            Private Function IsAssignableRefProperty(node As CSS.PropertyDeclarationSyntax) As Boolean
                Dim refExpression As CSS.RefExpressionSyntax = TryCast(node.ExpressionBody?.Expression, CSS.RefExpressionSyntax)
                If refExpression IsNot Nothing AndAlso TypeOf node.Type Is CSS.RefTypeSyntax Then
                    ' a ref readonly property, or one of a readonly field, can't be assigned through
                    If DirectCast(node.Type, CSS.RefTypeSyntax).ReadOnlyKeyword.IsKind(CS.SyntaxKind.ReadOnlyKeyword) Then
                        Return False
                    End If
                    Dim target As ISymbol = _semanticModel.GetSymbolInfo(refExpression.Expression).Symbol
                    If TypeOf target Is IFieldSymbol AndAlso DirectCast(target, IFieldSymbol).IsReadOnly Then
                        Return False
                    End If
                End If
                Return refExpression IsNot Nothing AndAlso TypeOf node.Type Is CSS.RefTypeSyntax AndAlso
                       (TypeOf refExpression.Expression Is CSS.IdentifierNameSyntax OrElse TypeOf refExpression.Expression Is CSS.MemberAccessExpressionSyntax OrElse TypeOf refExpression.Expression Is CSS.ElementAccessExpressionSyntax)
            End Function

            ''' <summary>
            ''' VB has no initializers on the fields of a structure, so the initializers are the first statements of the constructors that do not call
            ''' another one (which does it). That needs a constructor of that kind, and a structure that is not a record.
            ''' </summary>
            Private Function StructInitializersMoveToConstructors(node As CSS.StructDeclarationSyntax) As Boolean
                Return node IsNot Nothing AndAlso node.ParameterList Is Nothing AndAlso
                       node.Members.OfType(Of CSS.ConstructorDeclarationSyntax).Any(Function(c As CSS.ConstructorDeclarationSyntax) Me.TakesStructFieldInitializers(c))
            End Function

            Private Shared Function TakesStructFieldInitializers(node As CSS.ConstructorDeclarationSyntax) As Boolean
                Return Not node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso (node.ParameterList.Parameters.Count > 0 OrElse IsParameterlessStructInitializer(node)) AndAlso
                       (node.Initializer Is Nothing OrElse Not node.Initializer.ThisOrBaseKeyword.IsKind(CS.SyntaxKind.ThisKeyword))
            End Function

            ''' <summary>
            ''' Me.Field = value for each field of the structure that is declared with a value.
            ''' </summary>
            Private Function StructFieldInitializerStatements(node As CSS.ConstructorDeclarationSyntax) As List(Of VBS.StatementSyntax)
                Dim statements As New List(Of VBS.StatementSyntax)
                Dim parent As CSS.StructDeclarationSyntax = TryCast(node.Parent, CSS.StructDeclarationSyntax)
                If Not TakesStructFieldInitializers(node) OrElse Not Me.StructInitializersMoveToConstructors(parent) Then
                    Return statements
                End If
                For Each member As CSS.MemberDeclarationSyntax In parent.Members
                    Dim propertyMember As CSS.PropertyDeclarationSyntax = TryCast(member, CSS.PropertyDeclarationSyntax)
                    If propertyMember IsNot Nothing Then
                        If propertyMember.Initializer Is Nothing OrElse propertyMember.Modifiers.Any(CS.SyntaxKind.StaticKeyword) Then
                            Continue For
                        End If
                        Dim targetName As String = If(propertyMember.DescendantNodes().OfType(Of CSS.FieldExpressionSyntax).Any, Me.FieldKeywordBackingName(propertyMember), Me.GenerateSafeVbToken(propertyMember.Identifier, propertyMember, False, True).ValueText)
                        statements.Add(Factory.SimpleAssignmentStatement(Factory.SimpleMemberAccessExpression(MeExpression, Factory.IdentifierName(targetName)),
                                                                       Factory.Token(VB.SyntaxKind.EqualsToken).WithTrailingTrivia(SpaceTrivia).WithLeadingTrivia(SpaceTrivia),
                                                                       DirectCast(propertyMember.Initializer.Value.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia).WithTrailingEol)
                        Continue For
                    End If
                    Dim field As CSS.FieldDeclarationSyntax = TryCast(member, CSS.FieldDeclarationSyntax)
                    If field Is Nothing Then
                        Continue For
                    End If
                    If field.Modifiers.Any(CS.SyntaxKind.StaticKeyword) OrElse field.Modifiers.Any(CS.SyntaxKind.ConstKeyword) OrElse
                       Not field.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) v.Initializer IsNot Nothing) Then
                        Continue For
                    End If
                    For Each declarator As VBS.VariableDeclaratorSyntax In field.Declaration.RemodelVariableDeclaration(Me, _semanticModel, isFieldDeclaration:=True, New SyntaxTriviaList)
                        If declarator.Initializer Is Nothing Then
                            Continue For
                        End If
                        For Each name As VBS.ModifiedIdentifierSyntax In declarator.Names
                            statements.Add(Factory.SimpleAssignmentStatement(Factory.SimpleMemberAccessExpression(MeExpression, Factory.IdentifierName(name.Identifier.WithoutTrivia)),
                                                                           Factory.Token(VB.SyntaxKind.EqualsToken).WithTrailingTrivia(SpaceTrivia).WithLeadingTrivia(SpaceTrivia),
                                                                           declarator.Initializer.Value.WithoutTrivia).WithTrailingEol)
                        Next
                    Next
                Next
                Return statements
            End Function

            Private Function IsStructInstanceInitializer(node As CSS.PropertyDeclarationSyntax) As Boolean
                Return node.Initializer IsNot Nothing AndAlso Not node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not Me.PropertyInitializerUsesPrimaryConstructorParameter(node) AndAlso
                       (TypeOf node.Parent Is CSS.StructDeclarationSyntax OrElse node.Parent.IsKind(CS.SyntaxKind.RecordStructDeclaration))
            End Function

            Private Function ConvertPropertyDeclaration(node As CSS.PropertyDeclarationSyntax) As VB.VisualBasicSyntaxNode
                If node.Modifiers.Any(CS.SyntaxKind.PartialKeyword) Then
                    Return FlagUnsupportedStatements(node, "partial properties", commentOutOriginalStatements:=True)
                End If
                If TypeOf node.Parent Is CSS.InterfaceDeclarationSyntax AndAlso node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso
                   (node.Modifiers.Any(CS.SyntaxKind.AbstractKeyword) OrElse node.Modifiers.Any(CS.SyntaxKind.VirtualKeyword)) Then
                    Return FlagUnsupportedStatements(node, "static abstract and static virtual interface members", commentOutOriginalStatements:=True)
                End If
                If TypeOf node.Parent Is CSS.InterfaceDeclarationSyntax AndAlso node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not _convertingInterfaceStatics Then
                    Return FlagUnsupportedStatements(node, "static interface members", commentOutOriginalStatements:=True)
                End If
                Dim backingFieldName As String = Nothing
                If node.DescendantNodes().OfType(Of CSS.FieldExpressionSyntax).Any Then
                    If node.ExplicitInterfaceSpecifier IsNot Nothing OrElse TypeOf node.Parent Is CSS.InterfaceDeclarationSyntax Then
                        Return FlagUnsupportedStatements(node, "the field keyword in a property accessor", commentOutOriginalStatements:=True)
                    End If
                    backingFieldName = Me.FieldKeywordBackingName(node)
                    _fieldKeywordNames.Push(backingFieldName)
                End If
                Dim savedNeedEndUsingCount As Integer = _neededEndUsingCount
                Try

                    _neededEndUsingCount = 0
                    Dim csAccessors As New List(Of CSS.AccessorDeclarationSyntax)
                    If node.AccessorList IsNot Nothing Then
                        csAccessors.AddRange(node.AccessorList.Accessors)
                    End If
                    Dim implementsClauseOrNothing As VBS.ImplementsClauseSyntax
                    Dim identifierValueText As String = node.Identifier.ValueText
                    Dim simpleName As VBS.IdentifierNameSyntax = Factory.IdentifierName(identifierValueText)

                    Dim typeNode As VBS.TypeSyntax = DirectCast(node.Type.Accept(Me), VBS.TypeSyntax)
                    If typeNode.ToString.Equals("dynamic", StringComparison.OrdinalIgnoreCase) Then
                        typeNode = Factory.PredefinedType(ObjectKeyword).WithTriviaFrom(typeNode)
                    End If
                    Dim closingNodeBraces As SyntaxToken = node.GetBraces.Item2
                    Dim endPropertyStatement As VBS.EndBlockStatementSyntax = FactoryEndBlockStatement(VB.SyntaxKind.EndPropertyStatement, PropertyKeyword, closingNodeBraces.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))

                    Dim typeLeadingTrivia As New SyntaxTriviaList
                    typeLeadingTrivia = typeLeadingTrivia.AddRange(node.Type.GetLeadingTrivia.ConvertTriviaList())
                    If EndsWithSimilarTrivia(typeLeadingTrivia, Factory.TriviaList(node.GetLeadingTrivia.ConvertTriviaList())) Then
                        typeLeadingTrivia = New SyntaxTriviaList
                    End If
                    Dim idString As String = ""
                    Dim interfaceMembers As SeparatedSyntaxList(Of VBS.QualifiedNameSyntax)
                    If node.ExplicitInterfaceSpecifier IsNot Nothing Then
                        node.ExplicitInterfaceSpecifier.Accept(Me).TypeSwitch(
                        Sub(explicitInterfaceIdentifier As VBS.QualifiedNameSyntax)
                            idString = explicitInterfaceIdentifier.Right.ToString
                            Dim openParenIndex As Integer = idString.IndexOf("(", StringComparison.Ordinal)
                            If openParenIndex > 0 Then
                                idString = idString.Substring(startIndex:=0, openParenIndex)
                            End If
                            interfaceMembers = interfaceMembers.Add(Factory.QualifiedName(explicitInterfaceIdentifier, simpleName))
                        End Sub,
                        Sub(genericName As VBS.GenericNameSyntax)
                            idString = genericName.Identifier.ToString
                            interfaceMembers = interfaceMembers.Add(Factory.QualifiedName(genericName, simpleName))
                        End Sub,
                        Sub(identifierName As VBS.IdentifierNameSyntax)
                            idString = identifierName.Identifier.ToString
                            interfaceMembers = interfaceMembers.Add(Factory.QualifiedName(identifierName, simpleName))
                        End Sub,
                        Sub(__ As SyntaxNode)
                            Throw New NotImplementedException($"{__.GetType().FullName} not implemented!")
                        End Sub)
                    End If

                    Dim propertyNameToken As SyntaxToken
                    Dim propertyStatement As VBS.PropertyStatementSyntax
                    If node.ExplicitInterfaceSpecifier Is Nothing Then
                        propertyNameToken = Me.GenerateSafeVbToken(node.Identifier, node, False, True)
                        Dim propertySymbol As IPropertySymbol = CType(_semanticModel.GetDeclaredSymbol(node), IPropertySymbol)
                        implementsClauseOrNothing = If(propertySymbol Is Nothing, Nothing, Me.CreateImplementsClauseSyntaxOrNull(propertySymbol, propertyNameToken))
                    Else
                        propertyNameToken = Factory.Identifier($"{idString.Replace("[", "").Replace("]", "")}_{identifierValueText}")
                        implementsClauseOrNothing = Factory.ImplementsClause(interfaceMembers)
                    End If
                    propertyNameToken = propertyNameToken.WithTrailingTrivia(SpaceTrivia)
                    Dim returnAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                    Dim finalTrailingDirective As New SyntaxTriviaList
                    Dim attributes As List(Of VBS.AttributeListSyntax) = Me.ConvertAndSplitAttributes(node.AttributeLists, returnAttributes, finalTrailingDirective)
                    If finalTrailingDirective.Any Then
                        Stop
                    End If
                    Dim isIterator As Boolean = False
                    Dim accessors As New List(Of VBS.AccessorBlockSyntax)
                    Dim expressionOverrideHasSet As Boolean = False
                    Dim statements As SyntaxList(Of VBS.StatementSyntax)
                    Dim csModifiers As SyntaxTokenList = node.Modifiers
                    Dim asClause As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(returnAttributes, typeNode.WithoutTrivia)
                    Dim context As TokenContext = TokenContext.Property
                    Dim localIsModule As Boolean = Me.IsModule OrElse node.Parent.IsKind(CS.SyntaxKind.CompilationUnit)
                    Dim tableFieldName As String = Nothing
                    Dim tableValue As VBS.ExpressionSyntax = Nothing
                    Dim tableType As VBS.TypeSyntax = Nothing
                    If node.ExpressionBody IsNot Nothing Then
                        Dim exprSyntaxNode As VB.VisualBasicSyntaxNode = node.ExpressionBody.Expression.Accept(Me).WithConvertedLeadingTriviaFrom(node.ExpressionBody.Expression)
                        If Me.IsConstantTable(node) Then
                            ' a table of constants is one array of the type, not a new one on every read
                            tableFieldName = Me.FieldKeywordBackingName(node)
                            tableValue = DirectCast(exprSyntaxNode, VBS.ExpressionSyntax).WithoutTrivia
                            tableType = _semanticModel.GetTypeInfo(node.ExpressionBody.Expression).Type.ConvertToType.WithoutTrivia
                            exprSyntaxNode = Factory.IdentifierName(tableFieldName).WithConvertedTriviaFrom(node.ExpressionBody.Expression)
                        End If
                        Dim statementList As New List(Of VBS.StatementSyntax)
                        Select Case True
                            Case TypeOf exprSyntaxNode Is VBS.ThrowStatementSyntax
                                statements = Factory.SingletonList(Of VBS.StatementSyntax)(DirectCast(exprSyntaxNode, VBS.ThrowStatementSyntax).WithConvertedTriviaFrom(node.ExpressionBody))
                            Case TypeOf exprSyntaxNode Is VBS.SingleLineIfStatementSyntax
                                Dim ifStatement As VBS.SingleLineIfStatementSyntax = DirectCast(exprSyntaxNode, VBS.SingleLineIfStatementSyntax).WithTrailingEol
                                Dim retStmt As VBS.ReturnStatementSyntax = Factory.ReturnStatement(DirectCast(ifStatement.Condition, VBS.BinaryExpressionSyntax).Left).
                                                WithLeadingTrivia(ifStatement.Condition.GetLeadingTrivia)
                                retStmt = retStmt.RelocateDirectivesInLeadingTrivia
                                statementList.AddRange({ifStatement,
                                                    retStmt
                                                   })
                                statements = ReplaceStatementsWithMarkedStatements(node, statementList)
                            Case TypeOf exprSyntaxNode Is VBS.AssignmentStatementSyntax
                                Dim assignmentStmt As VBS.AssignmentStatementSyntax = DirectCast(exprSyntaxNode, VBS.AssignmentStatementSyntax).WithTrailingEol
                                Dim retStmt As VBS.ReturnStatementSyntax = Factory.ReturnStatement(assignmentStmt.Left.WithoutLeadingTrivia).
                                                WithLeadingTrivia(assignmentStmt.GetLeadingTrivia)
                                retStmt = retStmt.RelocateDirectivesInLeadingTrivia
                                statementList.AddRange({assignmentStmt,
                                                    retStmt
                                                   })
                                statements = ReplaceStatementsWithMarkedStatements(node, statementList)
                            Case TypeOf exprSyntaxNode Is VBS.ExpressionSyntax
                                Dim returnedExpr As VBS.ExpressionSyntax = DirectCast(exprSyntaxNode, VBS.ExpressionSyntax)
                                If returnedExpr Is Nothing Then
                                    ' ref expression
                                    Dim refExpr As CSS.ExpressionSyntax = node.ExpressionBody.Expression
                                    If refExpr Is Nothing Then
                                        Stop
                                    Else
                                        returnedExpr = DirectCast(DirectCast(refExpr, CSS.RefExpressionSyntax).Expression.Accept(Me), VBS.ExpressionSyntax)
                                    End If
                                Else
                                    returnedExpr = returnedExpr.WithConvertedTriviaFrom(node.ExpressionBody)
                                End If

                                Dim retStmt As VBS.ReturnStatementSyntax = Factory.ReturnStatement(returnedExpr.WithLeadingTrivia(SpaceTrivia)).
                                                WithLeadingTrivia(returnedExpr.GetLeadingTrivia)
                                retStmt = retStmt.RelocateDirectivesInLeadingTrivia
                                statements = ReplaceOneStatementWithMarkedStatements(node.ExpressionBody, retStmt)
                            Case Else
                                Throw UnreachableException
                        End Select
                        statements = Me.AdjustUsingIfNeeded(statements)
                        accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.GetAccessorBlock,
                                                        Factory.GetAccessorStatement.WithTrailingEol,
                                                        statements,
                                                        Factory.EndGetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), GetKeyword)))
                        ' an expression bodied override of a property that can be set still needs the Set VB asks for
                        If node.Modifiers.Any(CS.SyntaxKind.OverrideKeyword) AndAlso Not IsAssignableRefProperty(node) Then
                            Dim overridden As IPropertySymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IPropertySymbol)?.OverriddenProperty
                            If overridden IsNot Nothing AndAlso overridden.SetMethod IsNot Nothing AndAlso overridden.SetMethod.DeclaredAccessibility <> Accessibility.Private Then
                                Dim valueParameter As VBS.ParameterSyntax = Factory.Parameter(Factory.ModifiedIdentifier("value")).WithAsClause(Factory.SimpleAsClause(DirectCast(node.Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia.WithLeadingTrivia(SpaceTrivia)))
                                accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.SetAccessorBlock,
                                                                    Factory.SetAccessorStatement(Factory.List(Of VBS.AttributeListSyntax)(), Factory.TokenList(), Factory.ParameterList(Factory.SingletonSeparatedList(valueParameter))).WithTrailingEol,
                                                                    Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(Factory.ParseExpression($"MyBase.{propertyNameToken.ValueText}"), Factory.IdentifierName("value")).WithTrailingEol),
                                                                    Factory.EndSetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SetKeyword)))
                                expressionOverrideHasSet = True
                            End If
                        End If
                        ' ref int First => ref _first can be assigned through, so the VB property also gets a Set
                        If IsAssignableRefProperty(node) Then
                            Dim refTarget As VBS.ExpressionSyntax = DirectCast(DirectCast(node.ExpressionBody.Expression, CSS.RefExpressionSyntax).Expression.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia
                            Dim valueType As VBS.TypeSyntax = DirectCast(DirectCast(node.Type, CSS.RefTypeSyntax).Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia
                            Dim valueParameter As VBS.ParameterSyntax = Factory.Parameter(Factory.ModifiedIdentifier("value")).WithAsClause(Factory.SimpleAsClause(valueType.WithLeadingTrivia(SpaceTrivia)))
                            accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.SetAccessorBlock,
                                                                Factory.SetAccessorStatement(Factory.List(Of VBS.AttributeListSyntax)(), Factory.TokenList(), Factory.ParameterList(Factory.SingletonSeparatedList(valueParameter))).WithTrailingEol,
                                                                Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(refTarget, Factory.IdentifierName("value")).WithTrailingEol),
                                                                Factory.EndSetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SetKeyword)))
                        End If
                    Else
                        If node.AccessorList IsNot Nothing Then
                            If (Not node.Modifiers.Contains(CS.SyntaxKind.AbstractKeyword)) AndAlso csAccessors.Count = 2 AndAlso
                            csAccessors(0).Body Is Nothing AndAlso csAccessors(0).ExpressionBody Is Nothing AndAlso
                            csAccessors(1).Body Is Nothing AndAlso csAccessors(1).ExpressionBody Is Nothing Then
                                Dim getModifiers As List(Of SyntaxToken) = ConvertModifiers(RemoveReadOnly(csAccessors(0).Modifiers), localIsModule, context).ToList
                                Dim setModifiers As List(Of SyntaxToken) = ConvertModifiers(RemoveReadOnly(csAccessors(1).Modifiers), localIsModule, context).ToList
                                Dim propertyStatementLeadingTrivia As New SyntaxTriviaList
                                Dim getModifierStr As String = If(getModifiers.Any, getModifiers(0).ValueText, "")
                                Dim setModifierStr As String = If(setModifiers.Any, setModifiers(0).ValueText, "")
                                If getModifierStr <> setModifierStr Then
                                    ' Handle
                                    ' public string BuyerId { get; protected set; }
                                    ' Dim _buyerId As String
                                    If getModifiers.Any AndAlso getModifiers(0).LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                        propertyStatementLeadingTrivia = propertyStatementLeadingTrivia.AddRange(getModifiers(0).LeadingTrivia)
                                        getModifiers(0) = getModifiers(0).WithoutTrivia
                                    End If
                                    If setModifiers.Any AndAlso setModifiers?(0).LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                        propertyStatementLeadingTrivia = propertyStatementLeadingTrivia.AddRange(setModifiers(0).LeadingTrivia)
                                        setModifiers(0) = setModifiers(0).WithoutTrivia
                                    End If
                                    Dim newVariableToken As SyntaxToken = Factory.Identifier($"_{Char.ToLower(identifierValueText.Chars(0), Globalization.CultureInfo.InvariantCulture)}{identifierValueText.Substring(1)}")
                                    Dim newModifiedIdentifier As VBS.ModifiedIdentifierSyntax = Factory.ModifiedIdentifier(newVariableToken)
                                    Dim declarators As SeparatedSyntaxList(Of VBS.VariableDeclaratorSyntax) =
                                                        Factory.SingletonSeparatedList(
                                                            Factory.VariableDeclarator(
                                                                Factory.SingletonSeparatedList(newModifiedIdentifier),
                                                                asClause,
                                                                initializer:=Nothing)
                                                        )
                                    Dim dimStatement As VBS.StatementSyntax = Factory.LocalDeclarationStatement(If(node.Modifiers.Contains(CS.SyntaxKind.StaticKeyword) AndAlso Not localIsModule, Factory.TokenList(PrivateKeyword.WithTrailingTrivia(SpaceTrivia), SharedKeyword.WithTrailingTrivia(SpaceTrivia)), Factory.TokenList(PrivateKeyword.WithTrailingTrivia(SpaceTrivia))), declarators).WithConvertedLeadingTriviaFrom(node).WithTrailingEol
                                    Dim stmtWithIssues As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                                    stmtWithIssues.AddMarker(dimStatement, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                                    Dim stmt As VBS.AccessorStatementSyntax = Factory.GetAccessorStatement(Nothing, Factory.TokenList(getModifiers), parameterList:=Nothing)
                                    Dim body As SyntaxList(Of VBS.StatementSyntax) = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ReturnStatement(Factory.IdentifierName(newVariableToken)).WithTrailingEol)
                                    accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.GetAccessorBlock, stmt.WithTrailingEol, body, Factory.EndGetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), GetKeyword).WithTrailingEol))

                                    stmt = Factory.SetAccessorStatement(Nothing,
                                                                    Factory.TokenList(setModifiers),
                                                                    Factory.ParameterList(Factory.SingletonSeparatedList(Factory.Parameter(ValueModifiedIdentifier).WithAsClause(asClause))))
                                    Dim valueExpression As VBS.ExpressionSyntax = Factory.ParseExpression(newVariableToken.ValueText)
                                    body = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(valueExpression, Factory.IdentifierName(ValueModifiedIdentifier.Identifier)).WithTrailingEol)
                                    accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.SetAccessorBlock, stmt.WithTrailingEol, body, Factory.EndSetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SetKeyword).WithTrailingEol))

                                    propertyStatement = Factory.PropertyStatement(Factory.List(attributes),
                                                                              Factory.TokenList(ConvertModifiers(csModifiers, localIsModule, context)),
                                                                              propertyNameToken,
                                                                              parameterList:=Nothing,
                                                                              asClause,
                                                                              initializer:=Nothing,
                                                                              implementsClause:=implementsClauseOrNothing)
                                    Return Factory.PropertyBlock(propertyStatement.WithPrependedLeadingTrivia(propertyStatementLeadingTrivia).WithTrailingEol,
                                                             Factory.List(accessors),
                                                             endPropertyStatement.WithConvertedTrailingTriviaFrom(node)).
                                        RestructureAttributesAndModifiers(attributes.Any, hasModifiers:=True)

                                End If

                            End If
                            For Each a As CSS.AccessorDeclarationSyntax In csAccessors
                                Dim foundIterator As Boolean
                                accessors.Add(Me.ConvertAccessor(a, localIsModule, foundIterator))
                                isIterator = isIterator Or foundIterator
                            Next
                        End If
                    End If

                    Dim isWriteOnly As Boolean = False
                    ' C# can override only one accessor of a property, in VB an override has the accessors the property it overrides has
                    Dim overriddenProperty As IPropertySymbol = If(node.Modifiers.Any(CS.SyntaxKind.OverrideKeyword), TryCast(_semanticModel.GetDeclaredSymbol(node), IPropertySymbol)?.OverriddenProperty, Nothing)
                    If node.AccessorList IsNot Nothing AndAlso csAccessors.Count = 1 Then
                        Select Case csAccessors(0).Keyword.RawKind
                            Case CS.SyntaxKind.GetKeyword
                                If overriddenProperty IsNot Nothing AndAlso overriddenProperty.SetMethod IsNot Nothing AndAlso overriddenProperty.SetMethod.DeclaredAccessibility <> Accessibility.Private Then
                                    Dim valueType As VBS.TypeSyntax = typeNode.WithoutTrivia
                                    Dim valueParameter As VBS.ParameterSyntax = Factory.Parameter(Factory.ModifiedIdentifier("value")).WithAsClause(Factory.SimpleAsClause(valueType.WithLeadingTrivia(SpaceTrivia)))
                                    accessors.Add(Factory.AccessorBlock(VB.SyntaxKind.SetAccessorBlock,
                                                                        Factory.SetAccessorStatement(Factory.List(Of VBS.AttributeListSyntax)(), Factory.TokenList(), Factory.ParameterList(Factory.SingletonSeparatedList(valueParameter))).WithTrailingEol,
                                                                        Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(Factory.ParseExpression($"MyBase.{propertyNameToken.ValueText}"), Factory.IdentifierName("value")).WithTrailingEol),
                                                                        Factory.EndSetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), SetKeyword)))
                                ElseIf Not csModifiers.Any(CS.SyntaxKind.ReadOnlyKeyword) Then
                                    csModifiers = csModifiers.Add(s_csReadOnlyKeyword)
                                End If
                            Case CS.SyntaxKind.SetKeyword
                                If overriddenProperty IsNot Nothing AndAlso overriddenProperty.GetMethod IsNot Nothing AndAlso overriddenProperty.GetMethod.DeclaredAccessibility <> Accessibility.Private Then
                                    accessors.Insert(0, Factory.AccessorBlock(VB.SyntaxKind.GetAccessorBlock,
                                                                              Factory.GetAccessorStatement.WithTrailingEol,
                                                                              Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ReturnStatement(Factory.ParseExpression($"MyBase.{propertyNameToken.ValueText}")).WithTrailingEol),
                                                                              Factory.EndGetStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), GetKeyword)))
                                Else
                                    isWriteOnly = True
                                End If
                            Case Else
                                _reportException?.Invoke(UnreachableException)
                        End Select

                    End If
                    ' TODO find better way to find out if we are in interface
                    If node.IsParentKind(CS.SyntaxKind.InterfaceDeclaration) AndAlso Not _convertingInterfaceStatics Then
                        context = TokenContext.InterfaceOrModule
                    End If
                    Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(csModifiers, localIsModule, context).ToList
                    If isIterator Then
                        modifiers.Add(IteratorKeyword)
                    End If
                    If isWriteOnly Then
                        modifiers.Add(WriteOnlyKeyword)
                    End If

                    If node.AccessorList Is Nothing AndAlso Not IsAssignableRefProperty(node) AndAlso Not expressionOverrideHasSet AndAlso Not modifiers.Any(Function(m As SyntaxToken) m.IsKind(VB.SyntaxKind.ReadOnlyKeyword)) Then
                        modifiers.Add(ReadOnlyKeyword)
                    End If

                    ' An initializer that uses a primary constructor parameter is moved into the constructor
                    Dim initializer As VBS.EqualsValueSyntax = If(node.Initializer Is Nothing OrElse backingFieldName IsNot Nothing OrElse Me.PropertyInitializerUsesPrimaryConstructorParameter(node) OrElse Me.IsStructInstanceInitializer(node), Nothing, Factory.EqualsValue(DirectCast(node.Initializer.Value.Accept(Me), VBS.ExpressionSyntax)))
                    Dim keyword As SyntaxToken

                    If modifiers.Count = 0 Then
                        keyword = PropertyKeyword.WithLeadingTrivia(typeLeadingTrivia)
                        typeLeadingTrivia = New SyntaxTriviaList
                    Else
                        keyword = PropertyKeyword
                        If typeLeadingTrivia.Any Then
                            typeLeadingTrivia = typeLeadingTrivia.Insert(0, VbEolTrivia)
                        End If
                    End If
                    Dim prependedTrivia As SyntaxTriviaList = node.DedupLeadingTrivia(keyword, attributes, modifiers)
                    If attributes.Any AndAlso modifiers.Any AndAlso modifiers(0).LeadingTrivia.ContainsCommentTrivia Then
                        Dim attributeTrailingTrivia As SyntaxTriviaList = attributes.Last.GetTrailingTrivia
                        If attributeTrailingTrivia.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                            If attributeTrailingTrivia.Count = 1 Then
                                attributeTrailingTrivia = attributeTrailingTrivia.InsertRange(0, SpaceLineContinue)
                            ElseIf attributeTrailingTrivia(attributeTrailingTrivia.Count - 2).IsKind(VB.SyntaxKind.WhitespaceTrivia) Then
                                attributeTrailingTrivia = attributeTrailingTrivia.InsertRange(attributeTrailingTrivia.Count - 2, SpaceLineContinue)
                            Else
                                attributeTrailingTrivia = attributeTrailingTrivia.InsertRange(0, SpaceLineContinue)
                            End If
                        Else
                            Stop
                        End If
                        modifiers(0) = modifiers(0).AdjustTokenLeadingTrivia()
                        attributes(attributes.Count - 1) = attributes.Last.WithTrailingTrivia(attributeTrailingTrivia)
                    End If
                    propertyStatement = Factory.PropertyStatement(Factory.List(attributes),
                                                                Factory.TokenList(modifiers),
                                                                keyword,
                                                                propertyNameToken.WithTrailingTrivia(SpaceTrivia),
                                                                parameterList:=Nothing,
                                                                asClause,
                                                                If(implementsClauseOrNothing Is Nothing OrElse initializer Is Nothing, initializer.WithTrailingEol, initializer.WithTrailingTrivia(SpaceTrivia)),
                                                                implementsClauseOrNothing
                                                                ).WithPrependedLeadingTrivia(prependedTrivia).WithTrailingEol
                    If Not node.IsParentKind(CS.SyntaxKind.InterfaceDeclaration) AndAlso Not csModifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.PublicKeyword, CS.SyntaxKind.PrivateKeyword, CS.SyntaxKind.ProtectedKeyword, CS.SyntaxKind.InternalKeyword)) Then
                        propertyStatement = propertyStatement.WithAdditionalAnnotations(NestedTypeAccessRewriter.PrivateByDefault)
                    End If
                    Dim stmtList As SyntaxList(Of VBS.StatementSyntax) = ReplaceOneStatementWithMarkedStatements(node, propertyStatement)
                    If backingFieldName IsNot Nothing Then
                        ' the field keyword is a private field of the type, which has the value the property is declared with
                        Dim backingValue As VBS.EqualsValueSyntax = If(node.Initializer Is Nothing OrElse Me.IsStructInstanceInitializer(node), Nothing, Factory.EqualsValue(DirectCast(node.Initializer.Value.Accept(Me), VBS.ExpressionSyntax)).WithLeadingTrivia(SpaceTrivia))
                        Dim backingDeclarators As SeparatedSyntaxList(Of VBS.VariableDeclaratorSyntax) = Factory.SingletonSeparatedList(
                            Factory.VariableDeclarator(Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(backingFieldName)), asClause.WithLeadingTrivia(SpaceTrivia), backingValue))
                        Dim backingModifiers As SyntaxTokenList = If(node.Modifiers.Contains(CS.SyntaxKind.StaticKeyword) AndAlso Not localIsModule,
                                                                     Factory.TokenList(PrivateKeyword.WithTrailingTrivia(SpaceTrivia), SharedKeyword.WithTrailingTrivia(SpaceTrivia)),
                                                                     Factory.TokenList(PrivateKeyword.WithTrailingTrivia(SpaceTrivia)))
                        GetStatementWithIssues(node).AddMarker(Factory.LocalDeclarationStatement(backingModifiers, backingDeclarators).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                    End If
                    If tableFieldName IsNot Nothing Then
                        Dim tableDeclarators As SeparatedSyntaxList(Of VBS.VariableDeclaratorSyntax) = Factory.SingletonSeparatedList(
                            Factory.VariableDeclarator(Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(tableFieldName)),
                                                       Factory.SimpleAsClause(tableType.WithLeadingTrivia(SpaceTrivia)),
                                                       Factory.EqualsValue(tableValue.WithLeadingTrivia(SpaceTrivia)).WithLeadingTrivia(SpaceTrivia)))
                        Dim tableModifiers As SyntaxTokenList = If(localIsModule,
                                                                   Factory.TokenList(PrivateKeyword.WithTrailingTrivia(SpaceTrivia), ReadOnlyKeyword.WithTrailingTrivia(SpaceTrivia)),
                                                                   Factory.TokenList(PrivateKeyword.WithTrailingTrivia(SpaceTrivia), SharedKeyword.WithTrailingTrivia(SpaceTrivia), ReadOnlyKeyword.WithTrailingTrivia(SpaceTrivia)))
                        GetStatementWithIssues(node.ExpressionBody).AddMarker(Factory.LocalDeclarationStatement(tableModifiers, tableDeclarators).WithTrailingEol, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                    End If
                    Dim addedLeadingTrivia As New SyntaxTriviaList
                    Select Case stmtList.Count
                        Case 1
                            If TypeOf stmtList(0) Is VBS.EmptyStatementSyntax Then
                                addedLeadingTrivia = addedLeadingTrivia.AddRange(stmtList(0).GetLeadingTrivia)
                            End If
                        Case 2
                            addedLeadingTrivia = addedLeadingTrivia.AddRange(stmtList(0).GetLeadingTrivia)
                    End Select
                    If node.AccessorList IsNot Nothing Then
                        Dim bodyOrExpressionBodyIsNothing As Boolean = True
                        For Each a As CSS.AccessorDeclarationSyntax In csAccessors
                            If a.Body IsNot Nothing OrElse a.ExpressionBody IsNot Nothing Then
                                bodyOrExpressionBodyIsNothing = False
                                Exit For
                            End If
                        Next
                        If bodyOrExpressionBodyIsNothing Then
                            If addedLeadingTrivia.Any Then
                                Return propertyStatement.WithLeadingTrivia(addedLeadingTrivia).WithConvertedTrailingTriviaFrom(node).WithTrailingEol
                            End If
                            Return propertyStatement.WithConvertedTriviaFrom(node).WithTrailingEol
                        End If
                    End If
                    If addedLeadingTrivia.Any Then
                        Return Factory.PropertyBlock(propertyStatement.WithLeadingTrivia(addedLeadingTrivia).WithTrailingEol, Factory.List(accessors))
                    End If

                    Dim accessorOpenBraceTrivia As SyntaxTriviaList = node.AccessorList.GetBraces.Item1.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)
                    Dim accessorClosingBraceTrivia As SyntaxTriviaList = node.AccessorList.GetBraces.Item2.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)

                    endPropertyStatement = Factory.EndPropertyStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), PropertyKeyword).
                                WithConvertedTriviaFrom(closingNodeBraces).
                                WithPrependedLeadingTrivia(accessorClosingBraceTrivia).WithTrailingEol
                    accessors(0) = accessors(0).WithPrependedLeadingTrivia(accessorOpenBraceTrivia).WithTrailingEol
                    Return Factory.PropertyBlock(propertyStatement.WithTrailingEol,
                                               Factory.List(accessors),
                                               endPropertyStatement.WithTrailingEol).
                                        WithAppendedTrailingTrivia(typeLeadingTrivia).
                                        RestructureAttributesAndModifiers(attributes.Any, modifiers.Any).NormalizeWhitespaceEx(useDefaultCasing:=True).WithTrailingEol.WithDirectivesOnLinesOfTheirOwn
                Finally
                    _neededEndUsingCount = savedNeedEndUsingCount
                    If backingFieldName IsNot Nothing Then
                        _fieldKeywordNames.Pop()
                    End If
                End Try
            End Function

            ''' <summary>
            ''' A static property of a span type that is an array of literals, which is read-only data that is the same on every read.
            ''' </summary>
            Private Function IsConstantTable(node As CSS.PropertyDeclarationSyntax) As Boolean
                If Not node.Modifiers.Any(CS.SyntaxKind.StaticKeyword) OrElse node.ExpressionBody Is Nothing OrElse node.AccessorList IsNot Nothing Then
                    Return False
                End If
                If Not (TypeOf node.Type Is CSS.GenericNameSyntax AndAlso DirectCast(node.Type, CSS.GenericNameSyntax).Identifier.ValueText = "ReadOnlySpan") Then
                    Return False
                End If
                Dim initializer As CSS.InitializerExpressionSyntax = If(TryCast(node.ExpressionBody.Expression, CSS.ArrayCreationExpressionSyntax)?.Initializer, TryCast(node.ExpressionBody.Expression, CSS.ImplicitArrayCreationExpressionSyntax)?.Initializer)
                If initializer Is Nothing OrElse initializer.Expressions.Count = 0 Then
                    Return False
                End If
                Return initializer.Expressions.All(Function(e As CSS.ExpressionSyntax) _semanticModel.GetConstantValue(e).HasValue)
            End Function

            ''' <summary>
            ''' The name of the field the field keyword is: _property, numbered when the type has a member of that name.
            ''' </summary>
            Private Function FieldKeywordBackingName(node As CSS.PropertyDeclarationSyntax) As String
                Dim id As String = node.Identifier.ValueText
                Dim baseName As String = $"_{Char.ToLowerInvariant(id(0))}{id.Substring(1)}"
                Dim members As HashSet(Of String) = If(TryCast(_semanticModel.GetDeclaredSymbol(node), IPropertySymbol)?.ContainingType?.MemberNames.ToHashSet(StringComparer.OrdinalIgnoreCase), New HashSet(Of String))
                Dim name As String = baseName
                Dim number As Integer = 1
                Do While members.Contains(name)
                    name = $"{baseName}{number}"
                    number += 1
                Loop
                Return name
            End Function

        End Class

    End Class

End Namespace
