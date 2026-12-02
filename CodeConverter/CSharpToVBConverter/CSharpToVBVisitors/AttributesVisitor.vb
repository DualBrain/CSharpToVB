' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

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

            Public Overrides Function VisitAttribute(node As CSS.AttributeSyntax) As VB.VisualBasicSyntaxNode
                Dim genericAttributeName As CSS.GenericNameSyntax = TryCast(node.Name, CSS.GenericNameSyntax)
                If genericAttributeName IsNot Nothing Then
                    ' VB attributes can't be generic, the type arguments are dropped
                    Return Factory.Attribute(DirectCast(DirectCast(node.Parent, CSS.AttributeListSyntax).Target?.Accept(Me), VBS.AttributeTargetSyntax),
                                             Factory.IdentifierName(genericAttributeName.Identifier.ValueText).WithConvertedTriviaFrom(node.Name),
                                             DirectCast(node.ArgumentList?.Accept(Me), VBS.ArgumentListSyntax))
                End If
                Dim vbArguments As VBS.ArgumentListSyntax = DirectCast(node.ArgumentList?.Accept(Me), VBS.ArgumentListSyntax)
                vbArguments = Me.AddNameOfRenamedMember(node, vbArguments)
                Return Factory.Attribute(DirectCast(DirectCast(node.Parent, CSS.AttributeListSyntax).Target?.Accept(Me), VBS.AttributeTargetSyntax),
                                               DirectCast(node.Name.Accept(Me).WithConvertedTriviaFrom(node.Name), VBS.TypeSyntax),
                                               vbArguments)
            End Function

            ''' <summary>
            ''' A member that is renamed because it only differs by case from a nested type is found by reflection under its new name. An attribute that has
            ''' a name to give the member (AVM2ExportTrait(name := ...)) and does not give one gets the name that the member had.
            ''' </summary>
            Private Function AddNameOfRenamedMember(node As CSS.AttributeSyntax, vbArguments As VBS.ArgumentListSyntax) As VBS.ArgumentListSyntax
                If Not Me.IsRewriterOn(RewriterOptions.RenamedMemberNameAttribute) Then
                    Return vbArguments
                End If
                Dim member As CSS.MemberDeclarationSyntax = TryCast(node.Parent?.Parent, CSS.MemberDeclarationSyntax)
                Dim identifier As SyntaxToken
                If TypeOf member Is CSS.MethodDeclarationSyntax Then
                    identifier = DirectCast(member, CSS.MethodDeclarationSyntax).Identifier
                ElseIf TypeOf member Is CSS.PropertyDeclarationSyntax Then
                    identifier = DirectCast(member, CSS.PropertyDeclarationSyntax).Identifier
                Else
                    Return vbArguments
                End If
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree OrElse Me.GetMemberNameWithoutNestedTypeClash(identifier) Is Nothing Then
                    Return vbArguments
                End If
                Dim attributeType As INamedTypeSymbol = TryCast(_semanticModel.GetTypeInfo(node).Type, INamedTypeSymbol)
                If attributeType Is Nothing Then
                    Return vbArguments
                End If
                Dim nameMember As ISymbol = attributeType.GetMembers().FirstOrDefault(
                    Function(m As ISymbol) As Boolean
                        If Not String.Equals(m.Name, "name", StringComparison.OrdinalIgnoreCase) OrElse m.DeclaredAccessibility <> Accessibility.Public OrElse m.IsStatic Then
                            Return False
                        End If
                        Dim field As IFieldSymbol = TryCast(m, IFieldSymbol)
                        If field IsNot Nothing Then
                            Return Not field.IsReadOnly AndAlso field.Type.SpecialType = SpecialType.System_String
                        End If
                        Dim [property] As IPropertySymbol = TryCast(m, IPropertySymbol)
                        Return [property] IsNot Nothing AndAlso [property].SetMethod IsNot Nothing AndAlso [property].SetMethod.DeclaredAccessibility = Accessibility.Public AndAlso
                               [property].Type.SpecialType = SpecialType.System_String
                    End Function)
                If nameMember Is Nothing Then
                    Return vbArguments
                End If
                If node.ArgumentList IsNot Nothing AndAlso node.ArgumentList.Arguments.Any(
                        Function(a As CSS.AttributeArgumentSyntax) a.NameEquals IsNot Nothing AndAlso String.Equals(a.NameEquals.Name.Identifier.ValueText, nameMember.Name, StringComparison.OrdinalIgnoreCase)) Then
                    Return vbArguments
                End If
                Dim nameArgument As VBS.ArgumentSyntax = Factory.SimpleArgument(Factory.NameColonEquals(Factory.IdentifierName(nameMember.Name)),
                                                                                  Factory.LiteralExpression(VB.SyntaxKind.StringLiteralExpression, Factory.Literal(identifier.ValueText)))
                If vbArguments Is Nothing Then
                    Return Factory.ArgumentList(Factory.SingletonSeparatedList(nameArgument))
                End If
                Return vbArguments.AddArguments(nameArgument)
            End Function

            Public Overrides Function VisitAttributeArgument(node As CSS.AttributeArgumentSyntax) As VB.VisualBasicSyntaxNode
                Dim name As VBS.NameColonEqualsSyntax = Nothing
                If node.NameColon IsNot Nothing Then
                    ' VB reads name:= in an attribute as setting a property or field, an argument of the constructor is given by its place
                    name = Nothing
                ElseIf node.NameEquals IsNot Nothing Then
                    name = Factory.NameColonEquals(DirectCast(node.NameEquals.Name.Accept(Me), VBS.IdentifierNameSyntax))
                End If

                If node.Expression.SyntaxTree Is _semanticModel.SyntaxTree AndAlso node.Expression.DescendantNodesAndSelf().Any(Function(e As SyntaxNode) TypeOf e Is CSS.InterpolatedStringExpressionSyntax OrElse
                                                                                                                                    (TypeOf e Is CSS.InvocationExpressionSyntax AndAlso DirectCast(e, CSS.InvocationExpressionSyntax).Expression.ToString = "nameof")) Then
                    ' an attribute takes a constant, VB has no interpolated strings or NameOf there that are one, so the value is written
                    Dim constantValue As [Optional](Of Object) = _semanticModel.GetConstantValue(node.Expression)
                    Dim constantText As String = TryCast(If(constantValue.HasValue, constantValue.Value, Nothing), String)
                    If constantText IsNot Nothing Then
                        Return Factory.SimpleArgument(name, Factory.LiteralExpression(VB.SyntaxKind.StringLiteralExpression, Factory.Literal(constantText))).WithConvertedTriviaFrom(node)
                    End If
                End If
                Return Factory.SimpleArgument(name, DirectCast(node.Expression.Accept(Me), VBS.ExpressionSyntax)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitAttributeArgumentList(node As CSS.AttributeArgumentListSyntax) As VB.VisualBasicSyntaxNode
                Dim vbArguments As New List(Of VBS.ArgumentSyntax)
                Dim newTrailingTrivia As New SyntaxTriviaList
                Dim nameRequiredIndex As Integer = 0
                For Each e As IndexClass(Of CSS.AttributeArgumentSyntax) In node.Arguments.WithIndex
                    Dim localLeadingTrivia As New SyntaxTriviaList
                    Dim localTrailingTrivia As New SyntaxTriviaList
                    Dim item As VBS.ArgumentSyntax = DirectCast(e.Value.Accept(Me), VBS.ArgumentSyntax)
                    Dim name As VBS.IdentifierNameSyntax = Nothing
                    If item.IsNamed Then
                        If nameRequiredIndex = 0 Then
                            nameRequiredIndex = 1
                        End If
                        name = CType(item, VBS.SimpleArgumentSyntax).NameColonEquals.Name
                    End If
                    If nameRequiredIndex > 0 AndAlso Not item.IsNamed Then
                        Dim attributeSyntax = TryCast(node.Parent, CSS.AttributeSyntax)
                        If attributeSyntax IsNot Nothing Then
                            Dim possibleMethodInfo As SymbolInfo = _semanticModel.GetSymbolInfo(attributeSyntax)
                            If possibleMethodInfo.CandidateSymbols.Length = 1 Then
                                Dim method As IMethodSymbol = CType(possibleMethodInfo.CandidateSymbols(0), IMethodSymbol)
                                name = Factory.IdentifierName(method.Parameters(e.Index).Name)
                            End If
                        End If
                        If name Is Nothing Then
                            name = Factory.IdentifierName($"TODO_VBRequiresNameHere{nameRequiredIndex}")
                            nameRequiredIndex += 1
                        End If
                        Dim nameColonEquals As VBS.NameColonEqualsSyntax = Factory.NameColonEquals(name)
                        item = Factory.SimpleArgument(nameColonEquals, item.GetExpression)
                    End If
                    If item.HasLeadingTrivia Then
                        Dim initialTriviaList As SyntaxTriviaList = item.GetLeadingTrivia
                        For Each e1 As IndexClass(Of SyntaxTrivia) In initialTriviaList.WithIndex()
                            Dim trivia As SyntaxTrivia = e1.Value
                            Dim nextTrivia As SyntaxTrivia = initialTriviaList.GetForwardTriviaOrDefault(e1.Index, lookaheadCount:=1)
                            If trivia.IsComment Then
                                newTrailingTrivia = newTrailingTrivia.Add(trivia)
                                If nextTrivia.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                    e1.MoveNext()
                                End If
                            Else
                                If trivia.IsKind(VB.SyntaxKind.WhitespaceTrivia) Then
                                    Select Case nextTrivia.RawKind
                                        Case VB.SyntaxKind.EndOfLineTrivia
                                            e1.MoveNext()
                                            e1.MoveNext()
                                        Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.None
                                        Case Else
                                            localLeadingTrivia = localLeadingTrivia.Add(trivia)
                                    End Select
                                Else
                                    localLeadingTrivia = localLeadingTrivia.Add(trivia)
                                End If
                            End If
                        Next
                        item = item.WithLeadingTrivia(localLeadingTrivia)
                    End If
                    If item.HasTrailingTrivia Then
                        For Each t As SyntaxTrivia In item.GetTrailingTrivia
                            If t.IsComment OrElse t.IsEndOfLine Then
                                newTrailingTrivia = newTrailingTrivia.Add(t)
                            Else
                                localTrailingTrivia = localTrailingTrivia.Add(t)
                            End If
                        Next
                    End If
                    item = item.WithTrailingTrivia(localTrailingTrivia)
                    vbArguments.Add(item)
                Next
                Return Factory.ArgumentList(openParenToken, Factory.SeparatedList(vbArguments), CloseParenToken).WithConvertedLeadingTriviaFrom(node).WithTrailingTrivia(newTrailingTrivia).WithAppendedTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList())
            End Function

            Public Overrides Function VisitAttributeList(node As CSS.AttributeListSyntax) As VB.VisualBasicSyntaxNode
                Dim csSeparators As IEnumerable(Of SyntaxToken) = node.Attributes.GetSeparators
                Dim lessThanTokenWithTrivia As SyntaxToken = LessThanToken.WithConvertedTriviaFrom(node.OpenBracketToken)
                Dim greaterThenTokenWithTrivia As SyntaxToken = GreaterThanToken.WithTrailingTrivia(node.CloseBracketToken.TrailingTrivia.ConvertTriviaList()).AdjustTokenTrailingTrivia(removeTrailingLineContinuation:=True)
                Dim attributeList As New List(Of VBS.AttributeSyntax)
                Dim separators As New List(Of SyntaxToken)
                Dim separatorCount As Integer = node.Attributes.Count - 1
                For index As Integer = 0 To separatorCount
                    Dim e As CSS.AttributeSyntax = node.Attributes(index)
                    attributeList.Add(DirectCast(e.Accept(Me), VBS.AttributeSyntax).RemoveExtraLeadingEol)
                    If separatorCount > index Then
                        separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(index)))
                    End If
                Next
                RestructureNodesAndSeparators(lessThanTokenWithTrivia, attributeList, separators, greaterThenTokenWithTrivia)
                Dim attributes As SeparatedSyntaxList(Of VBS.AttributeSyntax) = Factory.SeparatedList(attributeList, separators)
                If attributes.Last.HasTrailingTrivia Then
                    attributes.Replace(attributes.Last, attributes.Last.WithoutTrailingTrivia)
                End If
                If node.Attributes.Any(Function(a As CSS.AttributeSyntax) TypeOf a.Name Is CSS.GenericNameSyntax) Then
                    lessThanTokenWithTrivia = lessThanTokenWithTrivia.WithPrependedLeadingTrivia(Factory.TriviaList(Factory.CommentTrivia("' TODO: Visual Basic does not support generic attributes, the type arguments were removed."), VbEolTrivia))
                End If
                If node.Target IsNot Nothing AndAlso node.Target.Identifier.IsKind(CS.SyntaxKind.FieldKeyword) Then
                    ' VB attributes on a property can't target the backing field
                    lessThanTokenWithTrivia = lessThanTokenWithTrivia.WithPrependedLeadingTrivia(Factory.TriviaList(Factory.CommentTrivia("' TODO: Visual Basic cannot apply this attribute to the backing field (field:), it applies to the property."), VbEolTrivia))
                End If
                Return Factory.AttributeList(lessThanTokenWithTrivia, attributes, greaterThenTokenWithTrivia)
            End Function

            Public Overrides Function VisitAttributeTargetSpecifier(node As CSS.AttributeTargetSpecifierSyntax) As VB.VisualBasicSyntaxNode
                Dim id As SyntaxToken
                Select Case CS.CSharpExtensions.Kind(node.Identifier)
                    Case CS.SyntaxKind.AssemblyKeyword
                        id = AssemblyKeyword
                    Case CS.SyntaxKind.ModuleKeyword
                        id = ModuleKeyword
                    Case CS.SyntaxKind.ParamKeyword, CS.SyntaxKind.TypeKeyword
                        Return Nothing
                    Case CS.SyntaxKind.ReturnKeyword
                        ' Not necessary, return attributes are moved by ConvertAndSplitAttributes.
                        Return Nothing
                    Case Else
                        Return Nothing
                End Select
                Return Factory.AttributeTarget(id).WithConvertedTriviaFrom(node)
            End Function

        End Class

    End Class

End Namespace
