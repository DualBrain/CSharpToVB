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

            Private Shared Function RemoveModifier(parameter As VBS.ParameterSyntax, modifierKind As VB.SyntaxKind) As VBS.ParameterSyntax
                Dim returnTokenList As New SyntaxTokenList
                If parameter.Modifiers.Any Then
                    For Each token As SyntaxToken In parameter.Modifiers
                        If token.IsKind(modifierKind) Then
                            Continue For
                        End If
                        returnTokenList = returnTokenList.Add(token)
                    Next
                End If
                Return parameter.WithModifiers(returnTokenList)
            End Function

            Public Overrides Function VisitBracketedParameterList(node As CSS.BracketedParameterListSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If

                Dim csSeparators As IEnumerable(Of SyntaxToken) = node.Parameters.GetSeparators
                Dim openParenTokenWithTrivia As SyntaxToken = openParenToken.WithConvertedTriviaFrom(node.OpenBracketToken)
                Dim closeParenTokenWithTrivia As SyntaxToken = CloseParenToken
                Dim items As New List(Of VBS.ParameterSyntax)
                Dim separators As New List(Of SyntaxToken)
                Dim separatorCount As Integer = node.Parameters.Count - 1
                For index As Integer = 0 To separatorCount
                    Dim e As CSS.ParameterSyntax = node.Parameters(index)
                    Dim itemWithTrivia As VBS.ParameterSyntax = DirectCast(e.Accept(Me).WithConvertedTrailingTriviaFrom(e), VBS.ParameterSyntax)
                    items.Add(itemWithTrivia)
                    If separatorCount > index Then
                        If items.Last.ContainsEolTrivia Then
                            separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(index)))
                        Else
                            separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(index)))
                        End If
                    End If
                Next
                RestructureNodesAndSeparators(openParenTokenWithTrivia, items, separators, closeParenTokenWithTrivia)

                Return Factory.ParameterList(openParenTokenWithTrivia, Factory.SeparatedList(items, separators), CloseParenToken).WithConvertedTriviaFrom(node)
            End Function

            ''' <summary>
            ''' C# lets the parameter of a lambda or local function have the name of a local or parameter around it, in VB the name is taken for the whole block.
            ''' Gives the name the parameter is declared with in that case, and has the uses of it follow, or Nothing when the name is free.
            ''' </summary>
            Private Function GetShadowingParameterName(node As CSS.ParameterSyntax) As String
                Dim owner As SyntaxNode = node.Parent
                If TypeOf owner Is CSS.ParameterListSyntax Then
                    owner = owner.Parent
                End If
                If Not (TypeOf owner Is CSS.AnonymousFunctionExpressionSyntax OrElse TypeOf owner Is CSS.LocalFunctionStatementSyntax) Then
                    Return Nothing
                End If
                Dim name As String = node.Identifier.ValueText
                Dim member As SyntaxNode = owner.Ancestors().FirstOrDefault(Function(a As SyntaxNode) TypeOf a Is CSS.BaseMethodDeclarationSyntax OrElse TypeOf a Is CSS.AccessorDeclarationSyntax OrElse TypeOf a Is CSS.GlobalStatementSyntax OrElse TypeOf a Is CSS.BaseFieldDeclarationSyntax OrElse TypeOf a Is CSS.PropertyDeclarationSyntax)
                If member Is Nothing Then
                    Return Nothing
                End If
                Dim clash As Boolean = False
                For Each candidate As SyntaxNode In member.DescendantNodes()
                    If candidate.Span.Start >= owner.Span.Start AndAlso candidate.Span.End <= owner.Span.End Then
                        Continue For
                    End If
                    Dim declaredName As String = Nothing
                    Select Case True
                        Case TypeOf candidate Is CSS.VariableDeclaratorSyntax
                            declaredName = DirectCast(candidate, CSS.VariableDeclaratorSyntax).Identifier.ValueText
                        Case TypeOf candidate Is CSS.ParameterSyntax
                            declaredName = DirectCast(candidate, CSS.ParameterSyntax).Identifier.ValueText
                        Case TypeOf candidate Is CSS.SingleVariableDesignationSyntax
                            declaredName = DirectCast(candidate, CSS.SingleVariableDesignationSyntax).Identifier.ValueText
                        Case TypeOf candidate Is CSS.ForEachStatementSyntax
                            declaredName = DirectCast(candidate, CSS.ForEachStatementSyntax).Identifier.ValueText
                    End Select
                    If declaredName Is Nothing OrElse Not String.Equals(declaredName, name, StringComparison.OrdinalIgnoreCase) Then
                        Continue For
                    End If
                    ' only a name whose scope takes in the lambda hides the parameter
                    Dim scope As SyntaxNode = If(TypeOf candidate Is CSS.ParameterSyntax,
                                                 candidate.Parent?.Parent,
                                                 candidate.Ancestors().FirstOrDefault(Function(a As SyntaxNode) TypeOf a Is CSS.BlockSyntax OrElse TypeOf a Is CSS.ForStatementSyntax OrElse TypeOf a Is CSS.ForEachStatementSyntax OrElse TypeOf a Is CSS.SwitchSectionSyntax OrElse TypeOf a Is CSS.GlobalStatementSyntax OrElse TypeOf a Is CSS.AnonymousFunctionExpressionSyntax OrElse TypeOf a Is CSS.LocalFunctionStatementSyntax))
                    If TypeOf candidate Is CSS.ForEachStatementSyntax Then
                        scope = candidate
                    End If
                    If TypeOf candidate Is CSS.VariableDeclaratorSyntax AndAlso TypeOf candidate.Parent?.Parent Is CSS.ForStatementSyntax AndAlso candidate.Parent.Parent.Parent IsNot Nothing Then
                        ' a for that VB writes as a While declares its variable in the block around it, where a lambda before the loop sees it
                        scope = candidate.Parent.Parent.Parent
                    End If
                    If scope IsNot Nothing AndAlso scope.Span.Start <= owner.Span.Start AndAlso scope.Span.End >= owner.Span.End Then
                        clash = True
                        Exit For
                    End If
                Next
                If Not clash Then
                    Return Nothing
                End If
                Dim newName As String = Me.GetUniqueVariableNameInScope(node, name, _usedIdentifiers)
                If String.Equals(newName, name, StringComparison.OrdinalIgnoreCase) Then
                    newName = name & "1"
                End If
                Dim parameterSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(node)
                If parameterSymbol IsNot Nothing Then
                    _parameterRenames(parameterSymbol) = newName
                End If
                Return newName
            End Function

            ''' <summary>The default value of the parameter of the method that is overridden, as an expression.</summary>
            Private Function InheritedDefaultValue(node As CSS.ParameterSyntax) As VBS.ExpressionSyntax
                If Not Me.IsRewriterOn(RewriterOptions.InheritedDefaults) Then
                    Return Nothing
                End If
                Dim parameter As IParameterSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), IParameterSymbol)
                Dim method As IMethodSymbol = TryCast(parameter?.ContainingSymbol, IMethodSymbol)
                Dim overridden As IMethodSymbol = method?.OverriddenMethod
                Do While overridden IsNot Nothing
                    If parameter.Ordinal < overridden.Parameters.Length AndAlso overridden.Parameters(parameter.Ordinal).HasExplicitDefaultValue Then
                        Dim value As Object = overridden.Parameters(parameter.Ordinal).ExplicitDefaultValue
                        Dim type As ITypeSymbol = overridden.Parameters(parameter.Ordinal).Type
                        If value Is Nothing Then
                            Return Factory.ParseExpression("Nothing")
                        End If
                        If type.TypeKind = TypeKind.Enum Then
                            Dim named As IFieldSymbol = type.GetMembers().OfType(Of IFieldSymbol).FirstOrDefault(Function(f As IFieldSymbol) f.HasConstantValue AndAlso Equals(f.ConstantValue, value))
                            If named IsNot Nothing Then
                                Return Factory.ParseExpression($"Global.{type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)}.{named.Name}")
                            End If
                            Return Nothing
                        End If
                        Select Case System.Type.GetTypeCode(value.GetType)
                            Case TypeCode.Boolean
                                Return Factory.ParseExpression(If(CBool(value), "True", "False"))
                            Case TypeCode.Char
                                Return If(AscW(CChar(value)) = 0, Factory.ParseExpression("Nothing"), Nothing)
                            Case TypeCode.Byte, TypeCode.SByte, TypeCode.Int16, TypeCode.UInt16, TypeCode.Int32, TypeCode.UInt32, TypeCode.Int64, TypeCode.UInt64, TypeCode.Single, TypeCode.Double
                                Return Factory.ParseExpression(Convert.ToString(value, Globalization.CultureInfo.InvariantCulture))
                            Case Else
                                Return Nothing
                        End Select
                    End If
                    overridden = overridden.OverriddenMethod
                Loop
                Return Nothing
            End Function

            Public Overrides Function VisitParameter(node As CSS.ParameterSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If

                Dim returnType As VBS.TypeSyntax = DirectCast(node.Type?.Accept(Me), VBS.TypeSyntax)
                ' params needs an array in VB, a span of the same elements is the closest
                If node.Modifiers.Any(CS.SyntaxKind.ParamsKeyword) AndAlso node.Type IsNot Nothing Then
                    Dim paramsType As INamedTypeSymbol = TryCast(_semanticModel.GetTypeInfo(node.Type).Type, INamedTypeSymbol)
                    ' A C# 13 params collection: arrays convert to these interfaces, so the body still compiles
                    If paramsType IsNot Nothing AndAlso paramsType.TypeArguments.Length = 1 AndAlso
                       {"Span", "ReadOnlySpan", "IEnumerable", "IReadOnlyCollection", "IReadOnlyList", "ICollection", "IList"}.Contains(paramsType.Name) Then
                        returnType = Factory.ParseTypeName($"{paramsType.TypeArguments(0).ConvertToType}()").WithTriviaFrom(returnType)
                    End If
                End If
                Dim equalsLeadingTrivia As New SyntaxTriviaList
                If returnType IsNot Nothing Then
                    If returnType.ToString.StartsWith("[", StringComparison.Ordinal) Then
                        Dim newReturnType As VBS.TypeSyntax = Factory.ParseTypeName(returnType.ToString.Substring(1) _
                                                                                                     .Replace("]", "", StringComparison.Ordinal)).WithTriviaFrom(returnType)
                        If Not newReturnType.IsMissing Then
                            returnType = newReturnType
                        End If

                    End If
                    If returnType.GetTrailingTrivia.Any AndAlso returnType.GetTrailingTrivia.Last.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                        Dim trailingTrivia As New SyntaxTriviaList
                        trailingTrivia = trailingTrivia.AddRange(returnType.GetTrailingTrivia)
                        trailingTrivia = trailingTrivia.InsertRange(trailingTrivia.Count - 1, SpaceLineContinue)
                        returnType = returnType.WithTrailingTrivia(trailingTrivia)
                    End If
                    If returnType IsNot Nothing Then
                        equalsLeadingTrivia = equalsLeadingTrivia.AddRange(node.Type.GetLeadingTrivia.ConvertTriviaList())
                    End If
                    If node.Identifier.HasLeadingTrivia Then
                        equalsLeadingTrivia = equalsLeadingTrivia.AddRange(node.Identifier.LeadingTrivia.ConvertTriviaList())
                    End If
                    If node.Identifier.HasTrailingTrivia AndAlso node.Identifier.TrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                        returnType = returnType.WithAppendedTrailingTrivia(node.Identifier.TrailingTrivia.ConvertTriviaList())
                    End If
                End If
                Dim defaultValue As VBS.EqualsValueSyntax = Nothing
                If node.Default IsNot Nothing Then
                    Dim defaultExpression As VBS.ExpressionSyntax = DirectCast(node.Default?.Value.Accept(Me), VBS.ExpressionSyntax)
                    Dim charDefault As CSS.LiteralExpressionSyntax = TryCast(node.Default.Value, CSS.LiteralExpressionSyntax)
                    If charDefault IsNot Nothing AndAlso charDefault.IsKind(CS.SyntaxKind.CharacterLiteralExpression) AndAlso AscW(CChar(charDefault.Token.Value)) = 0 Then
                        ' the default of a Char is a constant that VB reads without the runtime library
                        defaultExpression = Factory.ParseExpression("Nothing")
                    End If
                    defaultValue = Factory.EqualsValue(EqualsToken.WithLeadingTrivia(equalsLeadingTrivia), defaultExpression)
                ElseIf node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso TypeOf node.Parent?.Parent Is CSS.MethodDeclarationSyntax AndAlso DirectCast(node.Parent.Parent, CSS.MethodDeclarationSyntax).Modifiers.Any(CS.SyntaxKind.OverrideKeyword) Then
                    ' an override has the defaults of the method that it overrides in C#, and VB wants them written
                    Dim inherited As VBS.ExpressionSyntax = Me.InheritedDefaultValue(node)
                    If inherited IsNot Nothing Then
                        defaultValue = Factory.EqualsValue(EqualsToken.WithLeadingTrivia(equalsLeadingTrivia), inherited)
                    End If
                End If

                Dim newAttributes As VBS.AttributeListSyntax()
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Local).ToList
                ' ref readonly is just ByRef in VB, ReadOnly isn't allowed on a parameter
                modifiers.RemoveAll(Function(m As SyntaxToken) m.IsKind(VB.SyntaxKind.ReadOnlyKeyword))
                If (modifiers.Count = 0 AndAlso returnType IsNot Nothing) OrElse node.Modifiers.Contains(CS.SyntaxKind.ThisKeyword) Then
                    modifiers = Factory.TokenList(ByValKeyword).ToList
                    newAttributes = Array.Empty(Of VBS.AttributeListSyntax)
                ElseIf node.Modifiers.Contains(CS.SyntaxKind.OutKeyword) Then
                    If Not _allImports.ContainsName(s_interopServices) Then
                        _allImports.Add(FactoryImportInteropServices)
                    End If
                    newAttributes = {Factory.AttributeList(Factory.SingletonSeparatedList(OutAttribute)).WithConvertedLeadingTriviaFrom(node.Modifiers(node.Modifiers.IndexOf(CS.SyntaxKind.OutKeyword)))}
                Else
                    newAttributes = Array.Empty(Of VBS.AttributeListSyntax)
                End If

                Dim isHandleParameter As Boolean = node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso returnType IsNot Nothing AndAlso Me.IsHandleParameter(node)
                If isHandleParameter Then
                    ' a handle is passed by value
                    modifiers = Factory.TokenList(ByValKeyword).ToList
                    newAttributes = Array.Empty(Of VBS.AttributeListSyntax)
                    returnType = Factory.ParseTypeName($"RefCompat(Of {returnType.WithoutTrivia})").WithTriviaFrom(returnType)
                End If

                Dim parameterTrailingTrivia As New SyntaxTriviaList

                Dim id As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node).
                    WithTrailingTrivia(SpaceTrivia)
                Dim shadowedName As String = Me.GetShadowingParameterName(node)
                If shadowedName IsNot Nothing Then
                    id = Factory.Identifier(shadowedName).WithTrailingTrivia(SpaceTrivia)
                End If
                _declaredParameterNames(node) = id.ValueText
                If isHandleParameter Then
                    Dim parameterSymbol As ISymbol = _semanticModel.GetDeclaredSymbol(node)
                    If parameterSymbol IsNot Nothing Then
                        _refLocalHandles(parameterSymbol) = id.ToString.Trim
                        _refLocalTexts(parameterSymbol) = id.ToString.Trim & ".Value"
                    End If
                End If

                Dim typeLeadingTrivia As New SyntaxTriviaList
                If node.Type IsNot Nothing Then
                    typeLeadingTrivia = node.Type.GetLeadingTrivia.ConvertTriviaList()
                End If
                If defaultValue IsNot Nothing Then
                    modifiers.Add(OptionalKeyword.WithLeadingTrivia(typeLeadingTrivia))
                End If
                If modifiers.Any AndAlso Not modifiers(0).RawKind = VB.SyntaxKind.ByValKeyword Then
                    If modifiers(0).RawKind = VB.SyntaxKind.OptionalKeyword OrElse
                        modifiers(0).RawKind = VB.SyntaxKind.ParamArrayKeyword Then
                        typeLeadingTrivia = typeLeadingTrivia.InsertRange(0, modifiers(0).LeadingTrivia)
                        modifiers(0) = modifiers(0).WithLeadingTrivia(typeLeadingTrivia)
                    End If
                    id = id.WithLeadingTrivia(SpaceTrivia)
                Else
                    id = id.WithLeadingTrivia(typeLeadingTrivia)
                End If
                Dim originalAttributeListWithTrivia As New List(Of VBS.AttributeListSyntax)
                originalAttributeListWithTrivia.AddRange(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim originalAttributeListHasOut As Boolean = False
                For Each e As IndexClass(Of VBS.AttributeListSyntax) In originalAttributeListWithTrivia.WithIndex
                    For Each a As IndexClass(Of VBS.AttributeSyntax) In e.Value.Attributes.WithIndex
                        If a.Value.Name.ToString = "Out" Then
                            originalAttributeListHasOut = True
                            Exit For
                        End If
                    Next
                Next
                originalAttributeListWithTrivia = If(originalAttributeListHasOut, originalAttributeListWithTrivia, newAttributes.Concat(originalAttributeListWithTrivia)).ToList
                Dim leadingIndent As SyntaxTrivia = SpaceTrivia

                If originalAttributeListWithTrivia.Any Then
                    For index As Integer = 0 To originalAttributeListWithTrivia.Count - 1
                        Dim attributeLeadingTrivia As SyntaxTriviaList
                        Dim attributeTrailingTrivia As SyntaxTriviaList
                        Dim needEol As Boolean = False
                        For Each e As IndexClass(Of SyntaxTrivia) In originalAttributeListWithTrivia(index).GetLeadingTrivia.WithIndex
                            Dim trivia As SyntaxTrivia = e.Value
                            If e.IsFirst AndAlso trivia.RawKind = VB.SyntaxKind.WhitespaceTrivia AndAlso trivia.FullSpan.Length > 0 Then
                                If index = 0 Then
                                    leadingIndent = trivia
                                End If
                                attributeLeadingTrivia = attributeLeadingTrivia.Add(leadingIndent)
                                Continue For
                            End If
                            Select Case trivia.RawKind
                                Case VB.SyntaxKind.CommentTrivia
                                    If returnType IsNot Nothing Then
                                        parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                                    Else
                                        attributeTrailingTrivia = attributeTrailingTrivia.Add(SpaceTrivia)
                                        attributeTrailingTrivia = attributeTrailingTrivia.Add(trivia)
                                        needEol = True
                                    End If
                                Case VB.SyntaxKind.EndOfLineTrivia
                                    If needEol Then
                                        attributeTrailingTrivia = attributeTrailingTrivia.Add(trivia)
                                    Else
                                        parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                                    End If
                                    needEol = False
                                Case VB.SyntaxKind.WhitespaceTrivia
                                    If attributeLeadingTrivia.Any AndAlso attributeLeadingTrivia.Last.RawKind <> VB.SyntaxKind.WhitespaceTrivia Then
                                        attributeLeadingTrivia = attributeLeadingTrivia.Add(SpaceTrivia)
                                    End If
                                    needEol = False
                                Case VB.SyntaxKind.DisableWarningDirectiveTrivia
                                    GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                                Case VB.SyntaxKind.EnableWarningDirectiveTrivia
                                    GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=True)
                                Case Else
                                    Stop
                            End Select
                        Next
                        For Each t As SyntaxTrivia In originalAttributeListWithTrivia(index).GetTrailingTrivia
                            Dim foundComment As Boolean = False
                            Select Case t.RawKind
                                Case VB.SyntaxKind.CommentTrivia
                                    If returnType IsNot Nothing Then
                                        parameterTrailingTrivia = parameterTrailingTrivia.Add(t)
                                    Else
                                        attributeTrailingTrivia = attributeTrailingTrivia.Add(SpaceTrivia)
                                        attributeTrailingTrivia = attributeTrailingTrivia.Add(t)
                                        foundComment = True
                                    End If
                                Case VB.SyntaxKind.EndOfLineTrivia
                                    attributeTrailingTrivia = attributeTrailingTrivia.Add(t)
                                Case VB.SyntaxKind.WhitespaceTrivia
                                    attributeTrailingTrivia = attributeTrailingTrivia.Add(t)
                                    foundComment = False
                                Case VB.SyntaxKind.LineContinuationTrivia
                                    attributeTrailingTrivia = attributeTrailingTrivia.Add(t)
                                Case Else
                                    Stop
                            End Select
                            If foundComment Then
                                attributeTrailingTrivia = attributeTrailingTrivia.Add(VbEolTrivia)
                            End If
                        Next
                        originalAttributeListWithTrivia(index) = originalAttributeListWithTrivia(index).With(attributeLeadingTrivia, attributeTrailingTrivia)
                    Next
                End If
                Dim attributeLists As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(originalAttributeListWithTrivia)
                Dim identifier As VBS.ModifiedIdentifierSyntax = Factory.ModifiedIdentifier(id)

                Dim modifierLeadingTrivia As New SyntaxTriviaList
                Dim newModifiersWithoutComments As New List(Of SyntaxToken)
                For Each m As SyntaxToken In modifiers
                    For Each t As SyntaxTrivia In m.LeadingTrivia
                        If t.IsComment Then
                            parameterTrailingTrivia = parameterTrailingTrivia.Add(t)
                        Else
                            modifierLeadingTrivia = modifierLeadingTrivia.Add(t)
                        End If
                    Next

                    Dim modifierTrailingTrivia As SyntaxTriviaList
                    For Each t As SyntaxTrivia In m.TrailingTrivia
                        If t.IsComment Then
                            parameterTrailingTrivia = parameterTrailingTrivia.Add(t)
                        Else
                            modifierTrailingTrivia = modifierTrailingTrivia.Add(t)
                        End If
                    Next
                    newModifiersWithoutComments.Add(m.With(modifierLeadingTrivia, modifierTrailingTrivia))
                Next
                modifiers = Factory.TokenList(newModifiersWithoutComments).ToList
                Dim byValIndex As Integer = modifiers.FindIndex(Function(t As SyntaxToken) t.IsKind(VB.SyntaxKind.ByValKeyword))
                If byValIndex >= 0 Then
                    modifiers.RemoveAt(byValIndex)
                End If
                Dim asClause As VBS.SimpleAsClauseSyntax = Nothing
                If returnType IsNot Nothing Then
                    For Each trivia As SyntaxTrivia In returnType.GetLeadingTrivia
                        Select Case trivia.RawKind
                            Case VB.SyntaxKind.WhitespaceTrivia
                                ' ignore
                            Case VB.SyntaxKind.EndOfLineTrivia
                                ' Ignore
                            Case VB.SyntaxKind.CommentTrivia
                                parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                            Case VB.SyntaxKind.EndIfDirectiveTrivia
                                parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                            Case VB.SyntaxKind.DisableWarningDirectiveTrivia
                                GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                            Case VB.SyntaxKind.EnableWarningDirectiveTrivia
                                GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=True)
                            Case VB.SyntaxKind.IfDirectiveTrivia, VB.SyntaxKind.DisabledTextTrivia, VB.SyntaxKind.ElseDirectiveTrivia
                                ' Ignore for now
                            Case Else
                                Stop
                        End Select
                    Next
                    Dim foundEol As Boolean
                    Dim initialTriviaList As SyntaxTriviaList = returnType.GetTrailingTrivia
                    For index As Integer = 0 To initialTriviaList.Count - 1
                        Dim trivia As SyntaxTrivia = initialTriviaList(index)
                        Dim nextTrivia As SyntaxTrivia = initialTriviaList.GetForwardTriviaOrDefault(index, lookaheadCount:=1)

                        Select Case trivia.RawKind
                            Case VB.SyntaxKind.WhitespaceTrivia
                                If nextTrivia.IsKind(VB.SyntaxKind.LineContinuationTrivia) Then
                                    parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                                End If
                            Case VB.SyntaxKind.EndOfLineTrivia
                                foundEol = True
                            Case VB.SyntaxKind.CommentTrivia
                                parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                            Case VB.SyntaxKind.EndIfDirectiveTrivia
                                parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                            Case VB.SyntaxKind.DisableWarningDirectiveTrivia
                                GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                            Case VB.SyntaxKind.EnableWarningDirectiveTrivia
                                GetStatementWithIssues(node).AddMarker(Factory.EmptyStatement.WithLeadingTrivia(trivia), StatementHandlingOption.AppendEmptyStatement, allowDuplicates:=True)
                            Case VB.SyntaxKind.LineContinuationTrivia
                                parameterTrailingTrivia = parameterTrailingTrivia.Add(trivia)
                            Case Else
                                Stop
                        End Select
                    Next
                    If foundEol Then
                        parameterTrailingTrivia = parameterTrailingTrivia.Add(VbEolTrivia)
                    End If

                    returnType = returnType.WithLeadingTrivia(If(returnType.GetLeadingTrivia.FirstOrDefault.FullWidth > 0, Nothing, SpaceTrivia)).WithoutTrailingTrivia
                    asClause = Factory.SimpleAsClause(returnType).WithTrailingTrivia(parameterTrailingTrivia)
                Else
                    identifier = identifier.WithTrailingTrivia(parameterTrailingTrivia)
                End If

                Dim parameterSyntax1 As VBS.ParameterSyntax = Factory.Parameter(attributeLists,
                                                                                Factory.TokenList(modifiers),
                                                                                identifier,
                                                                                asClause,
                                                                                defaultValue) ' .WithLeadingTrivia(SpaceTrivia)
                Return parameterSyntax1
            End Function

            Public Overrides Function VisitParameterList(node As CSS.ParameterListSyntax) As VB.VisualBasicSyntaxNode
                If node Is Nothing Then
                    Throw New ArgumentNullException(NameOf(node))
                End If

                Dim csSeparators As IEnumerable(Of SyntaxToken) = node.Parameters.GetSeparators
                Dim openParenTokenWithTrivia As SyntaxToken = openParenToken.WithConvertedTriviaFrom(node.OpenParenToken)
                Dim items As New List(Of VBS.ParameterSyntax)
                Dim separators As New List(Of SyntaxToken)
                Dim separatorCount As Integer = node.Parameters.Count - 1
                For index As Integer = 0 To separatorCount
                    Dim itemWithTrivia As VBS.ParameterSyntax = DirectCast(node.Parameters(index).Accept(Me), VBS.ParameterSyntax)
                    itemWithTrivia = RemoveModifier(itemWithTrivia, VB.SyntaxKind.ByValKeyword)
                    items.Add(itemWithTrivia)
                    If separatorCount > index Then
                        separators.Add(CommaToken.WithConvertedTrailingTriviaFrom(csSeparators(index)))
                    End If
                Next
                Dim closeParenTokenWithTrivia As SyntaxToken = CloseParenToken.WithConvertedTriviaFrom(node.CloseParenToken)
                RestructureNodesAndSeparators(openParenTokenWithTrivia, items, separators, closeParenTokenWithTrivia)
                Return Factory.ParameterList(openParenTokenWithTrivia, Factory.SeparatedList(items, separators), closeParenTokenWithTrivia)
            End Function

        End Class

    End Class

End Namespace
