' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Diagnostics.CodeAnalysis
Imports System.Text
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
            Private ReadOnly _addedNames As New HashSet(Of String)

            Private ReadOnly _commonConversions As CommonConversions
            Private ReadOnly _defaultVbOptions As DefaultVbOptions

            ''' <summary>
            ''' With Option Compare Text VB compares strings ignoring case, C# compares them exactly
            ''' </summary>
            Friend ReadOnly Property CompareIsText As Boolean
                Get
                    Return _defaultVbOptions.OptionCompare = "Text"
                End Get
            End Property

            ''' <summary>
            ''' The type test of C# "x is T": a nullable value x has a value (TypeOf can't test a Nullable), and T? is tested as T
            ''' </summary>
            Friend Function TypeTestExpression(csSubject As CSS.ExpressionSyntax, vbSubject As VBS.ExpressionSyntax, testedType As VBS.TypeSyntax, Optional csTestedType As CSS.TypeSyntax = Nothing) As VBS.ExpressionSyntax
                Dim subjectType As ITypeSymbol = _semanticModel.GetTypeInfo(csSubject).Type
                If subjectType IsNot Nothing AndAlso subjectType.IsValueType AndAlso subjectType.OriginalDefinition.SpecialType <> SpecialType.System_Nullable_T AndAlso csTestedType IsNot Nothing Then
                    ' TypeOf needs a reference type; what a value has for a type is known without a test
                    Dim testedSymbol As ITypeSymbol = _semanticModel.GetTypeInfo(csTestedType).Type
                    If testedSymbol IsNot Nothing AndAlso Not testedSymbol.IsErrorType Then
                        Dim isMatch As Boolean = DirectCast(_semanticModel.Compilation, CS.CSharpCompilation).ClassifyConversion(subjectType, testedSymbol).IsImplicit
                        Return If(isMatch, DirectCast(Factory.TrueLiteralExpression(TrueKeyword), VBS.ExpressionSyntax), Factory.FalseLiteralExpression(FalseKeyword)).WithTriviaFrom(vbSubject)
                    End If
                End If
                If subjectType IsNot Nothing AndAlso subjectType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    Return Factory.SimpleMemberAccessExpression(vbSubject.WithoutTrivia, Factory.IdentifierName("HasValue")).WithTriviaFrom(vbSubject)
                End If
                Dim nullableType As VBS.NullableTypeSyntax = TryCast(testedType, VBS.NullableTypeSyntax)
                Return Factory.TypeOfIsExpression(vbSubject, If(nullableType Is Nothing, testedType, nullableType.ElementType.WithTriviaFrom(testedType)))
            End Function

            ''' <summary>
            ''' With Option Infer On a local's type can be left to VB when it is the type of the initializer
            ''' </summary>
            Private _topLevelFieldsAreLocals As Boolean

            ''' <summary>
            ''' Variables among top-level statements are fields to Roslyn, but become locals of Main (or of the snippet)
            ''' </summary>
            Friend Function IsLocalLikeVariable(variableDeclaration As CSS.VariableDeclarationSyntax) As Boolean
                Return Not TypeOf variableDeclaration.Parent Is CSS.FieldDeclarationSyntax OrElse
                    (_topLevelFieldsAreLocals AndAlso TypeOf variableDeclaration.Parent.Parent Is CSS.CompilationUnitSyntax)
            End Function

            Friend ReadOnly Property InferIsOn As Boolean
                Get
                    Return _defaultVbOptions.OptionInfer = "On"
                End Get
            End Property

            ''' <summary>
            ''' x ?? throw ... is the value of a nullable x, not the nullable
            ''' </summary>
            Friend Function ValueOfNullableOperand(csOperand As CSS.ExpressionSyntax, vbOperand As VBS.ExpressionSyntax) As VBS.ExpressionSyntax
                Dim operandType As ITypeSymbol = _semanticModel.GetTypeInfo(csOperand).Type
                If operandType IsNot Nothing AndAlso operandType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    Return Factory.SimpleMemberAccessExpression(vbOperand.WithoutTrivia, DotToken, Factory.IdentifierName("Value")).WithTriviaFrom(vbOperand)
                End If
                Return vbOperand
            End Function

            Friend Function IsObjectExpression(expression As CSS.ExpressionSyntax) As Boolean
                Dim expressionType As ITypeSymbol = _semanticModel.GetTypeInfo(expression).Type
                Return expressionType IsNot Nothing AndAlso expressionType.SpecialType = SpecialType.System_Object
            End Function

            ''' <summary>
            ''' An operand of + with a string that VB's & can't convert on its own: an Object, or a class, struct or enum that C# turns into text with ToString
            ''' </summary>
            Friend Function NeedsToStringInConcatenation(expression As CSS.ExpressionSyntax) As Boolean
                Dim expressionType As ITypeSymbol = _semanticModel.GetTypeInfo(expression).Type
                If expressionType Is Nothing OrElse expressionType.TypeKind = TypeKind.Error Then
                    Return False
                End If
                If expressionType.SpecialType = SpecialType.System_Object Then
                    Return True
                End If
                If expressionType.SpecialType <> SpecialType.None OrElse expressionType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    Return False
                End If
                Return expressionType.TypeKind = TypeKind.Struct OrElse expressionType.TypeKind = TypeKind.Class OrElse expressionType.TypeKind = TypeKind.Enum OrElse expressionType.TypeKind = TypeKind.Interface OrElse expressionType.TypeKind = TypeKind.TypeParameter
            End Function

            Friend Function IsStringExpression(expression As CSS.ExpressionSyntax) As Boolean
                Dim expressionType As ITypeSymbol = _semanticModel.GetTypeInfo(expression).Type
                Return expressionType IsNot Nothing AndAlso expressionType.SpecialType = SpecialType.System_String
            End Function

            Private Function GoverningTypeOfPattern(pattern As CSS.PatternSyntax) As ITypeSymbol
                Dim current As SyntaxNode = pattern
                Do While TypeOf current.Parent Is CSS.ParenthesizedPatternSyntax OrElse TypeOf current.Parent Is CSS.BinaryPatternSyntax OrElse TypeOf current.Parent Is CSS.UnaryPatternSyntax
                    current = current.Parent
                Loop
                Dim governing As CSS.ExpressionSyntax = Nothing
                Select Case True
                    Case TypeOf current.Parent Is CSS.IsPatternExpressionSyntax
                        governing = DirectCast(current.Parent, CSS.IsPatternExpressionSyntax).Expression
                    Case TypeOf current.Parent Is CSS.SwitchExpressionArmSyntax
                        governing = DirectCast(current.Parent.Parent, CSS.SwitchExpressionSyntax).GoverningExpression
                    Case TypeOf current.Parent Is CSS.CasePatternSwitchLabelSyntax
                        governing = TryCast(current.Parent.Parent.Parent, CSS.SwitchStatementSyntax)?.Expression
                End Select
                Return If(governing Is Nothing, Nothing, _semanticModel.GetTypeInfo(governing).Type)
            End Function

            ''' <summary>
            ''' The condition for a constant pattern: strings by value, an Object subject with Object.Equals, anything else with =
            ''' </summary>
            Friend Function ConstantPatternCondition(constantExpression As CSS.ExpressionSyntax, subject As String, value As String) As String
                Dim pattern As CSS.PatternSyntax = TryCast(constantExpression.Parent, CSS.PatternSyntax)
                Dim governing As ITypeSymbol = If(pattern Is Nothing, Nothing, Me.GoverningTypeOfPattern(pattern))
                If governing IsNot Nothing AndAlso governing.SpecialType = SpecialType.System_Object Then
                    Return $"Object.Equals({subject}, {value})"
                End If
                Dim constantType As ITypeSymbol = _semanticModel.GetTypeInfo(constantExpression).Type
                If (governing IsNot Nothing AndAlso governing.SpecialType = SpecialType.System_String) OrElse
                   (governing Is Nothing AndAlso constantType IsNot Nothing AndAlso constantType.SpecialType = SpecialType.System_String) Then
                    Return Me.StringEqualsCondition(subject, value)
                End If
                Return $"{subject} = {value}"
            End Function

            ''' <summary>
            ''' Strings are equal when their characters are, whatever Option Compare is
            ''' </summary>
            Friend Function StringEqualsCondition(subject As String, value As String) As String
                Return If(Me.CompareIsText, $"String.Equals({subject}, {value}, StringComparison.Ordinal)", $"{subject} = {value}")
            End Function
            Private ReadOnly _isModuleStack As New Stack(Of Boolean)
            Private ReadOnly _originalRequest As ConvertRequest

            Friend ReadOnly Property Wirings As DesignerWirings
                Get
                    Return _originalRequest.DesignerWirings
                End Get
            End Property
            Private ReadOnly _placeholder As Integer = 1
            Private ReadOnly _reportException As Action(Of Exception)
            Private _membersList As SyntaxList(Of VBS.StatementSyntax)
            Private ReadOnly _globalStatements As New List(Of VBS.StatementSyntax)
            Private ReadOnly _globalMethods As New List(Of VBS.StatementSyntax)
            Private _hasProgramModule As Boolean
            Friend ReadOnly _eventList As New Dictionary(Of String, Boolean)
            ''' <summary>
            ''' The model of the tree being converted, it is swapped for a moment to read a name that is decided in the tree of another file.
            ''' </summary>
            Friend _semanticModel As SemanticModel
            Friend _neededEndUsingCount As Integer

            ''' <summary>The names of the backing fields of the properties being converted that use the field keyword, innermost last.</summary>
            Private ReadOnly _fieldKeywordNames As New Stack(Of String)
            Friend _usedIdentifiers As Dictionary(Of String, SymbolTableEntry)
            Public ReadOnly _allImports As New List(Of VBS.ImportsStatementSyntax)()
            Public ReadOnly _discardHelperMarkers As New List(Of CSS.BaseTypeDeclarationSyntax)()
            Public ReadOnly _asyncStreamHelperMarkers As New List(Of CSS.BaseTypeDeclarationSyntax)()
            Public _asyncStreamTopLevelHelpers As Boolean
            Public ReadOnly _globalSymbols As New List(Of String)
            Public ReadOnly _inlineAssignHelperMarkers As New List(Of CSS.BaseTypeDeclarationSyntax)()
            Public ReadOnly _inlineCompoundHelperMarkers As New List(Of CSS.BaseTypeDeclarationSyntax)()
            Public ReadOnly _inlinePostfixHelperMarkers As New List(Of CSS.BaseTypeDeclarationSyntax)()
            Public ReadOnly _inlineNullableHelperMarkers As New List(Of CSS.BaseTypeDeclarationSyntax)()
            Public _vbHeaderLeadingTrivia As SyntaxTriviaList

            Friend Sub New(globalSymbols As List(Of String), originalRequest As ConvertRequest, lSemanticModel As SemanticModel, defaultVbOptions As DefaultVbOptions, reportException As Action(Of Exception))
                _semanticModel = lSemanticModel
                _reportException = reportException
                _defaultVbOptions = defaultVbOptions
                _commonConversions = New CommonConversions(lSemanticModel)
                _usedIdentifiers = New Dictionary(Of String, SymbolTableEntry)(StringComparer.Ordinal)
                _originalRequest = originalRequest
                _neededEndUsingCount = 0
                _globalSymbols = globalSymbols
            End Sub

            ''' <summary>False if the rewriter was switched off in the options. Without options every rewriter is on.</summary>
            Friend Function IsRewriterOn(key As String) As Boolean
                Return _defaultVbOptions Is Nothing OrElse _defaultVbOptions.Rewriters Is Nothing OrElse _defaultVbOptions.Rewriters.IsEnabled(key)
            End Function

            Public ReadOnly Property IsModule As Boolean
                Get
                    If _isModuleStack.Count = 0 Then
                        Return False
                    End If
                    Return _isModuleStack.Peek
                End Get
            End Property

            Private Shared Function ContainsProperty(propertyList As List(Of (Type As VBS.TypeSyntax, ArgumentNames As List(Of String))), name As String) As Boolean
                For Each e As (Type As VBS.TypeSyntax, ArgumentNames As List(Of String)) In propertyList
                    For Each argumentName As String In e.ArgumentNames
                        If argumentName = name Then
                            Return True
                        End If
                    Next
                Next
                Return False
            End Function

            Private Shared Function GetArgsFromInheritedClass(propertyList As List(Of (Type As VBS.TypeSyntax, ArgumentNames As List(Of String)))) As SeparatedSyntaxList(Of VBS.ArgumentSyntax)
                Dim argumentList As New SeparatedSyntaxList(Of VBS.ArgumentSyntax)
                For Each e As (Type As VBS.TypeSyntax, ArgumentNames As List(Of String)) In propertyList
                    For Each argumentName As String In e.ArgumentNames
                        If Not VB.SyntaxFacts.IsValidIdentifier(argumentName) Then
                            ' a literal or expression for the base constructor, passed by position
                            argumentList = argumentList.Add(Factory.SimpleArgument(Factory.ParseExpression(argumentName)))
                            Continue For
                        End If
                        Dim argument As VBS.IdentifierNameSyntax = Factory.IdentifierName(argumentName)
                        argumentList = argumentList.Add(Factory.SimpleArgument(Factory.NameColonEquals(argument), argument))
                    Next
                Next
                Return argumentList
            End Function

            Private Sub ConvertRecordBaseList(baseType As CSS.BaseTypeDeclarationSyntax, [inherits] As List(Of VBS.InheritsStatementSyntax), [implements] As List(Of VBS.ImplementsStatementSyntax), ByRef movedFinalTrivia As SyntaxTriviaList, ByRef implementedMembers As List(Of (Type As VBS.TypeSyntax, ArgumentNames As List(Of String))))
                If baseType.BaseList Is Nothing Then
                    Exit Sub
                End If
                ' the interfaces a record lists are implemented, only a record or class is inherited
                Dim baseTypes As New List(Of CSS.BaseTypeSyntax)
                For Each listed As CSS.BaseTypeSyntax In baseType.BaseList.Types
                    If _semanticModel.GetTypeInfo(listed.Type).Type?.TypeKind = TypeKind.Interface Then
                        [implements].Add(Factory.ImplementsStatement(DirectCast(listed.Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia).WithTrailingEol)
                    Else
                        baseTypes.Add(listed)
                    End If
                Next
                Dim recordType As CSS.TypeSyntax = baseTypes.FirstOrDefault()?.Type
                If recordType Is Nothing Then
                    Exit Sub
                End If
                Dim typeNode As VB.VisualBasicSyntaxNode = recordType.Accept(Me)
                If typeNode.HasLeadingTrivia Then
                    Dim typeNodeLeadingTrivia As SyntaxTriviaList = typeNode.GetLeadingTrivia
                    If typeNodeLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        [inherits].Add(Factory.InheritsStatement(DirectCast(typeNode.WithLeadingTrivia(SpaceTrivia), VBS.TypeSyntax)).WithLeadingTrivia(typeNodeLeadingTrivia))
                    Else
                        [inherits].Add(Factory.InheritsStatement(DirectCast(typeNode, VBS.TypeSyntax)))
                    End If
                Else
                    [inherits].Add(Factory.InheritsStatement(DirectCast(typeNode, VBS.TypeSyntax)))
                End If
                Dim separatorList As List(Of SyntaxToken) = baseType.BaseList.Types.GetSeparators.ToList
                Dim argumentNames As New List(Of String)
                For Each e As IndexClass(Of CSS.BaseTypeSyntax) In baseTypes.WithIndex
                    If e.Index < separatorList.Count Then
                        FilterLeadingTrivia(separatorList(e.Index).LeadingTrivia.ConvertTriviaList(), movedFinalTrivia)
                    End If
                    ' a base record or interface listed without arguments has none to pass on
                    Dim primaryBase As CSS.PrimaryConstructorBaseTypeSyntax = TryCast(e.Value, CSS.PrimaryConstructorBaseTypeSyntax)
                    If primaryBase IsNot Nothing Then
                        For Each name As VBS.ArgumentSyntax In CType(primaryBase.ArgumentList.Accept(Me), VBS.ArgumentListSyntax).Arguments
                            argumentNames.Add(name.ToString)
                        Next
                    End If
                    implementedMembers.Add((DirectCast(e.Value.Type.Accept(Me), VBS.TypeSyntax), argumentNames))
                Next
                If [inherits].Any Then
                    [inherits]([inherits].Count - 1) = [inherits].Last.WithTrailingEol
                End If
            End Sub

            <ExcludeFromCodeCoverage>
            Public Overrides Function DefaultVisit(node As SyntaxNode) As VB.VisualBasicSyntaxNode
                Throw New NotImplementedException(node.GetType().ToString & " not implemented!")
            End Function

            Public Overrides Function VisitCompilationUnit(node As CSS.CompilationUnitSyntax) As VB.VisualBasicSyntaxNode
                If node.GetLeadingTrivia.FirstOrDefault.IsKind(CS.SyntaxKind.SingleLineCommentTrivia) Then
                    _vbHeaderLeadingTrivia = node.GetLeadingTrivia.GetDocumentBanner
                End If
                Dim unsupportedUsingTrivia As New SyntaxTriviaList
                For Each [using] As CSS.UsingDirectiveSyntax In node.Usings
                    _originalRequest.CancelToken.ThrowIfCancellationRequested()
                    Dim unsupportedUsing As VBS.EmptyStatementSyntax = TryCast([using].Accept(Me), VBS.EmptyStatementSyntax)
                    If unsupportedUsing IsNot Nothing Then
                        unsupportedUsingTrivia = unsupportedUsingTrivia.AddRange(unsupportedUsing.GetLeadingTrivia)
                    End If
                Next
                Dim externList As New List(Of VB.VisualBasicSyntaxNode)
                ' externList is potentially a list of empty lines with trivia
                For Each extern As CSS.ExternAliasDirectiveSyntax In node.Externs
                    externList.Add(extern.Accept(Me))
                Next

                Dim options As New SyntaxList(Of VBS.OptionStatementSyntax)
                If Not _originalRequest.IsProjectConversion Then

                    With _defaultVbOptions
                        If .OptionCompareInclude Then
                            options = options.Add(Factory.OptionStatement(CompareToken, If(.OptionCompare = "Text", TextToken, BinaryToken)).WithTrailingEol)
                        End If
                        If .OptionExplicitInclude Then
                            options = options.Add(Factory.OptionStatement(ExplicitToken, If(.OptionExplicit = "On", OnToken, OffToken)).WithTrailingEol)
                        End If
                        If .OptionInferInclude Then
                            options = options.Add(Factory.OptionStatement(InferToken, If(.OptionInfer = "On", OnToken, OffToken)).WithTrailingEol)

                        End If
                        If .OptionStrictInclude Then
                            options = options.Add(Factory.OptionStatement(StrictToken, If(.OptionStrict = "On", OnToken, OffToken)).WithTrailingEol)
                        End If
                    End With
                    If options.Any Then
                        options = options.Replace(options(0), options(0).WithLeadingTrivia(Factory.CommentTrivia("' To configure or remove Option's included in result, go to Options/Advanced Options..."), VbEolTrivia))
                    End If
                End If
                _membersList = New SyntaxList(Of VBS.StatementSyntax)
                ' Variables declared among top-level statements are fields when parsed as a script, but belong to Main,
                ' unless a local function (which becomes a module method) may use them
                Dim hasGlobalStatements As Boolean = node.Members.OfType(Of CSS.GlobalStatementSyntax).Any
                Dim hasLocalFunctions As Boolean = node.Members.OfType(Of CSS.GlobalStatementSyntax).Any(Function(g As CSS.GlobalStatementSyntax) TypeOf g.Statement Is CSS.LocalFunctionStatementSyntax)
                Dim topLevelFieldsAreLocals As Boolean = hasGlobalStatements AndAlso (Not hasLocalFunctions OrElse Not _originalRequest.WrapTopLevelStatements)
                _topLevelFieldsAreLocals = topLevelFieldsAreLocals
                For Each m As CSS.MemberDeclarationSyntax In node.Members
                    _originalRequest.CancelToken.ThrowIfCancellationRequested()
                    Dim statement As VBS.StatementSyntax = DirectCast(m.Accept(Me), VBS.StatementSyntax)
                    Dim fieldStatement As VBS.FieldDeclarationSyntax = TryCast(statement, VBS.FieldDeclarationSyntax)
                    If fieldStatement IsNot Nothing AndAlso topLevelFieldsAreLocals Then
                        _globalStatements.Add(Factory.LocalDeclarationStatement(Factory.TokenList(DimKeyword.WithTrailingTrivia(SpaceTrivia)), fieldStatement.Declarators).WithLeadingTrivia(fieldStatement.GetLeadingTrivia))
                    ElseIf statement Is Nothing Then
                        options = New SyntaxList(Of VBS.OptionStatementSyntax)
                    Else
                        _membersList = _membersList.AddRange(ReplaceOneStatementWithMarkedStatements(m, statement))
                        Dim staticsClass As VBS.StatementSyntax = Nothing
                        If TypeOf m Is CSS.InterfaceDeclarationSyntax AndAlso _interfaceCompanions.TryGetValue(m, staticsClass) Then
                            _membersList = _membersList.Add(staticsClass)
                        End If
                    End If
                Next

                ' Top-level statements are the body of Main in a Module
                If _globalStatements.Any OrElse _globalMethods.Any Then
                    If Not _originalRequest.WrapTopLevelStatements Then
                        ' A snippet: the statements and local functions stay as they are, without a module around them
                        _membersList = _membersList.InsertRange(0, _globalStatements.Concat(_globalMethods))
                        If _asyncStreamTopLevelHelpers Then
                            _membersList = _membersList.AddRange(AsyncStreamHelperClasses("Friend"))
                        End If
                    Else
                        ' return 0; in top-level statements is the exit code of Main
                        Dim returnsExitCode As Boolean = node.Members.OfType(Of CSS.GlobalStatementSyntax).Any(
                            Function(g As CSS.GlobalStatementSyntax) g.Statement.DescendantNodesAndSelf(Function(n As SyntaxNode) Not TypeOf n Is CSS.LocalFunctionStatementSyntax AndAlso Not TypeOf n Is CSS.AnonymousFunctionExpressionSyntax).
                                OfType(Of CSS.ReturnStatementSyntax).Any(Function(r As CSS.ReturnStatementSyntax) r.Expression IsNot Nothing))
                        If _globalStatements.Any(Function(s As VBS.StatementSyntax) s.DescendantNodesAndSelf().OfType(Of VBS.AwaitExpressionSyntax).Any) Then
                            ' VB has no async Main, so Main waits for an async function that holds the statements
                            Dim asyncModule As VBS.ModuleBlockSyntax = DirectCast(Factory.ParseCompilationUnit("Module Program" & vbCrLf &
                                                                                                               If(returnsExitCode, "    Function Main(args As String()) As Integer" & vbCrLf & "        Return MainAsync(args).GetAwaiter().GetResult()" & vbCrLf & "    End Function" & vbCrLf & vbCrLf,
                                                                                                                                  "    Sub Main(args As String())" & vbCrLf & "        MainAsync(args).GetAwaiter().GetResult()" & vbCrLf & "    End Sub" & vbCrLf & vbCrLf) &
                                                                                                               "    Async Function MainAsync(args As String()) As " & If(returnsExitCode, "System.Threading.Tasks.Task(Of Integer)", "System.Threading.Tasks.Task") & vbCrLf &
                                                                                                               "    End Function" & vbCrLf &
                                                                                                               "End Module" & vbCrLf).Members(0), VBS.ModuleBlockSyntax)
                            Dim asyncBlock As VBS.MethodBlockSyntax = DirectCast(asyncModule.Members(1), VBS.MethodBlockSyntax)
                            asyncBlock = asyncBlock.WithStatements(Factory.List(_globalStatements))
                            _membersList = _membersList.Insert(0, SetApartProgramModule(asyncModule.WithMembers(asyncModule.Members.Replace(asyncModule.Members(1), asyncBlock).AddRange(_globalMethods).AddRange(If(_asyncStreamTopLevelHelpers, AsyncStreamHelperClasses("Private"), New List(Of VBS.StatementSyntax)))), False))
                        Else
                            Dim programModule As VBS.ModuleBlockSyntax = DirectCast(Factory.ParseCompilationUnit("Module Program" & vbCrLf & If(returnsExitCode, "    Function Main(args As String()) As Integer" & vbCrLf & "    End Function" & vbCrLf, "    Sub Main(args As String())" & vbCrLf & "    End Sub" & vbCrLf) & "End Module" & vbCrLf).Members(0), VBS.ModuleBlockSyntax)
                            Dim mainBlock As VBS.MethodBlockSyntax = DirectCast(programModule.Members(0), VBS.MethodBlockSyntax)
                            mainBlock = mainBlock.WithStatements(Factory.List(_globalStatements))
                            _membersList = _membersList.Insert(0, SetApartProgramModule(programModule.WithMembers(Factory.SingletonList(Of VBS.StatementSyntax)(mainBlock).AddRange(_globalMethods).AddRange(If(_asyncStreamTopLevelHelpers, AsyncStreamHelperClasses("Private"), New List(Of VBS.StatementSyntax)))), False))
                        End If
                    End If
                    _hasProgramModule = True
                    _globalStatements.Clear()
                    _globalMethods.Clear()
                    _asyncStreamTopLevelHelpers = False
                End If
                Dim listOfAttributes As List(Of VBS.AttributesStatementSyntax) = node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) Factory.AttributesStatement(Factory.SingletonList(DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))).ToList
                ' Usings VB can't express are kept as comments in front of the first member
                If unsupportedUsingTrivia.Any AndAlso _membersList.Any Then
                    _membersList = _membersList.Replace(_membersList(0), _membersList(0).WithPrependedLeadingTrivia(unsupportedUsingTrivia))
                End If
                If _allImports.Any Then
                    If _membersList.Any AndAlso _membersList(0).HasLeadingTrivia Then
                        If (TypeOf _membersList(0) IsNot VBS.NamespaceBlockSyntax AndAlso
                                TypeOf _membersList(0) IsNot VBS.ModuleBlockSyntax) OrElse
                                _membersList(0).GetLeadingTrivia.ToFullString.Contains("auto-generated", StringComparison.OrdinalIgnoreCase) Then
                            Dim headingTriviaList As SyntaxTriviaList = _membersList(0).GetLeadingTrivia
                            If headingTriviaList(0).IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                headingTriviaList = headingTriviaList.RemoveAt(0)
                                If headingTriviaList.Any Then
                                    headingTriviaList = headingTriviaList.Add(VbEolTrivia)
                                End If
                            End If
                            Dim newMemberList As New SyntaxList(Of VBS.StatementSyntax)
                            newMemberList = newMemberList.Add(_membersList(0).WithLeadingTrivia(SpaceTrivia))
                            _membersList = newMemberList.AddRange(_membersList.RemoveAt(0))
                            Dim newLeadingTrivia As New SyntaxTriviaList
                            ' Remove Leading whitespace
                            For Each t As SyntaxTrivia In headingTriviaList
                                If Not t.IsWhitespaceOrEndOfLine Then
                                    newLeadingTrivia = newLeadingTrivia.Add(t)
                                ElseIf t.IsKind(VB.SyntaxKind.EndOfLineTrivia) AndAlso newLeadingTrivia.Any AndAlso newLeadingTrivia.Last.IsKind(VB.SyntaxKind.CommentTrivia) Then
                                    ' the comments stay on lines of their own
                                    newLeadingTrivia = newLeadingTrivia.Add(t)
                                End If
                            Next
                            _allImports(0) = _allImports(0).WithPrependedLeadingTrivia(newLeadingTrivia)
                        End If
                    End If
                    For i As Integer = 0 To _allImports.Count - 1
                        Dim importsClause As VBS.ImportsClauseSyntax = _allImports(i).ImportsClauses.FirstOrDefault
                        Dim simpleImportsClause As VBS.SimpleImportsClauseSyntax = TryCast(importsClause, VBS.SimpleImportsClauseSyntax)
                        If simpleImportsClause IsNot Nothing Then
                            Dim identifierName As VBS.IdentifierNameSyntax = TryCast(simpleImportsClause.Name, VBS.IdentifierNameSyntax)
                            If identifierName IsNot Nothing Then
                                If i = 0 Then
                                    Select Case identifierName.Identifier.ValueText
                                        Case "System"
                                            Dim isLast As Boolean = i = (_allImports.Count - 1)
                                            If Not isLast Then
                                                _allImports(i + 1) = _allImports(i + 1).WithMergedLeadingTrivia(_allImports(i).GetLeadingTrivia)
                                            ElseIf _membersList.Any AndAlso node.Members.Count > 0 AndAlso node.Members(0).GetLeadingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(CS.SyntaxKind.IfDirectiveTrivia) OrElse t.IsKind(CS.SyntaxKind.SingleLineCommentTrivia) OrElse t.IsKind(CS.SyntaxKind.MultiLineCommentTrivia) OrElse t.IsKind(CS.SyntaxKind.SingleLineDocumentationCommentTrivia) OrElse t.IsKind(CS.SyntaxKind.MultiLineDocumentationCommentTrivia)) Then
                                                ' the comments and directives that were before the first member go back to it
                                                _membersList = _membersList.Replace(_membersList(0), _membersList(0).WithLeadingTrivia(_allImports(i).GetLeadingTrivia.AddRange(_membersList(0).GetLeadingTrivia)))
                                            End If
                                            _allImports.RemoveAt(i)
                                            Exit For
                                        Case s_compilerServices, s_interopServices
                                            _allImports(0) = _allImports(0).WithLeadingTrivia(node.GetLeadingTrivia.ConvertTriviaList).WithUniqueLeadingTrivia(_vbHeaderLeadingTrivia)
                                            If _membersList.Any Then
                                                _membersList = _membersList.Replace(_membersList(0), _membersList(0).WithUniqueLeadingTrivia(_allImports(0).GetLeadingTrivia))
                                            End If
                                    End Select
                                End If
                            End If
                        End If
                    Next
                    If options.Any Then
                        If _vbHeaderLeadingTrivia.Any Then
                            options = options.Replace(options.First, options.First.WithLeadingTrivia(_vbHeaderLeadingTrivia.Add(VbEolTrivia)))

                            If _allImports.Any AndAlso Not _allImports(0).GetLeadingTrivia.FirstOrDefault.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                options = options.Replace(options.Last, options.Last.WithAppendedEol)
                            End If
                        End If
                    End If
                ElseIf options.Any Then
                    If listOfAttributes.Any AndAlso listOfAttributes(0).GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        options = options.Replace(options(0), options(0).WithLeadingTrivia(_vbHeaderLeadingTrivia.Add(VbEolTrivia)))
                        listOfAttributes(0) = listOfAttributes(0).WithUniqueLeadingTrivia(_vbHeaderLeadingTrivia)

                        If Not listOfAttributes(0).GetLeadingTrivia.FirstOrDefault.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                            options = options.Replace(options.Last, options.Last.WithAppendedEol)
                        End If
                    ElseIf _membersList.Any AndAlso
                        _vbHeaderLeadingTrivia.Any AndAlso
                        _membersList(0).GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then

                        options = options.Replace(options(0), options(0).WithLeadingTrivia(_vbHeaderLeadingTrivia))
                        _membersList = _membersList.Replace(_membersList(0), _membersList(0).WithUniqueLeadingTrivia(_vbHeaderLeadingTrivia))

                        If Not _membersList(0).GetLeadingTrivia.FirstOrDefault.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                            options = options.Replace(options.Last, options.Last.WithAppendedEol)
                        End If
                    Else
                        If _vbHeaderLeadingTrivia.Any Then
                            options = options.Replace(options(0), options(0).WithLeadingTrivia(_vbHeaderLeadingTrivia.Add(VbEolTrivia)))
                        End If
                        options = options.Replace(options.Last, options.Last.WithAppendedEol)
                    End If
                End If
                If HasMarkerError() Then
                    ' There are statements that were left out of translation
                    Throw New ApplicationException(GetMarkerErrorMessage)
                End If
                If _hasProgramModule Then
                    _hasProgramModule = False
                    ' a blank line between the imports (or options) and the module of the top level statements
                    If (_allImports.Any OrElse options.Any) AndAlso _membersList.Any AndAlso TypeOf _membersList(0) Is VBS.ModuleBlockSyntax Then
                        _membersList = _membersList.Replace(_membersList(0), _membersList(0).WithLeadingTrivia(_membersList(0).GetLeadingTrivia.Insert(0, VbEolTrivia)))
                    End If
                End If
                Dim compilationUnitSyntax1 As VBS.CompilationUnitSyntax
                If _allImports.Any OrElse _membersList.Any OrElse listOfAttributes.Any Then
                    compilationUnitSyntax1 = Factory.CompilationUnit(options,
                                             Factory.List(_allImports),
                                             Factory.List(listOfAttributes),
                                             _membersList,
                                             EndOfFileToken.WithConvertedTriviaFrom(node.EndOfFileToken))
                Else
                    _membersList = _membersList.Add(Factory.EmptyStatement.WithLeadingTrivia(_vbHeaderLeadingTrivia))
                    compilationUnitSyntax1 = Factory.CompilationUnit(options:=Nothing,
                                                                     [imports]:=Nothing,
                                                                     attributes:=Nothing,
                                                                     _membersList,
                                                                     EndOfFileToken.WithConvertedTriviaFrom(node.EndOfFileToken))
                End If
                If externList.Any Then
                    Return compilationUnitSyntax1.
                                    WithTriviaFrom(externList(0))
                End If
                Return compilationUnitSyntax1
            End Function

            ''' <summary>
            ''' Blank lines around the module that holds the top level statements: before it when something precedes it,
            ''' after its header, before its End Module and after it.
            ''' </summary>
            Private Shared Function SetApartProgramModule(programModule As VBS.ModuleBlockSyntax, somethingPrecedes As Boolean) As VBS.ModuleBlockSyntax
                Dim header As VBS.ModuleStatementSyntax = programModule.ModuleStatement
                header = header.WithTrailingTrivia(header.GetTrailingTrivia.Add(VbEolTrivia))
                If somethingPrecedes Then
                    header = header.WithLeadingTrivia(header.GetLeadingTrivia.Insert(0, VbEolTrivia))
                End If
                Dim endStatement As VBS.EndBlockStatementSyntax = programModule.EndModuleStatement
                endStatement = endStatement.WithLeadingTrivia(endStatement.GetLeadingTrivia.Insert(0, VbEolTrivia))
                endStatement = endStatement.WithTrailingTrivia(endStatement.GetTrailingTrivia.Add(VbEolTrivia))
                Return programModule.WithModuleStatement(header).WithEndModuleStatement(endStatement)
            End Function

            Public Overrides Function VisitGlobalStatement(node As CSS.GlobalStatementSyntax) As VB.VisualBasicSyntaxNode
                ' Executable statements go into Main, anything that is really a member stays a member
                For Each globalStatement As VBS.StatementSyntax In node.Statement.Accept(New MethodBodyVisitor(_semanticModel, Me))
                    If TypeOf globalStatement Is VBS.MethodBlockSyntax Then
                        ' a local function declared among the top-level statements
                        _globalMethods.Add(globalStatement)
                    ElseIf TypeOf globalStatement Is VBS.DeclarationStatementSyntax OrElse TypeOf globalStatement Is VBS.EmptyStatementSyntax Then
                        _membersList = _membersList.Add(globalStatement)
                    Else
                        _globalStatements.Add(globalStatement)
                    End If
                Next
                Return Nothing
            End Function

            Public Overrides Function VisitImplicitElementAccess(node As CSS.ImplicitElementAccessSyntax) As VB.VisualBasicSyntaxNode
                Dim resultExpression As VBS.ExpressionSyntax = CType(node.ArgumentList.Arguments(0).Expression.Accept(Me).WithConvertedTriviaFrom(node.ArgumentList.Arguments(0).Expression), VBS.ExpressionSyntax)
                Return resultExpression
            End Function

            Public Overrides Function VisitImplicitObjectCreationExpression(node As CSS.ImplicitObjectCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim vbSyntaxNode As VB.VisualBasicSyntaxNode = node.Initializer?.Accept(Me)
                Dim attributeLists As SyntaxList(Of VBS.AttributeListSyntax) = Nothing
                Dim argumentList As VBS.ArgumentListSyntax = CType(node.ArgumentList.Accept(Me), VBS.ArgumentListSyntax)
                If node.Initializer IsNot Nothing AndAlso argumentList IsNot Nothing AndAlso argumentList.CloseParenToken.TrailingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(VB.SyntaxKind.EndOfLineTrivia)) Then
                    ' From and With follow the arguments on their line
                    argumentList = argumentList.WithCloseParenToken(argumentList.CloseParenToken.WithTrailingTrivia(SpaceTrivia))
                End If
                ' new() takes its type from the target
                Dim createdType As VBS.TypeSyntax = PredefinedTypeObject
                Dim createdTypeSymbol As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                If createdTypeSymbol IsNot Nothing AndAlso Not createdTypeSymbol.IsErrorType Then
                    If createdTypeSymbol.IsTupleType AndAlso node.Initializer Is Nothing AndAlso node.ArgumentList.Arguments.Count = 0 Then
                        ' new() of a tuple is its default value
                        Return NothingExpression
                    End If
                    createdType = createdTypeSymbol.ConvertToType()
                    If _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim) AndAlso TypeOf createdTypeSymbol Is INamedTypeSymbol AndAlso
                       createdTypeSymbol.OriginalDefinition.ToString().Equals("System.Buffers.SpanAction<T, TArg>", StringComparison.Ordinal) Then
                        createdType = Factory.ParseTypeName($"SpanCompatAction(Of {DirectCast(createdTypeSymbol, INamedTypeSymbol).TypeArguments(0).ConvertToType}, {DirectCast(createdTypeSymbol, INamedTypeSymbol).TypeArguments(1).ConvertToType})")
                    End If
                End If
                If TypeOf vbSyntaxNode Is VBS.ObjectCreationExpressionSyntax Then
                    Dim initializer As VBS.ObjectCreationInitializerSyntax = CType(vbSyntaxNode, VBS.ObjectCreationInitializerSyntax)
                    Return Factory.ObjectCreationExpression(attributeLists, createdType, argumentList, initializer)
                ElseIf TypeOf vbSyntaxNode Is VBS.CollectionInitializerSyntax Then
                    If createdTypeSymbol IsNot Nothing AndAlso Not createdTypeSymbol.IsErrorType AndAlso TypeOf createdTypeSymbol IsNot IArrayTypeSymbol Then
                        ' new() { 1, 2 } for a collection type is New List(Of Integer) From { 1, 2 }
                        Return Factory.ObjectCreationExpression(attributeLists, createdType, argumentList, Factory.ObjectCollectionInitializer(initializer:=CType(vbSyntaxNode, VBS.CollectionInitializerSyntax)))
                    End If
                    Return vbSyntaxNode
                ElseIf TypeOf vbSyntaxNode Is VBS.ObjectCreationInitializerSyntax Then
                    '	Private Shared ReadOnly s_xmlSettings As New XmlReaderSettings() With {.DtdProcessing = DtdProcessing.Prohibit}
                    Dim initializer As VBS.ObjectCreationInitializerSyntax = CType(vbSyntaxNode, VBS.ObjectCreationInitializerSyntax)
                    Return Factory.ObjectCreationExpression(newKeyword:=NewKeyword, attributeLists, createdType, argumentList, initializer)

                ElseIf vbSyntaxNode Is Nothing Then
                    Return Factory.ObjectCreationExpression(attributeLists, createdType, argumentList, Nothing)
                End If
                Throw UnreachableException
            End Function

            Public Overrides Function VisitImplicitStackAllocArrayCreationExpression(node As CSS.ImplicitStackAllocArrayCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim possibleInitializer As VB.VisualBasicSyntaxNode = node.Initializer?.Accept(Me)
                Dim initializer As VBS.ObjectCollectionInitializerSyntax = Nothing
                Dim argumentList As VBS.ArgumentListSyntax = Nothing
                Select Case possibleInitializer.Kind
                    Case VB.SyntaxKind.CollectionInitializer
                        initializer = Factory.ObjectCollectionInitializer(initializer:=DirectCast(possibleInitializer, VBS.CollectionInitializerSyntax))
                    Case VB.SyntaxKind.ObjectCollectionInitializer
                        initializer = DirectCast(possibleInitializer, VBS.ObjectCollectionInitializerSyntax)
                    Case VB.SyntaxKind.ObjectMemberInitializer
                        ' Remove trailing trivia before with
                        If argumentList IsNot Nothing Then
                            argumentList = argumentList.WithCloseParenToken(CloseParenToken)
                        End If
                        Dim memberInitializer As VBS.ObjectMemberInitializerSyntax = DirectCast(possibleInitializer, VBS.ObjectMemberInitializerSyntax)
                        Return Factory.ObjectCreationExpression(NewKeyword, Factory.List(Of VBS.AttributeListSyntax)(), PredefinedTypeObject, argumentList, memberInitializer)

                    Case Else
                        _reportException?.Invoke(UnexpectedValue(NameOf(possibleInitializer)))
                End Select
                Return Factory.ObjectCreationExpression(NewKeyword, attributeLists:=Nothing, PredefinedTypeObject, argumentList:=Nothing, initializer)
            End Function

            Public Overrides Function VisitMakeRefExpression(node As CSS.MakeRefExpressionSyntax) As VB.VisualBasicSyntaxNode
                GetStatementWithIssues(node).AddMarker(FlagUnsupportedStatements(GetStatementWithIssues(node),
                                                                                 "MakeRef Expressions",
                                                                                 commentOutOriginalStatements:=False),
                                                       StatementHandlingOption.PrependStatement,
                                                       allowDuplicates:=True)
                Return Factory.InvocationExpression(Factory.ParseExpression($"__makeref({node.Expression.Accept(Me).ToFullString})").WithConvertedTriviaFrom(node))
            End Function

            Public Overrides Function VisitOmittedArraySizeExpression(node As CSS.OmittedArraySizeExpressionSyntax) As VB.VisualBasicSyntaxNode
                Return Factory.OmittedArgument()
            End Function

            Public Overrides Function VisitRecordDeclaration(node As CSS.RecordDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim isRecordStruct As Boolean = node.IsKind(CS.SyntaxKind.RecordStructDeclaration)
                Dim recordName As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node)
                Dim recordTypeName As VBS.TypeSyntax = Factory.ParseTypeName(recordName.ToString)
                Dim asRecordName As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(recordTypeName)

                Dim members As New List(Of VBS.StatementSyntax)
                Dim [inherits] As New List(Of VBS.InheritsStatementSyntax)()

                Dim finalTrailingTrivia As SyntaxTriviaList
                Dim implementedMembers As New List(Of (Type As VBS.TypeSyntax, ArgumentNames As List(Of String)))
                Dim [implements] As New List(Of VBS.ImplementsStatementSyntax)()
                Me.ConvertRecordBaseList(node, [inherits], [implements], finalTrailingTrivia, implementedMembers)
                For Each m As CSS.MemberDeclarationSyntax In node.Members
                    Dim item As VBS.StatementSyntax = DirectCast(m.Accept(Me), VBS.StatementSyntax)
                    If item Is Nothing Then
                        members.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(m))
                    Else
                        members.AddRange(ReplaceOneStatementWithMarkedStatements(m, item))
                    End If
                Next

                Dim constructorStatements As New SyntaxList(Of VBS.StatementSyntax)
                If implementedMembers.Any Then
                    Dim myBaseNewExpression As VBS.InvocationExpressionSyntax = Factory.InvocationExpression(Factory.SimpleMemberAccessExpression(MyBaseExpression,
                                                                                                                                                  Factory.IdentifierName("New")),
                                                                                                             Factory.ArgumentList(GetArgsFromInheritedClass(implementedMembers)))
                    constructorStatements = constructorStatements.Add(Factory.ExpressionStatement(myBaseNewExpression))
                End If
                Dim fullElementList As New List(Of VBS.SimpleNameSyntax)
                Dim parameterList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax)
                If parameterList IsNot Nothing Then
                    For Each e As IndexClass(Of VBS.ParameterSyntax) In parameterList.Parameters.WithIndex
                        Dim assignmentStmt As VBS.AssignmentStatementSyntax
                        Dim left As VBS.ExpressionSyntax
                        Dim right As VBS.SimpleNameSyntax = Factory.IdentifierName(e.Value.Identifier.Identifier)
                        If Not ContainsProperty(implementedMembers, right.Identifier.ToString) Then
                            left = Factory.SimpleMemberAccessExpression(MeExpression, right)

                            ' A record can declare the property itself, e.g. to add an initializer or validation
                            If Not node.Members.OfType(Of CSS.PropertyDeclarationSyntax).Any(Function(pd As CSS.PropertyDeclarationSyntax) String.Equals(pd.Identifier.ValueText, right.Identifier.ValueText, StringComparison.OrdinalIgnoreCase)) Then
                                ' the property that a parameter makes can be what an interface asks for
                                Dim positionalProperty As IPropertySymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol)?.GetMembers().OfType(Of IPropertySymbol).FirstOrDefault(Function(ps As IPropertySymbol) String.Equals(ps.Name, right.Identifier.ValueText, StringComparison.Ordinal))
                                Dim propertyIdentifier As SyntaxToken = e.Value.Identifier.Identifier
                                Dim propertyImplements As VBS.ImplementsClauseSyntax = If(positionalProperty Is Nothing, Nothing, Me.CreateImplementsClauseSyntaxOrNull(positionalProperty, propertyIdentifier))
                                Dim propertyStatement As VBS.StatementSyntax = Factory.PropertyStatement(Nothing, PublicModifier, e.Value.Identifier.Identifier, Nothing, e.Value.AsClause, initializer:=Nothing, implementsClause:=propertyImplements).RemoveExtraLeadingEol
                                members.Add(propertyStatement)
                            End If
                            assignmentStmt = Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement, left, EqualsToken, right)
                            constructorStatements = constructorStatements.Add(assignmentStmt)
                        End If
                        fullElementList.Add(right)
                    Next
                End If
                ' Members declared in the body take part in Equals, GetHashCode and ToString as well
                Dim declaredNames As New List(Of String)
                For Each propertyNode As CSS.PropertyDeclarationSyntax In node.Members.OfType(Of CSS.PropertyDeclarationSyntax)
                    ' Only auto properties have a field that the record compares
                    If Not propertyNode.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso propertyNode.ExplicitInterfaceSpecifier Is Nothing AndAlso
                       propertyNode.ExpressionBody Is Nothing AndAlso propertyNode.AccessorList IsNot Nothing AndAlso
                       propertyNode.AccessorList.Accessors.All(Function(acc As CSS.AccessorDeclarationSyntax) acc.Body Is Nothing AndAlso acc.ExpressionBody Is Nothing) Then
                        declaredNames.Add(propertyNode.Identifier.ValueText)
                    End If
                Next
                For Each fieldNode As CSS.FieldDeclarationSyntax In node.Members.OfType(Of CSS.FieldDeclarationSyntax)
                    If fieldNode.Modifiers.Any(CS.SyntaxKind.PublicKeyword) AndAlso Not fieldNode.Modifiers.Any(CS.SyntaxKind.StaticKeyword) AndAlso Not fieldNode.Modifiers.Any(CS.SyntaxKind.ConstKeyword) Then
                        declaredNames.AddRange(fieldNode.Declaration.Variables.Select(Function(v As CSS.VariableDeclaratorSyntax) v.Identifier.ValueText))
                    End If
                Next
                For Each declaredName As String In declaredNames
                    If Not fullElementList.Any(Function(n As VBS.SimpleNameSyntax) String.Equals(n.Identifier.ValueText, declaredName, StringComparison.OrdinalIgnoreCase)) Then
                        fullElementList.Add(Factory.IdentifierName(declaredName))
                    End If
                Next
                ' A Structure can't declare a parameterless constructor
                ' what is before the open brace (the #endif of a header written once for each branch) goes before the first member
                Dim openBraceTrivia As SyntaxTriviaList = node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False)
                If members.Any AndAlso openBraceTrivia.ContainsCommentOrDirectiveTrivia Then
                    members(0) = members(0).WithPrependedLeadingTrivia(openBraceTrivia)
                    openBraceTrivia = New SyntaxTriviaList
                End If
                If Not (isRecordStruct AndAlso (parameterList Is Nothing OrElse Not parameterList.Parameters.Any)) Then
                    members.Add(Factory.ConstructorBlock(Factory.SubNewStatement(attributeLists:=Nothing,
                                                     modifiers:=Nothing,
                                                     parameterList
                                                    ).WithPrependedLeadingTrivia(openBraceTrivia).WithTrailingEol(), constructorStatements))
                End If

                ' Finalize Block (a Structure can't have one)
                Dim myBaseInvocationExpr As VBS.InvocationExpressionSyntax
                If Not isRecordStruct Then
                    myBaseInvocationExpr = Factory.InvocationExpression(Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression,
                                                                                                       MyBaseExpression,
                                                                                                       DotToken,
                                                                                                       Factory.IdentifierName(FinalizeToken)),
                                                                        Factory.ArgumentList())
                    members.Add(Factory.SubBlock(Factory.SubStatement(Nothing,
                                                                      ProtectedModifier.Add(OverridesKeyword),
                                                                      FinalizeToken,
                                                                      Nothing,
                                                                      Factory.ParameterList(),
                                                                      Nothing,
                                                                      Nothing,
                                                                      Nothing),
                                                 Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ExpressionStatement(myBaseInvocationExpr))))
                End If
                If Not implementedMembers.Any AndAlso Not isRecordStruct Then
                    ' Function Clone
                    Dim cloneFuncStmt As VBS.MethodStatementSyntax = Factory.FunctionStatement(attributeLists:=Nothing,
                                                                                           FriendModifier,
                                                                                           CloneIdentifier.Identifier,
                                                                                           typeParameterList:=Nothing,
                                                                                           Factory.ParameterList(),
                                                                                           Factory.SimpleAsClause(recordTypeName),
                                                                                           handlesClause:=Nothing,
                                                                                           implementsClause:=Nothing
                                                                                          )

                    ' DirectCast(Me.MemberwiseClone(), Point)
                    Dim cloneStatement As SyntaxList(Of VBS.StatementSyntax) = Factory.SingletonList(Of VBS.StatementSyntax)(
                        Factory.ReturnStatement(Factory.DirectCastExpression(Factory.SimpleMemberAccessExpression(MeExpression, MemberwiseCloneIdentifier), recordTypeName))
                        )
                    members.Add(Factory.FunctionBlock(cloneFuncStmt, cloneStatement))
                End If

                'Public Overrides Function Equals(anotherObject) As Boolean
                '    Dim anotherRecord = TryCast(anotherObject, Info)
                '    If anotherRecord Is Nothing Then Return False
                '    Return Me.Equals(anotherRecord)
                'End Function
                Dim anotherRecordAsObjectParam As VBS.ParameterSyntax = Factory.Parameter(attributeLists:=Nothing,
                                                                                          modifiers:=Nothing,
                                                                                          Factory.ModifiedIdentifier(Factory.Identifier("anotherObject")),
                                                                                          AsObject,
                                                                                          [default]:=Nothing
                                                                                         )
                Dim statements As New SyntaxList(Of VBS.StatementSyntax)

                ' Public Overrides Function Equals(anotherObject) As Boolean
                Dim equalsObjectFuncStmt As VBS.MethodStatementSyntax = Factory.FunctionStatement(attributeLists:=Nothing,
                                                                                                  PublicModifier.Add(OverridesKeyword),
                                                                                                  EqualsIdentifierToken,
                                                                                                  typeParameterList:=Nothing,
                                                                                                  Factory.ParameterList(Factory.SingletonSeparatedList(anotherRecordAsObjectParam)),
                                                                                                  Factory.SimpleAsClause(PredefinedTypeBoolean),
                                                                                                  handlesClause:=Nothing,
                                                                                                  implementsClause:=Nothing
                                                                                                 )
                Dim anotherRecordToken As SyntaxToken = Factory.Identifier("anotherRecord")
                Dim returnFalse As VBS.StatementSyntax = Factory.ReturnStatement(Factory.FalseLiteralExpression(FalseKeyword))
                Dim argument As VBS.ArgumentSyntax
                If isRecordStruct Then
                    ' A Structure can't use TryCast
                    statements = statements.Add(Factory.SingleLineIfStatement(Factory.ParseExpression($"Not TypeOf anotherObject Is {recordTypeName}"), Factory.SingletonList(returnFalse), elseClause:=Nothing))
                    argument = Factory.SimpleArgument(Factory.ParseExpression($"DirectCast(anotherObject, {recordTypeName})"))
                Else
                    Dim equalsValue As VBS.EqualsValueSyntax = Factory.EqualsValue(Factory.TryCastExpression(Factory.IdentifierName(Factory.Identifier("anotherObject")),
                                                                                                             recordTypeName
                                                                                                            )
                                                                                  )
                    statements = statements.Add(FactoryDimStatement(anotherRecordToken,
                                                                    asRecordName,
                                                                    equalsValue
                                                                    )
                                               )
                    statements = statements.Add(Factory.SingleLineIfStatement(Factory.IsExpression(Factory.IdentifierName(anotherRecordToken), NothingExpression), Factory.SingletonList(returnFalse), elseClause:=Nothing))
                    argument = Factory.SimpleArgument(Factory.IdentifierName(anotherRecordToken))
                End If
                Dim arguments As SeparatedSyntaxList(Of VBS.ArgumentSyntax) = Factory.SingletonSeparatedList(argument)
                Dim argumentList As VBS.ArgumentListSyntax = Factory.ArgumentList(arguments)
                Dim simpleMemberAccess As VBS.MemberAccessExpressionSyntax = Factory.SimpleMemberAccessExpression(MeExpression, Factory.IdentifierName(EqualsIdentifierToken))
                Dim invocationExpression As VBS.InvocationExpressionSyntax = Factory.InvocationExpression(simpleMemberAccess, argumentList)
                statements = statements.Add(Factory.ReturnStatement(invocationExpression))
                members.Add(Factory.FunctionBlock(equalsObjectFuncStmt, statements))

                'Public Overloads Function Equals(anotherRecord As {recordName}) As Boolean
                '    If Not MyBase.X.Equals(anotherRecord.X) Then Return False
                '    If Not MyBase.Y.Equals(anotherRecord.Y) Then Return False
                '    If Not Me.Z.Equals(anotherRecord.Z) Then Return False
                '    Return True
                'End Function
                Dim anotherRecordAsMeParam As VBS.ParameterSyntax = Factory.Parameter(attributeLists:=Nothing,
                                                                                      modifiers:=Nothing,
                                                                                      Factory.ModifiedIdentifier(anotherRecordToken),
                                                                                      asRecordName,
                                                                                      [default]:=Nothing
                                                                                     )
                statements = New SyntaxList(Of VBS.StatementSyntax)
                Dim equalsAnotherRecordFuncStmt As VBS.MethodStatementSyntax = Factory.FunctionStatement(attributeLists:=Nothing,
                                                                                                         PublicModifier.Add(OverloadsKeyword),
                                                                                                         EqualsIdentifierToken,
                                                                                                         typeParameterList:=Nothing,
                                                                                                         Factory.ParameterList(Factory.SingletonSeparatedList(anotherRecordAsMeParam)),
                                                                                                         Factory.SimpleAsClause(PredefinedTypeBoolean),
                                                                                                         handlesClause:=Nothing,
                                                                                                         implementsClause:=Nothing
                                                                                                        )

                For Each e As VBS.SimpleNameSyntax In fullElementList
                    '   If Not Me.X.Equals(anotherRecord.X) Then Return False

                    ' Object.Equals is the same as X.Equals, and a member that is Nothing does not fail
                    Dim operand As VBS.ExpressionSyntax = Factory.ParseExpression($"Object.Equals(Me.{e}, anotherRecord.{e})")
                    Dim condition As VBS.ExpressionSyntax = Factory.NotExpression(NotKeyword, operand)
                    statements = statements.Add(Factory.SingleLineIfStatement(condition, Factory.SingletonList(returnFalse), elseClause:=Nothing))
                Next
                statements = statements.Add(Factory.ReturnStatement(Factory.TrueLiteralExpression(TrueKeyword)))

                members.Add(Factory.FunctionBlock(equalsAnotherRecordFuncStmt, statements))

                '     Public Overrides Function GetHashCode() As Integer
                '         Return MyBase.GetHashCode()
                '     End Function
                Dim getHashCodeIdent As VBS.SimpleNameSyntax = Factory.IdentifierName("GetHashCode")
                Dim getHashCodeFuncStmt As VBS.MethodStatementSyntax = Factory.FunctionStatement(attributeLists:=Nothing,
                                                                                           PublicModifier.Add(OverridesKeyword),
                                                                                           getHashCodeIdent.Identifier,
                                                                                           typeParameterList:=Nothing,
                                                                                           Factory.ParameterList(),
                                                                                           Factory.SimpleAsClause(PredefinedTypeInteger),
                                                                                           handlesClause:=Nothing,
                                                                                           implementsClause:=Nothing
                                                                                          )
                myBaseInvocationExpr = Factory.InvocationExpression(Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression,
                                                                                                   MyBaseExpression,
                                                                                                   DotToken,
                                                                                                   Factory.IdentifierName(getHashCodeIdent.Identifier)),
                                                                    Factory.ArgumentList())

                Dim getHashCodeStatement As SyntaxList(Of VBS.StatementSyntax) = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ReturnStatement(myBaseInvocationExpr))
                ' Equals compares the members, so the hash code is made of them too (a base record adds its own).
                ' HashCode.Combine takes up to 8 values, more are combined in groups.
                Dim hashParts As New List(Of String)
                If Not isRecordStruct AndAlso _semanticModel.GetDeclaredSymbol(node) IsNot Nothing AndAlso DirectCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol).BaseType?.IsRecord = True Then
                    hashParts.Add("MyBase.GetHashCode()")
                End If
                hashParts.AddRange(fullElementList.Select(Function(n As VBS.SimpleNameSyntax) $"Me.{n}"))
                If hashParts.Count > 0 OrElse isRecordStruct Then
                    While hashParts.Count > 8
                        hashParts.Insert(0, $"HashCode.Combine({String.Join(", ", hashParts.Take(7))})")
                        hashParts.RemoveRange(1, 7)
                    End While
                    getHashCodeStatement = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ReturnStatement(If(hashParts.Count = 0, Factory.ParseExpression("0"), Factory.ParseExpression($"HashCode.Combine({String.Join(", ", hashParts)})"))))
                End If
                members.Add(Factory.FunctionBlock(getHashCodeFuncStmt, getHashCodeStatement))

                ' Public Overrides Function ToString() As String
                ' NamedPoint { X = 5, Y = 3, Name = A }
                Dim userDefinesToString As Boolean = node.Members.OfType(Of CSS.MethodDeclarationSyntax).Any(Function(m As CSS.MethodDeclarationSyntax) m.Identifier.ValueText = "ToString" AndAlso m.ParameterList.Parameters.Count = 0)
                ' a base record that sealed its ToString can't be overridden again
                Dim recordSymbol As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol)
                If recordSymbol?.BaseType IsNot Nothing AndAlso recordSymbol.BaseType.GetMembers("ToString").OfType(Of IMethodSymbol).Any(Function(m As IMethodSymbol) m.IsSealed AndAlso Not m.IsImplicitlyDeclared AndAlso m.Parameters.Length = 0) Then
                    userDefinesToString = True
                End If
                Dim toStringIdent As VBS.SimpleNameSyntax = Factory.IdentifierName("ToString")
                Dim toStringFuncStmt As VBS.MethodStatementSyntax = Factory.FunctionStatement(attributeLists:=Nothing,
                                                                                           PublicModifier.Add(OverridesKeyword),
                                                                                           toStringIdent.Identifier,
                                                                                           typeParameterList:=Nothing,
                                                                                           Factory.ParameterList(),
                                                                                           Factory.SimpleAsClause(PredefinedTypeString),
                                                                                           handlesClause:=Nothing,
                                                                                           implementsClause:=Nothing
                                                                                          )

                Dim contents As New SyntaxList(Of VBS.InterpolatedStringContentSyntax)
                Dim nameOfRecordText As String = If(fullElementList.Any, $"{recordTypeName} {{{{ ", $"{recordTypeName} {{{{ }}}}")
                contents = contents.Add(Factory.InterpolatedStringText(Factory.InterpolatedStringTextToken(nameOfRecordText, nameOfRecordText)))
                For Each e As IndexClass(Of VBS.SimpleNameSyntax) In fullElementList.WithIndex
                    contents = contents.Add(Factory.InterpolatedStringText(Factory.InterpolatedStringTextToken($"{e.Value} = ", $"{e.Value} = ")))
                    contents = contents.Add(Factory.Interpolation(Factory.SimpleMemberAccessExpression(MeExpression, e.Value)))
                    If e.IsLast Then
                        contents = contents.Add(Factory.InterpolatedStringText(Factory.InterpolatedStringTextToken(" }}", " }}")))
                    Else
                        contents = contents.Add(Factory.InterpolatedStringText(Factory.InterpolatedStringTextToken(", ", ", ")))
                    End If
                Next

                Dim interpolatedString As VBS.ExpressionSyntax = Factory.InterpolatedStringExpression(contents)
                Dim toStringStatement As SyntaxList(Of VBS.StatementSyntax) = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.ReturnStatement(interpolatedString))
                If Not userDefinesToString Then
                    members.Add(Factory.FunctionBlock(toStringFuncStmt, toStringStatement))
                End If

                Dim listOfAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim typeParameterList As VBS.TypeParameterListSyntax = DirectCast(node.TypeParameterList?.Accept(Me), VBS.TypeParameterListSyntax)
                Dim modifiers As SyntaxTokenList = Factory.TokenList(ConvertModifiers(node.Modifiers, Me.IsModule, If(isRecordStruct, TokenContext.Struct, TokenContext.Global)))
                Dim classBlock As VBS.TypeBlockSyntax
                If isRecordStruct Then
                    Dim structureStmt As VBS.StructureStatementSyntax = DirectCast(Factory.StructureStatement(listOfAttributes,
                                                                                                               Factory.TokenList(modifiers),
                                                                                                               StructureKeyword.WithConvertedTriviaFrom(node.Keyword),
                                                                                                               recordName,
                                                                                                               typeParameterList
                                                                                                              ).RestructureAttributesAndModifiers(listOfAttributes.Any, modifiers.Any), VBS.StructureStatementSyntax).WithTrailingEol
                    classBlock = Factory.StructureBlock(structureStmt,
                                                        Factory.List([inherits]),
                                                        [implements]:=Factory.List([implements]),
                                                        members:=Factory.List(members),
                                                        Factory.EndStructureStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), StructureKeyword).WithConvertedTriviaFrom(node.CloseBraceToken))
                Else
                    Dim classStmt As VBS.ClassStatementSyntax = DirectCast(Factory.ClassStatement(listOfAttributes,
                                                                                                  Factory.TokenList(modifiers),
                                                                                                  ClassKeyWord.WithConvertedTriviaFrom(node.Keyword),
                                                                                                  recordName,
                                                                                                  typeParameterList
                                                                                                 ).RestructureAttributesAndModifiers(listOfAttributes.Any, modifiers.Any), VBS.ClassStatementSyntax).WithTrailingEol
                    classBlock = Factory.ClassBlock(classStmt,
                                                    Factory.List([inherits]),
                                                    [implements]:=Factory.List([implements]),
                                                    members:=Factory.List(members),
                                                    Factory.EndClassStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), ClassKeyWord).WithConvertedTriviaFrom(node.CloseBraceToken))
                End If
                Dim errorModifiers As New List(Of String)
                For Each t As SyntaxToken In node.Modifiers
                    Select Case t.Text
                        Case "unsafe"
                            errorModifiers.Add("unsafe")
                        Case "ref"
                            errorModifiers.Add("ref")
                    End Select
                Next

                ' These errors are handled elsewhere just ignore
                ReplaceOneStatementWithMarkedStatements(node, classBlock)
                If errorModifiers.Any AndAlso (Not Me.IsRewriterOn(RewriterOptions.RefStructAsStructure) OrElse HasRefOrFixedFields(node)) Then
                    classBlock = classBlock.WithPrependedLeadingTrivia(Factory.CommentTrivia($"' TODO TASK: VB has no direct equivalent to C# {String.Join(" or ", errorModifiers)} Structure"))
                End If
                classBlock = classBlock.WithPrependedLeadingTrivia(Factory.CommentTrivia($"' C# record: its Equals, GetHashCode, ToString and Clone are written out"))
                Return classBlock
            End Function

            Public Overrides Function VisitRefExpression(node As CSS.RefExpressionSyntax) As VB.VisualBasicSyntaxNode
                If TypeOf node.Parent Is CSS.ReturnStatementSyntax OrElse TypeOf node.Parent Is CSS.ArrowExpressionClauseSyntax Then
                    Dim handleMethod As CSS.MethodDeclarationSyntax = EnclosingRefHandleMethod(node)
                    Dim handleSymbol As IMethodSymbol = If(handleMethod Is Nothing, Nothing, TryCast(_semanticModel.GetDeclaredSymbol(handleMethod), IMethodSymbol))
                    If handleSymbol IsNot Nothing Then
                        Return Me.CreateRefHandle(node, handleSymbol.ReturnType, handleSymbol.ReturnsByRefReadonly).WithConvertedTriviaFrom(node)
                    End If
                End If
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                statementWithIssue.CheckCorrectnessLeadingTrivia(attemptToPortMade:=True, "ref expression")
                Return node.Expression.Accept(Me)
            End Function

            Public Overrides Function VisitRefType(node As CSS.RefTypeSyntax) As VB.VisualBasicSyntaxNode
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                statementWithIssue.CheckCorrectnessLeadingTrivia(attemptToPortMade:=True, "ref type")
                Return node.Type.Accept(Me)
            End Function

            ''' <summary>
            ''' __refvalue is an undocumented C# keyword with no Visual Basic form: it is flagged like __makeref and left as it was written.
            ''' </summary>
            Public Overrides Function VisitRefValueExpression(node As CSS.RefValueExpressionSyntax) As VB.VisualBasicSyntaxNode
                GetStatementWithIssues(node).AddMarker(FlagUnsupportedStatements(GetStatementWithIssues(node),
                                                                                 "RefValue Expressions",
                                                                                 commentOutOriginalStatements:=False),
                                                       StatementHandlingOption.PrependStatement,
                                                       allowDuplicates:=True)
                Return Factory.ParseExpression($"__refvalue({node.Expression.Accept(Me).ToFullString}, {node.Type.Accept(Me).ToFullString})").WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitRefTypeExpression(node As CSS.RefTypeExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                statementWithIssue.CheckCorrectnessLeadingTrivia(attemptToPortMade:=True, "ref type expression")
                Return node.Expression.Accept(Me)
            End Function

            Public Overrides Function VisitStackAllocArrayCreationExpression(node As CSS.StackAllocArrayCreationExpressionSyntax) As VB.VisualBasicSyntaxNode
                ' VB can't allocate on the stack, a heap array converts to a Span the same way
                Return Me.ConvertArrayCreation(node, DirectCast(node.Type, CSS.ArrayTypeSyntax), node.Initializer)
            End Function

            Public Overrides Function VisitSwitchExpression(node As CSS.SwitchExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim conditionSwitch As VBS.ExpressionSyntax = Me.TryConvertSwitchExpressionToConditions(node)
                If conditionSwitch IsNot Nothing Then
                    Return conditionSwitch
                End If
                Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                ' positional patterns combined with or/and, and var (a, b), have no Case form
                If node.Arms.Any(Function(a As CSS.SwitchExpressionArmSyntax) (TypeOf a.Pattern Is CSS.BinaryPatternSyntax AndAlso a.Pattern.DescendantNodes().Any(Function(d As Microsoft.CodeAnalysis.SyntaxNode) TypeOf d Is CSS.RecursivePatternSyntax OrElse TypeOf d Is CSS.ListPatternSyntax)) OrElse
                                                 (TypeOf a.Pattern Is CSS.VarPatternSyntax AndAlso TypeOf DirectCast(a.Pattern, CSS.VarPatternSyntax).Designation Is CSS.ParenthesizedVariableDesignationSyntax)) Then
                    statementWithIssue.AddMarker(FlagUnsupportedStatements(statementWithIssue, "positional patterns combined with or/and, or var (a, b), in a switch expression", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                    Return NothingExpression
                End If
                Dim governingExpression As VBS.ExpressionSyntax = CType(node.GoverningExpression.Accept(Me), VBS.ExpressionSyntax)
                ' type patterns can only be tested with TypeOf ... Is, which needs Select Case True
                Dim selectOnTrue As Boolean = node.Arms.Any(Function(a As CSS.SwitchExpressionArmSyntax) TypeOf a.Pattern Is CSS.DeclarationPatternSyntax) OrElse
                                              (Me.CompareIsText AndAlso Me.IsStringExpression(node.GoverningExpression)) OrElse Me.IsObjectExpression(node.GoverningExpression)
                Dim selectCaseStatement As VBS.SelectStatementSyntax
                If selectOnTrue Then
                    selectCaseStatement = Factory.SelectStatement(Factory.TrueLiteralExpression(TrueKeyword).WithLeadingTrivia(SpaceTrivia)).WithLeadingTrivia(governingExpression.GetLeadingTrivia)
                Else
                    selectCaseStatement = Factory.SelectStatement(governingExpression.WithLeadingTrivia(SpaceTrivia)).WithLeadingTrivia(governingExpression.GetLeadingTrivia)
                End If
                Dim resultNameToken As SyntaxToken = Factory.Identifier(Me.GetUniqueVariableNameInScope(node, "tempVar", _usedIdentifiers))
                Dim resultIdentifier As VBS.IdentifierNameSyntax = Factory.IdentifierName(resultNameToken)
                Dim typeInf As TypeInfo = _semanticModel.GetTypeInfo(node.Arms(0).Expression)
                Dim asClause As VBS.AsClauseSyntax = Nothing
                ' a number that the switch is converted to, like the ushort a ushort method returns, is what the result is kept as
                Dim switchInfo As TypeInfo = _semanticModel.GetTypeInfo(node)
                Dim switchTarget As ITypeSymbol = switchInfo.ConvertedType
                If switchInfo.Type IsNot Nothing AndAlso Not switchInfo.Type.IsErrorType AndAlso typeInf.Type IsNot Nothing AndAlso Not SymbolEqualityComparer.Default.Equals(switchInfo.Type, typeInf.Type) Then
                    ' the arms have different types, the switch has the one that they have in common
                    asClause = Factory.SimpleAsClause(switchInfo.Type.ConvertToType.WithLeadingTrivia(SpaceTrivia))
                ElseIf switchInfo.Type Is Nothing AndAlso switchTarget IsNot Nothing AndAlso Not switchTarget.IsErrorType AndAlso switchTarget.TypeKind <> TypeKind.Error AndAlso
                   (typeInf.Type Is Nothing OrElse Not SymbolEqualityComparer.Default.Equals(switchTarget, typeInf.Type)) AndAlso Not (switchTarget.SpecialType >= SpecialType.System_SByte AndAlso switchTarget.SpecialType <= SpecialType.System_UInt64) Then
                    asClause = Factory.SimpleAsClause(switchTarget.ConvertToType.WithLeadingTrivia(SpaceTrivia))
                ElseIf switchTarget IsNot Nothing AndAlso typeInf.Type IsNot Nothing AndAlso
                   switchTarget.SpecialType >= SpecialType.System_SByte AndAlso switchTarget.SpecialType <= SpecialType.System_UInt64 AndAlso
                   typeInf.Type.SpecialType >= SpecialType.System_SByte AndAlso typeInf.Type.SpecialType <= SpecialType.System_UInt64 Then
                    asClause = Factory.SimpleAsClause(switchTarget.ConvertToType.WithLeadingTrivia(SpaceTrivia))
                ElseIf typeInf.Type IsNot Nothing AndAlso Not typeInf.Type.IsErrorType Then
                    If TypeOf typeInf.Type Is INamedTypeSymbol AndAlso typeInf.Type.IsTupleType Then
                        asClause = Factory.SimpleAsClause(typeInf.Type.ToString.ConvertCsStringToName.WithLeadingTrivia(SpaceTrivia))
                    Else
                        asClause = Factory.SimpleAsClause(typeInf.Type.ConvertToType.WithLeadingTrivia(SpaceTrivia))
                    End If
                End If

                Dim blocks As New SyntaxList(Of VBS.CaseBlockSyntax)
                Dim caseClause As SeparatedSyntaxList(Of VBS.CaseClauseSyntax)
                Dim statements As SyntaxList(Of VBS.StatementSyntax)
                Dim whenClause As VBS.ExpressionSyntax
                Dim caseStatement As VBS.CaseStatementSyntax = Nothing
                For Each e As IndexClass(Of CSS.SwitchExpressionArmSyntax) In node.Arms.WithIndex
                    Dim arm As CSS.SwitchExpressionArmSyntax = e.Value
                    Dim equalsTokenWithTrivia As SyntaxToken = EqualsToken
                    Dim armConditional As CSS.ConditionalExpressionSyntax = TryCast(arm.Expression, CSS.ConditionalExpressionSyntax)
                    Dim vbNode As VB.VisualBasicSyntaxNode = Nothing
                    If armConditional IsNot Nothing AndAlso Me.IsRewriterOn(RewriterOptions.ThrowInSwitchArm) AndAlso
                       (armConditional.WhenTrue.IsKind(CS.SyntaxKind.ThrowExpression) <> armConditional.WhenFalse.IsKind(CS.SyntaxKind.ThrowExpression)) Then
                        ' c ? x : throw ..., the throw is for this arm only, so it stays in the arm
                        Dim throwsWhenTrue As Boolean = armConditional.WhenTrue.IsKind(CS.SyntaxKind.ThrowExpression)
                        Dim armValue As CSS.ExpressionSyntax = If(throwsWhenTrue, armConditional.WhenFalse, armConditional.WhenTrue)
                        Dim armThrow As CSS.ExpressionSyntax = If(throwsWhenTrue, armConditional.WhenTrue, armConditional.WhenFalse)
                        Dim armCondition As String = armConditional.Condition.Accept(Me).WithoutTrivia.NormalizeWhitespace().ToString
                        Dim valueText As String = armValue.Accept(Me).WithoutTrivia.NormalizeWhitespace().ToString
                        Dim throwText As String = armThrow.Accept(Me).WithoutTrivia.NormalizeWhitespace().ToString
                        If throwsWhenTrue Then
                            armCondition = $"Not ({armCondition})"
                        End If
                        statements = Factory.SingletonList(Factory.ParseExecutableStatement($"If {armCondition} Then{vbCrLf}{resultNameToken.ValueText} = {valueText}{vbCrLf}Else{vbCrLf}{throwText}{vbCrLf}End If{vbCrLf}").WithTrailingEol)
                    Else
                        vbNode = arm.Expression.Accept(Me)
                    End If
                    If vbNode Is Nothing Then
                    ElseIf vbNode.IsKind(VB.SyntaxKind.ThrowStatement) Then
                        statements = Factory.SingletonList(DirectCast(vbNode, VBS.StatementSyntax))
                    Else
                        Dim expr As VBS.ExpressionSyntax = CType(vbNode, VBS.ExpressionSyntax)
                        Dim savedLeadingTrivia As SyntaxTriviaList = expr.GetLeadingTrivia
                        expr = expr.WithLeadingTrivia(SpaceTrivia)
                        statements = Factory.SingletonList(Of VBS.StatementSyntax)(Factory.SimpleAssignmentStatement(resultIdentifier,
                                                                                                                     expr.WithTrailingEol
                                                                                                                    ).WithLeadingTrivia(savedLeadingTrivia))
                    End If
                    If TypeOf arm.Pattern Is CSS.ConstantPatternSyntax Then
                        Dim constantPatternExpression As VBS.ExpressionSyntax = CType(arm.Pattern.Accept(Me), VBS.ExpressionSyntax)
                        If selectOnTrue Then
                            Dim selectedCondition As VBS.ExpressionSyntax
                            If DirectCast(arm.Pattern, CSS.ConstantPatternSyntax).Expression.IsKind(CS.SyntaxKind.NullLiteralExpression) Then
                                selectedCondition = Factory.IsExpression(governingExpression.WithoutTrivia, NothingExpression)
                            ElseIf Me.IsStringExpression(node.GoverningExpression) OrElse Me.IsObjectExpression(node.GoverningExpression) Then
                                selectedCondition = Factory.ParseExpression(Me.ConstantPatternCondition(DirectCast(arm.Pattern, CSS.ConstantPatternSyntax).Expression, governingExpression.WithoutTrivia.ToString, constantPatternExpression.WithoutTrivia.ToString))
                            Else
                                selectedCondition = Factory.EqualsExpression(governingExpression.WithoutTrivia, constantPatternExpression.WithoutTrivia)
                            End If
                            caseStatement = Factory.CaseStatement(Factory.SimpleCaseClause(selectedCondition)).WithPrependedLeadingTrivia(constantPatternExpression.GetLeadingTrivia)
                        Else
                            Dim relationalCaseClause As VBS.RelationalCaseClauseSyntax = Factory.CaseEqualsClause(CType(arm.Pattern.Accept(Me), VBS.ExpressionSyntax).WithLeadingTrivia(SpaceTrivia))
                            caseStatement = Factory.CaseStatement(relationalCaseClause).WithPrependedLeadingTrivia(constantPatternExpression.GetLeadingTrivia)
                        End If
                    ElseIf TypeOf arm.Pattern Is CSS.DiscardPatternSyntax Then
                        If arm.WhenClause IsNot Nothing Then
                            whenClause = CType(e.Value.WhenClause.Accept(Me), VBS.ExpressionSyntax)
                            caseClause = Factory.SingletonSeparatedList(Of VBS.CaseClauseSyntax)(Factory.SimpleCaseClause(whenClause))
                        End If
                        caseStatement = Factory.CaseStatement(caseClause)
                    ElseIf TypeOf arm.Pattern Is CSS.RecursivePatternSyntax Then
                        statementWithIssue.AddMarker(FlagUnsupportedStatements(node, "Switch Expression with Recursive Pattern Syntax", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=True)
                        Return resultIdentifier
                    ElseIf TypeOf arm.Pattern Is CSS.DeclarationPatternSyntax Then
                        Dim pattern As CSS.DeclarationPatternSyntax = DirectCast(arm.Pattern, CSS.DeclarationPatternSyntax)
                        Dim variableType As VBS.TypeSyntax = DirectCast(pattern.Type.Accept(Me), VBS.TypeSyntax).WithLeadingTrivia(SpaceTrivia)
                        Dim tryCastExpr As VBS.TryCastExpressionSyntax = Factory.TryCastExpression(governingExpression, variableType.WithLeadingTrivia(SpaceTrivia))
                        If pattern.Designation.IsKind(CS.SyntaxKind.SingleVariableDesignation) Then
                            Dim designation As CSS.SingleVariableDesignationSyntax = CType(pattern.Designation, CSS.SingleVariableDesignationSyntax)
                            Dim identifierToken As SyntaxToken = Me.GenerateSafeVbToken(designation.Identifier, node)
                            Dim initializer As VBS.EqualsValueSyntax = Factory.EqualsValue(Factory.DirectCastExpression(governingExpression, variableType))
                            statements = statements.Insert(0, FactoryDimStatement(identifierToken,
                                                                                        Factory.SimpleAsClause(variableType),
                                                                                        initializer).WithConvertedLeadingTriviaFrom(arm).WithTrailingEol
                                                                                       )
                            Dim armExpression As VBS.ExpressionSyntax = CType(arm.Expression.Accept(Me), VBS.ExpressionSyntax)
                            Dim right As VBS.ExpressionSyntax = armExpression.AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False)
                            If right.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                equalsTokenWithTrivia = equalsTokenWithTrivia.WithTrailingTrivia(SpaceLineContinueEOL)
                            End If
                            statements = statements.Replace(statements.Last, Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement, resultIdentifier, equalsTokenWithTrivia, right).WithTrailingEol)
                            If e.Value.WhenClause IsNot Nothing Then
                                whenClause = CType(e.Value.WhenClause.Accept(Me), VBS.ExpressionSyntax)
                                caseClause = Factory.SingletonSeparatedList(Of VBS.CaseClauseSyntax)(Factory.SimpleCaseClause(whenClause))
                            Else
                                caseClause = New SeparatedSyntaxList(Of VBS.CaseClauseSyntax)
                            End If
                            caseClause = caseClause.Insert(0, Factory.SimpleCaseClause(Factory.TypeOfIsExpression(governingExpression.WithoutTrivia, variableType.WithLeadingTrivia(SpaceTrivia))))
                        ElseIf pattern.Designation.IsKind(CS.SyntaxKind.DiscardDesignation) Then
                            Dim armExpression As VBS.ExpressionSyntax = CType(arm.Expression.Accept(Me), VBS.ExpressionSyntax)
                            Dim right As VBS.ExpressionSyntax = armExpression.AdjustExpressionTrivia(adjustLeading:=True, directiveNotAllowed:=False)
                            If right.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                equalsTokenWithTrivia = equalsTokenWithTrivia.WithTrailingTrivia(SpaceLineContinueEOL)
                            End If
                            statements = statements.Insert(0, Factory.AssignmentStatement(VB.SyntaxKind.SimpleAssignmentStatement,
                                                                                                resultIdentifier,
                                                                                                equalsTokenWithTrivia,
                                                                                                right
                                                                                               ).WithTrailingEol)
                            caseClause = Factory.SingletonSeparatedList(Of VBS.CaseClauseSyntax)(Factory.SimpleCaseClause(Factory.TypeOfIsExpression(governingExpression.WithoutTrivia, variableType.WithLeadingTrivia(SpaceTrivia))))
                        Else
                            Throw UnexpectedValue(pattern.Designation, NameOf(pattern.Designation))
                        End If
                        caseStatement = Factory.CaseStatement(caseClause)
                    ElseIf TypeOf arm.Pattern Is CSS.VarPatternSyntax Then
                        Dim varPattern As CSS.VarPatternSyntax = DirectCast(arm.Pattern, CSS.VarPatternSyntax)
                        Dim identifier As SyntaxToken
                        If TypeOf varPattern.Designation Is CSS.SingleVariableDesignationSyntax Then
                            identifier = Me.GenerateSafeVbToken(id:=DirectCast(varPattern.Designation, CSS.SingleVariableDesignationSyntax).Identifier, node:=node)
                        ElseIf TypeOf varPattern.Designation Is CSS.ParenthesizedVariableDesignationSyntax Then
                            Dim sBuilder As New StringBuilder
                            CreateDesignationName(ProcessVariableDesignation(CType(varPattern.Designation, CSS.ParenthesizedVariableDesignationSyntax)), sBuilder)
                            identifier = Me.GenerateSafeVbToken(id:=CS.SyntaxFactory.Identifier(sBuilder.ToString), node:=node)
                        Else
                            _reportException?.Invoke(UnreachableException)
                        End If

                        statements = statements.Insert(0, FactoryDimStatement(identifier,
                                                                                    asClause:=Nothing,
                                                                                    initializer:=Factory.EqualsValue(governingExpression)
                                                                                   ).WithTrailingEol)
                        If Not e.IsLast Then
                            whenClause = CType(e.Value.WhenClause?.Accept(Me), VBS.ExpressionSyntax)
                            caseClause = Factory.SingletonSeparatedList(Of VBS.CaseClauseSyntax)(Factory.SimpleCaseClause(whenClause))
                            caseStatement = Factory.CaseStatement(caseClause)
                        End If
                    ElseIf TypeOf arm.Pattern Is CSS.BinaryPatternSyntax Then
                        caseClause = Factory.SingletonSeparatedList(Of VBS.CaseClauseSyntax)(Factory.SimpleCaseClause(CType(arm.Pattern.Accept(Me), VBS.ExpressionSyntax)))
                        caseStatement = Factory.CaseStatement(caseClause)
                    Else
                        ' a pattern in this switch expression has no VB form
                        Dim switchStatement As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                        switchStatement.AddMarker(FlagUnsupportedStatements(switchStatement, $"the pattern {arm.Pattern} in a switch expression", commentOutOriginalStatements:=True), StatementHandlingOption.ReplaceStatement, allowDuplicates:=False)
                        Return NothingExpression
                    End If
                    If Not e.IsLast Then
                        If caseStatement Is Nothing Then
                            Throw New Exception($"TypeOf arm.Pattern is {arm.Pattern.Kind}")
                        End If
                        blocks = blocks.Add(Factory.CaseBlock(caseStatement.WithTrailingEol, statements))
                    Else
                        blocks = blocks.Add(Factory.CaseElseBlock(Factory.CaseElseStatement(Factory.ElseCaseClause).WithConvertedLeadingTriviaFrom(arm).WithTrailingEol, statements))
                    End If
                Next
                Dim endSelectStmt As VBS.EndBlockStatementSyntax = Factory.EndBlockStatement(
                                                                    VB.SyntaxKind.EndSelectStatement,
                                                                    EndKeyword,
                                                                    SelectKeyword).
                                                                        WithConvertedTriviaFrom(node.CloseBraceToken)
                Dim stmt As VBS.SelectBlockSyntax = Factory.SelectBlock(selectCaseStatement,
                                                                        blocks,
                                                                        endSelectStmt
                                                                        )
                statementWithIssue.AddMarker(FactoryDimStatement(resultNameToken,
                                                                 asClause,
                                                                 initializer:=Nothing).WithTrailingEol,
                                             StatementHandlingOption.PrependStatement,
                                             allowDuplicates:=True)
                statementWithIssue.AddMarker(stmt, StatementHandlingOption.PrependStatement, allowDuplicates:=True)
                Return resultIdentifier
            End Function

            Public Overrides Function VisitVariableDeclaration(node As CSS.VariableDeclarationSyntax) As VB.VisualBasicSyntaxNode
                ' TODO Implement
                'Dim statementWithIssue As CS.CSharpSyntaxNode = GetStatementWithIssues(node)
                'Dim leadingTrivia As SyntaxTriviaList = statementWithIssue.CheckCorrectnessLeadingTrivia(attemptToPortMade:=True, "VB has no direct equivalent To C# var pattern expressions")
                Return MyBase.VisitVariableDeclaration(node)
            End Function

            Public Overrides Function VisitVariableDeclarator(node As CSS.VariableDeclaratorSyntax) As VB.VisualBasicSyntaxNode
                Dim identifier As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node)
                Dim argumentList As New List(Of VBS.ArgumentSyntax)
                If node.ArgumentList Is Nothing Then
                    Return Factory.ModifiedIdentifier(identifier).WithTrailingTrivia(SpaceTrivia)
                Else
                    For Each e As IndexClass(Of CSS.ArgumentSyntax) In node.ArgumentList.Arguments.WithIndex
                        Dim vbExpression As VBS.ExpressionSyntax = CType(e.Value.Expression.Accept(Me), VBS.ExpressionSyntax)
                        If TypeOf vbExpression Is VBS.LiteralExpressionSyntax Then
                            Dim literalExpression As VBS.LiteralExpressionSyntax = CType(vbExpression, VBS.LiteralExpressionSyntax)
                            argumentList.Add(Factory.SimpleArgument(Factory.LiteralExpression(VB.SyntaxKind.NumericLiteralExpression, Factory.Literal(CInt(literalExpression.Token.Value) - 1))).WithConvertedLeadingTriviaFrom(e.Value.Expression))
                        ElseIf TypeOf vbExpression Is VBS.IdentifierNameSyntax Then
                            Dim identName As VBS.IdentifierNameSyntax = CType(vbExpression, VBS.IdentifierNameSyntax)
                            argumentList.Add(Factory.SimpleArgument(Factory.BinaryExpression(VB.SyntaxKind.SubtractExpression, identName, MinusToken, OneExpression)).WithConvertedLeadingTriviaFrom(e.Value.Expression))
                        ElseIf TypeOf vbExpression Is VBS.BinaryExpressionSyntax Then
                            Dim binaryExpr As VBS.BinaryExpressionSyntax = CType(vbExpression, VBS.BinaryExpressionSyntax)
                            If vbExpression.IsKind(VB.SyntaxKind.AddExpression) Then
                                If binaryExpr.Right.IsKind(VB.SyntaxKind.NumericLiteralExpression) AndAlso CType(binaryExpr.Right, VBS.LiteralExpressionSyntax).Token.ValueText = "1" Then
                                    argumentList.Add(Factory.SimpleArgument(binaryExpr.Left.WithConvertedLeadingTriviaFrom(e.Value.Expression)))
                                    Continue For
                                End If
                            End If
                            argumentList.Add(Factory.SimpleArgument(Factory.BinaryExpression(VB.SyntaxKind.SubtractExpression, binaryExpr, MinusToken, OneExpression)).WithConvertedLeadingTriviaFrom(e.Value.Expression))
                        Else
                            Stop
                        End If
                    Next
                End If
                Return Factory.ModifiedIdentifier(identifier.WithTrailingTrivia(SpaceTrivia),
                                                  nullable:=Nothing,
                                                  Factory.ArgumentList(Factory.SeparatedList(argumentList)),
                                                  arrayRankSpecifiers:=Nothing)
            End Function

            Public Overrides Function VisitWhenClause(node As CSS.WhenClauseSyntax) As VB.VisualBasicSyntaxNode
                Return node.Condition.Accept(Me)
            End Function

            Public Overrides Function VisitWithExpression(node As CSS.WithExpressionSyntax) As VB.VisualBasicSyntaxNode
                Dim attributeLists As New SyntaxList(Of VBS.AttributeListSyntax)
                Dim modifiers As New SyntaxTokenList
                Dim statements As New SyntaxList(Of VBS.StatementSyntax)
                Dim variableITypeSymbol As (_Error As Boolean, _ITypeSymbol As ITypeSymbol) = node.Expression.DetermineType(_semanticModel)
                Dim recordType As VBS.TypeSyntax
                Dim asClause As VBS.SimpleAsClauseSyntax = Nothing
                If Not variableITypeSymbol._Error Then
                    recordType = variableITypeSymbol._ITypeSymbol.ConvertToType
                    If TypeOf recordType Is VBS.QualifiedNameSyntax Then
                        asClause = Factory.SimpleAsClause(CType(recordType, VBS.QualifiedNameSyntax).Right)
                    Else
                        asClause = Factory.SimpleAsClause(recordType)
                    End If
                End If
                Dim identifier As VBS.ModifiedIdentifierSyntax = Factory.ModifiedIdentifier("_p1")
                Dim parameter As VBS.ParameterSyntax = Factory.Parameter(attributeLists, modifiers, identifier, asClause, Nothing)
                Dim parameters As SeparatedSyntaxList(Of VBS.ParameterSyntax)
                parameters = parameters.Add(parameter)
                Dim parameterList As VBS.ParameterListSyntax = Factory.ParameterList(parameters)
                Dim subOrFunctionHeader As VBS.LambdaHeaderSyntax = Factory.FunctionLambdaHeader(attributeLists, modifiers, parameterList, asClause)

                Dim p1Identifier As VBS.SimpleNameSyntax = Factory.IdentifierName("_p1")
                Dim tempIdToken As SyntaxToken = Factory.Identifier("temp")
                Dim expr As VBS.ExpressionSyntax = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, p1Identifier, DotToken, CloneIdentifier)
                If Not variableITypeSymbol._Error AndAlso variableITypeSymbol._ITypeSymbol.IsValueType Then
                    ' a struct is copied by assignment
                    expr = p1Identifier
                End If
                Dim initializer As VBS.EqualsValueSyntax = Factory.EqualsValue(expr)
                statements = statements.Add(FactoryDimStatement(tempIdToken, asClause, initializer))
                Dim withBlock As New SyntaxList(Of VBS.StatementSyntax)
                For Each expression As CSS.ExpressionSyntax In node.Initializer.Expressions
                    If TypeOf expression Is CSS.AssignmentExpressionSyntax Then
                        Dim assignmentExpression As CSS.AssignmentExpressionSyntax = CType(expression, CSS.AssignmentExpressionSyntax)
                        ' The left side names a member of the record, not a local, so don't let scope rename it
                        Dim leftName As CSS.IdentifierNameSyntax = TryCast(assignmentExpression.Left, CSS.IdentifierNameSyntax)
                        Dim vbExpression As VB.VisualBasicSyntaxNode = If(leftName IsNot Nothing, Factory.IdentifierName(Factory.Identifier(leftName.Identifier.ValueText)), assignmentExpression.Left.Accept(Me))
                        Dim left As VBS.MemberAccessExpressionSyntax
                        If TypeOf vbExpression Is VBS.MemberAccessExpressionSyntax Then
                            left = CType(vbExpression, VBS.MemberAccessExpressionSyntax)
                        ElseIf TypeOf vbExpression Is VBS.NameSyntax Then
                            Dim name As VBS.SimpleNameSyntax = CType(vbExpression, VBS.SimpleNameSyntax)
                            left = Factory.MemberAccessExpression(VB.SyntaxKind.SimpleMemberAccessExpression, DotToken, name)
                        Else
                            Throw UnreachableException
                        End If
                        Dim right As VBS.ExpressionSyntax = CType(assignmentExpression.Right.Accept(Me), VBS.ExpressionSyntax)
                        withBlock = withBlock.Add(Factory.SimpleAssignmentStatement(left, right))
                    Else
                        withBlock = withBlock.Add(Factory.ExpressionStatement(CType(expression.Accept(Me), VBS.ExpressionSyntax)))
                    End If
                Next

                Dim withStatement As VBS.WithStatementSyntax = Factory.WithStatement(Factory.IdentifierName(tempIdToken))
                statements = statements.Add(Factory.WithBlock(withStatement, withBlock))
                statements = statements.Add(Factory.ReturnStatement(Factory.IdentifierName(tempIdToken)))

                Dim endSubOrFunctionStatement As VBS.EndBlockStatementSyntax = Factory.EndFunctionStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), FunctionKeyword).WithConvertedTriviaFrom(node)

                Dim lambda As VBS.MultiLineLambdaExpressionSyntax = Factory.MultiLineFunctionLambdaExpression(subOrFunctionHeader, statements, endSubOrFunctionStatement)
                Dim lambdaArgument As SeparatedSyntaxList(Of VBS.ArgumentSyntax)
                lambdaArgument = lambdaArgument.Add(Factory.SimpleArgument(CType(node.Expression.Accept(Me), VBS.ExpressionSyntax)))
                Return Factory.InvocationExpression(lambda, Factory.ArgumentList(lambdaArgument))
            End Function

        End Class

    End Class

End Namespace
