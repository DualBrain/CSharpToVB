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
                Public HasReturn As Boolean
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
                Dim jumps As New List(Of String)
                Dim text As String
                Select Case info.Mode
                    Case AwaitUsingMode.Blocking
                        text = $"Try{vbCrLf}Placeholder(){vbCrLf}Finally{vbCrLf}{guarded}{info.Name}.DisposeAsync().GetAwaiter().GetResult(){vbCrLf}{guardEnd}End Try{vbCrLf}"
                    Case Else
                        If info.Mode = AwaitUsingMode.Returning Then
                            Dim outcomeType As String = If(info.ReturnType Is Nothing, "Integer", $"(Integer, {info.ReturnType})")
                            result.Add(Factory.ParseExecutableStatement($"Dim {info.OutcomeName} As {outcomeType} = Nothing{vbCrLf}"))
                            statements = {ParseAsyncStatement($"{info.OutcomeName} = Await (Async Function() As Task(Of {outcomeType}){vbCrLf}Placeholder(){vbCrLf}{If(info.ReturnType Is Nothing, "Return 0", "Return (0, Nothing)")}{vbCrLf}End Function)(){vbCrLf}")}
                            statements = Me.ReplaceAwaitUsingBody(statements.First(), body, info, jumps)
                        End If
                        text = $"Dim {info.PendingName} As Exception = Nothing{vbCrLf}Try{vbCrLf}Placeholder(){vbCrLf}Catch {info.FailureName} As Exception{vbCrLf}{info.PendingName} = {info.FailureName}{vbCrLf}End Try{vbCrLf}" &
                               $"{guarded}Await {info.Name}.DisposeAsync(){vbCrLf}{guardEnd}" &
                               $"If {info.PendingName} IsNot Nothing Then{vbCrLf}System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture({info.PendingName}).Throw(){vbCrLf}End If{vbCrLf}"
                End Select
                Dim template As VBS.MethodBlockSyntax = DirectCast(Factory.ParseCompilationUnit($"Async Sub T(){vbCrLf}{text}End Sub{vbCrLf}").DescendantNodes().First(Function(n As SyntaxNode) TypeOf n Is VBS.MethodBlockSyntax), VBS.MethodBlockSyntax)
                Dim placeholder As VBS.StatementSyntax = template.DescendantNodes().OfType(Of VBS.ExpressionStatementSyntax).First(Function(st As VBS.ExpressionStatementSyntax) st.ToString.Trim = "Placeholder()")
                result.AddRange(template.ReplaceNode(placeholder, statements.Select(Function(st As VBS.StatementSyntax) st.WithTrailingEol)).Statements)
                If info.Mode = AwaitUsingMode.Returning Then
                    ' what the body did is done again where the body was
                    Dim code As String = If(info.ReturnType Is Nothing, info.OutcomeName, info.OutcomeName & ".Item1")
                    If info.HasReturn Then
                        result.Add(Factory.ParseExecutableStatement(If(info.ReturnType Is Nothing,
                                                                        $"If {code} = 1 Then{vbCrLf}Return{vbCrLf}End If{vbCrLf}",
                                                                        $"If {code} = 1 Then{vbCrLf}Return {info.OutcomeName}.Item2{vbCrLf}End If{vbCrLf}")))
                    End If
                    For index As Integer = 0 To jumps.Count - 1
                        result.Add(Factory.ParseExecutableStatement($"If {code} = {index + 2} Then{vbCrLf}{jumps(index)}{vbCrLf}End If{vbCrLf}"))
                    Next
                End If
                Return result
            End Function

            Private Shared Function ParseAsyncStatement(text As String) As VBS.StatementSyntax
                Return DirectCast(Factory.ParseCompilationUnit($"Async Sub T(){vbCrLf}{text}End Sub{vbCrLf}").DescendantNodes().First(Function(n As SyntaxNode) TypeOf n Is VBS.MethodBlockSyntax), VBS.MethodBlockSyntax).Statements(0)
            End Function

            ''' <summary>
            ''' The statement that assigns what the body returns, the body takes the place of the placeholder in the async function it holds, its returns tell that the body returned.
            ''' </summary>
            Private Function ReplaceAwaitUsingBody(assignment As VBS.StatementSyntax, body As IEnumerable(Of VBS.StatementSyntax), info As AwaitUsingInfo, jumps As List(Of String)) As IEnumerable(Of VBS.StatementSyntax)
                Dim labels As New HashSet(Of String)(body.SelectMany(Function(st As VBS.StatementSyntax) st.DescendantNodesAndSelf().OfType(Of VBS.LabelStatementSyntax)).Select(Function(l As VBS.LabelStatementSyntax) l.LabelToken.ValueText), StringComparer.OrdinalIgnoreCase)
                Dim rewritten As List(Of VBS.StatementSyntax) = body.Select(
                    Function(st As VBS.StatementSyntax) DirectCast(st.ReplaceNodes(
                        st.DescendantNodesAndSelf().OfType(Of VBS.StatementSyntax).Where(Function(j As VBS.StatementSyntax) LeavesBody(j, labels)),
                        Function(j As VBS.StatementSyntax, unused As VBS.StatementSyntax) As VBS.StatementSyntax
                            Dim returned As VBS.ReturnStatementSyntax = TryCast(j, VBS.ReturnStatementSyntax)
                            Dim code As Integer = 1
                            If returned Is Nothing Then
                                Dim key As String = JumpText(j)
                                If Not jumps.Contains(key) Then
                                    jumps.Add(key)
                                End If
                                code = jumps.IndexOf(key) + 2
                            End If
                            If info.ReturnType Is Nothing Then
                                Return Factory.ReturnStatement(Factory.ParseExpression(code.ToString(Globalization.CultureInfo.InvariantCulture))).WithTriviaFrom(j)
                            End If
                            Dim value As String = If(returned?.Expression Is Nothing, "Nothing", returned.Expression.WithoutTrivia.ToString)
                            Return Factory.ReturnStatement(Factory.ParseExpression($"({code}, {value})")).WithTriviaFrom(j)
                        End Function), VBS.StatementSyntax)).ToList()
                info.HasReturn = rewritten.Any(Function(st As VBS.StatementSyntax) True) AndAlso body.Any(Function(st As VBS.StatementSyntax) st.DescendantNodesAndSelf().OfType(Of VBS.ReturnStatementSyntax).Any(Function(r As VBS.ReturnStatementSyntax) LeavesBody(r, labels)))
                Dim placeholder As VBS.StatementSyntax = assignment.DescendantNodes().OfType(Of VBS.ExpressionStatementSyntax).First(Function(st As VBS.ExpressionStatementSyntax) st.ToString.Trim = "Placeholder()")
                Return {assignment.ReplaceNode(placeholder, rewritten.Select(Function(st As VBS.StatementSyntax) st.WithTrailingEol))}
            End Function

            ''' <summary>
            ''' Whether a statement leaves the body it is in: a return, or an exit or continue of a loop or select that is not in the body.
            ''' </summary>
            Private Shared Function JumpText(statement As VBS.StatementSyntax) As String
                Select Case statement.Kind
                    Case VB.SyntaxKind.GoToStatement
                        Return "GoTo " & DirectCast(statement, VBS.GoToStatementSyntax).Label.ToString.Trim
                    Case VB.SyntaxKind.ExitForStatement
                        Return "Exit For"
                    Case VB.SyntaxKind.ContinueForStatement
                        Return "Continue For"
                    Case VB.SyntaxKind.ExitWhileStatement
                        Return "Exit While"
                    Case VB.SyntaxKind.ContinueWhileStatement
                        Return "Continue While"
                    Case VB.SyntaxKind.ExitDoStatement
                        Return "Exit Do"
                    Case VB.SyntaxKind.ContinueDoStatement
                        Return "Continue Do"
                    Case Else
                        Return "Exit Select"
                End Select
            End Function

            Private Shared Function LeavesBody(statement As VBS.StatementSyntax, labels As HashSet(Of String)) As Boolean
                If statement.Ancestors().OfType(Of VBS.LambdaExpressionSyntax).Any() Then
                    Return False
                End If
                If TypeOf statement Is VBS.ReturnStatementSyntax Then
                    Return True
                End If
                If TypeOf statement Is VBS.GoToStatementSyntax Then
                    Return Not labels.Contains(DirectCast(statement, VBS.GoToStatementSyntax).Label.LabelToken.ValueText)
                End If
                Dim blockType As Type
                Select Case statement.Kind
                    Case VB.SyntaxKind.ExitForStatement, VB.SyntaxKind.ContinueForStatement
                        Return Not statement.Ancestors().Any(Function(a As SyntaxNode) TypeOf a Is VBS.ForBlockSyntax OrElse TypeOf a Is VBS.ForEachBlockSyntax)
                    Case VB.SyntaxKind.ExitWhileStatement, VB.SyntaxKind.ContinueWhileStatement
                        blockType = GetType(VBS.WhileBlockSyntax)
                    Case VB.SyntaxKind.ExitDoStatement, VB.SyntaxKind.ContinueDoStatement
                        blockType = GetType(VBS.DoLoopBlockSyntax)
                    Case VB.SyntaxKind.ExitSelectStatement
                        blockType = GetType(VBS.SelectBlockSyntax)
                    Case Else
                        Return False
                End Select
                Return Not statement.Ancestors().Any(Function(a As SyntaxNode) blockType.IsInstanceOfType(a))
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
