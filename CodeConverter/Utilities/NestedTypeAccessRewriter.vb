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
