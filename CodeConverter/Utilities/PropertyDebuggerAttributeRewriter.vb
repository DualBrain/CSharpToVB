' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory

''' <summary>
''' The debugger attributes of a property (DebuggerHidden, DebuggerStepThrough, DebuggerNonUserCode) are for its accessors, VB warns that they do nothing on the property itself
''' (BC40051), so they are written on the Get and the Set.
''' </summary>
Friend Class PropertyDebuggerAttributeRewriter
    Inherits VisualBasicSyntaxRewriter

    Private Shared Function IsDebuggerAttribute(attributeList As AttributeListSyntax) As Boolean
        Return attributeList.Attributes.Count > 0 AndAlso attributeList.Attributes.All(
            Function(a As AttributeSyntax)
                Dim name As String = a.Name.ToString().Split("."c).Last()
                Return name.StartsWith("Debugger", StringComparison.Ordinal) AndAlso
                       (name = "DebuggerHidden" OrElse name = "DebuggerHiddenAttribute" OrElse name = "DebuggerStepThrough" OrElse name = "DebuggerStepThroughAttribute" OrElse
                        name = "DebuggerNonUserCode" OrElse name = "DebuggerNonUserCodeAttribute")
            End Function)
    End Function

    Public Overrides Function VisitPropertyBlock(node As PropertyBlockSyntax) As SyntaxNode
        Dim result As PropertyBlockSyntax = DirectCast(MyBase.VisitPropertyBlock(node), PropertyBlockSyntax)
        Dim moved As List(Of AttributeListSyntax) = result.PropertyStatement.AttributeLists.Where(AddressOf IsDebuggerAttribute).ToList()
        If moved.Count = 0 OrElse result.Accessors.Count = 0 Then
            Return result
        End If
        Dim remaining As SyntaxList(Of AttributeListSyntax) = Factory.List(result.PropertyStatement.AttributeLists.Where(Function(l As AttributeListSyntax) Not moved.Contains(l)))
        ' the leading trivia (documentation) of the first attribute list stays with the property
        Dim leading As SyntaxTriviaList = result.PropertyStatement.GetLeadingTrivia
        Dim statement As PropertyStatementSyntax = result.PropertyStatement.WithAttributeLists(remaining)
        If remaining.Count = 0 Then
            Dim firstToken As SyntaxToken = statement.GetFirstToken()
            statement = statement.ReplaceToken(firstToken, firstToken.WithLeadingTrivia(leading))
        End If
        Dim accessors As New List(Of AccessorBlockSyntax)
        For Each accessor As AccessorBlockSyntax In result.Accessors
            Dim indent As SyntaxTriviaList = Factory.TriviaList(accessor.GetLeadingTrivia().Where(Function(t As SyntaxTrivia) t.IsKind(SyntaxKind.WhitespaceTrivia)))
            Dim attributeLists As SyntaxList(Of AttributeListSyntax) = Factory.List(moved.Select(Function(l As AttributeListSyntax) l.WithoutLeadingTrivia().WithLeadingTrivia(Factory.TriviaList()).WithTrailingTrivia(Factory.Space)))
            Dim accessorStatement As AccessorStatementSyntax = accessor.AccessorStatement
            accessorStatement = accessorStatement.WithAttributeLists(accessorStatement.AttributeLists.AddRange(attributeLists))
            accessors.Add(accessor.WithAccessorStatement(accessorStatement))
        Next
        Return result.WithPropertyStatement(statement).WithAccessors(Factory.List(accessors))
    End Function

End Class
