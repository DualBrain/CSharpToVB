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

            Private Shared Function FindClauseForParameter(node As CSS.TypeParameterSyntax) As CSS.TypeParameterConstraintClauseSyntax
                Dim clauses As SyntaxList(Of CSS.TypeParameterConstraintClauseSyntax)
                Dim parentBlock As SyntaxNode = node.Parent.Parent
                If TypeOf parentBlock Is CSS.StructDeclarationSyntax OrElse TypeOf parentBlock Is CSS.RecordDeclarationSyntax Then
                    clauses = DirectCast(parentBlock, CSS.TypeDeclarationSyntax).ConstraintClauses
                    Return clauses.FirstOrDefault(Function(c As CSS.TypeParameterConstraintClauseSyntax) c.Name.ToString() = node.Identifier.ValueText)
                Else
                    clauses = parentBlock.TypeSwitch(
                    Function(m As CSS.MethodDeclarationSyntax) m.ConstraintClauses,
                    Function(l As CSS.LocalFunctionStatementSyntax) l.ConstraintClauses,
                    Function(c As CSS.ClassDeclarationSyntax) c.ConstraintClauses,
                    Function(d As CSS.DelegateDeclarationSyntax) d.ConstraintClauses,
                    Function(i As CSS.InterfaceDeclarationSyntax) i.ConstraintClauses,
                    Function(__ As SyntaxNode) As SyntaxList(Of CSS.TypeParameterConstraintClauseSyntax)
                        Throw New NotImplementedException($"{__.GetType().FullName} not implemented!")
                    End Function)
                    Return clauses.FirstOrDefault(Function(c As CSS.TypeParameterConstraintClauseSyntax) c.Name.ToString() = node.ToString())
                End If

            End Function

            Public Overrides Function VisitArrayRankSpecifier(node As CSS.ArrayRankSpecifierSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.ArrayRankSpecifier(openParenToken, Factory.TokenList(Enumerable.Repeat(CommaToken, node.Rank - 1)), CloseParenToken)
            End Function

            Public Overrides Function VisitArrayType(node As CSS.ArrayTypeSyntax) As VB.VisualBasicSyntaxNode
                Dim elementType As VBS.TypeSyntax = DirectCast(node.ElementType.Accept(Me), VBS.TypeSyntax)
                Dim rankSpecifiers As New List(Of VBS.ArrayRankSpecifierSyntax)
                ' an element that is itself an array (T[]?[] has a nullable annotation in between) is folded in: VB has T()()
                Dim innerArray As VBS.ArrayTypeSyntax = TryCast(elementType, VBS.ArrayTypeSyntax)
                If innerArray IsNot Nothing Then
                    elementType = innerArray.ElementType
                    rankSpecifiers.AddRange(innerArray.RankSpecifiers)
                End If
                rankSpecifiers.AddRange(node.RankSpecifiers.Select(Function(rs As CSS.ArrayRankSpecifierSyntax) DirectCast(rs.Accept(Me), VBS.ArrayRankSpecifierSyntax)))
                Return Factory.ArrayType(elementType, Factory.List(rankSpecifiers)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitClassOrStructConstraint(node As CSS.ClassOrStructConstraintSyntax) As VB.VisualBasicSyntaxNode
                If node.IsKind(CS.SyntaxKind.ClassConstraint) Then
                    Return Factory.ClassConstraint(ClassKeyWord).WithConvertedTriviaFrom(node)
                End If
                If node.IsKind(CS.SyntaxKind.StructConstraint) Then
                    Return Factory.StructureConstraint(StructureKeyword).WithConvertedTriviaFrom(node)
                End If
                Throw New NotSupportedException()
            End Function

            Public Overrides Function VisitConstructorConstraint(node As CSS.ConstructorConstraintSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.NewConstraint(NewKeyword).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitDefaultConstraint(node As CSS.DefaultConstraintSyntax) As VB.VisualBasicSyntaxNode
                Dim commentTrivia As New SyntaxTriviaList
                commentTrivia = commentTrivia.Add(SpaceTrivia)
                commentTrivia = commentTrivia.Add(LineContinuation)
                commentTrivia = commentTrivia.Add(SpaceTrivia)
                commentTrivia = commentTrivia.Add(Factory.CommentTrivia("' TODO Visual Basic does not support 'Default Constraint'"))
                Return Factory.TypeConstraint(Factory.ParseTypeName("[default]").WithTrailingTrivia(commentTrivia))
            End Function

            Public Overrides Function VisitScopedType(node As CSS.ScopedTypeSyntax) As VB.VisualBasicSyntaxNode
                ' scoped only restricts escape analysis, the type is the same
                Return node.Type.Accept(Me).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitNullableType(node As CSS.NullableTypeSyntax) As VB.VisualBasicSyntaxNode
                Dim elementType As VB.VisualBasicSyntaxNode = node.ElementType.Accept(Me)
                If TypeOf elementType Is VBS.ArrayTypeSyntax Then
                    ' T[]? is an array that may be missing, an array is a reference type and VB does not mark those
                    Return elementType.WithConvertedTriviaFrom(node)
                End If
                Dim elementTypeInfo As ITypeSymbol = _semanticModel.GetTypeInfo(node.ElementType).Type
                If elementTypeInfo IsNot Nothing AndAlso elementTypeInfo.TypeKind <> TypeKind.Error Then
                    ' T? on a reference type is only a nullable annotation, VB has no equivalent
                    If Not elementTypeInfo.IsValueType Then
                        Return elementType
                    End If
                    If TypeOf elementType Is VBS.NullableTypeSyntax Then
                        Return elementType
                    End If
                    Return Factory.NullableType(DirectCast(elementType, VBS.TypeSyntax)).WithConvertedTriviaFrom(node)
                End If
                If Not elementType.IsKind(VB.SyntaxKind.PredefinedType) OrElse elementType.ToString = "String" Then
                    Return elementType
                End If

                Return Factory.NullableType(DirectCast(elementType, VBS.TypeSyntax)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitPointerType(node As CSS.PointerTypeSyntax) As VB.VisualBasicSyntaxNode
                If node.ToString = "void*" Then
                    Return PredefinedTypeObject.WithConvertedTriviaFrom(node.Parent)
                End If

                Return node.Parent.TypeSwitch(
                    Function(m As CSS.CastExpressionSyntax)
                        Return Factory.AddressOfExpression(Factory.ParseExpression(m.Expression.ToString).WithConvertedTriviaFrom(m))
                    End Function,
                    Function(c As CSS.VariableDeclarationSyntax)
                        Dim operand As VBS.TypeSyntax = DirectCast(node.ElementType.Accept(Me), VBS.TypeSyntax)
                        Return Factory.AddressOfExpression(Factory.ParseExpression(operand.ToString).WithConvertedTriviaFrom(node.ElementType))
                    End Function,
                    Function(d As CSS.ParameterSyntax)
                        Dim operand As VBS.TypeSyntax = DirectCast(node.ElementType.Accept(Me), VBS.TypeSyntax)
                        Return operand.WithConvertedTriviaFrom(node.ElementType)
                    End Function,
                    Function(i As CSS.PointerTypeSyntax)
                        Return IntPtrType
                    End Function,
                    Function(t As CSS.TypeOfExpressionSyntax)
                        Return IntPtrType
                    End Function,
                    Function(m As CSS.ArrayTypeSyntax)
                        Return IntPtrType
                    End Function,
                   Function(__ As SyntaxNode) As VB.VisualBasicSyntaxNode
                       ' a pointer anywhere else (a property, a return type, a type argument) is an address that Visual Basic holds as an IntPtr
                       Return IntPtrType
                   End Function
                    )

            End Function

            Public Overrides Function VisitPredefinedType(node As CSS.PredefinedTypeSyntax) As VB.VisualBasicSyntaxNode
                If node.Keyword.ToString = "void" Then
                    Return Factory.IdentifierName("void")
                End If
                Return Factory.PredefinedType(CS.CSharpExtensions.Kind(node.Keyword).GetTypeToken())
            End Function

            Public Overrides Function VisitSimpleBaseType(node As CSS.SimpleBaseTypeSyntax) As VB.VisualBasicSyntaxNode
                Return ConvertToType(node.NormalizeWhitespace.ToString).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitTypeConstraint(node As CSS.TypeConstraintSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.TypeConstraint(DirectCast(node.Type.Accept(Me), VBS.TypeSyntax)).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitTypeParameter(node As CSS.TypeParameterSyntax) As VB.VisualBasicSyntaxNode
                Dim variance As SyntaxToken = Nothing
                If Not node.VarianceKeyword.IsKind(CS.SyntaxKind.None) Then
                    variance = If(node.VarianceKeyword.IsKind(CS.SyntaxKind.InKeyword), InKeyword, OutKeyword)
                End If

                ' copy generic constraints
                Dim clause As CSS.TypeParameterConstraintClauseSyntax = FindClauseForParameter(node)
                Dim typeParameterConstraintClause As VBS.TypeParameterConstraintClauseSyntax = DirectCast(clause?.Accept(Me), VBS.TypeParameterConstraintClauseSyntax)
                If typeParameterConstraintClause IsNot Nothing AndAlso typeParameterConstraintClause.IsKind(VB.SyntaxKind.TypeParameterMultipleConstraintClause) Then
                    Dim typeParameterMultipleConstraintClause As VBS.TypeParameterMultipleConstraintClauseSyntax = DirectCast(typeParameterConstraintClause, VBS.TypeParameterMultipleConstraintClauseSyntax)
                    If typeParameterMultipleConstraintClause.Constraints.Count = 0 Then
                        typeParameterConstraintClause = Nothing
                    End If
                End If
                Return Factory.TypeParameter(variance,
                                             Me.GenerateSafeVbToken(node.Identifier,
                                                 node,
                                                 isQualifiedName:=False,
                                                 isTypeName:=True),
                                             typeParameterConstraintClause).WithConvertedTriviaFrom(node)
            End Function

            Friend Shared Function IsDelegateOrEnumConstraint(constraint As CSS.TypeConstraintSyntax) As Boolean
                Return constraint IsNot Nothing AndAlso {"Delegate", "System.Delegate", "Enum", "System.Enum"}.Contains(constraint.Type.ToString)
            End Function

            ''' <summary>True if the type parameter of an override has no class (or struct) constraint on the method that it overrides.</summary>
            Private Function OverriddenParameterLacks(clause As CSS.TypeParameterConstraintClauseSyntax, isClass As Boolean) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.InheritedDefaults) Then
                    Return False
                End If
                Dim methodDeclaration As CSS.MethodDeclarationSyntax = TryCast(clause.Parent, CSS.MethodDeclarationSyntax)
                If methodDeclaration Is Nothing OrElse Not methodDeclaration.Modifiers.Any(CS.SyntaxKind.OverrideKeyword) OrElse methodDeclaration.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetDeclaredSymbol(methodDeclaration), IMethodSymbol)
                Dim overridden As IMethodSymbol = method?.OverriddenMethod
                If overridden Is Nothing Then
                    Return False
                End If
                Dim parameter As ITypeParameterSymbol = method.TypeParameters.FirstOrDefault(Function(t As ITypeParameterSymbol) t.Name = clause.Name.Identifier.ValueText)
                If parameter Is Nothing OrElse parameter.Ordinal >= overridden.TypeParameters.Length Then
                    Return False
                End If
                Dim base As ITypeParameterSymbol = overridden.TypeParameters(parameter.Ordinal)
                Return If(isClass, Not base.HasReferenceTypeConstraint, Not base.HasValueTypeConstraint)
            End Function

            Public Overrides Function VisitTypeParameterConstraintClause(node As CSS.TypeParameterConstraintClauseSyntax) As VB.VisualBasicSyntaxNode
                Dim braces As (openBrace As SyntaxToken, closeBrace As SyntaxToken) = node.GetBraces
                Dim constraints As New List(Of VBS.ConstraintSyntax)
                For Each constraint As CSS.TypeParameterConstraintSyntax In node.Constraints
                    Dim typeConstraint As CSS.TypeConstraintSyntax = TryCast(constraint, CSS.TypeConstraintSyntax)
                    Dim constraintName As String = If(TypeOf typeConstraint?.Type Is CSS.IdentifierNameSyntax, typeConstraint.Type.ToString, Nothing)
                    If constraintName = "notnull" Then
                        ' VB has no equivalent, the constraint only produces warnings in C#
                        Continue For
                    ElseIf constraintName = "unmanaged" Then
                        constraints.Add(Factory.StructureConstraint(StructureKeyword))
                    ElseIf TypeOf constraint Is CSS.AllowsConstraintClauseSyntax Then
                        Continue For
                    ElseIf IsDelegateOrEnumConstraint(typeConstraint) Then
                        ' VB doesn't accept System.Delegate or System.Enum as a constraint
                        Continue For
                    ElseIf (constraint.IsKind(CS.SyntaxKind.ClassConstraint) OrElse constraint.IsKind(CS.SyntaxKind.StructConstraint)) AndAlso Me.OverriddenParameterLacks(node, constraint.IsKind(CS.SyntaxKind.ClassConstraint)) Then
                        ' the override says class where the method it overrides has Delegate, which VB leaves out, and the constraints of both must be the same
                        Continue For
                    Else
                        constraints.Add(DirectCast(constraint.Accept(Me), VBS.ConstraintSyntax))
                    End If
                Next
                If constraints.Count = 1 Then
                    Return Factory.TypeParameterSingleConstraintClause(AsKeyword.WithTrailingTrivia(SpaceTrivia), constraints(0))
                End If
                Return Factory.TypeParameterMultipleConstraintClause(AsKeyword,
                                                                     OpenBraceToken.WithConvertedTriviaFrom(braces.openBrace),
                                                                     Factory.SeparatedList(constraints),
                                                                     CloseBraceToken.WithConvertedTriviaFrom(braces.closeBrace))
            End Function

            Public Overrides Function VisitTypeParameterList(node As CSS.TypeParameterListSyntax) As VB.VisualBasicSyntaxNode
                Dim nodes As New List(Of VBS.TypeParameterSyntax)
                Dim separators As New List(Of SyntaxToken)
                Dim finalTrailingTrivia As New SyntaxTriviaList
                Dim csSeparators As New List(Of SyntaxToken)
                csSeparators.AddRange(node.Parameters.GetSeparators)
                For index As Integer = 0 To node.Parameters.Count - 2
                    Dim param As CSS.TypeParameterSyntax = node.Parameters(index)
                    Dim itemWithTrivia As VBS.TypeParameterSyntax = DirectCast(param.Accept(Me), VBS.TypeParameterSyntax)
                    If itemWithTrivia.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        finalTrailingTrivia = finalTrailingTrivia.AddRange(itemWithTrivia.GetLeadingTrivia)
                    End If
                    finalTrailingTrivia = finalTrailingTrivia.AddRange(itemWithTrivia.GetTrailingTrivia)
                    nodes.Add(itemWithTrivia.WithLeadingTrivia(SpaceTrivia).WithTrailingTrivia(SpaceTrivia))
                    separators.Add(CommaToken.WithConvertedTriviaFrom(csSeparators(index)))
                Next
                nodes.Add(DirectCast(node.Parameters.Last.Accept(Me).WithConvertedTrailingTriviaFrom(node.Parameters.Last), VBS.TypeParameterSyntax))
                Dim parameters As SeparatedSyntaxList(Of VBS.TypeParameterSyntax) = Factory.SeparatedList(nodes, separators)
                Return Factory.TypeParameterList(openParenToken,
                                                 OfKeyword.WithTrailingTrivia(SpaceTrivia),
                                                 parameters:=parameters,
                                                 CloseParenToken.WithConvertedTriviaFrom(node.GreaterThanToken).WithAppendedTrailingTrivia(finalTrailingTrivia)
                                                )
            End Function

        End Class

    End Class

End Namespace
