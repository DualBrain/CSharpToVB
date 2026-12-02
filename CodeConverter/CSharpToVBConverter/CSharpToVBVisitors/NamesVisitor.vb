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

            Private Shared Function GetOverloadedFormalParameterTypeOrNull(model As SemanticModel, argumentChildExpression As CSS.ExpressionSyntax) As VBS.TypeSyntax
                If TypeOf argumentChildExpression?.Parent IsNot CSS.ArgumentSyntax Then
                    Return Nothing
                End If
                Dim nameArgument As CSS.ArgumentSyntax = CType(argumentChildExpression?.Parent, CSS.ArgumentSyntax)
                If TypeOf nameArgument.Parent?.Parent IsNot CSS.InvocationExpressionSyntax Then
                    Return Nothing
                End If
                Dim ies As CSS.InvocationExpressionSyntax = CType((nameArgument.Parent?.Parent), CSS.InvocationExpressionSyntax)
                Dim argIndex As Integer = ies.ArgumentList.Arguments.IndexOf(nameArgument)
                'TODO: Deal with named parameters
                Dim symbolInfo As SymbolInfo = model.GetSymbolInfo(ies.Expression)
                Dim destinationType As ISymbol = symbolInfo.ExtractBestMatch(Of ISymbol)(Function(m) m.GetParameters().Length > argIndex)
                If destinationType?.GetParameters.Any Then
                    Dim symbolType As ITypeSymbol = destinationType.GetParameters(argIndex).Type
                    Dim nameSyntax As VBS.NameSyntax = symbolType.GetFullyQualifiedNameSyntax()
                    Return nameSyntax
                End If

                Return Nothing
            End Function

            Private Shared Function GetScopingBlock(node As CS.CSharpSyntaxNode) As CS.CSharpSyntaxNode
                Dim blockNode As CS.CSharpSyntaxNode = node
                While blockNode IsNot Nothing

                    If TypeOf blockNode Is CSS.BlockSyntax Then
                        Return CType(blockNode.Parent, CS.CSharpSyntaxNode)
                    End If
                    If TypeOf blockNode Is CSS.EventDeclarationSyntax Then
                        Return blockNode
                    End If

                    If TypeOf blockNode Is CSS.NamespaceDeclarationSyntax Then
                        Return blockNode
                    End If
                    If TypeOf blockNode Is CSS.PropertyDeclarationSyntax Then
                        Return blockNode
                    End If
                    If TypeOf blockNode Is CSS.MethodDeclarationSyntax Then
                        Return blockNode
                    End If

                    If TypeOf blockNode Is CSS.ClassDeclarationSyntax Then
                        Return blockNode
                    End If

                    If TypeOf blockNode Is CSS.ConversionOperatorDeclarationSyntax Then
                        Return blockNode
                    End If
                    If TypeOf blockNode Is CSS.ConstructorDeclarationSyntax Then
                        Return blockNode
                    End If
                    If TypeOf blockNode Is CSS.EnumDeclarationSyntax Then
                        Return blockNode
                    End If

                    If TypeOf blockNode Is CSS.StructDeclarationSyntax Then
                        Return blockNode
                    End If

                    If TypeOf blockNode Is CSS.RecordDeclarationSyntax Then
                        Return blockNode
                    End If

                    If TypeOf blockNode Is CSS.UsingDirectiveSyntax Then
                        Return blockNode
                    End If
                    If TypeOf blockNode Is CSS.UsingStatementSyntax Then
                        Return CType(blockNode.Parent, CS.CSharpSyntaxNode)
                    End If
                    blockNode = CType(blockNode.Parent, CS.CSharpSyntaxNode)
                End While
                Return GetStatementWithIssues(node)
            End Function

            Private Shared Function IsKind(kind As VB.SyntaxKind, ParamArray kinds() As VB.SyntaxKind) As Boolean
                Return kinds.Contains(kind)
            End Function

            Private Function GetFormalParameterTypeOrNull(originalName As CSS.ExpressionSyntax) As VBS.TypeSyntax
                Return GetOverloadedFormalParameterTypeOrNull(_semanticModel, originalName)
            End Function

            Private Function GetNewUniqueName(convertedIdentifier As String, usedIdentifiers As Dictionary(Of String, SymbolTableEntry), isType As Boolean, node As CS.CSharpSyntaxNode) As String
                If isType Then
                    Return convertedIdentifier
                End If

                convertedIdentifier = convertedIdentifier.RemoveBrackets

                Dim uniqueId As String = Me.GetUniqueVariableNameInScope(node, convertedIdentifier, usedIdentifiers)
                If VB.SyntaxFacts.GetKeywordKind(uniqueId) = VB.SyntaxKind.None Then
                    Return uniqueId
                End If

                Return $"[{uniqueId}]"
            End Function

            ''' <summary>A variable can't have the name that the method around it was given, VB reads it as the function value</summary>
            Private Function AvoidNameOfEnclosingMember(name As String, node As CS.CSharpSyntaxNode) As String
                Dim method As CSS.MethodDeclarationSyntax = node.GetAncestor(Of CSS.MethodDeclarationSyntax)()
                If method Is Nothing Then
                    Return name
                End If
                Dim memberName As String = Me.GetMemberNameWithoutNestedTypeClash(method.Identifier)
                If memberName IsNot Nothing AndAlso String.Equals(memberName, name, StringComparison.OrdinalIgnoreCase) Then
                    Return name & "_1"
                End If
                Return name
            End Function

            ''' <summary>The declaration or the use of a local variable</summary>
            Private Function IsLocalVariableToken(id As SyntaxToken) As Boolean
                If id.Parent Is Nothing OrElse id.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim symbol As ISymbol = If(TypeOf id.Parent Is CSS.IdentifierNameSyntax, _semanticModel.GetSymbolInfo(DirectCast(id.Parent, CSS.IdentifierNameSyntax)).Symbol, _semanticModel.GetDeclaredSymbol(id.Parent))
                Return TypeOf symbol Is ILocalSymbol
            End Function

            Private Function GetSymbolTableEntry(csIdentifier As SyntaxToken, baseVbIdent As String, node As CS.CSharpSyntaxNode, isQualifiedNameOrTypeName As Boolean, isField As Boolean) As (IdentToken As SyntaxToken, MeNeeded As Boolean)
                If _globalSymbols.Contains(csIdentifier.ToString(), compareTypeOnly:=True, StringComparison.Ordinal) Then
                    Return (Factory.Identifier(csIdentifier.ToString()), False)
                End If
                If isField AndAlso baseVbIdent.Equals("value", StringComparison.InvariantCulture) AndAlso _usedIdentifiers.ContainsKey(baseVbIdent) AndAlso _usedIdentifiers(baseVbIdent).Name <> "value" Then
                    ' the value of an accessor is always called value, whatever a parameter called value elsewhere was named
                    Return (Factory.Identifier("value"), False)
                End If
                If Not isField AndAlso Me.IsTypeReference(csIdentifier) AndAlso Not _usedIdentifiers.ContainsKey(baseVbIdent) Then
                    ' the use of a type keeps its name, whatever the case of a variable that was seen before
                    Return (Factory.Identifier(baseVbIdent), False)
                End If
                If _usedIdentifiers.ContainsKey(baseVbIdent) Then
                    ' the name was seen in another type, where it did not clash with a member
                    Dim memberClash As String = Me.GetNameClashingWithMember(csIdentifier)
                    If memberClash IsNot Nothing Then
                        If Me.IsLocalVariableToken(csIdentifier) Then
                            memberClash = Me.AvoidNameOfEnclosingMember(memberClash, node)
                        End If
                        Return (Factory.Identifier(memberClash).WithConvertedTriviaFrom(csIdentifier), False)
                    End If
                    Dim symbolTableEntry As SymbolTableEntry = _usedIdentifiers(baseVbIdent)
                    If Not symbolTableEntry.Name.Equals(baseVbIdent, StringComparison.Ordinal) AndAlso Me.IsSourceMemberIdentifier(csIdentifier) AndAlso
                       Not _globalSymbols.Contains(baseVbIdent, compareTypeOnly:=True, StringComparison.OrdinalIgnoreCase) AndAlso Not Me.IsNamedLikeBackingFieldOfAutoProperty(csIdentifier) Then
                        ' the name was changed for a variable that has it in another case, a member does not clash with variables
                        Return (Factory.Identifier(baseVbIdent).WithConvertedTriviaFrom(csIdentifier), False)
                    End If
                    Dim cachedName As String = symbolTableEntry.Name
                    If Me.IsLocalVariableToken(csIdentifier) Then
                        cachedName = Me.AvoidNameOfEnclosingMember(cachedName, node)
                    End If
                    Return (Factory.Identifier(cachedName).WithConvertedTriviaFrom(csIdentifier), symbolTableEntry.IsProperty)
                End If

                If isField AndAlso baseVbIdent.Equals("value", StringComparison.InvariantCulture) Then
                    _usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry("value", isQualifiedNameOrTypeName, True))
                    Return (Factory.Identifier("value"), False)
                End If

                If _globalSymbols.Contains(baseVbIdent, compareTypeOnly:=True, StringComparison.OrdinalIgnoreCase) Then
                    ' We have a symbol we need to rename but _globalSymbol is not in SymbolTable
                    Dim globalSymbol As String = _globalSymbols.FindAll(baseVbIdent, compareTypeOnly:=True, StringComparison.OrdinalIgnoreCase).First()
                    If Not _usedIdentifiers.ContainsKey(globalSymbol) Then
                        _usedIdentifiers.Add(globalSymbol, New SymbolTableEntry(globalSymbol, isType:=True, isProperty:=False))
                    End If
                    Dim uniqueName As String = Me.GetNewUniqueName(baseVbIdent, _usedIdentifiers, isQualifiedNameOrTypeName, GetScopingBlock(node))
                            uniqueName = Me.AvoidNameOfEnclosingMember(uniqueName, node)
                    _usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(uniqueName, isType:=True, isProperty:=False))
                    Return (Factory.Identifier(uniqueName).WithConvertedTriviaFrom(csIdentifier), MeNeeded:=False)
                Else
                    For Each ident As KeyValuePair(Of String, SymbolTableEntry) In _usedIdentifiers
                        If String.Compare(ident.Key, baseVbIdent, ignoreCase:=False, Globalization.CultureInfo.InvariantCulture) = 0 Then
                            ' We have an exact match stop looking
                            Return (Factory.Identifier(ident.Key), ident.Value.IsProperty)
                        End If
                        If String.Compare(ident.Key, baseVbIdent, ignoreCase:=True, Globalization.CultureInfo.InvariantCulture) = 0 AndAlso Not ((Not ident.Value.IsType OrElse Me.IsMethodIdentifier(csIdentifier)) AndAlso Me.IsMemberOfSourceType(csIdentifier)) AndAlso
                           Not (ident.Value.IsType AndAlso Me.IsFieldOfTypeWithoutTypeNamed(csIdentifier)) Then
                            If Not ident.Value.IsType AndAlso (Me.IsTypeNameInSource(csIdentifier) OrElse Me.IsTypeReference(csIdentifier)) Then
                                ' a variable with the name in another case is the one that is renamed, the type keeps its name
                                Return (Factory.Identifier(baseVbIdent).WithConvertedTriviaFrom(csIdentifier), False)
                            End If
                            ' If we are here we have seen the variable in a different case so fix it
                            Dim uniqueName As String = Me.GetNewUniqueName(baseVbIdent, _usedIdentifiers, isQualifiedNameOrTypeName, GetScopingBlock(node))
                            uniqueName = Me.AvoidNameOfEnclosingMember(uniqueName, node)
                            If _usedIdentifiers(ident.Key).IsType Then
                                _usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(uniqueName, isType:=False, isField))
                            Else
                                _usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(uniqueName, isQualifiedNameOrTypeName, isField))
                            End If
                            Dim symbolTableEntry As SymbolTableEntry = _usedIdentifiers(baseVbIdent)
                            Return (Factory.Identifier(symbolTableEntry.Name).WithConvertedTriviaFrom(csIdentifier), symbolTableEntry.IsProperty)
                        End If
                    Next
                End If

                ' the first sight of a variable that hides a member must give it the name that its uses get
                Dim firstSightClash As String = If(TypeOf csIdentifier.Parent?.Parent?.Parent Is CSS.TypeDeclarationSyntax OrElse TypeOf csIdentifier.Parent?.Parent?.Parent Is CSS.RecordDeclarationSyntax, Nothing, Me.GetNameClashingWithMember(csIdentifier))
                If firstSightClash IsNot Nothing Then
                    Return (Factory.Identifier(firstSightClash).WithConvertedTriviaFrom(csIdentifier), False)
                End If
                Dim newIdentifier As String = baseVbIdent
                If _globalSymbols.Contains(baseVbIdent, compareTypeOnly:=True, StringComparison.Ordinal) OrElse Me.IsNamedLikeBackingFieldOfAutoProperty(csIdentifier) Then
                    newIdentifier &= "1"
                End If
                If baseVbIdent.Equals("value", StringComparison.InvariantCulture) Then
                    newIdentifier = "_" & newIdentifier
                    ' a field _value (the usual name for what a property Value holds) would be hidden by a parameter with the same name,
                    ' and _value = _value would assign the parameter to itself: the name is numbered until it is free
                    Dim visibleNames As HashSet(Of String) = _semanticModel.LookupSymbols(csIdentifier.SpanStart).Select(Function(symbol As ISymbol) symbol.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
                    Dim freeName As String = newIdentifier
                    Dim number As Integer = 1
                    Do While visibleNames.Contains(freeName)
                        freeName = $"{newIdentifier}{number}"
                        number += 1
                    Loop
                    newIdentifier = freeName
                End If
                _usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(newIdentifier, isQualifiedNameOrTypeName, isField))
                Return (Factory.Identifier(newIdentifier), False)
            End Function

            Private Function WrapTypedNameIfNecessary(name As VBS.ExpressionSyntax, originalName As CSS.ExpressionSyntax) As VB.VisualBasicSyntaxNode
                If _localFunctionNames.Count > 0 AndAlso TypeOf name Is VBS.IdentifierNameSyntax AndAlso originalName.SyntaxTree Is _semanticModel.SyntaxTree Then
                    ' the variable that a local function became has the name that was made for it, whatever the symbol table says of the name
                    Dim lambdaName As String = Nothing
                    Dim functionSymbol As ISymbol = _semanticModel.GetSymbolInfo(originalName).Symbol
                    If functionSymbol IsNot Nothing AndAlso functionSymbol.Kind = SymbolKind.Method AndAlso _localFunctionNames.TryGetValue(functionSymbol, lambdaName) Then
                        name = Factory.IdentifierName(Factory.Identifier(lambdaName)).WithTriviaFrom(name)
                    End If
                End If
                Dim originalNameParent As SyntaxNode = originalName.Parent

                If TypeOf originalNameParent Is CSS.AttributeSyntax OrElse
                   TypeOf originalNameParent Is CSS.TypeArgumentListSyntax OrElse
                   TypeOf originalNameParent Is CSS.MemberAccessExpressionSyntax OrElse
                   TypeOf originalNameParent Is CSS.MemberBindingExpressionSyntax OrElse
                   TypeOf originalNameParent Is CSS.InvocationExpressionSyntax OrElse
                   TypeOf originalNameParent Is CSS.SimpleBaseTypeSyntax OrElse
                   TypeOf originalNameParent Is CSS.TypeArgumentListSyntax OrElse
                   TypeOf originalNameParent.AncestorsAndSelf().OfType(Of CSS.AttributeSyntax).DefaultIfEmpty.First() Is CSS.AttributeSyntax Then
                    Return name
                End If

                Dim isTreeNotSame As Boolean = _semanticModel.SyntaxTree IsNot originalName.SyntaxTree
                If isTreeNotSame Then
                    Return name
                End If

                Dim symbolInfo As SymbolInfo
                symbolInfo = _semanticModel.GetSymbolInfo(originalName)
                Dim symbol As ISymbol = If(symbolInfo.Symbol, symbolInfo.CandidateSymbols.FirstOrDefault())
                ' a local function becomes a lambda variable, which already is the delegate
                If symbol IsNot Nothing AndAlso symbol.IsKind(SymbolKind.Method) AndAlso DirectCast(symbol, IMethodSymbol).MethodKind <> MethodKind.LocalFunction Then
                    Dim [addressOf] As VBS.UnaryExpressionSyntax = Factory.AddressOfExpression(AddressOfKeyword.WithTrailingTrivia(SpaceTrivia), name)
                    Dim formalParameterTypeOrNull As VB.VisualBasicSyntaxNode = Me.GetFormalParameterTypeOrNull(originalName)

                    If formalParameterTypeOrNull IsNot Nothing AndAlso _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso formalParameterTypeOrNull.ToString().Contains("Buffers.SpanAction(", StringComparison.Ordinal) Then
                        ' the delegate of the framework takes the span of the framework, the span file has its own
                        Dim formalText As String = formalParameterTypeOrNull.ToString()
                        formalParameterTypeOrNull = Factory.ParseTypeName("SpanCompatAction" & formalText.Substring(formalText.IndexOf("Buffers.SpanAction(", StringComparison.Ordinal) + "Buffers.SpanAction".Length))
                    End If
                    If formalParameterTypeOrNull IsNot Nothing Then
                        Return Factory.ObjectCreationExpression(CType(formalParameterTypeOrNull, VBS.TypeSyntax)) _
                                    .WithArgumentList(CreateArgList([addressOf]))
                    End If

                    Return [addressOf]
                End If
                ' a local function is a lambda variable of the type Action or Func, where a delegate of another type is wanted (an event, a parameter) it is passed as the address of its Invoke
                If symbol IsNot Nothing AndAlso symbol.IsKind(SymbolKind.Method) Then
                    Dim converted As ITypeSymbol = _semanticModel.GetTypeInfo(originalName).ConvertedType
                    If converted IsNot Nothing AndAlso converted.TypeKind = TypeKind.Delegate AndAlso Not (converted.ContainingNamespace?.ToDisplayString() = "System" AndAlso (converted.Name = "Action" OrElse converted.Name = "Func")) Then
                        Return Factory.AddressOfExpression(AddressOfKeyword.WithTrailingTrivia(SpaceTrivia), Factory.SimpleMemberAccessExpression(name, DotToken, Factory.IdentifierName("Invoke")))
                    End If
                End If
                Return name
            End Function

            '    ' This need to be looked up using current reference
            '    ' For now just include Path from System.IO
            '    If baseVbIdent.Equals("path", StringComparison.Ordinal) Then
            '        newIdentifier &= "1"
            '    End If
            '    usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(newIdentifier, isQualifiedNameOrTypeName, isField))
            '    Return (Factory.Identifier(newIdentifier), False)
            'End Function
            Friend Function MakeIdentifierUnique(csIdentifier As SyntaxToken, node As CS.CSharpSyntaxNode, isBracketNeeded As Boolean, isQualifiedNameOrTypeName As Boolean) As SyntaxToken
                Dim isField As Boolean = (node.AncestorsAndSelf().OfType(Of CSS.FieldDeclarationSyntax).Any And Not isQualifiedNameOrTypeName) OrElse (node.AncestorsAndSelf().OfType(Of CSS.AccessorDeclarationSyntax).Any AndAlso csIdentifier.ValueText.Equals("value", StringComparison.InvariantCulture))
                Dim baseIdent As String = If(isBracketNeeded, $"[{csIdentifier.ValueText}]", csIdentifier.ValueText)
                If baseIdent = "_" Then
                    baseIdent = "__"
                    Dim discardParameter As CSS.ParameterSyntax = TryCast(csIdentifier.Parent, CSS.ParameterSyntax)
                    Dim siblingParameters As IEnumerable(Of CSS.ParameterSyntax) = TryCast(discardParameter?.Parent, CSS.ParameterListSyntax)?.Parameters
                    If siblingParameters IsNot Nothing AndAlso siblingParameters.Any(Function(p As CSS.ParameterSyntax) p.Identifier.ValueText = "__") Then
                        ' the discard must not take the name of a parameter next to it
                        Return Factory.Identifier("___" & (siblingParameters.ToList.IndexOf(discardParameter) + 1).ToString(Globalization.CultureInfo.InvariantCulture)).WithConvertedTriviaFrom(csIdentifier)
                    End If
                    If siblingParameters IsNot Nothing AndAlso siblingParameters.Count(Function(p As CSS.ParameterSyntax) p.Identifier.ValueText = "_") > 1 Then
                        ' lambda (_, _) => 0 has several discards, VB needs distinct names
                        Return Factory.Identifier("__" & (siblingParameters.ToList.IndexOf(discardParameter) + 1).ToString(Globalization.CultureInfo.InvariantCulture)).WithConvertedTriviaFrom(csIdentifier)
                    End If
                End If
                If isQualifiedNameOrTypeName AndAlso TypeOf csIdentifier.Parent Is CSS.IdentifierNameSyntax AndAlso _semanticModel.SyntaxTree Is csIdentifier.SyntaxTree Then
                    ' The receiver of a member access is not a type name when it is a variable
                    Dim referredTo As ISymbol = _semanticModel.GetSymbolInfo(DirectCast(csIdentifier.Parent, CSS.IdentifierNameSyntax)).Symbol
                    If referredTo IsNot Nothing AndAlso (referredTo.Kind = SymbolKind.Local OrElse referredTo.Kind = SymbolKind.Parameter) Then
                        isQualifiedNameOrTypeName = False
                    End If
                End If
                If Not isQualifiedNameOrTypeName Then
                    Dim typeParameterClash As String = Me.GetNameClashingWithTypeParameter(csIdentifier)
                    If typeParameterClash IsNot Nothing Then
                        Return Factory.Identifier(typeParameterClash).WithConvertedTriviaFrom(csIdentifier)
                    End If
                End If
                ' a type parameter keeps the name it is declared with, a local named like it elsewhere is the one to rename
                If Not isQualifiedNameOrTypeName AndAlso TypeOf csIdentifier.Parent Is CSS.IdentifierNameSyntax AndAlso _semanticModel.SyntaxTree Is csIdentifier.SyntaxTree AndAlso
                   _semanticModel.GetSymbolInfo(DirectCast(csIdentifier.Parent, CSS.IdentifierNameSyntax)).Symbol?.Kind = SymbolKind.TypeParameter Then
                    isQualifiedNameOrTypeName = True
                End If
                ' Don't Change Qualified Names
                If isQualifiedNameOrTypeName Then
                    If Not _usedIdentifiers.ContainsKey(baseIdent) Then
                        _usedIdentifiers.Add(baseIdent, New SymbolTableEntry(baseIdent, isType:=True, isField))
                    End If
                    Return Factory.Identifier(baseIdent).WithConvertedTriviaFrom(csIdentifier)
                End If

                Return Me.GetSymbolTableEntry(csIdentifier, baseIdent, node, isQualifiedNameOrTypeName, isField).IdentToken
            End Function


            ''' <summary>The names that the fields of this file were declared with, which is the name of every use of the field.</summary>
            Friend ReadOnly _declaredFieldNames As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)

            Private Sub RecordDeclaredFieldName(csIdentifier As SyntaxToken, vbIdentifier As SyntaxToken)
                Dim declarator As CSS.VariableDeclaratorSyntax = TryCast(csIdentifier.Parent, CSS.VariableDeclaratorSyntax)
                If declarator Is Nothing OrElse Not TypeOf declarator.Parent?.Parent Is CSS.FieldDeclarationSyntax OrElse declarator.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return
                End If
                Dim declared As ISymbol = _semanticModel.GetDeclaredSymbol(declarator)
                If declared IsNot Nothing Then
                    _declaredFieldNames(declared.OriginalDefinition) = vbIdentifier.ValueText
                End If
            End Sub

            ''' <summary>
            ''' A field or property of a type of this file, declared or used by its simple name.
            ''' </summary>
            Private Shared Function IsFieldPropertyOrMethod(symbol As ISymbol) As Boolean
                Dim method As IMethodSymbol = TryCast(symbol, IMethodSymbol)
                Return symbol.Kind = SymbolKind.Field OrElse symbol.Kind = SymbolKind.Property OrElse symbol.Kind = SymbolKind.Event OrElse (method IsNot Nothing AndAlso method.MethodKind = MethodKind.Ordinary)
            End Function

            ''' <summary>
            ''' A field of a type in this file is named where it is declared, and the name is the same wherever it is used.
            ''' </summary>
            Private Function IsFieldDeclaredInThisFile(node As CSS.IdentifierNameSyntax) As Boolean
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim field As IFieldSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IFieldSymbol)
                Return field IsNot Nothing AndAlso Not field.IsImplicitlyDeclared AndAlso Not field.ContainingType.IsTupleType AndAlso field.DeclaringSyntaxReferences.Any(Function(r As SyntaxReference) r.SyntaxTree Is node.SyntaxTree)
            End Function

            ''' <summary>
            ''' A field named like a type that is not one of the members of its own type is not renamed, the type that is seen in another case
            ''' (Color Color) does not hide it. Its name is then the same in every file that uses it.
            ''' </summary>
            Private Function IsFieldOfTypeWithoutTypeNamed(id As SyntaxToken) As Boolean
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim field As IFieldSymbol = Nothing
                If TypeOf idParent Is CSS.VariableDeclaratorSyntax Then
                    field = TryCast(_semanticModel.GetDeclaredSymbol(idParent), IFieldSymbol)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    field = TryCast(_semanticModel.GetSymbolInfo(idParent).Symbol, IFieldSymbol)
                End If
                ' a field of a constructed type (C6<int>.x) is the field of the type that is declared
                field = field?.OriginalDefinition
                If field Is Nothing OrElse field.IsImplicitlyDeclared OrElse field.ContainingType Is Nothing OrElse field.ContainingType.IsTupleType OrElse Not field.DeclaringSyntaxReferences.Any Then
                    Return False
                End If
                Return Not field.ContainingType.GetMembers().Any(Function(m As ISymbol) m.Kind = SymbolKind.NamedType AndAlso String.Equals(m.Name, field.Name, StringComparison.OrdinalIgnoreCase))
            End Function

            ''' <summary>The name of a method of the source, where it is declared or called. A method that another type has in another case (Clear) is not renamed.</summary>
            Private Function IsMethodIdentifier(id As SyntaxToken) As Boolean
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                If TypeOf idParent Is CSS.MethodDeclarationSyntax Then
                    Return True
                End If
                If Not TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    Return False
                End If
                Dim called As ISymbol = _semanticModel.GetSymbolInfo(idParent).Symbol
                ' a local function is a variable of the method, not a member that is left as it is
                Return called IsNot Nothing AndAlso called.Kind = SymbolKind.Method AndAlso DirectCast(called, IMethodSymbol).MethodKind <> MethodKind.LocalFunction
            End Function

            Private Function IsSourceMemberIdentifier(id As SyntaxToken) As Boolean
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim member As ISymbol = Nothing
                If TypeOf idParent Is CSS.MethodDeclarationSyntax OrElse TypeOf idParent Is CSS.PropertyDeclarationSyntax Then
                    member = _semanticModel.GetDeclaredSymbol(idParent)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    member = _semanticModel.GetSymbolInfo(idParent).Symbol
                End If
                ' a member of a constructed type (C6<int>.x) is the member of the type that is declared
                member = member?.OriginalDefinition
                If member Is Nothing OrElse member.ContainingType Is Nothing OrElse Not member.DeclaringSyntaxReferences.Any() Then
                    Return False
                End If
                Dim method As IMethodSymbol = TryCast(member, IMethodSymbol)
                If method IsNot Nothing Then
                    If method.MethodKind <> MethodKind.Ordinary Then
                        Return False
                    End If
                ElseIf member.Kind <> SymbolKind.Property Then
                    Return False
                End If
                ' a member that has the name in another case is a clash that is solved by renaming
                Return Not member.ContainingType.GetMembers().Any(Function(m As ISymbol) Not m.IsImplicitlyDeclared AndAlso String.Equals(m.Name, member.Name, StringComparison.OrdinalIgnoreCase) AndAlso Not String.Equals(m.Name, member.Name, StringComparison.Ordinal))
            End Function

            Private Function IsMemberOfSourceType(id As SyntaxToken) As Boolean
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim symbol As ISymbol = Nothing
                If TypeOf idParent Is CSS.VariableDeclaratorSyntax OrElse TypeOf idParent Is CSS.PropertyDeclarationSyntax OrElse TypeOf idParent Is CSS.MethodDeclarationSyntax Then
                    symbol = _semanticModel.GetDeclaredSymbol(idParent)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    symbol = _semanticModel.GetSymbolInfo(idParent).Symbol
                End If
                symbol = symbol?.OriginalDefinition
                If symbol Is Nothing OrElse Not IsFieldPropertyOrMethod(symbol) OrElse symbol.IsImplicitlyDeclared OrElse Not symbol.DeclaringSyntaxReferences.Any Then
                    Return False
                End If
                If TypeOf symbol Is IMethodSymbol AndAlso DirectCast(symbol, IMethodSymbol).MethodKind = MethodKind.LocalFunction Then
                    Return False
                End If
                If symbol.Kind = SymbolKind.Method Then
                    ' a method is only left as it is when no other member has its name in another case, that one is renamed
                    Return Not symbol.ContainingType.GetMembers().Any(Function(m As ISymbol) m.Kind <> SymbolKind.NamedType AndAlso Not m.IsImplicitlyDeclared AndAlso Not String.Equals(m.Name, symbol.Name, StringComparison.Ordinal) AndAlso String.Equals(m.Name, symbol.Name, StringComparison.OrdinalIgnoreCase))
                End If
                Return True
            End Function

            ''' <summary>
            ''' VB names are case insensitive, so a local or parameter x hides the field or property X of its type.
            ''' </summary>
            ''' <returns>The new name, or Nothing if the name is fine</returns>
            ''' <summary>
            ''' True for a field of the type that is named like the field VB makes for an auto property, _Name, as the case of the name does not tell them apart.
            ''' </summary>
            Private Function IsNamedLikeBackingFieldOfAutoProperty(id As SyntaxToken) As Boolean
                If id.SyntaxTree IsNot _semanticModel.SyntaxTree OrElse id.Parent Is Nothing Then
                    Return False
                End If
                Dim field As IFieldSymbol = TryCast(If(TypeOf id.Parent Is CSS.VariableDeclaratorSyntax, _semanticModel.GetDeclaredSymbol(id.Parent), _semanticModel.GetSymbolInfo(id.Parent).Symbol), IFieldSymbol)
                If field Is Nothing OrElse field.ContainingType Is Nothing OrElse field.IsImplicitlyDeclared Then
                    Return False
                End If
                For Each propertySymbol As IPropertySymbol In field.ContainingType.GetMembers().OfType(Of IPropertySymbol)
                    If Not String.Equals("_" & propertySymbol.Name, field.Name, StringComparison.OrdinalIgnoreCase) Then
                        Continue For
                    End If
                    Dim declaration As CSS.PropertyDeclarationSyntax = TryCast(propertySymbol.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax, CSS.PropertyDeclarationSyntax)
                    If declaration IsNot Nothing AndAlso declaration.AccessorList IsNot Nothing AndAlso Not propertySymbol.IsAbstract AndAlso Not declaration.Modifiers.Any(CS.SyntaxKind.PartialKeyword) AndAlso
                       declaration.AccessorList.Accessors.All(Function(a As CSS.AccessorDeclarationSyntax) a.Body Is Nothing AndAlso a.ExpressionBody Is Nothing) Then
                        Return True
                    End If
                Next
                Return False
            End Function

            ''' <summary>
            ''' The name of the parameter that a named argument sets, which is the name the parameter was given where it is declared.
            ''' </summary>
            Private Function ConvertParameterNameOfArgument(nameColon As CSS.NameColonSyntax) As VBS.IdentifierNameSyntax
                Dim converted As VBS.IdentifierNameSyntax = DirectCast(nameColon.Name.Accept(Me), VBS.IdentifierNameSyntax)
                If nameColon.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return converted
                End If
                Dim parameter As IParameterSymbol = TryCast(_semanticModel.GetSymbolInfo(nameColon.Name).Symbol, IParameterSymbol)
                Dim declaration As CSS.ParameterSyntax = TryCast(parameter?.OriginalDefinition.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax, CSS.ParameterSyntax)
                If declaration Is Nothing OrElse Not _semanticModel.Compilation.ContainsSyntaxTree(declaration.SyntaxTree) OrElse declaration.SyntaxTree IsNot nameColon.SyntaxTree Then
                    ' the parameter of a method of a library, or of another file, is not renamed, whatever a variable of this name was called here
                    If declaration IsNot Nothing AndAlso _semanticModel.Compilation.ContainsSyntaxTree(declaration.SyntaxTree) Then
                        ' unless it has the name of a member of its own type, where it is renamed
                        Dim otherFileModel As SemanticModel = _semanticModel
                        Try
                            _semanticModel = otherFileModel.Compilation.GetSemanticModel(declaration.SyntaxTree)
                            Dim clash As String = Me.GetNameClashingWithMember(declaration.Identifier)
                            If clash IsNot Nothing Then
                                Return DirectCast(Factory.IdentifierName(clash).WithTriviaFrom(converted), VBS.IdentifierNameSyntax)
                            End If
                        Finally
                            _semanticModel = otherFileModel
                        End Try
                    End If
                    If parameter IsNot Nothing Then
                        Return DirectCast(Factory.IdentifierName(MakeVbSafeName(parameter.Name)).WithTriviaFrom(converted), VBS.IdentifierNameSyntax)
                    End If
                    Return converted
                End If
                Dim declaredName As String = Nothing
                If _declaredParameterNames.TryGetValue(declaration, declaredName) Then
                    Return DirectCast(Factory.IdentifierName(declaredName).WithTriviaFrom(converted), VBS.IdentifierNameSyntax)
                End If
                Dim callerModel As SemanticModel = _semanticModel
                Try
                    _semanticModel = callerModel.Compilation.GetSemanticModel(declaration.SyntaxTree)
                    Return Factory.IdentifierName(Me.GenerateSafeVbToken(declaration.Identifier, declaration).WithConvertedTriviaFrom(nameColon.Name.Identifier))
                Finally
                    _semanticModel = callerModel
                End Try
            End Function

            Private Function IsTypeNameInSource(id As SyntaxToken) As Boolean
                If id.SyntaxTree IsNot _semanticModel.SyntaxTree OrElse id.Parent Is Nothing Then
                    Return False
                End If
                Return TypeOf _semanticModel.GetSymbolInfo(id.Parent).Symbol Is INamedTypeSymbol
            End Function

            ''' <summary>True if the name is the use of a type, also in an attribute where it is the constructor that the name binds to. A type keeps its name.</summary>
            Private Function IsTypeReference(id As SyntaxToken) As Boolean
                If id.SyntaxTree IsNot _semanticModel.SyntaxTree OrElse Not (TypeOf id.Parent Is CSS.IdentifierNameSyntax OrElse (TypeOf id.Parent Is CSS.GenericNameSyntax AndAlso TypeOf id.Parent.Parent Is CSS.TupleElementSyntax)) Then
                    Return False
                End If
                Dim info As SymbolInfo = _semanticModel.GetSymbolInfo(id.Parent)
                Dim candidates As IEnumerable(Of ISymbol) = If(info.Symbol IsNot Nothing, {info.Symbol}, info.CandidateSymbols.AsEnumerable())
                Return candidates.Any(Function(c As ISymbol) TypeOf c Is INamedTypeSymbol OrElse (TypeOf c Is IMethodSymbol AndAlso DirectCast(c, IMethodSymbol).MethodKind = MethodKind.Constructor AndAlso TypeOf id.Parent.Parent Is CSS.AttributeSyntax))
            End Function

            ''' <summary>
            ''' True if a lambda or local function has the declaration inside, and a parameter or a local of the same name is declared in what is around it.
            ''' </summary>
            Private Shared Function IsHidingNameAround(declaration As SyntaxNode, name As String) As Boolean
                Dim insideFunction As Boolean = False
                Dim child As SyntaxNode = declaration
                For Each ancestor As SyntaxNode In declaration.Ancestors()
                    Dim parameters As IEnumerable(Of CSS.ParameterSyntax) = Nothing
                    If TypeOf ancestor Is CSS.ParenthesizedLambdaExpressionSyntax Then
                        parameters = DirectCast(ancestor, CSS.ParenthesizedLambdaExpressionSyntax).ParameterList.Parameters
                    ElseIf TypeOf ancestor Is CSS.SimpleLambdaExpressionSyntax Then
                        parameters = {DirectCast(ancestor, CSS.SimpleLambdaExpressionSyntax).Parameter}
                    ElseIf TypeOf ancestor Is CSS.LocalFunctionStatementSyntax Then
                        parameters = DirectCast(ancestor, CSS.LocalFunctionStatementSyntax).ParameterList.Parameters
                    ElseIf TypeOf ancestor Is CSS.BaseMethodDeclarationSyntax Then
                        parameters = DirectCast(ancestor, CSS.BaseMethodDeclarationSyntax).ParameterList.Parameters
                    End If
                    If insideFunction Then
                        If parameters IsNot Nothing AndAlso parameters.Any(Function(p As CSS.ParameterSyntax) p.Identifier.ValueText.Equals(name, StringComparison.OrdinalIgnoreCase)) Then
                            Return True
                        End If
                        Dim block As CSS.BlockSyntax = TryCast(ancestor, CSS.BlockSyntax)
                        If block IsNot Nothing AndAlso block.Statements.OfType(Of CSS.LocalDeclarationStatementSyntax).Any(
                            Function(d As CSS.LocalDeclarationStatementSyntax) d.Declaration.Variables.Any(Function(v As CSS.VariableDeclaratorSyntax) v.Identifier.ValueText.Equals(name, StringComparison.OrdinalIgnoreCase) AndAlso Not v.Equals(child) AndAlso Not v.Equals(declaration))) Then
                            Return True
                        End If
                    ElseIf parameters IsNot Nothing Then
                        insideFunction = True
                        If TypeOf ancestor Is CSS.BaseMethodDeclarationSyntax Then
                            Exit For
                        End If
                    End If
                    child = ancestor
                Next
                Return False
            End Function

            Private Shared Function IsNameAfterDot(name As CSS.IdentifierNameSyntax) As Boolean
                Dim access As CSS.MemberAccessExpressionSyntax = TryCast(name.Parent, CSS.MemberAccessExpressionSyntax)
                If access IsNot Nothing AndAlso access.Name Is name Then
                    ' this.Value is a use of the member, as the name alone is
                    Return Not TypeOf access.Expression Is CSS.ThisExpressionSyntax
                End If
                Return TypeOf name.Parent Is CSS.MemberBindingExpressionSyntax OrElse (TypeOf name.Parent Is CSS.QualifiedNameSyntax AndAlso DirectCast(name.Parent, CSS.QualifiedNameSyntax).Right Is name)
            End Function

            Private Function GetNameClashingWithMember(id As SyntaxToken) As String
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim symbol As ISymbol = Nothing
                If TypeOf idParent Is CSS.VariableDeclaratorSyntax OrElse TypeOf idParent Is CSS.ParameterSyntax OrElse TypeOf idParent Is CSS.SingleVariableDesignationSyntax OrElse
                   TypeOf idParent Is CSS.ForEachStatementSyntax OrElse TypeOf idParent Is CSS.CatchDeclarationSyntax Then
                    symbol = _semanticModel.GetDeclaredSymbol(idParent)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    symbol = _semanticModel.GetSymbolInfo(idParent).Symbol
                End If
                If symbol Is Nothing OrElse (symbol.Kind <> SymbolKind.Local AndAlso symbol.Kind <> SymbolKind.Parameter) Then
                    Return Nothing
                End If
                Dim containingType As INamedTypeSymbol = symbol.ContainingType
                ' a variable that a pattern makes is declared before the statement that has it, where a local of the same name in a block of that statement would hide it
                Dim designation As SyntaxNode = If(symbol.Kind = SymbolKind.Local, symbol.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax, Nothing)
                If TypeOf designation Is CSS.SingleVariableDesignationSyntax AndAlso designation.SyntaxTree Is _semanticModel.SyntaxTree Then
                    ' the statement that is in a block, which is where the declaration goes
                    Dim ownerMember As SyntaxNode = designation.Ancestors().FirstOrDefault(Function(a As SyntaxNode) TypeOf a Is CSS.StatementSyntax AndAlso (TypeOf a.Parent Is CSS.BlockSyntax OrElse TypeOf a.Parent Is CSS.SwitchSectionSyntax OrElse TypeOf a.Parent Is CSS.GlobalStatementSyntax))
                    If ownerMember IsNot Nothing AndAlso ownerMember.DescendantNodes().Any(
                        Function(n As SyntaxNode)
                            Dim otherName As SyntaxToken = Nothing
                            If TypeOf n Is CSS.VariableDeclaratorSyntax Then
                                otherName = DirectCast(n, CSS.VariableDeclaratorSyntax).Identifier
                            Else
                                Return False
                            End If
                            Return otherName.ValueText.Equals(symbol.Name, StringComparison.OrdinalIgnoreCase) AndAlso Not SymbolEqualityComparer.Default.Equals(_semanticModel.GetDeclaredSymbol(n), symbol)
                        End Function) Then
                        Return symbol.Name & "1"
                    End If
                End If
                ' a local of a lambda or local function that has the name of a parameter or local around it, which C# allows and VB does not
                If symbol.Kind = SymbolKind.Local Then
                    Dim localSyntax As SyntaxNode = symbol.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax
                    If localSyntax IsNot Nothing AndAlso localSyntax.SyntaxTree Is _semanticModel.SyntaxTree AndAlso Me.IsHidingNameAround(localSyntax, symbol.Name) Then
                        Return symbol.Name & "1"
                    End If
                End If
                ' a local can not have the name of the function it is in
                Dim containingMethod As IMethodSymbol = TryCast(symbol.ContainingSymbol, IMethodSymbol)
                If symbol.Kind = SymbolKind.Local AndAlso containingMethod IsNot Nothing AndAlso containingMethod.MethodKind = MethodKind.Ordinary AndAlso Not containingMethod.ReturnsVoid AndAlso
                   String.Equals(containingMethod.Name, symbol.Name, StringComparison.OrdinalIgnoreCase) Then
                    Return symbol.Name & "1"
                End If
                If containingType Is Nothing OrElse containingType.TypeKind = TypeKind.Enum Then
                    Return Nothing
                End If
                ' the members of the type and the ones it inherits that it can see
                Dim visibleMembers As New List(Of ISymbol)
                Dim memberType As INamedTypeSymbol = containingType
                While memberType IsNot Nothing
                    Dim isOwn As Boolean = SymbolEqualityComparer.Default.Equals(memberType, containingType)
                    visibleMembers.AddRange(memberType.GetMembers().Where(Function(mb As ISymbol) isOwn OrElse mb.DeclaredAccessibility <> Accessibility.Private))
                    memberType = memberType.BaseType
                End While
                ' a nested type sees the members of the types around it too
                Dim outerType As INamedTypeSymbol = containingType.ContainingType
                While outerType IsNot Nothing
                    visibleMembers.AddRange(outerType.GetMembers())
                    outerType = outerType.ContainingType
                End While
                Dim clashes As Boolean = visibleMembers.Any(
                    Function(m As ISymbol) As Boolean
                        If Not IsFieldPropertyOrMethod(m) OrElse m.IsImplicitlyDeclared OrElse
                           Not String.Equals(m.Name, symbol.Name, StringComparison.OrdinalIgnoreCase) OrElse String.Equals(m.Name, symbol.Name, StringComparison.Ordinal) Then
                            Return False
                        End If
                        ' a field that is renamed because of its own clash no longer hides the name
                        Dim declarator As CSS.VariableDeclaratorSyntax = TryCast(m.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax, CSS.VariableDeclaratorSyntax)
                        If declarator IsNot Nothing AndAlso Me.GetFieldNameWithoutCaseClash(declarator.Identifier) IsNot Nothing Then
                            Return False
                        End If
                        ' it only matters when the member is used by its simple name next to the variable
                        Dim owner As SyntaxNode = symbol.ContainingSymbol?.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax
                        ' the name after a dot (value.Value) is not read by its simple name, and counting it would make the name of the parameter
                        ' depend on whether a branch of an #if that has it is the one that is active
                        Return owner IsNot Nothing AndAlso owner.SyntaxTree Is _semanticModel.SyntaxTree AndAlso owner.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)().Any(
                            Function(n As CSS.IdentifierNameSyntax) n.Identifier.ValueText.Equals(m.Name, StringComparison.Ordinal) AndAlso
                                                                    Not IsNameAfterDot(n) AndAlso
                                                                    SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(n).Symbol?.OriginalDefinition, m.OriginalDefinition))
                    End Function)
                If Not clashes Then
                    ' a type used by its simple name next to the variable is hidden by it, Color.Red is read as a member of the parameter color
                    Dim typeOwner As SyntaxNode = symbol.ContainingSymbol?.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax
                    clashes = typeOwner IsNot Nothing AndAlso typeOwner.SyntaxTree Is _semanticModel.SyntaxTree AndAlso typeOwner.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)().Any(
                        Function(n As CSS.IdentifierNameSyntax) String.Equals(n.Identifier.ValueText, symbol.Name, StringComparison.OrdinalIgnoreCase) AndAlso
                                                                Not String.Equals(n.Identifier.ValueText, symbol.Name, StringComparison.Ordinal) AndAlso
                                                                TypeOf _semanticModel.GetSymbolInfo(n).Symbol Is INamedTypeSymbol)
                End If
                Return If(clashes, symbol.Name & "1", Nothing)
            End Function

            ''' <summary>
            ''' VB names are case insensitive, so a local or parameter t is declared twice next to the type parameter T of its method or type.
            ''' </summary>
            ''' <returns>The new name, or Nothing if the name is fine</returns>
            Private Function GetNameClashingWithTypeParameter(id As SyntaxToken) As String
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim symbol As ISymbol = Nothing
                If TypeOf idParent Is CSS.VariableDeclaratorSyntax OrElse TypeOf idParent Is CSS.ParameterSyntax OrElse TypeOf idParent Is CSS.SingleVariableDesignationSyntax OrElse
                   TypeOf idParent Is CSS.ForEachStatementSyntax OrElse TypeOf idParent Is CSS.CatchDeclarationSyntax Then
                    symbol = _semanticModel.GetDeclaredSymbol(idParent)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    symbol = _semanticModel.GetSymbolInfo(idParent).Symbol
                End If
                If symbol Is Nothing OrElse (symbol.Kind <> SymbolKind.Local AndAlso symbol.Kind <> SymbolKind.Parameter) Then
                    Return Nothing
                End If
                Dim container As ISymbol = symbol.ContainingSymbol
                While container IsNot Nothing
                    Dim typeParameters As System.Collections.Immutable.ImmutableArray(Of ITypeParameterSymbol) = Nothing
                    If TypeOf container Is IMethodSymbol Then
                        typeParameters = DirectCast(container, IMethodSymbol).TypeParameters
                    ElseIf TypeOf container Is INamedTypeSymbol Then
                        typeParameters = DirectCast(container, INamedTypeSymbol).TypeParameters
                    End If
                    If Not typeParameters.IsDefaultOrEmpty AndAlso typeParameters.Any(Function(tp As ITypeParameterSymbol) String.Equals(tp.Name, symbol.Name, StringComparison.OrdinalIgnoreCase)) Then
                        Return symbol.Name & "1"
                    End If
                    container = container.ContainingSymbol
                End While
                Return Nothing
            End Function

            ''' <summary>
            ''' VB names are case insensitive, so a field that only differs by case from another member
            ''' of its type (field name, property Name) gets a leading underscore.
            ''' </summary>
            ''' <returns>The new name, or Nothing if id is not such a field</returns>
            Private Function GetFieldNameWithoutCaseClash(id As SyntaxToken) As String
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim field As IFieldSymbol
                If TypeOf idParent Is CSS.VariableDeclaratorSyntax Then
                    field = TryCast(_semanticModel.GetDeclaredSymbol(idParent), IFieldSymbol)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    field = TryCast(_semanticModel.GetSymbolInfo(idParent).Symbol, IFieldSymbol)
                End If
                If field Is Nothing OrElse field.IsImplicitlyDeclared OrElse field.ContainingType Is Nothing Then
                    Return Nothing
                End If
                If field.ContainingType.TypeKind = TypeKind.Enum Then
                    Return Nothing
                End If
                Dim clashes As Boolean = field.ContainingType.GetMembers.Any(
                    Function(m As ISymbol) As Boolean
                        If m Is field OrElse m.IsImplicitlyDeclared OrElse m.Kind = SymbolKind.Method AndAlso DirectCast(m, IMethodSymbol).AssociatedSymbol IsNot Nothing Then
                            Return False
                        End If
                        If Not String.Equals(m.Name, field.Name, StringComparison.OrdinalIgnoreCase) OrElse String.Equals(m.Name, field.Name, StringComparison.Ordinal) Then
                            Return False
                        End If
                        Return m.Kind <> SymbolKind.Field OrElse String.CompareOrdinal(m.Name, field.Name) < 0
                    End Function)
                If Not clashes Then
                    Return Nothing
                End If
                ' an auto-property named Label has the hidden backing field _Label in VB
                Dim backingFieldName As String = "_" & field.Name
                Dim hasBackingFieldClash As Boolean = field.ContainingType.GetMembers.OfType(Of IPropertySymbol).Any(
                    Function(p As IPropertySymbol) As Boolean
                        Dim propertyDeclaration As CSS.PropertyDeclarationSyntax = TryCast(p.DeclaringSyntaxReferences.FirstOrDefault?.GetSyntax, CSS.PropertyDeclarationSyntax)
                        Return propertyDeclaration IsNot Nothing AndAlso propertyDeclaration.ExpressionBody Is Nothing AndAlso
                               propertyDeclaration.AccessorList.Accessors.All(Function(a As CSS.AccessorDeclarationSyntax) a.Body Is Nothing AndAlso a.ExpressionBody Is Nothing) AndAlso
                               String.Equals("_" & p.Name, backingFieldName, StringComparison.OrdinalIgnoreCase)
                    End Function)
                Return If(hasBackingFieldClash, "m_" & field.Name, backingFieldName)
            End Function

            ''' <summary>
            ''' VB names are case insensitive, so a property, method or event that only differs by case from a type nested in its type is declared twice.
            ''' </summary>
            ''' <returns>The new name, or Nothing if the name is fine</returns>
            Private Function GetMemberNameWithoutNestedTypeClash(id As SyntaxToken) As String
                If Not Me.IsRewriterOn(RewriterOptions.NestedTypeNameClash) Then
                    Return Nothing
                End If
                Dim idParent As SyntaxNode = id.Parent
                If idParent Is Nothing OrElse idParent.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim member As ISymbol = Nothing
                If TypeOf idParent Is CSS.PropertyDeclarationSyntax OrElse TypeOf idParent Is CSS.MethodDeclarationSyntax OrElse TypeOf idParent Is CSS.EventDeclarationSyntax Then
                    member = _semanticModel.GetDeclaredSymbol(idParent)
                ElseIf TypeOf idParent Is CSS.IdentifierNameSyntax Then
                    member = _semanticModel.GetSymbolInfo(idParent).Symbol
                End If
                If member Is Nothing OrElse member.IsImplicitlyDeclared OrElse member.ContainingType Is Nothing OrElse member.IsOverride OrElse
                   Not (TypeOf member Is IPropertySymbol OrElse TypeOf member Is IEventSymbol OrElse (TypeOf member Is IMethodSymbol AndAlso DirectCast(member, IMethodSymbol).MethodKind = MethodKind.Ordinary)) Then
                    Return Nothing
                End If
                If member.ContainingType.GetTypeMembers().Any(Function(t As INamedTypeSymbol) String.Equals(t.Name, member.Name, StringComparison.OrdinalIgnoreCase) AndAlso Not String.Equals(t.Name, member.Name, StringComparison.Ordinal)) Then
                    Return member.Name & "1"
                End If
                Return Nothing
            End Function

            ''' <summary>
            ''' Returns Safe VB Name
            ''' </summary>
            ''' <param name="id">Original Variable Name</param>
            ''' <param name="node"></param>
            ''' <param name="isQualifiedName">True if name is part of a Qualified Name and should not be renamed</param>
            ''' <param name="isTypeName"></param>
            ''' <returns></returns>
            Public Function GenerateSafeVbToken(id As SyntaxToken, node As CS.CSharpSyntaxNode, isQualifiedName As Boolean, isTypeName As Boolean) As SyntaxToken
                Dim identifierToken As SyntaxToken = Me.GenerateSafeVbTokenCore(id, node, isQualifiedName, isTypeName)
                Me.RecordDeclaredFieldName(id, identifierToken)
                Return identifierToken
            End Function

            Private Function GenerateSafeVbTokenCore(id As SyntaxToken, node As CS.CSharpSyntaxNode, isQualifiedName As Boolean, isTypeName As Boolean) As SyntaxToken
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If
                Dim nestedTypeClashFreeName As String = Me.GetMemberNameWithoutNestedTypeClash(id)
                If nestedTypeClashFreeName IsNot Nothing Then
                    Return Factory.Identifier(nestedTypeClashFreeName).WithConvertedTriviaFrom(id)
                End If
                If Not isTypeName Then
                    Dim clashFreeName As String = Me.GetFieldNameWithoutCaseClash(id)
                    If clashFreeName IsNot Nothing Then
                        Return Factory.Identifier(clashFreeName).WithConvertedTriviaFrom(id)
                    End If
                End If
                If id.ValueText = "var" AndAlso TypeOf id.Parent Is CSS.IdentifierNameSyntax AndAlso DirectCast(id.Parent, CSS.IdentifierNameSyntax).IsVar Then
                    ' The var keyword is not a name, so it must not claim Var for itself
                    Return Factory.Identifier("var").WithConvertedTriviaFrom(id)
                End If
                Dim keywordKind As VB.SyntaxKind = VB.SyntaxFacts.GetKeywordKind(id.ValueText)
                If isTypeName Then
                    isQualifiedName = True
                Else
                    If VB.SyntaxFacts.IsPredefinedType(keywordKind) Then
                        Return Me.MakeIdentifierUnique(id, node, isBracketNeeded:=True, isQualifiedNameOrTypeName:=isQualifiedName)
                    End If
                End If
                ' TODO Workaround till we get a list of special variables
                If id.Text().Equals("RECT", StringComparison.Ordinal) Then
                    Return Factory.Identifier("RECT_Renamed")
                End If
                Dim idParent As SyntaxNode = id.Parent
                If VB.SyntaxFacts.IsKeywordKind(keywordKind) OrElse id.ValueText = "Yield" Then
                    Dim bracketNeeded As Boolean = True
                    If idParent Is Nothing OrElse
                    IsKind(keywordKind, VB.SyntaxKind.REMKeyword, VB.SyntaxKind.DelegateKeyword) OrElse
                    id.Text.Chars(0) = "@" Then
                        ' Do nothing
                    ElseIf TypeOf idParent.Parent Is CSS.MemberAccessExpressionSyntax Then
                        Dim memberAccessExpression As CSS.MemberAccessExpressionSyntax = CType(idParent?.Parent, CSS.MemberAccessExpressionSyntax)
                        If TypeOf memberAccessExpression.Expression IsNot CSS.GenericNameSyntax Then
                            bracketNeeded = memberAccessExpression.Expression.ToString.Equals(id.ToString, StringComparison.Ordinal)
                        End If
                        ' ReSharper disable once VBUseFirstInstead
                    ElseIf idParent.AncestorsAndSelf().OfType(Of CSS.UsingDirectiveSyntax).FirstOrDefault().IsKind(CS.SyntaxKind.UsingDirective) Then
                        id = Factory.Token(keywordKind).WithTriviaFrom(id)
                        bracketNeeded = False
                    End If
                    Return Me.MakeIdentifierUnique(id, node, bracketNeeded, isQualifiedNameOrTypeName:=isQualifiedName)
                End If
                If (Not isQualifiedName) AndAlso idParent?.IsParentKind(CS.SyntaxKind.Parameter) Then
                    Dim param As CSS.ParameterSyntax = DirectCast(idParent.Parent, CSS.ParameterSyntax)
                    Dim methodDeclaration As CSS.MethodDeclarationSyntax = TryCast(param.Parent?.Parent, CSS.MethodDeclarationSyntax)
                    isQualifiedName = methodDeclaration Is Nothing OrElse
                                      String.Compare(methodDeclaration.Identifier.ValueText, id.ValueText, ignoreCase:=True, Globalization.CultureInfo.InvariantCulture) = 0 OrElse
                                      String.Compare(param.Type.ToString, id.ValueText, ignoreCase:=False,
                                      Globalization.CultureInfo.InvariantCulture) = 0
                End If
                Return Me.MakeIdentifierUnique(id, node, isBracketNeeded:=False, isQualifiedNameOrTypeName:=isQualifiedName)
            End Function

            ''' <summary>
            ''' Returns Safe VB Name with QualifiedName and TypeName both false
            ''' </summary>
            ''' <param name="id"></param>
            ''' <returns></returns>
            ''' <param name="node"></param>
            Public Function GenerateSafeVbToken(id As SyntaxToken, node As CS.CSharpSyntaxNode) As SyntaxToken
                Return Me.GenerateSafeVbToken(id, node, isQualifiedName:=False, isTypeName:=False)
            End Function

            'Private Function GetSymbolTableEntry(csIdentifier As SyntaxToken, baseVbIdent As String, usedIdentifiers As Dictionary(Of String, SymbolTableEntry), node As CS.CSharpSyntaxNode, model As SemanticModel, isQualifiedNameOrTypeName As Boolean, isField As Boolean) As (IdentToken As SyntaxToken, MeNeeded As Boolean)
            '    ' TODO Workaround till we get a list of special variables
            '    If csIdentifier.ToString().Equals("Path", StringComparison.Ordinal) Then
            '        Return (Factory.Identifier("Path"), False)
            '    End If
            '    If usedIdentifiers.ContainsKey(baseVbIdent) Then
            '        Dim symbolTableEntry As SymbolTableEntry = usedIdentifiers(baseVbIdent)
            '        Return (Factory.Identifier(symbolTableEntry.Name).WithConvertedTriviaFrom(csIdentifier), symbolTableEntry.IsProperty)
            '    End If
            '    For Each ident As KeyValuePair(Of String, SymbolTableEntry) In usedIdentifiers
            '        If String.Compare(ident.Key, baseVbIdent, ignoreCase:=False, Globalization.CultureInfo.InvariantCulture) = 0 Then
            '            ' We have an exact match keep looking
            '            Return (Factory.Identifier(ident.Key), ident.Value.IsProperty)
            '        End If
            '        If String.Compare(ident.Key, baseVbIdent, ignoreCase:=True, Globalization.CultureInfo.InvariantCulture) = 0 Then
            '            ' If we are here we have seen the variable in a different case so fix it
            '            Dim uniqueName As String = baseVbIdent.GetNewUniqueName(usedIdentifiers, isQualifiedNameOrTypeName, node.GetScopingBlock, model)
            '            If usedIdentifiers(ident.Key).IsType Then
            '                usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(uniqueName, isType:=False, isField))
            '            Else
            '                usedIdentifiers.Add(baseVbIdent, New SymbolTableEntry(uniqueName, isQualifiedNameOrTypeName, isField))
            '            End If
            '            Dim symbolTableEntry As SymbolTableEntry = usedIdentifiers(baseVbIdent)
            '            Return (Factory.Identifier(symbolTableEntry.Name).WithConvertedTriviaFrom(csIdentifier), symbolTableEntry.IsProperty)
            '        End If
            '    Next
            '    Dim newIdentifier As String = baseVbIdent
            Public Overrides Function VisitAliasQualifiedName(node As CSS.AliasQualifiedNameSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If
                Return Me.WrapTypedNameIfNecessary(Factory.QualifiedName(DirectCast(node.Alias.Accept(Me), VBS.NameSyntax), DirectCast(node.Name.Accept(Me), VBS.SimpleNameSyntax)), node).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitGenericName(node As CSS.GenericNameSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If

                Dim typeArguments As VBS.TypeArgumentListSyntax = DirectCast(node.TypeArgumentList.Accept(Me), VBS.TypeArgumentListSyntax)
                If node.Parent.IsKind(CS.SyntaxKind.MethodDeclaration) Then
                    If CType(node.Parent, CSS.MethodDeclarationSyntax).ReturnType.Equals(node) Then
                        Return Me.WrapTypedNameIfNecessary(Factory.GenericName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=False, isTypeName:=True).WithTrailingTrivia, typeArguments), node)
                    End If
                End If
                If node.Parent.IsKind(CS.SyntaxKind.ObjectCreationExpression) Then
                    Return Me.WrapTypedNameIfNecessary(Factory.GenericName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=False, isTypeName:=True).WithTrailingTrivia, typeArguments), node)
                End If
                Dim accessedParent As CSS.MemberAccessExpressionSyntax = TryCast(node.Parent, CSS.MemberAccessExpressionSyntax)
                If accessedParent IsNot Nothing AndAlso accessedParent.Name Is node AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso Me.AreTypeArgumentsOfExtensionInferredFromItsReceiver(node) Then
                    ' VB turns an extension method down that has type arguments written where they could be inferred, when it has overloads without any
                    Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=False).WithTrailingTrivia), node)
                End If
                If (accessedParent IsNot Nothing AndAlso accessedParent.Name Is node) OrElse TypeOf node.Parent Is CSS.MemberBindingExpressionSyntax Then
                    ' Array.Empty<T>() is a member of another type, a local of the same name does not rename it
                    Return Me.WrapTypedNameIfNecessary(Factory.GenericName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=False).WithTrailingTrivia, typeArguments), node)
                End If
                Return Me.WrapTypedNameIfNecessary(Factory.GenericName(Me.GenerateSafeVbToken(node.Identifier, node).WithTrailingTrivia, typeArguments), node)
            End Function

            ''' <summary>
            ''' True for a call of an extension method, written with type arguments, whose type parameters all appear in the type it extends.
            ''' </summary>
            Private Function AreTypeArgumentsOfExtensionInferredFromItsReceiver(node As CSS.GenericNameSyntax) As Boolean
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If method Is Nothing OrElse method.ReducedFrom Is Nothing OrElse method.ReducedFrom.TypeParameters.Length = 0 Then
                    Return False
                End If
                Dim receiverType As ITypeSymbol = method.ReducedFrom.Parameters(0).Type
                Return method.ReducedFrom.TypeParameters.All(Function(p As ITypeParameterSymbol) Me.MentionsTypeParameter(receiverType, p))
            End Function

            Private Function MentionsTypeParameter(type As ITypeSymbol, parameter As ITypeParameterSymbol) As Boolean
                If SymbolEqualityComparer.Default.Equals(type, parameter) Then
                    Return True
                End If
                Dim named As INamedTypeSymbol = TryCast(type, INamedTypeSymbol)
                If named IsNot Nothing Then
                    Return named.TypeArguments.Any(Function(a As ITypeSymbol) Me.MentionsTypeParameter(a, parameter))
                End If
                Dim array As IArrayTypeSymbol = TryCast(type, IArrayTypeSymbol)
                Return array IsNot Nothing AndAlso Me.MentionsTypeParameter(array.ElementType, parameter)
            End Function

            ''' <summary>
            ''' The parameter, if node refers to a parameter of a C# 12 primary constructor on a class or struct.
            ''' Such parameters are captured by the type, VB has no equivalent so they become private fields.
            ''' </summary>
            Private Function GetPrimaryConstructorParameter(node As CSS.IdentifierNameSyntax) As IParameterSymbol
                Dim parameter As IParameterSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IParameterSymbol)
                Dim constructorSymbol As IMethodSymbol = TryCast(parameter?.ContainingSymbol, IMethodSymbol)
                If constructorSymbol Is Nothing OrElse constructorSymbol.MethodKind <> MethodKind.Constructor Then
                    Return Nothing
                End If
                If Not constructorSymbol.DeclaringSyntaxReferences.Any(Function(r As SyntaxReference) TypeOf r.GetSyntax() Is CSS.ClassDeclarationSyntax OrElse TypeOf r.GetSyntax() Is CSS.StructDeclarationSyntax) Then
                    Return Nothing
                End If
                ' The base type arguments (class D(int x) : B(x)) are evaluated by the constructor itself, where the real parameter is in scope.
                If node.Ancestors().OfType(Of CSS.PrimaryConstructorBaseTypeSyntax).Any Then
                    Return Nothing
                End If
                Return parameter
            End Function

            ''' <summary>
            ''' Greater than zero while an initializer is converted to be written in the constructor.
            ''' </summary>
            Private _primaryInitializerDepth As Integer

            Private ReadOnly _primaryParameterNames As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)

            Friend Function InitializerUsesPrimaryConstructorParameter(initializer As CSS.EqualsValueClauseSyntax) As Boolean
                Return initializer IsNot Nothing AndAlso
                       initializer.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax).Any(Function(i As CSS.IdentifierNameSyntax) Me.GetPrimaryConstructorParameter(i) IsNot Nothing)
            End Function

            ''' <summary>
            ''' Whether a member of the type reads the parameter other than in an initializer, which is where the parameter has to be kept in a field.
            ''' </summary>
            Private Function IsPrimaryConstructorParameterCaptured(node As CSS.TypeDeclarationSyntax, parameter As IParameterSymbol) As Boolean
                If parameter Is Nothing Then
                    Return True
                End If
                For Each member As CSS.MemberDeclarationSyntax In node.Members
                    For Each identifier As CSS.IdentifierNameSyntax In member.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax)
                        If Not SymbolEqualityComparer.Default.Equals(_semanticModel.GetSymbolInfo(identifier).Symbol, parameter) Then
                            Continue For
                        End If
                        Dim holder As CSS.EqualsValueClauseSyntax = identifier.Ancestors().OfType(Of CSS.EqualsValueClauseSyntax).FirstOrDefault
                        Dim isMovedInitializer As Boolean = holder IsNot Nothing AndAlso
                            ((TypeOf holder.Parent Is CSS.VariableDeclaratorSyntax AndAlso TypeOf holder.Parent.Parent?.Parent Is CSS.FieldDeclarationSyntax AndAlso Not DirectCast(holder.Parent.Parent.Parent, CSS.FieldDeclarationSyntax).Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not DirectCast(holder.Parent.Parent.Parent, CSS.FieldDeclarationSyntax).Modifiers.Any(CS.SyntaxKind.ConstKeyword)) OrElse
                             (TypeOf holder.Parent Is CSS.PropertyDeclarationSyntax AndAlso Not DirectCast(holder.Parent, CSS.PropertyDeclarationSyntax).Modifiers.Any(CS.SyntaxKind.StaticKeyword)))
                        If Not isMovedInitializer Then
                            Return True
                        End If
                    Next
                Next
                Return False
            End Function

            Private Function PropertyInitializerUsesPrimaryConstructorParameter(node As CSS.PropertyDeclarationSyntax) As Boolean
                Return node.Initializer IsNot Nothing AndAlso
                       node.Initializer.DescendantNodes().OfType(Of CSS.IdentifierNameSyntax).Any(Function(i As CSS.IdentifierNameSyntax) Me.GetPrimaryConstructorParameter(i) IsNot Nothing)
            End Function

            ''' <summary>
            ''' Name of the private field that holds a primary constructor parameter.
            ''' </summary>
            Private Shared Function PrimaryConstructorFieldName(parameterName As String, containingType As INamedTypeSymbol) As String
                ' an escaped name ([next]) is a name of its own as part of the longer one
                parameterName = parameterName.TrimStart("["c).TrimEnd("]"c)
                ' VB names are case insensitive: a property X gets a backing field _X, which would clash with _x
                If containingType IsNot Nothing AndAlso containingType.GetMembers().OfType(Of IPropertySymbol).Any(Function(p As IPropertySymbol) String.Equals(p.Name, parameterName, StringComparison.OrdinalIgnoreCase)) Then
                    Return $"m_{parameterName}"
                End If
                Return $"_{parameterName}"
            End Function

            ''' <summary>
            ''' class C(int x) : B(x) becomes a private field per parameter plus a constructor that assigns them.
            ''' </summary>
            Private Function BuildPrimaryConstructorMembers(node As CSS.TypeDeclarationSyntax) As List(Of VBS.StatementSyntax)
                Dim result As New List(Of VBS.StatementSyntax)
                Dim csParameters As CSS.ParameterListSyntax = node.ParameterList
                If csParameters Is Nothing OrElse Not csParameters.Parameters.Any Then
                    Return result
                End If

                Dim vbParameters As VBS.ParameterListSyntax = DirectCast(csParameters.Accept(Me), VBS.ParameterListSyntax)
                Dim constructorStatements As New SyntaxList(Of VBS.StatementSyntax)

                Dim baseWithArguments As CSS.PrimaryConstructorBaseTypeSyntax = node.BaseList?.Types.OfType(Of CSS.PrimaryConstructorBaseTypeSyntax).FirstOrDefault
                If baseWithArguments IsNot Nothing Then
                    Dim baseArguments As VBS.ArgumentListSyntax = DirectCast(baseWithArguments.ArgumentList.Accept(Me), VBS.ArgumentListSyntax)
                    Dim baseNew As VBS.InvocationExpressionSyntax = Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(MyBaseExpression, Factory.IdentifierName("New")), baseArguments)
                    constructorStatements = constructorStatements.Add(Factory.ExpressionStatement(baseNew))
                End If

                For Each parameterEntry As IndexClass(Of VBS.ParameterSyntax) In vbParameters.Parameters.WithIndex
                    Dim vbParameter As VBS.ParameterSyntax = parameterEntry.Value
                    Dim parameterName As String = vbParameter.Identifier.Identifier.ValueText
                    Dim csParameterSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(csParameters.Parameters(parameterEntry.Index))
                    If csParameterSymbol IsNot Nothing Then
                        _primaryParameterNames(csParameterSymbol) = parameterName
                    End If
                    If Not Me.IsPrimaryConstructorParameterCaptured(node, TryCast(_semanticModel.GetDeclaredSymbol(csParameters.Parameters(parameterEntry.Index)), IParameterSymbol)) Then
                        Continue For
                    End If
                    Dim fieldName As String = PrimaryConstructorFieldName(parameterName, TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol))
                    Dim asClause As VBS.SimpleAsClauseSyntax = TryCast(vbParameter.AsClause, VBS.SimpleAsClauseSyntax)
                    Dim declarator As VBS.VariableDeclaratorSyntax = Factory.VariableDeclarator(Factory.SingletonSeparatedList(Factory.ModifiedIdentifier(Factory.Identifier(fieldName))),
                                                                                                asClause?.WithoutTrivia.WithLeadingTrivia(SpaceTrivia),
                                                                                                initializer:=Nothing)
                    Dim field As VBS.FieldDeclarationSyntax = Factory.FieldDeclaration(Factory.List(Of VBS.AttributeListSyntax)(),
                                                                                       Factory.TokenList(PrivateKeyword),
                                                                                       Factory.SingletonSeparatedList(declarator))
                    result.Add(field)
                    constructorStatements = constructorStatements.Add(Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement,
                                                                                                  Factory.IdentifierName(fieldName),
                                                                                                  EqualsToken,
                                                                                                  Factory.IdentifierName(parameterName)))
                Next
                ' VB runs property initializers before the constructor body, so those that use a parameter are assigned in the constructor.
                For Each propertyNode As CSS.PropertyDeclarationSyntax In node.Members.OfType(Of CSS.PropertyDeclarationSyntax)
                    If Me.PropertyInitializerUsesPrimaryConstructorParameter(propertyNode) Then
                        _primaryInitializerDepth += 1
                        Dim propertyValue As VBS.ExpressionSyntax = DirectCast(propertyNode.Initializer.Value.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia
                        _primaryInitializerDepth -= 1
                        constructorStatements = constructorStatements.Add(Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement,
                                                                                                      Factory.SimpleMemberAccessExpression(MeExpression, Factory.IdentifierName(propertyNode.Identifier.ValueText)),
                                                                                                      EqualsToken,
                                                                                                      propertyValue))
                    End If
                Next
                ' the same goes for fields, whose initializers are left out where the field is declared
                For Each fieldNode As CSS.FieldDeclarationSyntax In node.Members.OfType(Of CSS.FieldDeclarationSyntax)
                    If fieldNode.Modifiers.Any(CS.SyntaxKind.StaticKeyword) OrElse fieldNode.Modifiers.Any(CS.SyntaxKind.ConstKeyword) Then
                        Continue For
                    End If
                    For Each variable As CSS.VariableDeclaratorSyntax In fieldNode.Declaration.Variables
                        If Me.InitializerUsesPrimaryConstructorParameter(variable.Initializer) Then
                            _primaryInitializerDepth += 1
                            Dim fieldValue As VBS.ExpressionSyntax = DirectCast(variable.Initializer.Value.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia
                            _primaryInitializerDepth -= 1
                            constructorStatements = constructorStatements.Add(Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement,
                                                                                                          Factory.SimpleMemberAccessExpression(MeExpression, Factory.IdentifierName(Me.GenerateSafeVbToken(variable.Identifier, variable))),
                                                                                                          EqualsToken,
                                                                                                          fieldValue))
                        End If
                    Next
                Next
                result.Add(Factory.ConstructorBlock(Factory.SubNewStatement(attributeLists:=Nothing,
                                                                            modifiers:=Factory.TokenList(PublicKeyword),
                                                                            vbParameters.WithoutTrivia
                                                                           ).WithTrailingEol(), constructorStatements).WithTrailingEol)
                Return result
            End Function

            ''' <summary>
            ''' Ref locals that are written as the variable they refer to, VB has no way to alias a variable.
            ''' </summary>
            Friend ReadOnly _refLocalAliases As New Dictionary(Of ISymbol, CSS.ExpressionSyntax)(SymbolEqualityComparer.Default)

            ''' <summary>
            ''' For a ref local whose target is made of variables that change later: the variable that keeps the value each one had.
            ''' </summary>
            Friend ReadOnly _refLocalSnapshots As New Dictionary(Of ISymbol, Dictionary(Of ISymbol, String))(SymbolEqualityComparer.Default)

            ''' <summary>
            ''' Parameters of an async iterator that are copied into locals of each enumeration, so enumerations don't share what the body changes.
            ''' </summary>
            ''' <summary>The name that a parameter was declared with, a name argument that comes after it must use the same.</summary>
            Friend ReadOnly _declaredParameterNames As New Dictionary(Of CSS.ParameterSyntax, String)
            ''' <summary>The name of the variable that a local function became, its calls use it whatever the symbol table says of the name.</summary>
            Friend ReadOnly _declaredLocalNames As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)

            ''' <summary>The name a variable of a pattern was declared with, its uses have the same</summary>
            Friend Sub RecordDeclaredLocalName(designation As CSS.SingleVariableDesignationSyntax, token As SyntaxToken)
                Dim declared As ISymbol = _semanticModel.GetDeclaredSymbol(designation)
                If declared IsNot Nothing Then
                    _declaredLocalNames(declared) = token.ValueText
                End If
            End Sub

            Friend ReadOnly _localFunctionNames As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)
            Friend ReadOnly _parameterRenames As New Dictionary(Of ISymbol, String)(SymbolEqualityComparer.Default)

            Private ReadOnly _discardNames As New Dictionary(Of CSS.IdentifierNameSyntax, String)

            Public Overrides Function VisitIdentifierName(node As CSS.IdentifierNameSyntax) As VB.VisualBasicSyntaxNode
                Return Me.WrapVolatileRead(node, Me.VisitIdentifierNameCore(node))
            End Function

            Private Function VisitIdentifierNameCore(node As CSS.IdentifierNameSyntax) As VB.VisualBasicSyntaxNode
                If _parameterRenames.Count > 0 Then
                    Dim renamed As String = Nothing
                    Dim renamedSymbol As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                    If renamedSymbol IsNot Nothing AndAlso _parameterRenames.TryGetValue(renamedSymbol, renamed) Then
                        Return Factory.IdentifierName(Factory.Identifier(renamed).WithConvertedTriviaFrom(node.Identifier))
                    End If
                End If
                If _refLocalTexts.Count > 0 Then
                    Dim aliasText As String = Nothing
                    Dim textSymbol As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                    If textSymbol IsNot Nothing AndAlso _refLocalTexts.TryGetValue(textSymbol, aliasText) Then
                        Return Factory.ParseExpression(aliasText).WithConvertedTriviaFrom(node)
                    End If
                End If
                If _refLocalAliases.Count > 0 Then
                    Dim aliased As CSS.ExpressionSyntax = Nothing
                    Dim aliasSymbol As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                    If aliasSymbol IsNot Nothing AndAlso _refLocalAliases.TryGetValue(aliasSymbol, aliased) Then
                        Dim snapshots As Dictionary(Of ISymbol, String) = Nothing
                        If _refLocalSnapshots.TryGetValue(aliasSymbol, snapshots) Then
                            For Each pair As KeyValuePair(Of ISymbol, String) In snapshots
                                _parameterRenames(pair.Key) = pair.Value
                            Next
                            Try
                                Return aliased.Accept(Me).WithConvertedTriviaFrom(node)
                            Finally
                                For Each pair As KeyValuePair(Of ISymbol, String) In snapshots
                                    _parameterRenames.Remove(pair.Key)
                                Next
                            End Try
                        End If
                        Return aliased.Accept(Me).WithConvertedTriviaFrom(node)
                    End If
                End If
                Dim qualifiedStatic As VB.VisualBasicSyntaxNode = Nothing
                If Not (TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax AndAlso DirectCast(node.Parent, CSS.MemberAccessExpressionSyntax).Name Is node) AndAlso
                   Not TypeOf node.Parent Is CSS.NameColonSyntax AndAlso Me.TryQualifyInterfaceStatic(node, qualifiedStatic) Then
                    Return qualifiedStatic
                End If
                Dim importedStatic As String = Me.GetShadowedStaticImportOwner(node)
                If importedStatic IsNot Nothing Then
                    Return Factory.ParseExpression($"{importedStatic}.{Me.ConvertIdentifierName(node).WithoutTrivia.ToString}").WithConvertedTriviaFrom(node)
                End If
                Dim hiddenType As String = If(Me.GetTypeHiddenByImportedNamespace(node), Me.GetTypeHiddenByMember(node))
                If hiddenType IsNot Nothing Then
                    Return Factory.ParseTypeName(hiddenType).WithConvertedTriviaFrom(node)
                End If
                Dim converted As VB.VisualBasicSyntaxNode = Me.ConvertIdentifierName(node)
                If TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax OrElse TypeOf node.Parent Is CSS.NameColonSyntax Then
                    Return converted
                End If
                Return Me.WithNativeIntegerConversion(node, converted)
            End Function

            ''' <summary>
            ''' A type that is written by its simple name where a namespace that is imported has a namespace of that name, which VB finds first
            ''' (Console beside Microsoft.Extensions.Logging.Console). Gives the fully qualified name to write in that case.
            ''' </summary>
            ''' <summary>
            ''' A type that is the receiver of a member access, where a member of the enclosing types has the name in another case: VB reads the name as the member.
            ''' Gives the fully qualified name in that case.
            ''' </summary>
            Private Function GetTypeHiddenByMember(node As CSS.IdentifierNameSyntax) As String
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree OrElse Not (TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax AndAlso DirectCast(node.Parent, CSS.MemberAccessExpressionSyntax).Expression Is node) Then
                    Return Nothing
                End If
                Dim type As INamedTypeSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, INamedTypeSymbol)
                If type Is Nothing OrElse type.ContainingType IsNot Nothing OrElse type.ContainingNamespace Is Nothing OrElse type.ContainingNamespace.IsGlobalNamespace OrElse type.IsGenericType Then
                    Return Nothing
                End If
                Dim current As INamedTypeSymbol = _semanticModel.GetEnclosingSymbol(node.SpanStart)?.ContainingType
                While current IsNot Nothing
                    If current.GetMembers().Any(Function(m As ISymbol) m.Kind <> SymbolKind.NamedType AndAlso Not m.IsImplicitlyDeclared AndAlso String.Equals(m.Name, type.Name, StringComparison.OrdinalIgnoreCase)) Then
                        Return $"Global.{type.ContainingNamespace.ToDisplayString()}.{MakeVbSafeName(type.Name)}"
                    End If
                    current = current.BaseType
                End While
                Return Nothing
            End Function

            Private Function GetTypeHiddenByImportedNamespace(node As CSS.IdentifierNameSyntax) As String
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree OrElse node.Ancestors().OfType(Of CSS.UsingDirectiveSyntax).Any OrElse
                   (TypeOf node.Parent Is CSS.MemberAccessExpressionSyntax AndAlso DirectCast(node.Parent, CSS.MemberAccessExpressionSyntax).Name Is node) Then
                    Return Nothing
                End If
                Dim type As INamedTypeSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, INamedTypeSymbol)
                If type Is Nothing OrElse type.ContainingType IsNot Nothing OrElse type.ContainingNamespace Is Nothing OrElse type.ContainingNamespace.IsGlobalNamespace OrElse type.IsGenericType Then
                    Return Nothing
                End If
                For Each usingDirective As CSS.UsingDirectiveSyntax In node.SyntaxTree.GetRoot().DescendantNodes().OfType(Of CSS.UsingDirectiveSyntax)
                    If usingDirective.Alias IsNot Nothing OrElse usingDirective.StaticKeyword.IsKind(CS.SyntaxKind.StaticKeyword) OrElse usingDirective.Name Is Nothing Then
                        Continue For
                    End If
                    Dim importedNamespace As INamespaceSymbol = TryCast(_semanticModel.GetSymbolInfo(usingDirective.Name).Symbol, INamespaceSymbol)
                    If importedNamespace IsNot Nothing AndAlso importedNamespace.GetNamespaceMembers().Any(Function(n As INamespaceSymbol) String.Equals(n.Name, type.Name, StringComparison.OrdinalIgnoreCase)) Then
                        Return $"Global.{type.ContainingNamespace.ToDisplayString()}.{type.Name}"
                    End If
                Next
                Return Nothing
            End Function

            ''' <summary>
            ''' A method called by its simple name that comes from a using static: C# only looks at methods when a call is made, VB finds a field or property of that name in the class first.
            ''' Gives the type to qualify the call with in that case, Nothing when the call can stay as it is.
            ''' </summary>
            Private Function GetShadowedStaticImportOwner(node As CSS.IdentifierNameSyntax) As String
                Dim invocation As CSS.InvocationExpressionSyntax = TryCast(node.Parent, CSS.InvocationExpressionSyntax)
                If invocation Is Nothing OrElse invocation.Expression IsNot node Then
                    Return Nothing
                End If
                Dim method As IMethodSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IMethodSymbol)
                If method Is Nothing OrElse Not method.IsStatic OrElse method.MethodKind <> MethodKind.Ordinary Then
                    Return Nothing
                End If
                Dim enclosing As INamedTypeSymbol = _semanticModel.GetEnclosingSymbol(node.SpanStart)?.ContainingType
                Dim current As INamedTypeSymbol = enclosing
                While current IsNot Nothing
                    If SymbolEqualityComparer.Default.Equals(current, method.ContainingType) Then
                        Return Nothing
                    End If
                    current = current.BaseType
                End While
                current = enclosing
                While current IsNot Nothing
                    If current.GetMembers().Any(Function(m As ISymbol) m.Kind <> SymbolKind.Method AndAlso m.Kind <> SymbolKind.NamedType AndAlso String.Equals(m.Name, method.Name, StringComparison.OrdinalIgnoreCase)) Then
                        Return method.ContainingType.ConvertToType.ToString
                    End If
                    current = current.ContainingType
                End While
                Return Nothing
            End Function

            Private Function ConvertIdentifierName(node As CSS.IdentifierNameSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If

                ' VB can't alias a tuple, array or nullable type, so the aliased type is written out
                Dim aliasSymbol As IAliasSymbol = _semanticModel.GetAliasInfo(node)
                Dim aliasedType As ITypeSymbol = TryCast(aliasSymbol?.Target, ITypeSymbol)
                If aliasedType IsNot Nothing AndAlso (aliasedType.IsTupleType OrElse TypeOf aliasedType Is IArrayTypeSymbol OrElse
                                                       aliasedType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T) Then
                    Return aliasedType.ConvertToType().WithConvertedTriviaFrom(node)
                End If
                Dim primaryConstructorParameter As IParameterSymbol = Me.GetPrimaryConstructorParameter(node)
                If primaryConstructorParameter IsNot Nothing AndAlso _primaryInitializerDepth > 0 Then
                    ' an initializer that is written in the constructor reads the parameter itself
                    Dim parameterVbName As String = Nothing
                    If _primaryParameterNames.TryGetValue(primaryConstructorParameter, parameterVbName) Then
                        Return Factory.IdentifierName(Factory.Identifier(parameterVbName).WithConvertedTriviaFrom(node.Identifier))
                    End If
                End If
                If primaryConstructorParameter IsNot Nothing Then
                    Return Factory.IdentifierName(Factory.Identifier(PrimaryConstructorFieldName(primaryConstructorParameter.Name, primaryConstructorParameter.ContainingSymbol.ContainingType)).WithConvertedTriviaFrom(node.Identifier))
                End If

                ' dynamic is Object, late binding is VB's default for Object
                If node.Identifier.Text = "dynamic" AndAlso _semanticModel.GetSymbolInfo(node).Symbol?.Kind = SymbolKind.DynamicType Then
                    Return PredefinedTypeObject.WithConvertedTriviaFrom(node)
                End If

                If _declaredLocalNames.Count > 0 AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree Then
                    Dim declaredLocalName As String = Nothing
                    Dim usedLocal As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                    If TypeOf usedLocal Is ILocalSymbol AndAlso _declaredLocalNames.TryGetValue(usedLocal, declaredLocalName) Then
                        Return Factory.IdentifierName(Factory.Identifier(declaredLocalName).WithConvertedTriviaFrom(node.Identifier))
                    End If
                End If
                ' A discard (_) has no VB equivalent, a variable that is never used takes its place
                If node.Identifier.Text = "_" AndAlso TypeOf _semanticModel.GetSymbolInfo(node).Symbol Is IDiscardSymbol Then
                    Dim discardType As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                    ' a node that is converted again keeps its variable, a second one would stay unused
                    Dim discardName As String = Nothing
                    If Not _discardNames.TryGetValue(node, discardName) Then
                        discardName = Me.GetUniqueVariableNameInScope(node, "discard", _usedIdentifiers)
                        _discardNames.Add(node, discardName)
                    End If
                    Dim discardAsClause As VBS.SimpleAsClauseSyntax = Nothing
                    If discardType IsNot Nothing AndAlso Not discardType.IsErrorType Then
                        ' VB does not mark a reference type as one that may be missing
                        If discardType.IsReferenceType Then
                            discardType = discardType.WithNullableAnnotation(NullableAnnotation.None)
                        End If
                        discardAsClause = Factory.SimpleAsClause(discardType.ConvertToType.WithLeadingTrivia(SpaceTrivia))
                    End If
                    GetStatementWithIssues(node).AddMarker(FactoryDimStatement(discardName, discardAsClause, initializer:=Nothing).WithTrailingEol,
                                                           StatementHandlingOption.PrependStatement,
                                                           allowDuplicates:=True)
                    Return Factory.IdentifierName(discardName).WithConvertedTriviaFrom(node)
                End If

                ' nint and nuint are IntPtr and UIntPtr to VB
                If node.Identifier.Text = "nint" OrElse node.Identifier.Text = "nuint" Then
                    Dim nativeType As INamedTypeSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, INamedTypeSymbol)
                    If nativeType IsNot Nothing AndAlso nativeType.IsNativeIntegerType Then
                        Return Factory.IdentifierName(If(node.Identifier.Text = "nint", "IntPtr", "UIntPtr")).WithConvertedTriviaFrom(node)
                    End If
                End If

                ' var handler = Changed; reads the delegate behind a field-like event, which VB calls ChangedEvent
                Dim eventSymbol As IEventSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IEventSymbol)
                If eventSymbol IsNot Nothing AndAlso eventSymbol.DeclaringSyntaxReferences.Any(Function(r As SyntaxReference) TypeOf r.GetSyntax().Parent?.Parent Is CSS.EventFieldDeclarationSyntax) AndAlso
                   (TypeOf node.Parent Is CSS.EqualsValueClauseSyntax OrElse TypeOf node.Parent Is CSS.ArgumentSyntax OrElse TypeOf node.Parent Is CSS.ReturnStatementSyntax OrElse
                    (Me.IsRewriterOn(RewriterOptions.EventNullCheck) AndAlso (node.Parent.IsKind(CS.SyntaxKind.EqualsExpression, CS.SyntaxKind.NotEqualsExpression) OrElse TypeOf node.Parent Is CSS.IsPatternExpressionSyntax)) OrElse
                    (TypeOf node.Parent Is CSS.AssignmentExpressionSyntax AndAlso node.Parent.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) AndAlso DirectCast(node.Parent, CSS.AssignmentExpressionSyntax).Right Is node)) Then
                    Return Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node).ValueText & "Event").WithConvertedTriviaFrom(node)
                End If

                Dim declaredFieldAccess As CSS.MemberAccessExpressionSyntax = TryCast(node.Parent, CSS.MemberAccessExpressionSyntax)
                If declaredFieldAccess IsNot Nothing AndAlso declaredFieldAccess.Name Is node Then
                    ' obj.name is a field that was declared in this file with the name that its declaration was given
                    If node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso _declaredFieldNames.Count > 0 Then
                        Dim usedField As IFieldSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IFieldSymbol)
                        Dim declaredName As String = Nothing
                        If usedField IsNot Nothing AndAlso _declaredFieldNames.TryGetValue(usedField.OriginalDefinition, declaredName) AndAlso Not _globalSymbols.Contains(declaredName, compareTypeOnly:=True, StringComparison.Ordinal) Then
                            Return Factory.IdentifierName(Factory.Identifier(declaredName).WithConvertedTriviaFrom(node.Identifier))
                        End If
                    End If
                End If
                Dim originalNameParent As SyntaxNode = node.Parent
                If TypeOf originalNameParent Is CSS.MemberAccessExpressionSyntax OrElse
                   TypeOf originalNameParent Is CSS.MemberBindingExpressionSyntax OrElse
                   originalNameParent.IsKind(CS.SyntaxKind.AsExpression) OrElse
                   originalNameParent.IsKind(CS.SyntaxKind.Argument) OrElse
                   (TypeOf originalNameParent Is CSS.NameEqualsSyntax AndAlso
                    TypeOf originalNameParent.Parent Is CSS.AnonymousObjectMemberDeclaratorSyntax) Then
                    Dim parentAsMemberAccessExpr As CSS.MemberAccessExpressionSyntax = TryCast(originalNameParent, CSS.MemberAccessExpressionSyntax)
                    If parentAsMemberAccessExpr IsNot Nothing Then
                        If parentAsMemberAccessExpr.Expression.IsKind(CS.SyntaxKind.IdentifierName) Then
                            Dim identifierExpr As CSS.IdentifierNameSyntax =
                                    DirectCast(parentAsMemberAccessExpr.Expression, CSS.IdentifierNameSyntax)
                            If identifierExpr.Identifier.ToString = node.Identifier.ToString Then
                                Dim isQualifiedName As Boolean = Not _usedIdentifiers.ContainsKey(node.Identifier.ToString())
                                ' a field seen for the first time is still a field, it may need renaming
                                Dim isField As Boolean = isQualifiedName AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso TypeOf _semanticModel.GetSymbolInfo(node).Symbol Is IFieldSymbol
                                Return Me.WrapTypedNameIfNecessary(
                                        Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier,
                                            node,
                                            isQualifiedName:=isQualifiedName,
                                            isTypeName:=isQualifiedName AndAlso Not isField)
                                                                   ), node)
                            End If
                        End If
                    End If

                    ' this.name is the field or property of the type, which has the name that its declaration was given
                    If parentAsMemberAccessExpr IsNot Nothing AndAlso parentAsMemberAccessExpr.Name Is node AndAlso (parentAsMemberAccessExpr.Expression.IsKind(CS.SyntaxKind.ThisExpression) OrElse Me.IsFieldDeclaredInThisFile(node)) Then
                        Dim isQualifiedThisName As Boolean = Not _usedIdentifiers.ContainsKey(node.Identifier.ToString())
                        Dim isThisField As Boolean = isQualifiedThisName AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso TypeOf _semanticModel.GetSymbolInfo(node).Symbol Is IFieldSymbol
                        Return Me.WrapTypedNameIfNecessary(
                                Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier,
                                    node,
                                    isQualifiedName:=isQualifiedThisName,
                                    isTypeName:=isQualifiedThisName AndAlso Not isThisField)
                                                           ), node)
                    End If

                    Dim argument As CSS.ArgumentSyntax = TryCast(originalNameParent, CSS.ArgumentSyntax)
                    If argument IsNot Nothing Then
                        Dim argumentSymbolKind As SymbolKind = If(node.SyntaxTree Is _semanticModel.SyntaxTree, If(_semanticModel.GetSymbolInfo(node).Symbol?.Kind, SymbolKind.ErrorType), SymbolKind.ErrorType)
                        ' a local or parameter has the name that was made for its declaration
                        If VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(node.Identifier.ValueText)) AndAlso argumentSymbolKind <> SymbolKind.Local AndAlso argumentSymbolKind <> SymbolKind.Parameter Then
                            Return Factory.ParseName(MakeVbSafeName(node.Identifier.ValueText))
                        End If
                        Dim identifierName As CSS.IdentifierNameSyntax = TryCast(argument.Expression, CSS.IdentifierNameSyntax)
                        If identifierName IsNot Nothing Then
                            If identifierName.Identifier.Span.Equals(node.Identifier.Span) Then
                                ' a property is not renamed for a parameter of another method that has its name
                                Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=(argumentSymbolKind = SymbolKind.Property), isTypeName:=False)), node)
                            End If
                        End If
                    End If
                    Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=False)), node)
                End If
                Dim declarationPattern As CSS.DeclarationPatternSyntax = TryCast(originalNameParent, CSS.DeclarationPatternSyntax)
                If declarationPattern IsNot Nothing Then
                    Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=declarationPattern.Type.ToString.Equals(node.Identifier.ToString, StringComparison.Ordinal))), node)
                End If
                If originalNameParent.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                    Dim assignmentStmt As CSS.AssignmentExpressionSyntax = CType(originalNameParent, CSS.AssignmentExpressionSyntax)
                    If node.ToString.Equals(assignmentStmt.Left.ToString, StringComparison.Ordinal) AndAlso assignmentStmt.Left.ToString.Equals(assignmentStmt.Right.ToString, StringComparison.OrdinalIgnoreCase) Then
                        If originalNameParent.IsParentKind(CS.SyntaxKind.ObjectInitializerExpression) Then
                            Dim name As VBS.IdentifierNameSyntax = Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=True))
                            Return name
                        End If
                        If node.Ancestors().OfType(Of CSS.ConstructorDeclarationSyntax).Any Then
                            Dim name As VBS.IdentifierNameSyntax = Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=False))
                            If node.Parent.IsParentKind(CS.SyntaxKind.ObjectInitializerExpression) Then
                                Return name
                            End If
                            Return Factory.SimpleMemberAccessExpression(MeExpression.WithLeadingTrivia(name.GetLeadingTrivia), name.WithoutLeadingTrivia)
                        End If
                    End If
                End If
                Dim variableDeclaration As CSS.VariableDeclarationSyntax = TryCast(originalNameParent, CSS.VariableDeclarationSyntax)
                If variableDeclaration IsNot Nothing Then
                    If variableDeclaration.Type.ToString().Equals(node.ToString(), StringComparison.Ordinal) Then
                        Return Me.WrapTypedNameIfNecessary(
                            Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier,
                                node,
                                isQualifiedName:=False,
                                isTypeName:=True)
                                                                      ), node)

                    End If
                End If
                If TypeOf originalNameParent Is CSS.DeclarationExpressionSyntax Then
                    If node.ToString = "var" Then
                        Return PredefinedTypeObject
                    End If
                    Return ConvertToType(node.ToString)
                End If
                If node.Identifier.ValueText = "dynamic" Then
                    If TypeOf originalNameParent Is CSS.ArrayTypeSyntax Then
                        Return PredefinedTypeObject
                    End If
                    Dim parent As CSS.VariableDeclarationSyntax = TryCast(originalNameParent, CSS.VariableDeclarationSyntax)
                    If parent IsNot Nothing AndAlso parent.Variables.Count > 0 Then
                        If parent.Variables(0).Initializer Is Nothing Then
                            Return PredefinedTypeObject
                        Else
                            Dim type As (_Error As Boolean, _ITypeSymbol As VBS.TypeSyntax) = parent.Variables(0).Initializer.Value.DetermineTypeSyntax(_semanticModel)
                            If type._Error Then
                                Return PredefinedTypeObject
                            End If
                            Return type._ITypeSymbol
                        End If
                    End If
                End If
                If TypeOf originalNameParent Is CSS.ParameterSyntax AndAlso node.ToString = "Variant" Then
                    Return PredefinedTypeObject
                End If
                If node.AncestorsAndSelf().OfType(Of CSS.UsingDirectiveSyntax).FirstOrDefault.IsKind(CS.SyntaxKind.UsingDirective) OrElse
                    originalNameParent.IsKind(CS.SyntaxKind.TypeArgumentList, CS.SyntaxKind.SimpleBaseType) Then
                    'Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(GenerateSafeVBToken(node.identifier, node, _mSemanticModel, IsQualifiedName:=True, IsTypeName:=True)), node)
                    Return Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=True))
                End If
                If TypeOf originalNameParent Is CSS.ArrayTypeSyntax Then
                    Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=False, isTypeName:=True)), node)
                End If
                ' The trivial on node reflects the wrong place on the file as order is switched so don't convert trivia here
                If TypeOf originalNameParent Is CSS.AliasQualifiedNameSyntax Then
                    If node.Identifier.ValueText = "global" Then
                        Dim cSharpNode As CS.CSharpSyntaxNode = GetStatementWithIssues(node, reportErrors:=False)
                        If cSharpNode IsNot Nothing AndAlso cSharpNode.IsKind(CS.SyntaxKind.UsingDirective) Then
                            Return Factory.ParseExpression("[Global]")
                        Else
                            Return Me.WrapTypedNameIfNecessary(Factory.ParseTypeName("Global"), node)
                        End If
                    End If
                End If
                If TypeOf originalNameParent Is CSS.NameColonSyntax Then
                    Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, isQualifiedName:=True, isTypeName:=True)), node)
                End If
                If TypeOf originalNameParent IsNot CSS.ExpressionSyntax AndAlso TypeOf originalNameParent IsNot CSS.StatementSyntax Then
                    Dim keywordKind As VB.SyntaxKind = VB.SyntaxFacts.GetKeywordKind(node.Identifier.ValueText)
                    If VB.SyntaxFacts.IsPredefinedType(keywordKind) AndAlso keywordKind <> VB.SyntaxKind.DateKeyword Then
                        Return Factory.PredefinedType(keywordKind.GetPredefinedType())
                    End If
                End If
                If TypeOf originalNameParent Is CSS.QualifiedNameSyntax Then
                    Return Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, originalNameParent.IsKind(CS.SyntaxKind.QualifiedName), isTypeName:=TypeOf originalNameParent Is CSS.InvocationExpressionSyntax))
                End If
                Dim isInvokedName As Boolean = TypeOf originalNameParent Is CSS.InvocationExpressionSyntax
                If isInvokedName Then
                    ' invoking a delegate held in a parameter or local, it is renamed with its declaration
                    Dim invokedSymbol As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                    If TypeOf invokedSymbol Is IParameterSymbol OrElse TypeOf invokedSymbol Is ILocalSymbol Then
                        isInvokedName = False
                    End If
                End If
                Return Me.WrapTypedNameIfNecessary(Factory.IdentifierName(Me.GenerateSafeVbToken(node.Identifier, node, originalNameParent.IsKind(CS.SyntaxKind.QualifiedName), isTypeName:=isInvokedName)), node)
            End Function

            ''' <summary>
            ''' True if dropping the leading System. would make the name resolve to a different
            ''' type or namespace declared in the source, e.g. System.Text beside a class named Text.
            ''' </summary>
            Private Function IsHiddenBySourceName(node As CSS.QualifiedNameSyntax) As Boolean
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim symbol As ISymbol = _semanticModel.GetSymbolInfo(node).Symbol
                If symbol Is Nothing Then
                    Return False
                End If
                Dim found As IEnumerable(Of ISymbol) = _semanticModel.LookupNamespacesAndTypes(node.SpanStart, Nothing, node.Right.Identifier.ValueText)
                Return found.Any(Function(s As ISymbol) Not SymbolEqualityComparer.Default.Equals(s, symbol))
            End Function

            ''' <summary>
            ''' True if the first name of a qualified name is a namespace under the global namespace that a name in an enclosing namespace
            ''' hides in VB, which does not tell upper and lower case apart, e.g. dnlib beside the namespace Dnlib.
            ''' </summary>
            Private Function IsGlobalNamespaceHiddenByCase(node As CSS.IdentifierNameSyntax) As Boolean
                If node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return False
                End If
                Dim symbol As INamespaceSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, INamespaceSymbol)
                If symbol Is Nothing OrElse symbol.ContainingNamespace Is Nothing OrElse Not symbol.ContainingNamespace.IsGlobalNamespace Then
                    Return False
                End If
                Dim current As INamespaceSymbol = _semanticModel.GetEnclosingSymbol(node.SpanStart)?.ContainingNamespace
                While current IsNot Nothing AndAlso Not current.IsGlobalNamespace
                    If current.GetMembers().Any(Function(m As ISymbol) (TypeOf m Is INamespaceSymbol OrElse TypeOf m Is INamedTypeSymbol) AndAlso
                                                    String.Equals(m.Name, symbol.Name, StringComparison.OrdinalIgnoreCase) AndAlso Not SymbolEqualityComparer.Default.Equals(m, symbol)) Then
                        Return True
                    End If
                    current = current.ContainingNamespace
                End While
                Return False
            End Function

            ''' <summary>
            ''' With System.Windows imported, Threading.Tasks.Task is read as System.Windows.Threading.Tasks.Task, so System.Threading keeps its System
            ''' </summary>
            Private Function ImportsSystemWindowsNamespace(node As SyntaxNode) As Boolean
                Dim root As CSS.CompilationUnitSyntax = TryCast(node.SyntaxTree.GetRoot(), CSS.CompilationUnitSyntax)
                Return root IsNot Nothing AndAlso root.DescendantNodes().OfType(Of CSS.UsingDirectiveSyntax)().Any(Function(u As CSS.UsingDirectiveSyntax) u.Name IsNot Nothing AndAlso u.Name.ToString().StartsWith("System.Windows", StringComparison.Ordinal))
            End Function

            Public Overrides Function VisitQualifiedName(node As CSS.QualifiedNameSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If
                Dim left As VB.VisualBasicSyntaxNode = node.Left.Accept(Me)
                If TypeOf node.Left Is CSS.IdentifierNameSyntax AndAlso Not node.AncestorsAndSelf().OfType(Of CSS.UsingDirectiveSyntax).Any AndAlso TypeOf left Is VBS.SimpleNameSyntax AndAlso Me.IsGlobalNamespaceHiddenByCase(DirectCast(node.Left, CSS.IdentifierNameSyntax)) Then
                    left = Factory.QualifiedName(Factory.GlobalName(), DirectCast(left, VBS.SimpleNameSyntax))
                End If
                Dim right As VB.VisualBasicSyntaxNode = node.Right.Accept(Me)
                If node.AncestorsAndSelf().OfType(Of CSS.UsingDirectiveSyntax).Any Then
                    Return Factory.QualifiedName(DirectCast(left, VBS.NameSyntax), CType(right, VBS.SimpleNameSyntax))
                End If
                ' Windows.Forms.Button does not resolve in a project (Windows is not found through the System import), so System.Windows keeps its System
                If left.ToString = "System" AndAlso Not _originalRequest.IsProjectConversion AndAlso Not Me.IsHiddenBySourceName(node) AndAlso
                   Not (node.Right.ToString = "Windows" AndAlso TypeOf _semanticModel.GetSymbolInfo(node).Symbol Is INamespaceSymbol) AndAlso
                   Not (node.Right.ToString = "Threading" AndAlso Me.ImportsSystemWindowsNamespace(node)) Then
                    If TypeOf right Is VBS.NameSyntax Then
                        Return Me.WrapTypedNameIfNecessary(CType(right, VBS.ExpressionSyntax), node)
                    Else
                        Return right
                    End If
                End If
                Return Me.WrapTypedNameIfNecessary(Factory.QualifiedName(DirectCast(left, VBS.NameSyntax), CType(GetTypeSyntaxFromPossibleAddressOf(right), VBS.SimpleNameSyntax)), node)
            End Function

        End Class

    End Class

End Namespace
