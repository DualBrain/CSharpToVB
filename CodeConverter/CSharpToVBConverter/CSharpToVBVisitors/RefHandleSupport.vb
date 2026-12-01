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
            ''' Ref locals that are written as a piece of VB text: the handle a ref returning method gave (x.Value), or an element of what
            ''' a call returned, which is only evaluated once.
            ''' </summary>
            Friend ReadOnly _refLocalTexts As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)

            ''' <summary>
            ''' A method that returns a ref and does more than hand out one variable: VB has no ref returns, it returns a RefCompat that holds
            ''' how to read and write the variable.
            ''' </summary>
            Friend Function IsRefHandleDeclaration(node As CSS.MethodDeclarationSyntax) As Boolean
                Return Me.IsRewriterOn(RewriterOptions.RefHandles) AndAlso TypeOf node.ReturnType Is CSS.RefTypeSyntax AndAlso GetRefReturnTarget(node) Is Nothing
            End Function

            Friend Function IsRefHandleMethod(method As IMethodSymbol) As Boolean
                If method Is Nothing OrElse Not method.ReturnsByRef Then
                    Return False
                End If
                Dim declaration As CSS.MethodDeclarationSyntax = method.OriginalDefinition.DeclaringSyntaxReferences.Select(Function(r As SyntaxReference) TryCast(r.GetSyntax, CSS.MethodDeclarationSyntax)).FirstOrDefault(Function(m As CSS.MethodDeclarationSyntax) m IsNot Nothing)
                Return declaration IsNot Nothing AndAlso IsRefHandleDeclaration(declaration)
            End Function

            ''' <summary>The method that a return ref statement is in, when it is one that returns a RefCompat.</summary>
            Friend Function EnclosingRefHandleMethod(node As SyntaxNode) As CSS.MethodDeclarationSyntax
                Dim owner As SyntaxNode = node.Ancestors().FirstOrDefault(Function(a As SyntaxNode) TypeOf a Is CSS.MethodDeclarationSyntax OrElse TypeOf a Is CSS.LocalFunctionStatementSyntax OrElse TypeOf a Is CSS.AnonymousFunctionExpressionSyntax OrElse TypeOf a Is CSS.AccessorDeclarationSyntax)
                Dim method As CSS.MethodDeclarationSyntax = TryCast(owner, CSS.MethodDeclarationSyntax)
                Return If(method IsNot Nothing AndAlso IsRefHandleDeclaration(method), method, Nothing)
            End Function

            ''' <summary>The ref locals that are variables holding a RefCompat: the name of the variable.</summary>
            Friend ReadOnly _refLocalHandles As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)

            ''' <summary>What a ref local that stands for an expression is written as, with the values that the variables of the expression had where it was made.</summary>
            Friend Function ConvertRefAlias(aliasSymbol As ISymbol, aliased As CSS.ExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim snapshots As Dictionary(Of ISymbol, String) = Nothing
                If Not _refLocalSnapshots.TryGetValue(aliasSymbol, snapshots) Then
                    Return aliased.Accept(Me)
                End If
                For Each pair As KeyValuePair(Of ISymbol, String) In snapshots
                    _parameterRenames(pair.Key) = pair.Value
                Next
                Try
                    Return aliased.Accept(Me)
                Finally
                    For Each pair As KeyValuePair(Of ISymbol, String) In snapshots
                        _parameterRenames.Remove(pair.Key)
                    Next
                End Try
            End Function

            Friend Function ValueTypeText(type As ITypeSymbol) As String
                Return If(type.IsTupleType, type.ToString.ConvertCsStringToName.ToString, type.ConvertToType.ToString).Trim
            End Function

            ''' <summary>
            ''' What a return ref statement hands out: the RefCompat that reads and writes the variable.
            ''' </summary>
            Friend Function CreateRefHandle(target As CSS.ExpressionSyntax, valueType As ITypeSymbol, isReadOnly As Boolean) As VBS.ExpressionSyntax
                Select Case True
                    Case TypeOf target Is CSS.RefExpressionSyntax
                        Return Me.CreateRefHandle(DirectCast(target, CSS.RefExpressionSyntax).Expression, valueType, isReadOnly)
                    Case TypeOf target Is CSS.ParenthesizedExpressionSyntax
                        Return Me.CreateRefHandle(DirectCast(target, CSS.ParenthesizedExpressionSyntax).Expression, valueType, isReadOnly)
                    Case TypeOf target Is CSS.ConditionalExpressionSyntax
                        Dim conditional As CSS.ConditionalExpressionSyntax = DirectCast(target, CSS.ConditionalExpressionSyntax)
                        Return Factory.ParseExpression($"If({conditional.Condition.Accept(Me).WithoutTrivia.NormalizeWhitespace()}, {Me.CreateRefHandle(conditional.WhenTrue, valueType, isReadOnly).WithoutTrivia}, {Me.CreateRefHandle(conditional.WhenFalse, valueType, isReadOnly).WithoutTrivia})")
                    Case TypeOf target Is CSS.InvocationExpressionSyntax AndAlso IsRefHandleMethod(TryCast(_semanticModel.GetSymbolInfo(target).Symbol, IMethodSymbol))
                        ' a handle is passed on as it is
                        Return DirectCast(target.Accept(Me), VBS.ExpressionSyntax)
                End Select
                Dim variableText As String = target.Accept(Me).WithoutTrivia.ToString
                Dim typeText As String = Me.ValueTypeText(valueType)
                If TypeOf target Is CSS.InvocationExpressionSyntax AndAlso Not isReadOnly Then
                    ' a method that hands out one variable has a Sub that stores into it
                    Dim store As VBS.StatementSyntax = Me.TryStoreIntoRefCall(target, TryCast(target.Accept(Me), VBS.ExpressionSyntax), "", "refValue")
                    If store IsNot Nothing Then
                        Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText}, Sub(refValue) {store.WithoutTrivia.ToString.Trim})")
                    End If
                End If
                If isReadOnly Then
                    Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText})")
                End If
                Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText}, Sub(refValue) {variableText} = refValue)")
            End Function

        End Class

    End Class

End Namespace
