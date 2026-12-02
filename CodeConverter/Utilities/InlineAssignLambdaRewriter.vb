' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory

''' <summary>
''' () => a[i] = v is a value in C#, VB has no assignment that is a value so the converter calls its inline assignment method, which VB warns is obsolete.
''' A function that assigns and then returns what it assigned says the same without it, when what is assigned to has nothing in it that runs code twice.
''' </summary>
Friend Class InlineAssignLambdaRewriter
    Inherits VisualBasicSyntaxRewriter

    ' the method is only written for a type that needed it, when the lambdas were all it was for it goes
    Private Shared Function WithoutUnusedHelper(Of T As TypeBlockSyntax)(block As T) As T
        Dim helper As MethodBlockSyntax = block.Members.OfType(Of MethodBlockSyntax)().FirstOrDefault(Function(m As MethodBlockSyntax) m.SubOrFunctionStatement.Identifier.ValueText = "__InlineAssignHelper")
        If helper Is Nothing Then
            Return block
        End If
        Dim used As Boolean = block.DescendantNodes().OfType(Of IdentifierNameSyntax)().Any(Function(i As IdentifierNameSyntax) i.Identifier.ValueText = "__InlineAssignHelper" AndAlso Not helper.Span.Contains(i.Span))
        If used Then
            Return block
        End If
        Return DirectCast(block.RemoveNode(helper, SyntaxRemoveOptions.KeepNoTrivia), T)
    End Function

    Public Overrides Function VisitClassBlock(node As ClassBlockSyntax) As SyntaxNode
        Return WithoutUnusedHelper(DirectCast(MyBase.VisitClassBlock(node), ClassBlockSyntax))
    End Function

    Public Overrides Function VisitStructureBlock(node As StructureBlockSyntax) As SyntaxNode
        Return WithoutUnusedHelper(DirectCast(MyBase.VisitStructureBlock(node), StructureBlockSyntax))
    End Function

    Public Overrides Function VisitModuleBlock(node As ModuleBlockSyntax) As SyntaxNode
        Return WithoutUnusedHelper(DirectCast(MyBase.VisitModuleBlock(node), ModuleBlockSyntax))
    End Function

    Public Overrides Function VisitSingleLineLambdaExpression(node As SingleLineLambdaExpressionSyntax) As SyntaxNode
        Dim visited As SingleLineLambdaExpressionSyntax = DirectCast(MyBase.VisitSingleLineLambdaExpression(node), SingleLineLambdaExpressionSyntax)
        If Not visited.IsKind(SyntaxKind.SingleLineFunctionLambdaExpression) Then
            Return visited
        End If
        Dim assignCall As InvocationExpressionSyntax = TryCast(visited.Body, InvocationExpressionSyntax)
        Dim name As IdentifierNameSyntax = TryCast(assignCall?.Expression, IdentifierNameSyntax)
        If name Is Nothing OrElse name.Identifier.ValueText <> "__InlineAssignHelper" OrElse assignCall.ArgumentList.Arguments.Count <> 2 Then
            Return visited
        End If
        Dim target As ExpressionSyntax = DirectCast(assignCall.ArgumentList.Arguments(0), SimpleArgumentSyntax).Expression
        ' a assignCall in the target (other than an index) would run twice
        If target.DescendantNodesAndSelf().OfType(Of InvocationExpressionSyntax)().Any(Function(i As InvocationExpressionSyntax) Not (i Is target OrElse TypeOf i.Expression Is IdentifierNameSyntax OrElse TypeOf i.Expression Is MemberAccessExpressionSyntax) OrElse i IsNot target) Then
            Return visited
        End If
        Dim value As ExpressionSyntax = DirectCast(assignCall.ArgumentList.Arguments(1), SimpleArgumentSyntax).Expression
        Dim targetText As String = target.WithoutTrivia().ToString()
        Dim text As String = visited.SubOrFunctionHeader.WithoutTrivia().ToString() & vbCrLf &
                             targetText & " = " & value.WithoutTrivia().ToString() & vbCrLf &
                             "Return " & targetText & vbCrLf &
                             "End Function"
        Dim lambda As ExpressionSyntax = Factory.ParseExpression(text)
        If lambda.ContainsDiagnostics Then
            Return visited
        End If
        Return lambda.WithTriviaFrom(visited)
    End Function

End Class
