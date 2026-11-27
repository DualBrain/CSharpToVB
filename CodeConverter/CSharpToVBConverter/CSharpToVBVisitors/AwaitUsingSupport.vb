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
            ''' How the dispose of an await using is written. VB can't await in a Finally block.
            ''' Pending: the exception is taken out of a Try block, the resource is disposed, the exception is thrown again.
            ''' Returning: the body also contains returns, it runs as an async function that tells whether it returned (and what), which is checked after disposing.
            ''' Blocking: the body leaves by other jumps, the Finally block waits for the dispose.
            ''' </summary>
            Friend Enum AwaitUsingMode
                Pending
                Returning
                Blocking
            End Enum

            Friend NotInheritable Class AwaitUsingInfo
                Public Name As String
                Public IsValueType As Boolean
                Public Mode As AwaitUsingMode
                ''' <summary>The type a returning body returns, Nothing when it returns no value.</summary>
                Public ReturnType As String
                Public PendingName As String
                Public FailureName As String
                Public OutcomeName As String
            End Class

            Friend Const AwaitUsingAnnotationKind As String = "awaitUsing"

            Friend ReadOnly _awaitUsings As New List(Of AwaitUsingInfo)

            ''' <summary>
            ''' An empty statement that stands where the rest of the block is to be wrapped, once the block is complete (a using declaration).
            ''' </summary>
            Friend Function CreateAwaitUsingMarker(info As AwaitUsingInfo) As VBS.StatementSyntax
                _awaitUsings.Add(info)
                Return Factory.EmptyStatement.WithAdditionalAnnotations(New SyntaxAnnotation(AwaitUsingAnnotationKind, (_awaitUsings.Count - 1).ToString(Globalization.CultureInfo.InvariantCulture))).WithTrailingEol
            End Function

            ''' <summary>
            ''' The statements that dispose of one resource after the body, the declaration of the resource is not among them.
            ''' </summary>
            Friend Function WrapAwaitUsing(info As AwaitUsingInfo, body As IEnumerable(Of VBS.StatementSyntax)) As List(Of VBS.StatementSyntax)
                Dim guarded As String = If(info.IsValueType, "", $"If {info.Name} IsNot Nothing Then{vbCrLf}")
                Dim guardEnd As String = If(info.IsValueType, "", $"End If{vbCrLf}")
                Dim statements As IEnumerable(Of VBS.StatementSyntax) = body
                Dim result As New List(Of VBS.StatementSyntax)
                Dim text As String
                Select Case info.Mode
                    Case AwaitUsingMode.Blocking
                        text = $"Try{vbCrLf}Placeholder(){vbCrLf}Finally{vbCrLf}{guarded}{info.Name}.DisposeAsync().GetAwaiter().GetResult(){vbCrLf}{guardEnd}End Try{vbCrLf}"
                    Case Else
                        If info.Mode = AwaitUsingMode.Returning Then
                            Dim outcomeType As String = If(info.ReturnType Is Nothing, "Boolean", $"(Boolean, {info.ReturnType})")
                            result.Add(Factory.ParseExecutableStatement($"Dim {info.OutcomeName} As {outcomeType} = Nothing{vbCrLf}"))
                            statements = {ParseAsyncStatement($"{info.OutcomeName} = Await (Async Function() As Task(Of {outcomeType}){vbCrLf}Placeholder(){vbCrLf}{If(info.ReturnType Is Nothing, "Return False", "Return (False, Nothing)")}{vbCrLf}End Function)(){vbCrLf}")}
                            statements = Me.ReplaceAwaitUsingBody(statements.First(), body, info)
                        End If
                        text = $"Dim {info.PendingName} As Exception = Nothing{vbCrLf}Try{vbCrLf}Placeholder(){vbCrLf}Catch {info.FailureName} As Exception{vbCrLf}{info.PendingName} = {info.FailureName}{vbCrLf}End Try{vbCrLf}" &
                               $"{guarded}Await {info.Name}.DisposeAsync(){vbCrLf}{guardEnd}" &
                               $"If {info.PendingName} IsNot Nothing Then{vbCrLf}System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture({info.PendingName}).Throw(){vbCrLf}End If{vbCrLf}"
                End Select
                Dim template As VBS.MethodBlockSyntax = DirectCast(Factory.ParseCompilationUnit($"Async Sub T(){vbCrLf}{text}End Sub{vbCrLf}").DescendantNodes().First(Function(n As SyntaxNode) TypeOf n Is VBS.MethodBlockSyntax), VBS.MethodBlockSyntax)
                Dim placeholder As VBS.StatementSyntax = template.DescendantNodes().OfType(Of VBS.ExpressionStatementSyntax).First(Function(st As VBS.ExpressionStatementSyntax) st.ToString.Trim = "Placeholder()")
                result.AddRange(template.ReplaceNode(placeholder, statements.Select(Function(st As VBS.StatementSyntax) st.WithTrailingEol)).Statements)
                If info.Mode = AwaitUsingMode.Returning Then
                    result.Add(Factory.ParseExecutableStatement(If(info.ReturnType Is Nothing,
                                                                    $"If {info.OutcomeName} Then{vbCrLf}Return{vbCrLf}End If{vbCrLf}",
                                                                    $"If {info.OutcomeName}.Item1 Then{vbCrLf}Return {info.OutcomeName}.Item2{vbCrLf}End If{vbCrLf}")))
                End If
                Return result
            End Function

            Private Shared Function ParseAsyncStatement(text As String) As VBS.StatementSyntax
                Return DirectCast(Factory.ParseCompilationUnit($"Async Sub T(){vbCrLf}{text}End Sub{vbCrLf}").DescendantNodes().First(Function(n As SyntaxNode) TypeOf n Is VBS.MethodBlockSyntax), VBS.MethodBlockSyntax).Statements(0)
            End Function

            ''' <summary>
            ''' The statement that assigns what the body returns, the body takes the place of the placeholder in the async function it holds, its returns tell that the body returned.
            ''' </summary>
            Private Function ReplaceAwaitUsingBody(assignment As VBS.StatementSyntax, body As IEnumerable(Of VBS.StatementSyntax), info As AwaitUsingInfo) As IEnumerable(Of VBS.StatementSyntax)
                Dim rewritten As List(Of VBS.StatementSyntax) = body.Select(
                    Function(st As VBS.StatementSyntax) DirectCast(st.ReplaceNodes(
                        st.DescendantNodesAndSelf().OfType(Of VBS.ReturnStatementSyntax).Where(Function(r As VBS.ReturnStatementSyntax) Not r.Ancestors().OfType(Of VBS.LambdaExpressionSyntax).Any()),
                        Function(r As VBS.ReturnStatementSyntax, unused As VBS.ReturnStatementSyntax) As VBS.ReturnStatementSyntax
                            If info.ReturnType Is Nothing OrElse r.Expression Is Nothing Then
                                Return Factory.ReturnStatement(Factory.ParseExpression("True")).WithTriviaFrom(r)
                            End If
                            Return Factory.ReturnStatement(Factory.ParseExpression($"(True, {r.Expression.WithoutTrivia})")).WithTriviaFrom(r)
                        End Function), VBS.StatementSyntax)).ToList()
                Dim placeholder As VBS.StatementSyntax = assignment.DescendantNodes().OfType(Of VBS.ExpressionStatementSyntax).First(Function(st As VBS.ExpressionStatementSyntax) st.ToString.Trim = "Placeholder()")
                Return {assignment.ReplaceNode(placeholder, rewritten.Select(Function(st As VBS.StatementSyntax) st.WithTrailingEol))}
            End Function

            ''' <summary>
            ''' Wraps what follows each marker of a using declaration, from the last marker to the first so the wrapping nests.
            ''' </summary>
            Private Function ApplyAwaitUsingMarkers(blockStatements As SyntaxList(Of VBS.StatementSyntax)) As SyntaxList(Of VBS.StatementSyntax)
                Dim statements As List(Of VBS.StatementSyntax) = blockStatements.ToList()
                For index As Integer = statements.Count - 1 To 0 Step -1
                    Dim annotation As SyntaxAnnotation = statements(index).GetAnnotations(AwaitUsingAnnotationKind).FirstOrDefault()
                    If annotation Is Nothing Then
                        Continue For
                    End If
                    Dim info As AwaitUsingInfo = _awaitUsings(Integer.Parse(annotation.Data, Globalization.CultureInfo.InvariantCulture))
                    Dim wrapped As List(Of VBS.StatementSyntax) = Me.WrapAwaitUsing(info, statements.Skip(index + 1))
                    statements.RemoveRange(index, statements.Count - index)
                    statements.AddRange(wrapped)
                Next
                Return Factory.List(statements)
            End Function

        End Class

    End Class

End Namespace
