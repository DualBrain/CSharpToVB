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
            ''' A variable of the method around a generic local function, the method it becomes gets it as a parameter.
            ''' </summary>
            Friend NotInheritable Class HoistedCapture
                Friend ReadOnly Name As String
                Friend ReadOnly VbType As String

                Friend Sub New(name As String, vbType As String)
                    Me.Name = name
                    Me.VbType = vbType
                End Sub
            End Class

            ''' <summary>
            ''' A local function that has type parameters, or a parameter that is passed by reference, can't be a lambda in VB (an Action has no ByRef parameter).
            ''' </summary>
            Friend Shared Function CanBeHoisted(node As CSS.LocalFunctionStatementSyntax) As Boolean
                Return node.TypeParameterList IsNot Nothing OrElse
                       node.ParameterList.Parameters.Any(Function(p As CSS.ParameterSyntax) p.Default IsNot Nothing OrElse p.Modifiers.Any(CS.SyntaxKind.RefKeyword) OrElse p.Modifiers.Any(CS.SyntaxKind.OutKeyword) OrElse p.Modifiers.Any(CS.SyntaxKind.InKeyword) OrElse p.Modifiers.Any(CS.SyntaxKind.ParamsKeyword)) OrElse IsCalledWithNamedArguments(node)
            End Function

            ''' <summary>A call of a delegate (a lambda) can't name its arguments, a method can.</summary>
            Private Shared Function IsCalledWithNamedArguments(node As CSS.LocalFunctionStatementSyntax) As Boolean
                Dim member As CSS.MemberDeclarationSyntax = node.GetAncestor(Of CSS.MemberDeclarationSyntax)()
                If member Is Nothing Then
                    Return False
                End If
                Return member.DescendantNodes().OfType(Of CSS.InvocationExpressionSyntax)().Any(Function(i As CSS.InvocationExpressionSyntax)
                                                                                                  Dim called As CSS.IdentifierNameSyntax = TryCast(i.Expression, CSS.IdentifierNameSyntax)
                                                                                                  Return called IsNot Nothing AndAlso called.Identifier.ValueText = node.Identifier.ValueText AndAlso i.ArgumentList.Arguments.Any(Function(a As CSS.ArgumentSyntax) a.NameColon IsNot Nothing)
                                                                                              End Function)
            End Function

            Private ReadOnly _usedByHoisted As New Dictionary(Of CSS.LocalFunctionStatementSyntax, Boolean)

            ''' <summary>
            ''' A local function that is a method, or one that needs no variables of the method around it and is called by one that is a method:
            ''' a method can't call a lambda of the method that it came from.
            ''' </summary>
            Friend Function MustBeHoisted(node As CSS.LocalFunctionStatementSyntax) As Boolean
                If CanBeHoisted(node) Then
                    Return True
                End If
                Dim known As Boolean = False
                If _usedByHoisted.TryGetValue(node, known) Then
                    Return known
                End If
                _usedByHoisted(node) = False
                Dim result As Boolean = False
                Dim ownSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(node)
                Dim member As CSS.MemberDeclarationSyntax = node.GetAncestor(Of CSS.MemberDeclarationSyntax)()
                Dim captures As List(Of HoistedCapture) = Nothing
                If ownSymbol IsNot Nothing AndAlso member IsNot Nothing AndAlso Me.IsRewriterOn(RewriterOptions.LocalFunctionHoisting) Then
                    For Each other As CSS.LocalFunctionStatementSyntax In member.DescendantNodes().OfType(Of CSS.LocalFunctionStatementSyntax)
                        If other IsNot node AndAlso CanBeHoisted(other) AndAlso
                           other.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax).Any(Function(i As CSS.IdentifierNameSyntax) SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(i).Symbol?.OriginalDefinition, ownSymbol)) Then
                            result = True
                            Exit For
                        End If
                    Next
                    result = result AndAlso Me.TryGetHoistedLocalFunction(node, captures)
                End If
                _usedByHoisted(node) = result
                Return result
            End Function

            Private ReadOnly _hoistedLocalFunctions As New Dictionary(Of CSS.LocalFunctionStatementSyntax, List(Of HoistedCapture))

            ''' <summary>
            ''' A generic local function can't be a lambda, so it becomes a method of the type. That works when it only reads the variables
            ''' of the method around it (they become parameters, every call passes them) and doesn't use that method's type parameters.
            ''' Returns False when it can't be done, the captures are empty when it needs none.
            ''' </summary>
            Friend Function TryGetHoistedLocalFunction(node As CSS.LocalFunctionStatementSyntax, ByRef captures As List(Of HoistedCapture)) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.LocalFunctionHoisting) Then
                    captures = Nothing
                    Return False
                End If
                If _hoistedLocalFunctions.TryGetValue(node, captures) Then
                    Return captures IsNot Nothing
                End If
                Dim outer As New List(Of ITypeParameterSymbol)
                captures = Me.FindHoistedCaptures(node, outer)
                _hoistedOuterTypeParameters(node) = outer
                _hoistedLocalFunctions(node) = captures
                If captures IsNot Nothing Then
                    _hoistedNames(node) = Me.ChooseHoistedName(node)
                End If
                Return captures IsNot Nothing
            End Function

            Private ReadOnly _hoistedOuterTypeParameters As New Dictionary(Of CSS.LocalFunctionStatementSyntax, List(Of ITypeParameterSymbol))

            ''' <summary>
            ''' The type parameters of the method around a generic local function that it uses, the method it becomes has them as type parameters too.
            ''' </summary>
            Friend Function GetHoistedOuterTypeParameters(node As CSS.LocalFunctionStatementSyntax) As List(Of ITypeParameterSymbol)
                Dim outer As List(Of ITypeParameterSymbol) = Nothing
                Return If(_hoistedOuterTypeParameters.TryGetValue(node, outer), outer, New List(Of ITypeParameterSymbol))
            End Function

            ''' <summary>
            ''' The type arguments to call a generic local function with when it became a method with the type parameters of the method around it,
            ''' VB can't infer only some of them. Nothing when there is nothing to add.
            ''' </summary>
            Friend Function GetHoistedTypeArgumentsForCall(symbol As IMethodSymbol) As List(Of VBS.TypeSyntax)
                If symbol Is Nothing OrElse symbol.MethodKind <> MethodKind.LocalFunction Then
                    Return Nothing
                End If
                Dim declaration As CSS.LocalFunctionStatementSyntax = TryCast(symbol.OriginalDefinition.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(), CSS.LocalFunctionStatementSyntax)
                Dim captures As List(Of HoistedCapture) = Nothing
                If declaration Is Nothing OrElse Not Me.MustBeHoisted(declaration) OrElse Not Me.TryGetHoistedLocalFunction(declaration, captures) Then
                    Return Nothing
                End If
                Dim outer As List(Of ITypeParameterSymbol) = Me.GetHoistedOuterTypeParameters(declaration)
                If Not outer.Any Then
                    Return Nothing
                End If
                Dim typeArguments As New List(Of VBS.TypeSyntax)
                For Each typeArgument As ITypeSymbol In symbol.TypeArguments.Concat(outer)
                    typeArguments.Add(If(typeArgument.IsTupleType, DirectCast(typeArgument.ToString.ConvertCsStringToName, VBS.TypeSyntax), typeArgument.ConvertToType))
                Next
                Return typeArguments
            End Function

            ''' <summary>
            ''' Adds the type parameters a type uses to the list, and the ones their constraints use
            ''' </summary>
            Private Shared Sub CollectMethodTypeParameters(type As ITypeSymbol, ownSymbol As ISymbol, found As List(Of ITypeParameterSymbol))
                Select Case True
                    Case TypeOf type Is ITypeParameterSymbol
                        Dim typeParameter As ITypeParameterSymbol = DirectCast(type, ITypeParameterSymbol)
                        If typeParameter.TypeParameterKind = TypeParameterKind.Method AndAlso Not SymbolEqualityComparer.Default.Equals(typeParameter.DeclaringMethod, ownSymbol) AndAlso
                           Not found.Contains(typeParameter, SymbolEqualityComparer.Default) Then
                            found.Add(typeParameter)
                            For Each constraint As ITypeSymbol In typeParameter.ConstraintTypes
                                CollectMethodTypeParameters(constraint, ownSymbol, found)
                            Next
                        End If
                    Case TypeOf type Is IArrayTypeSymbol
                        CollectMethodTypeParameters(DirectCast(type, IArrayTypeSymbol).ElementType, ownSymbol, found)
                    Case TypeOf type Is INamedTypeSymbol
                        For Each typeArgument As ITypeSymbol In DirectCast(type, INamedTypeSymbol).TypeArguments
                            CollectMethodTypeParameters(typeArgument, ownSymbol, found)
                        Next
                End Select
            End Sub

            Private ReadOnly _hoistedNames As New Dictionary(Of CSS.LocalFunctionStatementSyntax, String)
            Private ReadOnly _hoistedNamesInType As New Dictionary(Of ISymbol, HashSet(Of String))(SymbolEqualityComparer.Default)

            ''' <summary>
            ''' The name of the method a local function becomes: the local function's own name unless the type already has a member of that name,
            ''' or another local function was moved there with it. VB names don't depend on case.
            ''' </summary>
            Private Function ChooseHoistedName(node As CSS.LocalFunctionStatementSyntax) As String
                Dim typeSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(node.GetAncestor(Of CSS.TypeDeclarationSyntax)())
                Dim baseName As String = node.Identifier.ValueText
                If typeSymbol Is Nothing Then
                    Return baseName
                End If
                Dim used As HashSet(Of String) = Nothing
                If Not _hoistedNamesInType.TryGetValue(typeSymbol, used) Then
                    used = New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                    _hoistedNamesInType(typeSymbol) = used
                End If
                ' what code in the type can already call by that name: its members and what it inherits, and the same for the types it is nested in
                Dim memberNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                Dim enclosing As INamedTypeSymbol = DirectCast(typeSymbol, INamedTypeSymbol)
                Do While enclosing IsNot Nothing
                    Dim current As INamedTypeSymbol = enclosing
                    Do While current IsNot Nothing
                        For Each m As ISymbol In current.GetMembers()
                            If m.DeclaredAccessibility <> Accessibility.Private OrElse SymbolEqualityComparer.Default.Equals(current, enclosing) Then
                                memberNames.Add(m.Name)
                            End If
                        Next
                        current = current.BaseType
                    Loop
                    enclosing = enclosing.ContainingType
                Loop
                Dim name As String = baseName
                Dim suffix As Integer = 0
                If typeSymbol.DeclaringSyntaxReferences.Length > 1 Then
                    ' the files of a partial type are converted one by one, each local function has the name that only its place among the ones of that name in all the files gives
                    Dim siblings As List(Of CSS.LocalFunctionStatementSyntax) = typeSymbol.DeclaringSyntaxReferences.SelectMany(Function(r As SyntaxReference) r.GetSyntax().DescendantNodes().OfType(Of CSS.LocalFunctionStatementSyntax)).
                        Where(Function(f As CSS.LocalFunctionStatementSyntax) String.Equals(f.Identifier.ValueText, baseName, StringComparison.OrdinalIgnoreCase)).
                        OrderBy(Function(f As CSS.LocalFunctionStatementSyntax) f.SyntaxTree.FilePath, StringComparer.Ordinal).ThenBy(Function(f As CSS.LocalFunctionStatementSyntax) f.SpanStart).ToList()
                    Dim position As Integer = Math.Max(0, siblings.FindIndex(Function(f As CSS.LocalFunctionStatementSyntax) f Is node OrElse (f.SpanStart = node.SpanStart AndAlso String.Equals(f.SyntaxTree.FilePath, node.SyntaxTree.FilePath, StringComparison.OrdinalIgnoreCase))))
                    Dim taken As Integer = -1
                    suffix = -1
                    Do
                        suffix += 1
                        name = If(suffix = 0, baseName, baseName & suffix.ToString(Globalization.CultureInfo.InvariantCulture))
                        If Not memberNames.Contains(name) Then
                            taken += 1
                        End If
                    Loop While taken < position
                End If
                Do While memberNames.Contains(name) OrElse used.Contains(name)
                    suffix += 1
                    name = baseName & suffix.ToString(Globalization.CultureInfo.InvariantCulture)
                Loop
                used.Add(name)
                Return name
            End Function

            ''' <summary>
            ''' The name of the method a generic local function became
            ''' </summary>
            Friend Function GetHoistedName(node As CSS.LocalFunctionStatementSyntax) As String
                Dim name As String = Nothing
                Return If(_hoistedNames.TryGetValue(node, name), name, node.Identifier.ValueText)
            End Function

            ''' <summary>
            ''' The name to call a local function by when it became a method, Nothing when it is not one.
            ''' </summary>
            Friend Function GetHoistedNameForCall(symbol As IMethodSymbol) As String
                If symbol Is Nothing OrElse symbol.MethodKind <> MethodKind.LocalFunction Then
                    Return Nothing
                End If
                Dim declaration As CSS.LocalFunctionStatementSyntax = TryCast(symbol.OriginalDefinition.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(), CSS.LocalFunctionStatementSyntax)
                Dim captures As List(Of HoistedCapture) = Nothing
                If declaration Is Nothing OrElse Not Me.MustBeHoisted(declaration) OrElse Not Me.TryGetHoistedLocalFunction(declaration, captures) Then
                    Return Nothing
                End If
                Return Me.GetHoistedName(declaration)
            End Function

            ''' <summary>
            ''' The captures to pass at a call of the local function when it was moved to a method, Nothing when it is not a method now.
            ''' </summary>
            Friend Function GetHoistedCapturesForCall(symbol As IMethodSymbol) As List(Of HoistedCapture)
                If symbol Is Nothing OrElse symbol.MethodKind <> MethodKind.LocalFunction Then
                    Return Nothing
                End If
                Dim declaration As CSS.LocalFunctionStatementSyntax = TryCast(symbol.OriginalDefinition.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(), CSS.LocalFunctionStatementSyntax)
                Dim captures As List(Of HoistedCapture) = Nothing
                If declaration Is Nothing OrElse Not Me.MustBeHoisted(declaration) OrElse Not Me.TryGetHoistedLocalFunction(declaration, captures) Then
                    Return Nothing
                End If
                Return captures
            End Function

            Private Function FindHoistedCaptures(node As CSS.LocalFunctionStatementSyntax, outerTypeParameters As List(Of ITypeParameterSymbol)) As List(Of HoistedCapture)
                Dim member As CSS.MemberDeclarationSyntax = node.GetAncestor(Of CSS.MemberDeclarationSyntax)()
                If TypeOf node.Parent Is CSS.GlobalStatementSyntax OrElse node.GetAncestor(Of CSS.TypeDeclarationSyntax)() Is Nothing OrElse member Is Nothing Then
                    Return Nothing
                End If
                Dim ownSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(node)
                If ownSymbol Is Nothing Then
                    Return Nothing
                End If

                ' a type parameter or another local function of the method around it
                Dim scanned As New List(Of CSS.LocalFunctionStatementSyntax) From {node}
                Dim scanIndex As Integer = 0
                Do While scanIndex < scanned.Count
                For Each name As CSS.IdentifierNameSyntax In scanned(scanIndex).DescendantNodes().OfType(Of CSS.IdentifierNameSyntax).Where(Function(i As CSS.IdentifierNameSyntax) Not TypeOf i.Parent Is CSS.NameColonSyntax)
                    Dim used As ISymbol = _semanticModel.GetSymbolInfo(name).Symbol
                    CollectMethodTypeParameters(TryCast(used, ITypeParameterSymbol), ownSymbol, outerTypeParameters)
                    Dim usedMethod As IMethodSymbol = TryCast(used, IMethodSymbol)
                    If usedMethod IsNot Nothing AndAlso usedMethod.MethodKind = MethodKind.LocalFunction AndAlso Not SymbolEqualityComparer.Default.Equals(usedMethod.OriginalDefinition, ownSymbol) Then
                        ' another local function is fine when it is a method too and needs nothing of the method around it
                        Dim usedDeclaration As CSS.LocalFunctionStatementSyntax = TryCast(usedMethod.OriginalDefinition.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(), CSS.LocalFunctionStatementSyntax)
                        Dim usedCaptures As List(Of HoistedCapture) = Nothing
                        If usedDeclaration Is Nothing OrElse Not Me.MustBeHoisted(usedDeclaration) OrElse Not Me.TryGetHoistedLocalFunction(usedDeclaration, usedCaptures) Then
                            Return Nothing
                        End If
                        ' what it needs, this one needs too to pass it on
                        If Not scanned.Contains(usedDeclaration) Then
                            scanned.Add(usedDeclaration)
                        End If
                    End If
                Next
                scanIndex += 1
                Loop

                ' it can only be called, a method group or a delegate would have to carry the captured values
                For Each simpleName As CSS.SimpleNameSyntax In member.DescendantNodes().OfType(Of CSS.SimpleNameSyntax)
                    Dim used As ISymbol = _semanticModel.GetSymbolInfo(simpleName).Symbol
                    If used IsNot Nothing AndAlso SymbolEqualityComparer.Default.Equals(used.OriginalDefinition, ownSymbol) Then
                        Dim invocation As CSS.InvocationExpressionSyntax = TryCast(simpleName.Parent, CSS.InvocationExpressionSyntax)
                        If invocation Is Nothing OrElse invocation.Expression IsNot simpleName Then
                            Return Nothing
                        End If
                    End If
                Next

                Dim captures As New List(Of HoistedCapture)
                ' the variables and parameters of the method around it that the function uses, in the order it uses them
                Dim capturedSymbols As New List(Of ISymbol)
                For Each scannedFunction As CSS.LocalFunctionStatementSyntax In scanned
                    For Each name As CSS.IdentifierNameSyntax In scannedFunction.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax).Where(Function(i As CSS.IdentifierNameSyntax) Not TypeOf i.Parent Is CSS.NameColonSyntax)
                        Dim used As ISymbol = _semanticModel.GetSymbolInfo(name).Symbol
                        If (TypeOf used Is ILocalSymbol OrElse TypeOf used Is IParameterSymbol) AndAlso Not capturedSymbols.Contains(used, SymbolEqualityComparer.Default) AndAlso
                           Not used.Locations.Any(Function(l As Location) l.IsInSource AndAlso l.SourceTree Is scannedFunction.SyntaxTree AndAlso (scannedFunction.Span.Contains(l.SourceSpan) OrElse node.Span.Contains(l.SourceSpan))) Then
                            capturedSymbols.Add(used)
                        End If
                    Next
                Next
                For Each captured As ISymbol In capturedSymbols
                    Dim parameter As IParameterSymbol = TryCast(captured, IParameterSymbol)
                    If parameter IsNot Nothing AndAlso parameter.IsThis Then
                        Continue For
                    End If
                    Dim variableType As ITypeSymbol
                    If parameter IsNot Nothing Then
                        If parameter.RefKind <> RefKind.None Then
                            Return Nothing
                        End If
                        variableType = parameter.Type
                    ElseIf TypeOf captured Is ILocalSymbol AndAlso Not DirectCast(captured, ILocalSymbol).IsRef Then
                        variableType = DirectCast(captured, ILocalSymbol).Type
                    Else
                        Return Nothing
                    End If
                    If variableType.IsErrorType OrElse variableType.IsAnonymousType OrElse variableType.TypeKind = TypeKind.Dynamic Then
                        Return Nothing
                    End If
                    ' a value that can change would be read when the function is called instead of when it runs
                    If Me.IsAssignedIn(member, captured, node) Then
                        Return Nothing
                    End If
                    Dim use As CSS.IdentifierNameSyntax = scanned.SelectMany(Function(f As CSS.LocalFunctionStatementSyntax) f.DescendantNodes()).OfType(Of CSS.IdentifierNameSyntax).Where(Function(i As CSS.IdentifierNameSyntax) Not TypeOf i.Parent Is CSS.NameColonSyntax).FirstOrDefault(
                        Function(i As CSS.IdentifierNameSyntax) SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(i).Symbol, captured))
                    If use Is Nothing Then
                        Return Nothing
                    End If
                    If variableType.IsReferenceType Then
                        variableType = variableType.WithNullableAnnotation(NullableAnnotation.None)
                    End If
                    CollectMethodTypeParameters(variableType, ownSymbol, outerTypeParameters)
                    Dim typeText As String = If(variableType.IsTupleType, variableType.ToString.ConvertCsStringToName.ToString, variableType.ConvertToType.ToString)
                    captures.Add(New HoistedCapture(Me.ConvertIdentifierName(use).WithoutTrivia.ToString, typeText.Trim))
                Next
                ' a type parameter that has the name of one of its own would be hidden
                If outerTypeParameters.Any(Function(o As ITypeParameterSymbol) DirectCast(ownSymbol, IMethodSymbol).TypeParameters.Any(Function(t As ITypeParameterSymbol) String.Equals(t.Name, o.Name, StringComparison.OrdinalIgnoreCase))) Then
                    Return Nothing
                End If
                Return captures
            End Function

            ''' <summary>
            ''' True when the variable is given a value anywhere in the member after it was declared
            ''' </summary>
            Private Function IsAssignedIn(member As CSS.MemberDeclarationSyntax, variable As ISymbol, localFunction As CSS.LocalFunctionStatementSyntax) As Boolean
                Dim refersToVariable As Func(Of Microsoft.CodeAnalysis.SyntaxNode, Boolean) =
                    Function(target As Microsoft.CodeAnalysis.SyntaxNode) target.DescendantNodesAndSelf().OfType(Of CSS.IdentifierNameSyntax).Any(
                        Function(i As CSS.IdentifierNameSyntax) SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(i).Symbol, variable))
                For Each descendant As Microsoft.CodeAnalysis.SyntaxNode In member.DescendantNodes()
                    ' the value is passed by every call, so it can only differ from the one the function would read when the function or a lambda that
                    ' may run during it gives the variable a value, an assignment of the method itself is done before or after the call
                    If Not localFunction.Span.Contains(descendant.Span) AndAlso Not descendant.Ancestors().Any(Function(a As Microsoft.CodeAnalysis.SyntaxNode) TypeOf a Is CSS.AnonymousFunctionExpressionSyntax OrElse (TypeOf a Is CSS.LocalFunctionStatementSyntax AndAlso a IsNot localFunction)) Then
                        Continue For
                    End If
                    Select Case True
                        Case TypeOf descendant Is CSS.AssignmentExpressionSyntax
                            If refersToVariable(DirectCast(descendant, CSS.AssignmentExpressionSyntax).Left) Then
                                Return True
                            End If
                        Case TypeOf descendant Is CSS.PrefixUnaryExpressionSyntax
                            Dim prefix As CSS.PrefixUnaryExpressionSyntax = DirectCast(descendant, CSS.PrefixUnaryExpressionSyntax)
                            If (prefix.IsKind(CS.SyntaxKind.PreIncrementExpression) OrElse prefix.IsKind(CS.SyntaxKind.PreDecrementExpression)) AndAlso refersToVariable(prefix.Operand) Then
                                Return True
                            End If
                        Case TypeOf descendant Is CSS.PostfixUnaryExpressionSyntax
                            Dim postfix As CSS.PostfixUnaryExpressionSyntax = DirectCast(descendant, CSS.PostfixUnaryExpressionSyntax)
                            If (postfix.IsKind(CS.SyntaxKind.PostIncrementExpression) OrElse postfix.IsKind(CS.SyntaxKind.PostDecrementExpression)) AndAlso refersToVariable(postfix.Operand) Then
                                Return True
                            End If
                        Case TypeOf descendant Is CSS.ArgumentSyntax
                            Dim argument As CSS.ArgumentSyntax = DirectCast(descendant, CSS.ArgumentSyntax)
                            If Not argument.RefKindKeyword.IsKind(CS.SyntaxKind.None) AndAlso refersToVariable(argument.Expression) Then
                                Return True
                            End If
                    End Select
                Next
                Return False
            End Function

        End Class

    End Class

End Namespace
