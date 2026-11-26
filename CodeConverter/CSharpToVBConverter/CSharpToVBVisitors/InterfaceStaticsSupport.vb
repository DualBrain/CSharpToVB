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

            ''' <summary>
            ''' VB interfaces can't hold static members, so they are moved to a class named after the interface with "Statics" added
            ''' </summary>
            Private ReadOnly _interfaceCompanions As New Dictionary(Of CSS.MemberDeclarationSyntax, VBS.StatementSyntax)

            Private _convertingInterfaceStatics As Boolean

            Friend Const InterfaceStaticsSuffix As String = "Statics"

            ''' <summary>
            ''' A static member of an interface (a field, a constant, a method or a property that is not abstract or virtual)
            ''' </summary>
            Friend Shared Function IsInterfaceStaticMember(member As CSS.MemberDeclarationSyntax) As Boolean
                Dim interfaceDeclaration As CSS.InterfaceDeclarationSyntax = TryCast(member.Parent, CSS.InterfaceDeclarationSyntax)
                If interfaceDeclaration Is Nothing OrElse interfaceDeclaration.TypeParameterList IsNot Nothing Then
                    Return False
                End If
                Dim modifiers As SyntaxTokenList
                Select Case True
                    Case TypeOf member Is CSS.FieldDeclarationSyntax
                        modifiers = DirectCast(member, CSS.FieldDeclarationSyntax).Modifiers
                        Return modifiers.Any(CS.SyntaxKind.StaticKeyword) OrElse modifiers.Any(CS.SyntaxKind.ConstKeyword)
                    Case TypeOf member Is CSS.MethodDeclarationSyntax
                        modifiers = DirectCast(member, CSS.MethodDeclarationSyntax).Modifiers
                    Case TypeOf member Is CSS.PropertyDeclarationSyntax
                        modifiers = DirectCast(member, CSS.PropertyDeclarationSyntax).Modifiers
                    Case Else
                        Return False
                End Select
                Return modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not modifiers.Any(CS.SyntaxKind.AbstractKeyword) AndAlso Not modifiers.Any(CS.SyntaxKind.VirtualKeyword)
            End Function

            ''' <summary>
            ''' The class that holds the static members of the interface that the symbol belongs to, Nothing for any other symbol
            ''' </summary>
            Private Shared Function GetInterfaceStaticsClassName(symbol As ISymbol) As String
                If symbol Is Nothing OrElse Not symbol.IsStatic OrElse symbol.IsAbstract OrElse symbol.IsVirtual Then
                    Return Nothing
                End If
                Dim containingType As INamedTypeSymbol = symbol.ContainingType
                If containingType Is Nothing OrElse containingType.TypeKind <> TypeKind.Interface OrElse containingType.IsGenericType OrElse Not symbol.DeclaringSyntaxReferences.Any Then
                    Return Nothing
                End If
                Dim method As IMethodSymbol = TryCast(symbol, IMethodSymbol)
                If (method IsNot Nothing AndAlso method.MethodKind <> MethodKind.Ordinary) OrElse
                   Not (method IsNot Nothing OrElse TypeOf symbol Is IPropertySymbol OrElse TypeOf symbol Is IFieldSymbol) Then
                    Return Nothing
                End If
                Return containingType.Name & InterfaceStaticsSuffix
            End Function

            ''' <summary>
            ''' Tag is Prefix.Tag when it is a static member of an interface, so is ILogger.Tag
            ''' </summary>
            Private Function TryQualifyInterfaceStatic(node As CSS.ExpressionSyntax, ByRef qualified As VB.VisualBasicSyntaxNode) As Boolean
                Dim className As String = GetInterfaceStaticsClassName(_semanticModel.GetSymbolInfo(node).Symbol)
                If className Is Nothing Then
                    Return False
                End If
                Dim memberAccess As CSS.MemberAccessExpressionSyntax = TryCast(node, CSS.MemberAccessExpressionSyntax)
                If memberAccess IsNot Nothing Then
                    If Not memberAccess.IsKind(CS.SyntaxKind.SimpleMemberAccessExpression) Then
                        Return False
                    End If
                    qualified = Factory.ParseExpression($"{memberAccess.Expression.Accept(Me).WithoutTrivia.ToString}{InterfaceStaticsSuffix}.{memberAccess.Name.Accept(Me).WithoutTrivia.ToString}").WithConvertedTriviaFrom(node)
                Else
                    qualified = Factory.ParseExpression($"{className}.{Me.ConvertIdentifierName(DirectCast(node, CSS.IdentifierNameSyntax)).WithoutTrivia.ToString}").WithConvertedTriviaFrom(node)
                End If
                Return True
            End Function

            Private Shared Function WithPublicAccess(member As VBS.StatementSyntax) As VBS.StatementSyntax
                Dim field As VBS.FieldDeclarationSyntax = TryCast(member, VBS.FieldDeclarationSyntax)
                If field IsNot Nothing AndAlso Not field.Modifiers.Any(Function(t As SyntaxToken) t.IsKind(VB.SyntaxKind.PublicKeyword, VB.SyntaxKind.PrivateKeyword, VB.SyntaxKind.FriendKeyword, VB.SyntaxKind.ProtectedKeyword)) Then
                    Return field.WithModifiers(field.Modifiers.Insert(0, Factory.Token(VB.SyntaxKind.PublicKeyword).WithTrailingTrivia(SpaceTrivia)))
                End If
                Return member
            End Function

            ''' <summary>
            ''' The class that holds the static members of the interface, Nothing when it has none
            ''' </summary>
            Private Function BuildInterfaceStaticsClass(node As CSS.InterfaceDeclarationSyntax, interfaceModifiers As List(Of SyntaxToken)) As VBS.StatementSyntax
                Dim staticMembers As List(Of CSS.MemberDeclarationSyntax) = node.Members.Where(Function(m As CSS.MemberDeclarationSyntax) IsInterfaceStaticMember(m)).ToList
                If staticMembers.Count = 0 Then
                    Return Nothing
                End If
                Dim members As New List(Of VBS.StatementSyntax)
                Dim saved As Boolean = _convertingInterfaceStatics
                ' the names made unique for the static members don't belong to the other types
                Dim savedIdentifiers As Dictionary(Of String, SymbolTableEntry) = _usedIdentifiers
                _usedIdentifiers = New Dictionary(Of String, SymbolTableEntry)(savedIdentifiers)
                _convertingInterfaceStatics = True
                Try
                    For Each m As CSS.MemberDeclarationSyntax In staticMembers
                        Dim statement As VBS.StatementSyntax = DirectCast(m.Accept(Me), VBS.StatementSyntax)
                        If statement Is Nothing Then
                            Continue For
                        End If
                        members.AddRange(ReplaceOneStatementWithMarkedStatements(m, WithPublicAccess(statement).WithTrailingEol))
                    Next
                Finally
                    _convertingInterfaceStatics = saved
                    _usedIdentifiers = savedIdentifiers
                End Try
                Dim modifiers As List(Of SyntaxToken) = interfaceModifiers.Where(Function(t As SyntaxToken) Not t.IsKind(VB.SyntaxKind.PartialKeyword)).ToList
                modifiers.Add(NotInheritableKeyword.WithTrailingTrivia(SpaceTrivia))
                Dim classStatement As VBS.ClassStatementSyntax = Factory.ClassStatement(New SyntaxList(Of VBS.AttributeListSyntax),
                                                                                         Factory.TokenList(modifiers),
                                                                                         ClassKeyWord.WithTrailingTrivia(SpaceTrivia),
                                                                                         Factory.Identifier(Me.GenerateSafeVbToken(node.Identifier, node).ValueText & InterfaceStaticsSuffix),
                                                                                         Nothing).WithTrailingEol
                Return Factory.ClassBlock(classStatement,
                                          New SyntaxList(Of VBS.InheritsStatementSyntax),
                                          New SyntaxList(Of VBS.ImplementsStatementSyntax),
                                          Factory.List(members),
                                          FactoryEndBlockStatement(VB.SyntaxKind.EndClassStatement, ClassKeyWord, New SyntaxTriviaList)).WithPrependedLeadingTrivia(VbEolTrivia).WithTrailingEol
            End Function

            ''' <summary>
            ''' The class with the static members of the interface goes right after the interface
            ''' </summary>
            Private Sub AddInterfaceStaticsClass(member As CSS.MemberDeclarationSyntax, members As List(Of VBS.StatementSyntax))
                Dim companion As VBS.StatementSyntax = Nothing
                If TypeOf member Is CSS.InterfaceDeclarationSyntax AndAlso _interfaceCompanions.TryGetValue(member, companion) Then
                    members.Add(companion)
                End If
            End Sub

        End Class

    End Class

End Namespace
