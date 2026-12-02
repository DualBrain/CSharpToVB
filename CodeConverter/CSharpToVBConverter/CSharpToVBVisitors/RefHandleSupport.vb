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

            '''<summary>
            '''A ref parameter of a method that returns a handle, when the method hands out the parameter itself (return ref node). VB can't capture a ByRef
            '''parameter in the lambdas of a handle, so the parameter is a handle too: the callers pass the handle of their variable.
            '''</summary>
            Friend Function IsHandleParameter(node As CSS.ParameterSyntax) As Boolean
                If node Is Nothing OrElse Not Me.IsRewriterOn(RewriterOptions.RefHandleParameters) OrElse Not node.Modifiers.Any(CS.SyntaxKind.RefKeyword) Then
                    Return False
                End If
                Dim method As CSS.MethodDeclarationSyntax = TryCast(node.Parent?.Parent, CSS.MethodDeclarationSyntax)
                If method Is Nothing OrElse Not Me.IsRefHandleDeclaration(method) OrElse method.Modifiers.Any(CS.SyntaxKind.AbstractKeyword) OrElse method.Modifiers.Any(CS.SyntaxKind.VirtualKeyword) OrElse method.Modifiers.Any(CS.SyntaxKind.OverrideKeyword) Then
                    Return False
                End If
                Dim targets As New List(Of CSS.ExpressionSyntax)
                For Each handedOut As CSS.RefExpressionSyntax In method.DescendantNodes().OfType(Of CSS.RefExpressionSyntax)
                    If TypeOf handedOut.Parent Is CSS.ReturnStatementSyntax OrElse TypeOf handedOut.Parent Is CSS.ArrowExpressionClauseSyntax Then
                        Me.CollectRefTargets(handedOut, targets)
                    End If
                Next
                Return targets.OfType(Of CSS.IdentifierNameSyntax).Any(Function(i As CSS.IdentifierNameSyntax) String.Equals(i.Identifier.ValueText, node.Identifier.ValueText, StringComparison.Ordinal))
            End Function

            Private Sub CollectRefTargets(expression As CSS.ExpressionSyntax, targets As List(Of CSS.ExpressionSyntax))
                Select Case True
                    Case TypeOf expression Is CSS.RefExpressionSyntax
                        Me.CollectRefTargets(DirectCast(expression, CSS.RefExpressionSyntax).Expression, targets)
                    Case TypeOf expression Is CSS.ParenthesizedExpressionSyntax
                        Me.CollectRefTargets(DirectCast(expression, CSS.ParenthesizedExpressionSyntax).Expression, targets)
                    Case TypeOf expression Is CSS.ConditionalExpressionSyntax
                        Me.CollectRefTargets(DirectCast(expression, CSS.ConditionalExpressionSyntax).WhenTrue, targets)
                        Me.CollectRefTargets(DirectCast(expression, CSS.ConditionalExpressionSyntax).WhenFalse, targets)
                    Case Else
                        targets.Add(expression)
                End Select
            End Sub

            '''<summary>A ref argument for a parameter that is a handle: the handle of the variable is passed.</summary>
            Friend Function IsHandleArgument(node As CSS.ArgumentSyntax) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.RefHandleParameters) OrElse Not node.RefKindKeyword.IsKind(CS.SyntaxKind.RefKeyword) OrElse Not TypeOf node.Parent Is CSS.ArgumentListSyntax Then
                    Return False
                End If
                Dim called As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node.Parent.Parent).Symbol, IMethodSymbol)
                If called Is Nothing OrElse called.MethodKind = MethodKind.ReducedExtension Then
                    Return False
                End If
                Dim declaration As CSS.MethodDeclarationSyntax = called.OriginalDefinition.DeclaringSyntaxReferences.Select(Function(r As SyntaxReference) TryCast(r.GetSyntax, CSS.MethodDeclarationSyntax)).FirstOrDefault(Function(m As CSS.MethodDeclarationSyntax) m IsNot Nothing)
                If declaration Is Nothing Then
                    Return False
                End If
                Dim index As Integer
                If node.NameColon IsNot Nothing Then
                    index = declaration.ParameterList.Parameters.IndexOf(Function(p As CSS.ParameterSyntax) String.Equals(p.Identifier.ValueText, node.NameColon.Name.Identifier.ValueText, StringComparison.Ordinal))
                Else
                    index = DirectCast(node.Parent, CSS.ArgumentListSyntax).Arguments.IndexOf(node)
                End If
                Return index >= 0 AndAlso index < declaration.ParameterList.Parameters.Count AndAlso Me.IsHandleParameter(declaration.ParameterList.Parameters(index))
            End Function

            '''<summary>The name of the variable that holds the handle of a ref local or a handle parameter, or Nothing.</summary>
            Friend Function HandleNameOf(target As CSS.ExpressionSyntax) As String
                Dim symbol As ISymbol = _semanticModel.GetSymbolInfo(target).Symbol
                Dim handleName As String = Nothing
                If symbol IsNot Nothing AndAlso _refLocalHandles.TryGetValue(symbol, handleName) Then
                    Return handleName
                End If
                Return Nothing
            End Function

            ''' <summary>
            ''' Unsafe.AreSame(ref a[i], ref b[j]) of elements of arrays and spans: VB passes the values, so the places are compared, the array and the index.
            ''' </summary>
            Friend Function TryAreSameElements(node As CSS.InvocationExpressionSyntax) As VBS.ExpressionSyntax
                If Not _originalRequest.IsProjectConversion OrElse Not Me.IsRewriterOn(RewriterOptions.SpanShim) OrElse Not Me.IsRewriterOn(RewriterOptions.ElementIdentity) OrElse node.ArgumentList.Arguments.Count <> 2 Then
                    Return Nothing
                End If
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If method Is Nothing OrElse method.Name <> "AreSame" OrElse method.ContainingType Is Nothing OrElse method.ContainingType.ToDisplayString() <> "System.Runtime.CompilerServices.Unsafe" Then
                    Return Nothing
                End If
                Dim parts As New List(Of String)
                For Each argument As CSS.ArgumentSyntax In node.ArgumentList.Arguments
                    Dim expression As CSS.ExpressionSyntax = argument.Expression
                    Dim vbElement As VB.VisualBasicSyntaxNode = Nothing
                    Dim aliased As CSS.ExpressionSyntax = Nothing
                    If TypeOf expression Is CSS.IdentifierNameSyntax Then
                        Dim aliasSymbol As ISymbol = _semanticModel.GetSymbolInfo(expression).Symbol
                        Dim keptText As String = Nothing
                        If aliasSymbol IsNot Nothing AndAlso Not _refLocalAliases.ContainsKey(aliasSymbol) AndAlso _refLocalTexts.TryGetValue(aliasSymbol, keptText) Then
                            ' a ref local whose element was worked out where it was made
                            Dim declarator As CSS.VariableDeclaratorSyntax = aliasSymbol.DeclaringSyntaxReferences.Select(Function(r As SyntaxReference) TryCast(r.GetSyntax, CSS.VariableDeclaratorSyntax)).FirstOrDefault(Function(d As CSS.VariableDeclaratorSyntax) d IsNot Nothing)
                            aliased = TryCast(TryCast(declarator?.Initializer?.Value, CSS.RefExpressionSyntax)?.Expression, CSS.ElementAccessExpressionSyntax)
                            If aliased Is Nothing Then
                                Return Nothing
                            End If
                            vbElement = Factory.ParseExpression(keptText)
                        ElseIf aliasSymbol Is Nothing OrElse Not _refLocalAliases.TryGetValue(aliasSymbol, aliased) Then
                            Return Nothing
                        Else
                            vbElement = Me.ConvertRefAlias(aliasSymbol, aliased)
                        End If
                        expression = aliased
                    Else
                        vbElement = expression.Accept(Me)
                    End If
                    Dim elementAccess As CSS.ElementAccessExpressionSyntax = TryCast(expression, CSS.ElementAccessExpressionSyntax)
                    Dim vbAccess As VBS.InvocationExpressionSyntax = TryCast(vbElement, VBS.InvocationExpressionSyntax)
                    If elementAccess Is Nothing OrElse vbAccess Is Nothing OrElse vbAccess.ArgumentList Is Nothing OrElse vbAccess.ArgumentList.Arguments.Count <> 1 OrElse elementAccess.ArgumentList.Arguments.Count <> 1 Then
                        Return Nothing
                    End If
                    Dim receiverType As ITypeSymbol = _semanticModel.GetTypeInfo(elementAccess.Expression).Type
                    If receiverType Is Nothing OrElse Not (receiverType.TypeKind = TypeKind.Array OrElse receiverType.Name = "Span" OrElse receiverType.Name = "ReadOnlySpan") Then
                        Return Nothing
                    End If
                    If _semanticModel.GetTypeInfo(elementAccess.ArgumentList.Arguments(0).Expression).Type?.SpecialType <> SpecialType.System_Int32 Then
                        Return Nothing
                    End If
                    parts.Add(vbAccess.Expression.WithoutTrivia.ToString)
                    parts.Add(vbAccess.ArgumentList.Arguments(0).WithoutTrivia.ToString)
                Next
                Return Factory.ParseExpression($"SpanCompatExtensions.SameElement({String.Join(", ", parts)})").WithConvertedTriviaFrom(node)
            End Function

            Private _refElementCallCount As Integer

            ''' <summary>
            ''' a[i].Method() where a[i] is the structure that a ref returning indexer gives and Method changes it: VB reads the element as a copy,
            ''' so the call is made through a handle that reads the element, calls the method on it and stores it.
            ''' </summary>
            Friend Function TryCallOnRefElement(node As CSS.InvocationExpressionSyntax, vbCall As VBS.InvocationExpressionSyntax) As VBS.ExpressionSyntax
                Dim method As IMethodSymbol = Nothing
                Dim element As String = Me.RefElementCallElement(node, vbCall, False, method)
                If element Is Nothing Then
                    Return Nothing
                End If
                _refElementCallCount += 1
                Dim targetName As String = If(_refElementCallCount = 1, "refTarget", $"refTarget{_refElementCallCount}")
                Dim vbMember As VBS.MemberAccessExpressionSyntax = DirectCast(vbCall.Expression, VBS.MemberAccessExpressionSyntax)
                Dim body As VBS.InvocationExpressionSyntax = vbCall.WithExpression(vbMember.WithExpression(Factory.IdentifierName(targetName)).WithoutTrivia)
                Dim lambda As String = If(method.ReturnsVoid,
                                          $"Run(Sub(ByRef {targetName}) {body.WithoutTrivia.NormalizeWhitespace()})",
                                          $"Eval(Function(ByRef {targetName}) {body.WithoutTrivia.NormalizeWhitespace()})")
                Return Factory.ParseExpression($"RefCompat.Make(Function() {element}, Sub(refValue) {element} = refValue).{lambda}").WithTriviaFrom(vbCall)
            End Function

            ''' <summary>
            ''' The VB text of the element when the call changes a structure that a ref returning indexer gives. A lambda in a structure can't use the instance,
            ''' so there (inStructure) only a call that is a whole statement is handled, with a copy of the element that is stored again.
            ''' </summary>
            Friend Function RefElementCallElement(node As CSS.InvocationExpressionSyntax, vbCall As VBS.InvocationExpressionSyntax, inStructure As Boolean, ByRef method As IMethodSymbol) As String
                If vbCall Is Nothing OrElse Not Me.IsRewriterOn(RewriterOptions.RefElementCall) OrElse Not Me.IsRewriterOn(RewriterOptions.RefHandles) Then
                    Return Nothing
                End If
                Dim member As CSS.MemberAccessExpressionSyntax = TryCast(node.Expression, CSS.MemberAccessExpressionSyntax)
                Dim vbMember As VBS.MemberAccessExpressionSyntax = TryCast(vbCall.Expression, VBS.MemberAccessExpressionSyntax)
                If member Is Nothing OrElse vbMember Is Nothing OrElse Not member.IsKind(CS.SyntaxKind.SimpleMemberAccessExpression) Then
                    Return Nothing
                End If
                method = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If method Is Nothing OrElse method.IsStatic OrElse method.IsReadOnly OrElse method.MethodKind <> MethodKind.Ordinary OrElse method.ContainingType Is Nothing OrElse
                   method.ContainingType.TypeKind <> TypeKind.Struct OrElse method.ContainingType.IsReadOnly OrElse method.ContainingType.SpecialType <> SpecialType.None OrElse method.IsExtensionMethod Then
                    Return Nothing
                End If
                Dim receiver As CSS.ExpressionSyntax = member.Expression
                Do While TypeOf receiver Is CSS.ParenthesizedExpressionSyntax
                    receiver = DirectCast(receiver, CSS.ParenthesizedExpressionSyntax).Expression
                Loop
                Dim aliased As CSS.ExpressionSyntax = Nothing
                If TypeOf receiver Is CSS.IdentifierNameSyntax Then
                    Dim receiverSymbol As ISymbol = _semanticModel.GetSymbolInfo(receiver).Symbol
                    If receiverSymbol IsNot Nothing AndAlso _refLocalAliases.TryGetValue(receiverSymbol, aliased) Then
                        ' a ref local that stands for the element
                        receiver = aliased
                    End If
                End If
                Dim elementAccess As CSS.ElementAccessExpressionSyntax = TryCast(receiver, CSS.ElementAccessExpressionSyntax)
                If elementAccess Is Nothing Then
                    Return Nothing
                End If
                ' a lambda in a structure can't use its instance members
                If TypeOf node.FirstAncestorOrSelf(Of CSS.TypeDeclarationSyntax)() Is CSS.StructDeclarationSyntax AndAlso Not _semanticModel.GetEnclosingSymbol(node.SpanStart)?.IsStatic AndAlso Not inStructure Then
                    Return Nothing
                End If
                Dim indexer As IPropertySymbol = TryCast(_semanticModel.GetSymbolInfo(elementAccess).Symbol, IPropertySymbol)
                If indexer Is Nothing OrElse Not indexer.ReturnsByRef OrElse indexer.ReturnsByRefReadonly Then
                    Return Nothing
                End If
                ' the element is read and stored again, so the access can't do anything
                If elementAccess.DescendantNodesAndSelf().Any(Function(n As SyntaxNode) TypeOf n Is CSS.InvocationExpressionSyntax OrElse TypeOf n Is CSS.AssignmentExpressionSyntax OrElse TypeOf n Is CSS.ObjectCreationExpressionSyntax OrElse
                                                                  n.IsKind(CS.SyntaxKind.PostIncrementExpression) OrElse n.IsKind(CS.SyntaxKind.PostDecrementExpression) OrElse n.IsKind(CS.SyntaxKind.PreIncrementExpression) OrElse n.IsKind(CS.SyntaxKind.PreDecrementExpression)) Then
                    Return Nothing
                End If
                ' the types are worked out by VB, a type nested in a generic type is hard to write
                Return DirectCast(vbCall.Expression, VBS.MemberAccessExpressionSyntax).Expression.WithoutTrivia.NormalizeWhitespace().ToString
            End Function

            Friend Function ValueTypeText(type As ITypeSymbol) As String
                Return If(type.IsTupleType, type.ToString.ConvertCsStringToName.ToString, type.ConvertToType.ToString).Trim
            End Function

            ''' <summary>
            ''' What a return ref statement hands out: the RefCompat that reads and writes the variable.
            ''' </summary>
            Friend Function CreateRefHandle(target As CSS.ExpressionSyntax, valueType As ITypeSymbol, isReadOnly As Boolean, Optional converted As VBS.ExpressionSyntax = Nothing) As VBS.ExpressionSyntax
                Select Case True
                    Case TypeOf target Is CSS.RefExpressionSyntax
                        Return Me.CreateRefHandle(DirectCast(target, CSS.RefExpressionSyntax).Expression, valueType, isReadOnly)
                    Case TypeOf target Is CSS.ParenthesizedExpressionSyntax
                        Return Me.CreateRefHandle(DirectCast(target, CSS.ParenthesizedExpressionSyntax).Expression, valueType, isReadOnly)
                    Case TypeOf target Is CSS.ConditionalExpressionSyntax
                        Dim conditional As CSS.ConditionalExpressionSyntax = DirectCast(target, CSS.ConditionalExpressionSyntax)
                        Return Factory.ParseExpression($"If({conditional.Condition.Accept(Me).WithoutTrivia.NormalizeWhitespace()}, {Me.CreateRefHandle(conditional.WhenTrue, valueType, isReadOnly).WithoutTrivia}, {Me.CreateRefHandle(conditional.WhenFalse, valueType, isReadOnly).WithoutTrivia})")
                    Case TypeOf target Is CSS.IdentifierNameSyntax AndAlso Me.HandleNameOf(target) IsNot Nothing
                        ' a variable that is a handle is handed out as it is
                        Return Factory.IdentifierName(Me.HandleNameOf(target))
                    Case TypeOf target Is CSS.InvocationExpressionSyntax AndAlso IsRefHandleMethod(TryCast(_semanticModel.GetSymbolInfo(target).Symbol, IMethodSymbol))
                        ' a handle is passed on as it is
                        Return DirectCast(target.Accept(Me), VBS.ExpressionSyntax)
                End Select
                Dim variableText As String = If(converted, DirectCast(target.Accept(Me), VBS.ExpressionSyntax)).WithoutTrivia.ToString
                Dim typeText As String = Me.ValueTypeText(valueType)
                If TypeOf target Is CSS.InvocationExpressionSyntax AndAlso Not isReadOnly Then
                    ' a method that hands out one variable has a Sub that stores into it
                    Dim store As VBS.StatementSyntax = Me.TryStoreIntoRefCall(target, If(converted, TryCast(target.Accept(Me), VBS.ExpressionSyntax)), "", "refValue")
                    If store IsNot Nothing Then
                        Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText}, Sub(refValue) {store.WithoutTrivia.ToString.Trim})")
                    End If
                End If
                If isReadOnly Then
                    Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText})")
                End If
                If TypeOf target Is CSS.MemberAccessExpressionSyntax Then
                    Dim elementSetter As String = Me.StructElementSetter(target, variableText)
                    If elementSetter IsNot Nothing Then
                        Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText}, {elementSetter})")
                    End If
                End If
                Return Factory.ParseExpression($"New RefCompat(Of {typeText})(Function() {variableText}, Sub(refValue) {variableText} = refValue)")
            End Function

            '''<summary>
            '''A member of a structure that is an element of something other than an array (a span, a list) can't be assigned in VB, the element is a copy:
            '''the setter of the handle reads the element, changes the member of the copy and stores the element.
            '''</summary>
            Private Function StructElementSetter(target As CSS.ExpressionSyntax, variableText As String) As String
                Dim root As CSS.ExpressionSyntax = target
                Do While TypeOf root Is CSS.MemberAccessExpressionSyntax
                    root = DirectCast(root, CSS.MemberAccessExpressionSyntax).Expression
                Loop
                Dim aliasSymbol As ISymbol = Nothing
                Dim aliased As CSS.ExpressionSyntax = Nothing
                If TypeOf root Is CSS.IdentifierNameSyntax Then
                    aliasSymbol = _semanticModel.GetSymbolInfo(root).Symbol
                    If aliasSymbol Is Nothing OrElse Not _refLocalAliases.TryGetValue(aliasSymbol, aliased) Then
                        Return Nothing
                    End If
                    root = aliased
                End If
                Dim element As CSS.ElementAccessExpressionSyntax = TryCast(root, CSS.ElementAccessExpressionSyntax)
                If element Is Nothing Then
                    Return Nothing
                End If
                Dim elementType As ITypeSymbol = _semanticModel.GetTypeInfo(element).Type
                Dim indexedType As ITypeSymbol = _semanticModel.GetTypeInfo(element.Expression).Type
                If elementType Is Nothing OrElse Not elementType.IsValueType OrElse elementType.SpecialType <> SpecialType.None OrElse indexedType Is Nothing OrElse TypeOf indexedType Is IArrayTypeSymbol Then
                    Return Nothing
                End If
                Dim rootText As String = If(aliasSymbol IsNot Nothing, Me.ConvertRefAlias(aliasSymbol, element), element.Accept(Me)).WithoutTrivia.ToString
                If Not variableText.StartsWith(rootText, StringComparison.Ordinal) OrElse variableText.Length = rootText.Length Then
                    Return Nothing
                End If
                Dim tempName As String = Me.GetUniqueVariableNameInScope(target, "refElement", _usedIdentifiers)
                Return $"Sub(refValue){vbCrLf}Dim {tempName} = {rootText}{vbCrLf}{tempName}{variableText.Substring(rootText.Length)} = refValue{vbCrLf}{rootText} = {tempName}{vbCrLf}End Sub"
            End Function

        End Class

    End Class

End Namespace
