' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public Class CSharpConverter

        Partial Friend Class NodesVisitor

            ''' <summary>
            ''' A lambda of VB can't use a ByRef parameter of the method around it. The method gets the parameter under another name and works on a variable
            ''' of the old name, which holds the value that came in and is stored back when the method ends.
            ''' A method that hands out a handle to the parameter keeps it as it is (a copy would not be the variable of the caller).
            ''' </summary>
            Friend Function CopyByRefParametersUsedInLambdas(ByRef header As VBS.MethodStatementSyntax, statements As SyntaxList(Of VBS.StatementSyntax)) As SyntaxList(Of VBS.StatementSyntax)
                If Not Me.IsRewriterOn(RewriterOptions.ByRefParameterCopy) OrElse header.ParameterList Is Nothing OrElse statements.Count = 0 Then
                    Return statements
                End If
                If header.AsClause IsNot Nothing AndAlso header.AsClause.ToString().Contains("RefCompat(Of", StringComparison.Ordinal) Then
                    Return statements
                End If
                Dim lambdas As List(Of VBS.LambdaExpressionSyntax) = statements.SelectMany(Function(s As VBS.StatementSyntax) s.DescendantNodesAndSelf().OfType(Of VBS.LambdaExpressionSyntax)).ToList()
                If lambdas.Count = 0 Then
                    Return statements
                End If
                Dim bodyText As String = String.Concat(statements.Select(Function(s As VBS.StatementSyntax) s.ToString()))
                Dim copies As New List(Of VBS.StatementSyntax)
                Dim writeBacks As New List(Of VBS.StatementSyntax)
                Dim parameters As SeparatedSyntaxList(Of VBS.ParameterSyntax) = header.ParameterList.Parameters
                For index As Integer = 0 To parameters.Count - 1
                    Dim parameter As VBS.ParameterSyntax = parameters(index)
                    Dim simpleType As VBS.SimpleAsClauseSyntax = TryCast(parameter.AsClause, VBS.SimpleAsClauseSyntax)
                    If simpleType Is Nothing OrElse Not parameter.Modifiers.Any(VB.SyntaxKind.ByRefKeyword) Then
                        Continue For
                    End If
                    Dim name As String = parameter.Identifier.Identifier.ValueText
                    Dim used As Boolean = lambdas.Any(Function(l As VBS.LambdaExpressionSyntax) l.DescendantNodes().OfType(Of VBS.IdentifierNameSyntax).Any(Function(i As VBS.IdentifierNameSyntax) String.Equals(i.Identifier.ValueText, name, StringComparison.OrdinalIgnoreCase)))
                    If Not used Then
                        Continue For
                    End If
                    Dim incoming As String = name & "_Ref"
                    Dim suffix As Integer = 1
                    Do While bodyText.Contains(incoming, StringComparison.OrdinalIgnoreCase)
                        suffix += 1
                        incoming = $"{name}_Ref{suffix}"
                    Loop
                    parameters = parameters.Replace(parameter, parameter.WithIdentifier(parameter.Identifier.WithIdentifier(Factory.Identifier(incoming))))
                    copies.Add(Factory.ParseExecutableStatement($"Dim {name} As {simpleType.Type.WithoutTrivia} = {incoming}{vbCrLf}").WithTrailingEol)
                    writeBacks.Add(Factory.ParseExecutableStatement($"{incoming} = {name}{vbCrLf}").WithTrailingEol)
                Next
                If copies.Count = 0 Then
                    Return statements
                End If
                header = header.WithParameterList(header.ParameterList.WithParameters(parameters))
                Dim tryBlock As VBS.TryBlockSyntax = Factory.TryBlock(Factory.TryStatement.WithTrailingEol,
                                                                       statements,
                                                                       catchBlocks:=Nothing,
                                                                       Factory.FinallyBlock(Factory.FinallyStatement.WithTrailingEol, Factory.List(writeBacks)),
                                                                       Factory.EndTryStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), TryKeyword)).WithTrailingEol
                copies.Add(tryBlock)
                Return Factory.List(copies)
            End Function

        End Class

    End Class

End Namespace
