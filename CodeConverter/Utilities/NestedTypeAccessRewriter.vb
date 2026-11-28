' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory

''' <summary>
''' A type, property or constructor in a class, structure or module is private in C# when it has no access modifier, in VB it is public.
''' </summary>
Friend Class NestedTypeAccessRewriter
    Inherits VisualBasicSyntaxRewriter

    ''' <summary>Marks a property or constructor written without an access modifier in C#, members the converter makes up have none and stay as they are.</summary>
    Friend Shared ReadOnly PrivateByDefault As New SyntaxAnnotation("PrivateByDefault")

    Private Shared Function NeedsPrivate(node As VisualBasicSyntaxNode, modifiers As SyntaxTokenList) As Boolean
        Dim container As SyntaxNode = If(TypeOf node Is DelegateStatementSyntax OrElse (TypeOf node Is PropertyStatementSyntax AndAlso TypeOf node.Parent Is TypeBlockSyntax), node.Parent, node.Parent?.Parent)
        If Not (TypeOf container Is ClassBlockSyntax OrElse TypeOf container Is StructureBlockSyntax OrElse TypeOf container Is ModuleBlockSyntax) Then
            Return False
        End If
        Return Not modifiers.Any(Function(m As SyntaxToken) m.IsKind(SyntaxKind.PublicKeyword, SyntaxKind.PrivateKeyword, SyntaxKind.ProtectedKeyword, SyntaxKind.FriendKeyword))
    End Function

    Private Shared Function WithPrivate(Of T As VisualBasicSyntaxNode)(node As T, attributeLists As SyntaxList(Of AttributeListSyntax), getModifiers As Func(Of T, SyntaxTokenList), setModifiers As Func(Of T, SyntaxTokenList, T)) As T
        Dim privateToken As SyntaxToken = Factory.Token(SyntaxKind.PrivateKeyword).WithTrailingTrivia(Factory.Space)
        Dim result As T = node
        If Not attributeLists.Any Then
            Dim first As SyntaxToken = node.GetFirstToken
            privateToken = privateToken.WithLeadingTrivia(first.LeadingTrivia)
            result = node.ReplaceToken(first, first.WithLeadingTrivia(Factory.TriviaList()))
        End If
        Return setModifiers(result, getModifiers(result).Insert(0, privateToken))
    End Function

    ''' <summary>Members of an interface are public, VB does not accept the modifier there.</summary>
    Private Shared Function IsInInterface(node As VisualBasicSyntaxNode) As Boolean
        Return TypeOf node.Parent Is InterfaceBlockSyntax
    End Function

    Private Shared Function WithoutPublic(modifiers As SyntaxTokenList) As SyntaxTokenList
        Dim publicToken As SyntaxToken = modifiers.FirstOrDefault(Function(m As SyntaxToken) m.IsKind(SyntaxKind.PublicKeyword))
        If publicToken.IsKind(SyntaxKind.None) Then
            Return modifiers
        End If
        Dim index As Integer = modifiers.IndexOf(publicToken)
        Dim result As SyntaxTokenList = modifiers.RemoveAt(index)
        If index < result.Count Then
            ' what came before the removed token stays in front of the next one
            result = result.Replace(result(index), result(index).WithLeadingTrivia(publicToken.LeadingTrivia))
        End If
        Return result
    End Function

    ''' <summary>NotOverridable is for a member that can be overridden further, a class that can't be inherited has none of those.</summary>
    Private Shared Function WithoutNotOverridableInSealedClass(node As VisualBasicSyntaxNode, modifiers As SyntaxTokenList) As SyntaxTokenList
        Dim sealedToken As SyntaxToken = modifiers.FirstOrDefault(Function(m As SyntaxToken) m.IsKind(SyntaxKind.NotOverridableKeyword))
        Dim container As ClassBlockSyntax = TryCast(node.Parent?.Parent, ClassBlockSyntax)
        If sealedToken.IsKind(SyntaxKind.None) OrElse container Is Nothing OrElse Not container.ClassStatement.Modifiers.Any(SyntaxKind.NotInheritableKeyword) Then
            Return modifiers
        End If
        Return WithoutToken(modifiers, sealedToken)
    End Function

    Private Shared Function WithoutToken(modifiers As SyntaxTokenList, token As SyntaxToken) As SyntaxTokenList
        Dim index As Integer = modifiers.IndexOf(token)
        Dim result As SyntaxTokenList = modifiers.RemoveAt(index)
        If index < result.Count Then
            result = result.Replace(result(index), result(index).WithLeadingTrivia(token.LeadingTrivia))
        End If
        Return result
    End Function

    Public Overrides Function VisitMethodStatement(node As MethodStatementSyntax) As SyntaxNode
        Dim visited As MethodStatementSyntax = DirectCast(MyBase.VisitMethodStatement(node), MethodStatementSyntax)
        visited = visited.WithModifiers(WithoutNotOverridableInSealedClass(node, visited.Modifiers))
        If IsInInterface(node) Then
            Return visited.WithModifiers(WithoutPublic(visited.Modifiers))
        End If
        Return visited
    End Function

    Public Overrides Function VisitEventStatement(node As EventStatementSyntax) As SyntaxNode
        Dim visited As EventStatementSyntax = DirectCast(MyBase.VisitEventStatement(node), EventStatementSyntax)
        If IsInInterface(node) Then
            Return visited.WithModifiers(WithoutPublic(visited.Modifiers))
        End If
        Return visited
    End Function

    Public Overrides Function VisitClassStatement(node As ClassStatementSyntax) As SyntaxNode
        Dim visited As ClassStatementSyntax = DirectCast(MyBase.VisitClassStatement(node), ClassStatementSyntax)
        If NeedsPrivate(node, node.Modifiers) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function

    Public Overrides Function VisitStructureStatement(node As StructureStatementSyntax) As SyntaxNode
        Dim visited As StructureStatementSyntax = DirectCast(MyBase.VisitStructureStatement(node), StructureStatementSyntax)
        If NeedsPrivate(node, node.Modifiers) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function

    Public Overrides Function VisitInterfaceStatement(node As InterfaceStatementSyntax) As SyntaxNode
        Dim visited As InterfaceStatementSyntax = DirectCast(MyBase.VisitInterfaceStatement(node), InterfaceStatementSyntax)
        If NeedsPrivate(node, node.Modifiers) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function

    Public Overrides Function VisitEnumStatement(node As EnumStatementSyntax) As SyntaxNode
        Dim visited As EnumStatementSyntax = DirectCast(MyBase.VisitEnumStatement(node), EnumStatementSyntax)
        If NeedsPrivate(node, node.Modifiers) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function

    Public Overrides Function VisitDelegateStatement(node As DelegateStatementSyntax) As SyntaxNode
        Dim visited As DelegateStatementSyntax = DirectCast(MyBase.VisitDelegateStatement(node), DelegateStatementSyntax)
        If NeedsPrivate(node, node.Modifiers) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function

    Public Overrides Function VisitPropertyStatement(node As PropertyStatementSyntax) As SyntaxNode
        Dim visited As PropertyStatementSyntax = DirectCast(MyBase.VisitPropertyStatement(node), PropertyStatementSyntax)
        visited = visited.WithModifiers(WithoutNotOverridableInSealedClass(node, visited.Modifiers))
        If IsInInterface(node) Then
            Return visited.WithModifiers(WithoutPublic(visited.Modifiers))
        End If
        If node.HasAnnotation(PrivateByDefault) AndAlso NeedsPrivate(node, node.Modifiers) AndAlso Not node.Modifiers.Any(SyntaxKind.OverridesKeyword) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function

    Public Overrides Function VisitSubNewStatement(node As SubNewStatementSyntax) As SyntaxNode
        Dim visited As SubNewStatementSyntax = DirectCast(MyBase.VisitSubNewStatement(node), SubNewStatementSyntax)
        If node.HasAnnotation(PrivateByDefault) AndAlso NeedsPrivate(node, node.Modifiers) AndAlso Not node.Modifiers.Any(SyntaxKind.SharedKeyword) Then
            Return WithPrivate(visited, visited.AttributeLists, Function(n) n.Modifiers, Function(n, m) n.WithModifiers(m))
        End If
        Return visited
    End Function
End Class
