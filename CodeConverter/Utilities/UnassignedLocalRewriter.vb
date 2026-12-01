' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory

''' <summary>
''' C# knows that an out argument assigns the variable it is given. VB warns when a variable of a reference type or a structure is passed by reference
''' (BC42030, BC42108) before it was assigned, so a local whose first use is as an argument of a call is given Nothing.
''' </summary>
Friend Class UnassignedLocalRewriter
    Inherits VisualBasicSyntaxRewriter

    Public Overrides Function VisitLocalDeclarationStatement(node As LocalDeclarationStatementSyntax) As SyntaxNode
        Dim result As LocalDeclarationStatementSyntax = DirectCast(MyBase.VisitLocalDeclarationStatement(node), LocalDeclarationStatementSyntax)
        If node.Declarators.Count <> 1 OrElse Not node.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(SyntaxKind.DimKeyword)) Then
            Return result
        End If
        Dim declarator As VariableDeclaratorSyntax = node.Declarators(0)
        Dim asClause As SimpleAsClauseSyntax = TryCast(declarator.AsClause, SimpleAsClauseSyntax)
        If declarator.Initializer IsNot Nothing OrElse asClause Is Nothing OrElse declarator.Names.Count <> 1 OrElse declarator.Names(0).ArrayBounds IsNot Nothing OrElse
           (TypeOf asClause.Type Is PredefinedTypeSyntax AndAlso IsValueKeyword(DirectCast(asClause.Type, PredefinedTypeSyntax))) Then
            Return result
        End If
        If node.Parent Is Nothing OrElse Not IsPassedBeforeItIsAssigned(node, declarator.Names(0).Identifier.ValueText) Then
            Return result
        End If
        Dim newDeclarator As VariableDeclaratorSyntax = result.Declarators(0).WithInitializer(
            Factory.EqualsValue(Factory.NothingLiteralExpression(Factory.Token(SyntaxKind.NothingKeyword))).WithLeadingTrivia(Factory.Space))
        Dim trailing As SyntaxTriviaList = newDeclarator.GetTrailingTrivia
        Return result.WithDeclarators(Factory.SingletonSeparatedList(newDeclarator.WithAsClause(asClause.WithTrailingTrivia(Factory.TriviaList())).WithTrailingTrivia(trailing)))
    End Function

    Private Shared Function IsValueKeyword(type As PredefinedTypeSyntax) As Boolean
        Return Not type.Keyword.IsKind(SyntaxKind.StringKeyword, SyntaxKind.ObjectKeyword)
    End Function

    ''' <summary>True when the name is given as an argument of a call after the declaration, and no statement of its own assigned it first.</summary>
    Private Shared Function IsPassedBeforeItIsAssigned(declaration As LocalDeclarationStatementSyntax, name As String) As Boolean
        Dim following As Boolean = False
        For Each sibling As SyntaxNode In declaration.Parent.ChildNodes()
            If sibling Is declaration Then
                following = True
                Continue For
            End If
            If Not following Then
                Continue For
            End If
            ' assigned by a statement of its own before anything else, nothing to warn about
            Dim assignment As AssignmentStatementSyntax = TryCast(sibling, AssignmentStatementSyntax)
            If assignment IsNot Nothing AndAlso assignment.IsKind(SyntaxKind.SimpleAssignmentStatement) AndAlso TypeOf assignment.Left Is IdentifierNameSyntax AndAlso
               String.Equals(DirectCast(assignment.Left, IdentifierNameSyntax).Identifier.ValueText, name, StringComparison.OrdinalIgnoreCase) Then
                Return False
            End If
            For Each identifier As IdentifierNameSyntax In sibling.DescendantNodesAndSelf().OfType(Of IdentifierNameSyntax)()
                If Not String.Equals(identifier.Identifier.ValueText, name, StringComparison.OrdinalIgnoreCase) Then
                    Continue For
                End If
                Dim argument As SimpleArgumentSyntax = TryCast(identifier.Parent, SimpleArgumentSyntax)
                If argument IsNot Nothing AndAlso argument.Expression Is identifier AndAlso TypeOf argument.Parent Is ArgumentListSyntax Then
                    Return True
                End If
            Next
        Next
        Return False
    End Function

End Class
