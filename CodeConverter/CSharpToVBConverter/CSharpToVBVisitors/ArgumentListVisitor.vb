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
            Inherits CS.CSharpSyntaxVisitor(Of VB.VisualBasicSyntaxNode)

            Private Function VisitCsArguments(openToken As SyntaxToken, csArguments As SeparatedSyntaxList(Of CSS.ArgumentSyntax), closeToken As SyntaxToken) As VB.VisualBasicSyntaxNode
                If csArguments.Count = 0 Then
                    Return Factory.ArgumentList(Factory.SeparatedList(csArguments.Select(Function(a As CSS.ArgumentSyntax) DirectCast(a.Accept(Me), VBS.ArgumentSyntax))))
                End If
                Dim vbNodeList As New List(Of VBS.ArgumentSyntax)
                Dim separators As New List(Of SyntaxToken)
                For Each e As IndexClass(Of CSS.ArgumentSyntax) In csArguments.WithIndex
                    Dim argument As VBS.ArgumentSyntax = DirectCast(e.Value.Accept(Me), VBS.ArgumentSyntax)
                    vbNodeList.Add(argument.AdjustNodeTrivia(separatorFollows:=Not e.IsLast))
                    If Not e.IsLast Then
                        separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csArguments.GetSeparators()(e.Index)))
                    End If
                Next
                Dim openParenTokenWithTrivia As SyntaxToken = openParenToken.WithConvertedTriviaFrom(openToken)
                Dim closeParenTokenWithTrivia As SyntaxToken = CloseParenToken.WithConvertedTriviaFrom(closeToken)
                RestructureNodesAndSeparators(openParenTokenWithTrivia, vbNodeList, separators, closeParenTokenWithTrivia)
                Return Factory.ArgumentList(openParenTokenWithTrivia,
                                              Factory.SeparatedList(vbNodeList, separators),
                                              closeParenTokenWithTrivia
                                             )
            End Function

            ''' <summary>True when another overload of the same count takes a type at the place of the null that the type of the null does not convert to (VB takes Nothing for any of them).</summary>
            Private Function NullFitsOverloadsThatAreNotBases(index As Integer, called As IMethodSymbol, target As ITypeSymbol) As Boolean
                Return called.ContainingType.GetMembers(called.Name).OfType(Of IMethodSymbol).Any(Function(o As IMethodSymbol) o.Parameters.Length = called.Parameters.Length AndAlso index < o.Parameters.Length AndAlso
                    Not SymbolEqualityComparer.Default.Equals(o.Parameters(index).Type, target) AndAlso Not CType(_semanticModel.Compilation, CS.CSharpCompilation).ClassifyConversion(target, o.Parameters(index).Type).IsImplicit)
            End Function

            Private Function HasUnknownReceiverType(invocation As CSS.InvocationExpressionSyntax) As Boolean
                Dim memberAccess As CSS.MemberAccessExpressionSyntax = TryCast(invocation.Expression, CSS.MemberAccessExpressionSyntax)
                If memberAccess Is Nothing Then
                    Return False
                End If
                Dim receiverType As ITypeSymbol = _semanticModel.GetTypeInfo(memberAccess.Expression).Type
                Return receiverType Is Nothing OrElse receiverType.TypeKind = TypeKind.Error
            End Function

            ''' <summary>
            ''' null given to an Object parameter: a structure can't be null in C#, so an overload that takes one is not a candidate, VB would pick it with Nothing.
            ''' </summary>
            Private Function NullToObjectFitsStructureOverload(index As Integer, called As IMethodSymbol) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.ObjectNullAmongStructureOverloads) Then
                    Return False
                End If
                Return called.ContainingType.GetMembers(called.Name).OfType(Of IMethodSymbol).Any(
                    Function(o As IMethodSymbol) o.Parameters.Length = called.Parameters.Length AndAlso index < o.Parameters.Length AndAlso
                        o.Parameters(index).Type.IsValueType AndAlso o.Parameters(index).Type.OriginalDefinition.SpecialType <> SpecialType.System_Nullable_T)
            End Function

            Public Overrides Function VisitArgument(node As CSS.ArgumentSyntax) As VB.VisualBasicSyntaxNode
                Dim name As VBS.NameColonEqualsSyntax = Nothing
                Dim csExpression As CSS.ExpressionSyntax = node?.Expression
                Dim argumentWithTrivia As VBS.ExpressionSyntax
                Dim newLeadingTrivia As New SyntaxTriviaList
                Dim newTrailingTrivia As New SyntaxTriviaList
                Try
                    If (Not node.RefKindKeyword.IsKind(CS.SyntaxKind.None)) AndAlso node.RefKindKeyword.Text = "ref" Then
                        If Me.IsHandleArgument(node) Then
                            ' the parameter is a handle, the variable is handed over as one
                            Dim handleType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                            argumentWithTrivia = Me.CreateRefHandle(node.Expression, handleType, False).WithConvertedTriviaFrom(node.Expression)
                        Else
                            argumentWithTrivia = DirectCast(node.Expression.Accept(Me), VBS.ExpressionSyntax)
                        End If
                    ElseIf csExpression.IsKind(CS.SyntaxKind.CoalesceExpression) Then
                        Dim csBinaryExpression As CSS.BinaryExpressionSyntax = DirectCast(csExpression, CSS.BinaryExpressionSyntax)
                        If csBinaryExpression.Right.IsKind(CS.SyntaxKind.ThrowExpression) Then
                            Dim leftExpression As VBS.ExpressionSyntax = DirectCast(csBinaryExpression.Left.Accept(Me).WithConvertedTriviaFrom(csBinaryExpression.Left), VBS.ExpressionSyntax)
                            Dim rightExpression As VBS.ThrowStatementSyntax = DirectCast(csBinaryExpression.Right.Accept(Me).WithConvertedTriviaFrom(csBinaryExpression.Right), VBS.ThrowStatementSyntax)
                            Dim vbStatements As SyntaxList(Of VBS.StatementSyntax) = Factory.SingletonList(Of VBS.StatementSyntax)(rightExpression)

                            Dim condition As VBS.ExpressionSyntax = Factory.IsExpression(leftExpression, NothingExpression)
                            Dim ifBlock As VBS.SingleLineIfStatementSyntax = Factory.SingleLineIfStatement(condition,
                                                                                                              vbStatements,
                                                                                                              elseClause:=Nothing)
                            GetStatementWithIssues(node).AddMarker(ifBlock, StatementHandlingOption.PrependStatement, allowDuplicates:=False)
                            argumentWithTrivia = DirectCast(csBinaryExpression.Left.Accept(Me).WithConvertedTriviaFrom(csBinaryExpression.Left).AdjustNodeTrivia(separatorFollows:=True), VBS.ExpressionSyntax)
                        Else
                            argumentWithTrivia = DirectCast(csExpression.Accept(Me).AdjustNodeTrivia(separatorFollows:=True), VBS.ExpressionSyntax)
                        End If
                    ElseIf csExpression.IsKind(CS.SyntaxKind.IndexExpression) Then
                        Try
                            Dim offsetFromLength As VBS.ExpressionSyntax = CType(CType(csExpression, CSS.PrefixUnaryExpressionSyntax).Operand.Accept(Me), VBS.ExpressionSyntax)
                            Dim elementAccessExpression As CSS.ElementAccessExpressionSyntax = TryCast(node.Parent.Parent, CSS.ElementAccessExpressionSyntax)
                            Dim identName As VBS.IdentifierNameSyntax
                            If elementAccessExpression IsNot Nothing Then
                                ' x[^n] is x[x.Length - n] (x.Count - n for lists and other collections)
                                Dim indexedType As ITypeSymbol = _semanticModel.GetTypeInfo(elementAccessExpression.Expression).Type
                                Dim countName As String = "Length"
                                If indexedType IsNot Nothing AndAlso TypeOf indexedType IsNot IArrayTypeSymbol AndAlso indexedType.SpecialType <> SpecialType.System_String AndAlso
                                   indexedType.GetMembers("Count").OfType(Of IPropertySymbol).Concat(indexedType.AllInterfaces.SelectMany(Function(i As INamedTypeSymbol) i.GetMembers("Count").OfType(Of IPropertySymbol))).Any Then
                                    countName = "Count"
                                End If
                                Dim indexedExpression As String = elementAccessExpression.Expression.Accept(Me).WithoutTrivia.ToString
                                argumentWithTrivia = Factory.ParseExpression($"{indexedExpression}.{countName} - {offsetFromLength.WithoutTrivia}")
                            Else
                                Dim invocationExpression As CSS.InvocationExpressionSyntax = TryCast(node.Parent.Parent, CSS.InvocationExpressionSyntax)
                                identName = Factory.IdentifierName(MakeVbSafeName(CType(invocationExpression.Expression, CSS.MemberAccessExpressionSyntax).Expression.ToString))
                                argumentWithTrivia = Factory.BinaryExpression(VB.SyntaxKind.SubtractExpression,Factory.QualifiedName( identName,Factory.IdentifierName("Length")), MinusToken, right:=offsetFromLength)
                            End If
                        Catch ex As Exception
                            Throw UnexpectedValue(node.Parent.Parent, NameOf(node.Parent.Parent))
                        End Try
                    Else
                        Dim visualBasicSyntaxNode As VB.VisualBasicSyntaxNode = csExpression.Accept(Me)
                        If TypeOf visualBasicSyntaxNode Is VBS.LambdaExpressionSyntax Then
                            argumentWithTrivia = DirectCast(visualBasicSyntaxNode, VBS.ExpressionSyntax)
                            ' overloads that take other delegates (a Comparison and a comparer with in parameters) both fit a lambda in VB, the delegate that C# chose is named
                            Dim lambdaType As ITypeSymbol = _semanticModel.GetTypeInfo(csExpression).ConvertedType
                            Dim lambdaCall As IMethodSymbol = If(TypeOf node.Parent?.Parent Is CSS.InvocationExpressionSyntax, TryCast(_semanticModel.GetSymbolInfo(node.Parent.Parent).Symbol, IMethodSymbol), Nothing)
                            If lambdaCall IsNot Nothing AndAlso lambdaType IsNot Nothing AndAlso lambdaType.TypeKind = TypeKind.Delegate AndAlso lambdaCall.ContainingType IsNot Nothing AndAlso
                               lambdaCall.ContainingType.GetMembers(lambdaCall.Name).OfType(Of IMethodSymbol).Any(Function(o As IMethodSymbol) Not SymbolEqualityComparer.Default.Equals(o, lambdaCall.OriginalDefinition) AndAlso o.Parameters.Length = lambdaCall.Parameters.Length AndAlso
                                    o.Parameters.Zip(lambdaCall.OriginalDefinition.Parameters, Function(a As IParameterSymbol, b As IParameterSymbol) a.Type.TypeKind = TypeKind.Delegate AndAlso b.Type.TypeKind = TypeKind.Delegate AndAlso Not SymbolEqualityComparer.Default.Equals(a.Type.OriginalDefinition, b.Type.OriginalDefinition)).Any(Function(differs As Boolean) differs)) AndAlso
                               lambdaCall.ContainingType.GetMembers(lambdaCall.Name).OfType(Of IMethodSymbol).Count() > 1 Then
                                argumentWithTrivia = Factory.ObjectCreationExpression(Factory.ParseTypeName(lambdaType.ConvertToType.WithoutTrivia.ToString)).WithArgumentList(Factory.ArgumentList(Factory.SingletonSeparatedList(Of VBS.ArgumentSyntax)(Factory.SimpleArgument(argumentWithTrivia.WithoutTrivia)))).WithTriviaFrom(argumentWithTrivia)
                            End If
                        Else
                            argumentWithTrivia = DirectCast(visualBasicSyntaxNode.AdjustNodeTrivia(separatorFollows:=True), VBS.ExpressionSyntax)
                        End If
                        Dim tupleElementType As ITypeSymbol = If(TypeOf node.Parent Is CSS.TupleExpressionSyntax AndAlso argumentWithTrivia.IsKind(VB.SyntaxKind.AddressOfExpression), _semanticModel.GetTypeInfo(csExpression).ConvertedType, Nothing)
                        If tupleElementType IsNot Nothing AndAlso tupleElementType.TypeKind = TypeKind.Delegate Then
                            ' a method in a tuple that is given where a tuple of delegates is expected is the delegate, a tuple has no AddressOf
                            argumentWithTrivia = Factory.ParseExpression($"New {tupleElementType.ConvertToType.WithoutTrivia}(AddressOf {CType(argumentWithTrivia, VBS.UnaryExpressionSyntax).Operand.WithoutTrivia})").WithTriviaFrom(argumentWithTrivia)
                        ElseIf argumentWithTrivia.IsKind(VB.SyntaxKind.AddressOfExpression) AndAlso TypeOf node.Parent IsNot CSS.ArgumentListSyntax Then
                            argumentWithTrivia = CType(argumentWithTrivia, VBS.UnaryExpressionSyntax).Operand.WithTriviaFrom(argumentWithTrivia)
                        End If
                    End If

                    If TypeOf node.Parent Is CSS.ArgumentListSyntax AndAlso node.RefKindKeyword.IsKind(CS.SyntaxKind.None) AndAlso Not TypeOf argumentWithTrivia Is VBS.LambdaExpressionSyntax Then
                        ' null given where overloads of the same count take other types is the one of the parameter, VB finds the overloads equally specific
                        If csExpression.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                            Dim nullTarget As ITypeSymbol = _semanticModel.GetTypeInfo(csExpression).ConvertedType
                            Dim nullCalled As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node.Parent.Parent).Symbol, IMethodSymbol)
                            Dim unresolvedEquals As CSS.InvocationExpressionSyntax = TryCast(node.Parent.Parent, CSS.InvocationExpressionSyntax)
                            If unresolvedEquals IsNot Nothing AndAlso (nullCalled Is Nothing OrElse Me.HasUnknownReceiverType(unresolvedEquals)) AndAlso Me.IsRewriterOn(RewriterOptions.ObjectNullAmongStructureOverloads) AndAlso
                               unresolvedEquals.ArgumentList.Arguments.Count = 1 AndAlso TypeOf unresolvedEquals.Expression Is CSS.MemberAccessExpressionSyntax AndAlso
                               DirectCast(unresolvedEquals.Expression, CSS.MemberAccessExpressionSyntax).Name.Identifier.ValueText = "Equals" Then
                                ' the type of the receiver is not known (it is in a project that is not read), x.Equals(null) is Equals(object) for a structure, VB would take Equals(T)
                                argumentWithTrivia = Factory.ParseExpression("CType(Nothing, Object)").WithTriviaFrom(argumentWithTrivia)
                            End If
                            If nullTarget IsNot Nothing AndAlso nullCalled IsNot Nothing AndAlso nullCalled.ContainingType IsNot Nothing AndAlso
                               If(nullTarget.SpecialType <> SpecialType.System_Object, Me.NullFitsOverloadsThatAreNotBases(DirectCast(node.Parent, CSS.ArgumentListSyntax).Arguments.IndexOf(node), nullCalled, nullTarget),
                                  Me.NullToObjectFitsStructureOverload(DirectCast(node.Parent, CSS.ArgumentListSyntax).Arguments.IndexOf(node), nullCalled)) Then
                                argumentWithTrivia = Factory.ParseExpression($"CType(Nothing, {nullTarget.ConvertToType.WithoutTrivia})").WithTriviaFrom(argumentWithTrivia)
                            End If
                        End If
                        ' an enum given to an object parameter is boxed as the enum in C#, VB would pick an overload that takes its number, so the choice is made explicit
                        Dim enumInfo As TypeInfo = _semanticModel.GetTypeInfo(csExpression)
                        If enumInfo.Type?.TypeKind = TypeKind.Enum AndAlso enumInfo.ConvertedType?.SpecialType = SpecialType.System_Object Then
                            Dim called As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node.Parent.Parent).Symbol, IMethodSymbol)
                            If called IsNot Nothing AndAlso called.ContainingType.GetMembers(called.Name).OfType(Of IMethodSymbol).Count > 1 Then
                                argumentWithTrivia = Factory.ParseExpression($"CObj({argumentWithTrivia.WithoutTrivia})").WithTriviaFrom(argumentWithTrivia)
                            End If
                        End If
                    End If

                    If TypeOf node.Parent Is CSS.BracketedArgumentListSyntax Then
                        Dim typeInf As TypeInfo = _semanticModel.GetTypeInfo(csExpression)
                        If Not SymbolEqualityComparer.Default.Equals(typeInf.ConvertedType, typeInf.Type) Then
                            If typeInf.Type?.SpecialType = SpecialType.System_Char Then '
                                argumentWithTrivia = Factory.ParseExpression($"ChrW({argumentWithTrivia.WithoutTrivia})").WithTriviaFrom(argumentWithTrivia)
                            End If
                        End If
                    End If

                    If node.NameColon IsNot Nothing AndAlso TypeOf node.Parent Is CSS.ArgumentListSyntax Then
                        ' VB takes the array itself for a ParamArray that is named: tags: x is tags:={x} when x is one element
                        ' another argument that cannot be resolved leaves the candidates, one of which has the params parameter of that name
                        Dim calledInfo As SymbolInfo = _semanticModel.GetSymbolInfo(node.Parent.Parent)
                        Dim namedParameter As IParameterSymbol = Nothing
                        For Each candidate As ISymbol In If(calledInfo.Symbol IsNot Nothing, {calledInfo.Symbol}, calledInfo.CandidateSymbols.ToArray())
                            Dim candidateMethod As IMethodSymbol = TryCast(candidate, IMethodSymbol)
                            namedParameter = candidateMethod?.Parameters.FirstOrDefault(Function(p As IParameterSymbol) p.Name = node.NameColon.Name.Identifier.ValueText AndAlso p.IsParams)
                            If namedParameter IsNot Nothing Then
                                Exit For
                            End If
                        Next
                        If namedParameter IsNot Nothing AndAlso namedParameter.IsParams AndAlso TypeOf namedParameter.Type Is IArrayTypeSymbol Then
                            Dim argumentType As ITypeSymbol = _semanticModel.GetTypeInfo(csExpression).ConvertedType
                            If argumentType IsNot Nothing AndAlso Not SymbolEqualityComparer.Default.Equals(argumentType, namedParameter.Type) AndAlso Not argumentType.IsKind(SymbolKind.ErrorType) Then
                                argumentWithTrivia = Factory.ParseExpression($"{{{argumentWithTrivia.WithoutTrivia}}}").WithTriviaFrom(argumentWithTrivia)
                            End If
                        End If
                    End If

                    If node.NameColon IsNot Nothing Then
                        name = Factory.NameColonEquals(Me.ConvertParameterNameOfArgument(node.NameColon))
                    End If

                    If argumentWithTrivia.HasLeadingTrivia Then
                        For Each trivia As SyntaxTrivia In argumentWithTrivia.GetLeadingTrivia
                            Select Case trivia.RawKind
                                Case VB.SyntaxKind.WhitespaceTrivia, VB.SyntaxKind.EndOfLineTrivia,
                                     VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia,
                                     VB.SyntaxKind.IfDirectiveTrivia,
                                     VB.SyntaxKind.DisabledTextTrivia, VB.SyntaxKind.ElseDirectiveTrivia,
                                     VB.SyntaxKind.ElseIfDirectiveTrivia, VB.SyntaxKind.EndIfDirectiveTrivia
                                    newLeadingTrivia = newLeadingTrivia.Add(trivia)
                                Case VB.SyntaxKind.DisableWarningDirectiveTrivia
                                    GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                                Case VB.SyntaxKind.EnableWarningDirectiveTrivia
                                    GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=True)
                                Case VB.SyntaxKind.LineContinuationTrivia
                                    If newLeadingTrivia.Last.IsKind(VB.SyntaxKind.LineContinuationTrivia) Then
                                        Continue For
                                    End If
                                    newLeadingTrivia = newLeadingTrivia.Add(LineContinuation)
                                Case Else
                                    Throw UnexpectedValue(trivia.RawKind, "trivia.RawKind")
                            End Select
                        Next
                    End If
                    newTrailingTrivia = newTrailingTrivia.AddRange(argumentWithTrivia.GetTrailingTrivia)
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    Throw
                End Try
                argumentWithTrivia = argumentWithTrivia.WithLeadingTrivia(newLeadingTrivia).WithTrailingTrivia(SpaceTrivia)
                If name IsNot Nothing Then
                    Dim tempTrivia As SyntaxTriviaList = node.NameColon.GetLeadingTrivia.ConvertTriviaList()
                    tempTrivia = tempTrivia.AddRange(argumentWithTrivia.GetLeadingTrivia)
                    argumentWithTrivia = argumentWithTrivia.WithLeadingTrivia(SpaceTrivia)
                    name = name.WithLeadingTrivia(tempTrivia)
                End If
                Return Factory.SimpleArgument(name, argumentWithTrivia).WithTrailingTrivia(newTrailingTrivia)
            End Function

            Public Overrides Function VisitArgumentList(node As CSS.ArgumentListSyntax) As VB.VisualBasicSyntaxNode
                Dim converted As VB.VisualBasicSyntaxNode = Me.VisitCsArguments(node.OpenParenToken, node.Arguments, node.CloseParenToken)
                Return Me.MakeNamedParamsArgumentPositional(node, TryCast(converted, VBS.ArgumentListSyntax))
            End Function

            ''' <summary>
            ''' VB does not take a ParamArray by name (BC30588), so the arguments of a call that names one are written by position:
            ''' the parameters that were left out get their default value.
            ''' </summary>
            Private Function MakeNamedParamsArgumentPositional(node As CSS.ArgumentListSyntax, converted As VBS.ArgumentListSyntax) As VB.VisualBasicSyntaxNode
                If converted Is Nothing OrElse node.Parent Is Nothing OrElse converted.Arguments.Count <> node.Arguments.Count OrElse Not node.Arguments.Any(Function(a As CSS.ArgumentSyntax) a.NameColon IsNot Nothing) Then
                    Return converted
                End If
                Dim called As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node.Parent).Symbol, IMethodSymbol)
                If called Is Nothing OrElse called.Parameters.Length = 0 OrElse Not called.Parameters.Last.IsParams Then
                    Return converted
                End If
                Dim paramsName As String = called.Parameters.Last.Name
                If Not node.Arguments.Any(Function(a As CSS.ArgumentSyntax) a.NameColon IsNot Nothing AndAlso a.NameColon.Name.Identifier.ValueText = paramsName) Then
                    Return converted
                End If
                Dim positional As New List(Of VBS.ArgumentSyntax)
                Dim unnamedCount As Integer = node.Arguments.Where(Function(a As CSS.ArgumentSyntax) a.NameColon Is Nothing).Count()
                Dim csArguments As List(Of CSS.ArgumentSyntax) = node.Arguments.ToList()
                For parameterIndex As Integer = 0 To called.Parameters.Length - 1
                    Dim parameter As IParameterSymbol = called.Parameters(parameterIndex)
                    Dim csIndex As Integer
                    If parameterIndex < unnamedCount Then
                        csIndex = parameterIndex
                    Else
                        csIndex = csArguments.FindIndex(Function(a As CSS.ArgumentSyntax) a.NameColon IsNot Nothing AndAlso a.NameColon.Name.Identifier.ValueText = parameter.Name)
                    End If
                    If csIndex >= 0 Then
                        Dim simple As VBS.SimpleArgumentSyntax = TryCast(converted.Arguments(csIndex), VBS.SimpleArgumentSyntax)
                        If simple Is Nothing Then
                            Return converted
                        End If
                        positional.Add(Factory.SimpleArgument(simple.Expression.WithoutLeadingTrivia.WithoutTrailingTrivia))
                        Continue For
                    End If
                    Dim defaultValue As Object = If(parameter.HasExplicitDefaultValue, parameter.ExplicitDefaultValue, Nothing)
                    Dim defaultText As String
                    If TypeOf defaultValue Is Boolean Then
                        defaultText = If(CBool(defaultValue), "True", "False")
                    ElseIf TypeOf defaultValue Is String Then
                        defaultText = ControlChars.Quote & CStr(defaultValue).Replace(ControlChars.Quote, ControlChars.Quote & ControlChars.Quote) & ControlChars.Quote
                    ElseIf defaultValue IsNot Nothing AndAlso TypeOf defaultValue Is IConvertible AndAlso Not parameter.Type.TypeKind = TypeKind.Enum Then
                        defaultText = DirectCast(defaultValue, IConvertible).ToString(Globalization.CultureInfo.InvariantCulture)
                    Else
                        defaultText = "Nothing"
                    End If
                    positional.Add(Factory.SimpleArgument(Factory.ParseExpression(defaultText)))
                Next
                Dim separators As New List(Of SyntaxToken)
                For i As Integer = 1 To positional.Count - 1
                    separators.Add(CommaToken.WithTrailingTrivia(SpaceTrivia))
                Next
                Return converted.WithArguments(Factory.SeparatedList(positional, separators))
            End Function

            Public Overrides Function VisitBracketedArgumentList(node As CSS.BracketedArgumentListSyntax) As VB.VisualBasicSyntaxNode
                Return Me.VisitCsArguments(node.OpenBracketToken, node.Arguments, node.CloseBracketToken)
            End Function

            Public Overrides Function VisitOmittedTypeArgument(node As CSS.OmittedTypeArgumentSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.ParseTypeName("").WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitTypeArgumentList(node As CSS.TypeArgumentListSyntax) As VB.VisualBasicSyntaxNode
                Dim csVisitorArguments As SeparatedSyntaxList(Of CSS.TypeSyntax) = node.Arguments
                Debug.Assert(csVisitorArguments.Any, "VisitTypeArgumentList csVisitorArguments.Count = 0")
                Dim csSeparators As IEnumerable(Of SyntaxToken) = csVisitorArguments.GetSeparators
                Dim nodeList As New List(Of VBS.TypeSyntax)
                Dim separators As New List(Of SyntaxToken)
                For Each e As IndexClass(Of CSS.TypeSyntax) In csVisitorArguments.WithIndex
                    nodeList.Add(DirectCast(e.Value.Accept(Me), VBS.TypeSyntax))
                    If Not e.IsLast Then
                        separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(e.Index)))
                    End If
                Next
                Dim openParenTokenWithTrivia As SyntaxToken = openParenToken.WithConvertedTriviaFrom(node.LessThanToken)
                Dim closeParenTokenWithTrivia As SyntaxToken = CloseParenToken.WithConvertedTriviaFrom(node.GreaterThanToken)
                RestructureNodesAndSeparators(openParenTokenWithTrivia, nodeList, separators, closeParenTokenWithTrivia)
                Return Factory.TypeArgumentList(
                        openParenTokenWithTrivia,
                        OfKeyword.WithTrailingTrivia(SpaceTrivia),
                        Factory.SeparatedList(nodeList, separators),
                        closeParenTokenWithTrivia)
            End Function

        End Class

    End Class

End Namespace
