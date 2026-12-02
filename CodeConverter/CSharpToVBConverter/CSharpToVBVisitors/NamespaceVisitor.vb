' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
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

            Private Const DiscardHelperCode As String = "
Private Shared WriteOnly Property __ As Object
    Set
    End Set
End Property
"

            Friend Const AsyncStreamHelperName As String = "__AsyncStream"

            ''' <summary>
            ''' An async iterator with a parameter marked EnumeratorCancellation gets the token its enumerator is given, that is only known once the enumeration starts
            ''' </summary>
            Private Const AsyncStreamHelperCode As String = "Private NotInheritable Class __AsyncStream(Of T)
Implements System.Collections.Generic.IAsyncEnumerable(Of T)
Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))
Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
_start = start
End Sub
Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
Return _start(cancellationToken)
End Function
End Class

Private NotInheritable Class __AsyncStreamEnumerator(Of T)
Implements System.Collections.Generic.IAsyncEnumerator(Of T)
Private NotInheritable Class StopException
Inherits Exception
End Class
Private _body As Func(Of Task)
Private _bodyTask As Task
Private _current As T
Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)
Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)
Private _done As Boolean
Private Disposing As Boolean
Public Sub Start(body As Func(Of Task))
_body = body
End Sub
Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
Get
Return _current
End Get
End Property
Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
Return New ValueTask(Of Boolean)(MoveNextCore())
End Function
Private Async Function MoveNextCore() As Task(Of Boolean)
If _done Then
Return False
End If
Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
_signal = signal
If _bodyTask Is Nothing Then
_bodyTask = Run()
Else
Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
_resume = Nothing
waiting.SetResult(True)
End If
Return Await signal.Task
End Function
Private Async Function Run() As Task
Try
Await _body()
Catch ex As StopException
Catch ex As Exception When Not Disposing
_done = True
_signal.SetException(ex)
Return
End Try
_done = True
_signal.TrySetResult(False)
End Function
Public Async Function YieldAsync(value As T) As Task
_current = value
Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
_resume = waiting
_signal.SetResult(True)
Await waiting.Task
If Disposing Then
Throw New StopException()
End If
End Function
Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
Return New ValueTask(DisposeCore())
End Function
Private Async Function DisposeCore() As Task
If _done Then
Return
End If
If _bodyTask Is Nothing Then
_done = True
Return
End If
Disposing = True
Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
_resume = Nothing
If waiting IsNot Nothing Then
waiting.SetResult(True)
End If
Await _bodyTask
_done = True
End Function
End Class
"

            ''' <summary>
            ''' The classes an async iterator needs, for a place that has no type of its own to hold them.
            ''' </summary>
            Friend Shared Function AsyncStreamHelperClasses(accessibility As String) As List(Of VBS.StatementSyntax)
                Return Factory.ParseSyntaxTree(AsyncStreamHelperCode.Replace("Private NotInheritable Class", accessibility & " NotInheritable Class", StringComparison.Ordinal)).GetRoot().ChildNodes().OfType(Of VBS.StatementSyntax)().ToList()
            End Function

            Private Const InlineAssignHelperCode As String = "<Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate inline assignment in VB!"")>
Private Shared Function __InlineAssignHelper(Of T)(ByRef target As T, value As T) As T
target = value
Return value
End Function
"

            Private Const InlineCompoundHelperCode As String = "<Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
target = update(target, operand)
Return target
End Function
"

            Private Const InlinePostfixHelperCode As String = "<Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline increment in VB!"")>
Private Shared Function __InlinePostfixHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
Dim previous As T = target
target = update(previous, operand)
Return previous
End Function
"

            Private Const InlineNullableHelperCode As String = "<Obsolete(""Please refactor code that uses this function, it is a simple work-around to compute with Nullable operands once in VB!"")>
Private Shared Function __InlineNullableHelper(Of T As Structure, U As Structure, R As Structure)(left As T?, right As U?, compute As Func(Of T, U, R)) As R?
If left.HasValue AndAlso right.HasValue Then
Return compute(left.Value, right.Value)
End If
Return Nothing
End Function
"

            Private Shared Function FilterLeadingTrivia(initialTriviaList As SyntaxTriviaList, ByRef movedLeadingTrivia As SyntaxTriviaList) As SyntaxTriviaList
                If Not initialTriviaList.ContainsDirectiveTrivia Then
                    Return initialTriviaList
                End If
                Dim replacementLeadingTrivia As SyntaxTriviaList
                Dim foundSpace As Boolean = False
                Dim useReplacementLeadingTrivia As Boolean = True
                For Each e As IndexClass(Of SyntaxTrivia) In initialTriviaList.WithIndex
                    Dim trivia As SyntaxTrivia = e.Value
                    Dim nextTrivia As SyntaxTrivia = initialTriviaList.GetForwardTriviaOrDefault(e.Index, lookaheadCount:=1)
                    Select Case trivia.RawKind
                        Case VB.SyntaxKind.WhitespaceTrivia
                            If nextTrivia.IsKind(VB.SyntaxKind.None) OrElse nextTrivia.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                Continue For
                            End If
                            If useReplacementLeadingTrivia Then
                                replacementLeadingTrivia = replacementLeadingTrivia.Add(trivia)
                            Else
                                movedLeadingTrivia = movedLeadingTrivia.Add(trivia)
                            End If
                            foundSpace = True
                        Case VB.SyntaxKind.EndOfLineTrivia
                            foundSpace = False
                        Case VB.SyntaxKind.IfDirectiveTrivia, VB.SyntaxKind.ElseIfDirectiveTrivia, VB.SyntaxKind.ElseDirectiveTrivia, VB.SyntaxKind.EndIfDirectiveTrivia, VB.SyntaxKind.DisabledTextTrivia
                            If e.IsFirst Then
                                movedLeadingTrivia = movedLeadingTrivia.Add(VbEolTrivia)
                            End If
                            movedLeadingTrivia = movedLeadingTrivia.Add(trivia)
                            If nextTrivia.IsKind(VB.SyntaxKind.WhitespaceTrivia) Then
                                movedLeadingTrivia = movedLeadingTrivia.Add(VbEolTrivia)
                                movedLeadingTrivia = movedLeadingTrivia.Add(nextTrivia)
                                e.MoveNext()
                            End If
                            useReplacementLeadingTrivia = False
                        Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                            If useReplacementLeadingTrivia Then
                                If Not foundSpace Then
                                    replacementLeadingTrivia = replacementLeadingTrivia.Add(SpaceTrivia)
                                End If
                                replacementLeadingTrivia = replacementLeadingTrivia.AddRange(LineContinueSpace)
                                replacementLeadingTrivia = replacementLeadingTrivia.Add(trivia)
                            Else
                                If Not foundSpace Then
                                    movedLeadingTrivia = movedLeadingTrivia.Add(SpaceTrivia)
                                End If
                                movedLeadingTrivia = movedLeadingTrivia.AddRange(LineContinueSpace)
                                movedLeadingTrivia = movedLeadingTrivia.Add(trivia)
                            End If
                        Case VB.SyntaxKind.LineContinuationTrivia
                            If Not foundSpace Then
                                replacementLeadingTrivia = replacementLeadingTrivia.Add(SpaceTrivia)
                            End If
                            replacementLeadingTrivia = replacementLeadingTrivia.Add(trivia)
                            foundSpace = False
                        Case Else
                            Stop
                    End Select
                Next

                Return replacementLeadingTrivia
            End Function

            Private Shared Function FilterTrailingTrivia(initialTriviaList As SyntaxTriviaList, ByRef newTrailingTrivia As SyntaxTriviaList) As SyntaxTriviaList
                If Not initialTriviaList.ContainsDirectiveTrivia Then
                    Return initialTriviaList
                End If
                Dim replacementTrailingTrivia As SyntaxTriviaList
                Dim useReplacementTrailingTrivia As Boolean = False
                Dim foundSpace As Boolean = False
                Dim foundLineContinuation As Boolean = False
                For Each e As IndexClass(Of SyntaxTrivia) In initialTriviaList.WithIndex
                    Dim trivia As SyntaxTrivia = e.Value
                    Dim nextTrivia As SyntaxTrivia = initialTriviaList.GetForwardTriviaOrDefault(e.Index, lookaheadCount:=1)
                    Select Case trivia.RawKind
                        Case VB.SyntaxKind.WhitespaceTrivia
                            If nextTrivia.IsKind(VB.SyntaxKind.None) OrElse nextTrivia.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                                Continue For
                            End If
                            If useReplacementTrailingTrivia Then
                                replacementTrailingTrivia = replacementTrailingTrivia.Add(SpaceTrivia)
                            Else
                                newTrailingTrivia = newTrailingTrivia.Add(SpaceTrivia)
                            End If
                            foundSpace = True
                        Case VB.SyntaxKind.EndOfLineTrivia
                            If useReplacementTrailingTrivia Then
                                replacementTrailingTrivia = replacementTrailingTrivia.Add(trivia)
                            Else
                                newTrailingTrivia = newTrailingTrivia.Add(trivia)
                            End If
                            foundSpace = False
                        Case VB.SyntaxKind.IfDirectiveTrivia, VB.SyntaxKind.ElseIfDirectiveTrivia, VB.SyntaxKind.ElseDirectiveTrivia, VB.SyntaxKind.EndIfDirectiveTrivia, VB.SyntaxKind.DisabledTextTrivia
                            If e.IsFirst Then
                                newTrailingTrivia = newTrailingTrivia.Add(VbEolTrivia)
                            End If
                            newTrailingTrivia = newTrailingTrivia.Add(trivia)

                            If nextTrivia.IsKind(VB.SyntaxKind.WhitespaceTrivia) Then
                                newTrailingTrivia = newTrailingTrivia.Add(VbEolTrivia)
                                newTrailingTrivia = newTrailingTrivia.Add(nextTrivia)
                                e.MoveNext()
                            End If
                            useReplacementTrailingTrivia = True
                        Case VB.SyntaxKind.CommentTrivia, VB.SyntaxKind.DocumentationCommentTrivia
                            If useReplacementTrailingTrivia Then
                                If Not foundSpace Then
                                    replacementTrailingTrivia = replacementTrailingTrivia.Add(SpaceTrivia)
                                End If
                                replacementTrailingTrivia = replacementTrailingTrivia.AddRange(LineContinueSpace)
                                replacementTrailingTrivia = replacementTrailingTrivia.Add(trivia)
                            Else
                                If Not foundSpace Then
                                    newTrailingTrivia = newTrailingTrivia.Add(SpaceTrivia)
                                End If
                                If Not foundLineContinuation Then
                                    newTrailingTrivia = newTrailingTrivia.AddRange(LineContinueSpace)
                                End If
                                newTrailingTrivia = newTrailingTrivia.Add(trivia)
                                foundLineContinuation = False
                            End If
                        Case VB.SyntaxKind.LineContinuationTrivia
                            replacementTrailingTrivia = replacementTrailingTrivia.Add(trivia)
                            foundLineContinuation = True
                            foundSpace = False
                        Case Else
                            Throw UnreachableException
                    End Select
                Next

                Return replacementTrailingTrivia
            End Function

            ''' <summary>
            ''' True for an interface member that has an implementation (a default interface member).
            ''' </summary>
            Private Shared Function HasInterfaceMemberBody(member As CSS.MemberDeclarationSyntax) As Boolean
                Select Case True
                    Case TypeOf member Is CSS.MethodDeclarationSyntax
                        Dim method As CSS.MethodDeclarationSyntax = DirectCast(member, CSS.MethodDeclarationSyntax)
                        Return method.Body IsNot Nothing OrElse method.ExpressionBody IsNot Nothing
                    Case TypeOf member Is CSS.BasePropertyDeclarationSyntax
                        Dim baseProperty As CSS.BasePropertyDeclarationSyntax = DirectCast(member, CSS.BasePropertyDeclarationSyntax)
                        If TypeOf baseProperty Is CSS.PropertyDeclarationSyntax AndAlso DirectCast(baseProperty, CSS.PropertyDeclarationSyntax).ExpressionBody IsNot Nothing Then Return True
                        If TypeOf baseProperty Is CSS.IndexerDeclarationSyntax AndAlso DirectCast(baseProperty, CSS.IndexerDeclarationSyntax).ExpressionBody IsNot Nothing Then Return True
                        Return baseProperty.AccessorList IsNot Nothing AndAlso baseProperty.AccessorList.Accessors.Any(Function(a As CSS.AccessorDeclarationSyntax) a.Body IsNot Nothing OrElse a.ExpressionBody IsNot Nothing)
                End Select
                Return False
            End Function

            ''' <summary>
            ''' A default interface member that can be part of the VB interface: a public instance method or property
            ''' </summary>
            Private Shared Function IsDefaultMemberEligible(member As CSS.MemberDeclarationSyntax) As Boolean
                Dim modifiers As SyntaxTokenList = If(TryCast(member, CSS.BaseMethodDeclarationSyntax)?.Modifiers, TryCast(member, CSS.BasePropertyDeclarationSyntax)?.Modifiers).GetValueOrDefault
                Return Not modifiers.Any(Function(t As SyntaxToken) t.IsKind(CS.SyntaxKind.StaticKeyword, CS.SyntaxKind.PrivateKeyword, CS.SyntaxKind.ProtectedKeyword, CS.SyntaxKind.InternalKeyword)) AndAlso
                    (TypeOf member Is CSS.MethodDeclarationSyntax OrElse TypeOf member Is CSS.PropertyDeclarationSyntax)
            End Function

            ''' <summary>
            ''' VB interfaces can't contain implementations, so a default interface member is declared without its body
            ''' (the classes that don't implement it get a copy of the body, see GetDefaultInterfaceMemberImplementations)
            ''' </summary>
            Private Function ConvertDefaultInterfaceMember(member As CSS.MemberDeclarationSyntax) As VBS.StatementSyntax
                If IsDefaultMemberEligible(member) Then
                    Dim converted As VBS.StatementSyntax = TryCast(member.Accept(Me), VBS.StatementSyntax)
                    Dim methodBlock As VBS.MethodBlockSyntax = TryCast(converted, VBS.MethodBlockSyntax)
                    If methodBlock IsNot Nothing Then
                        Return methodBlock.SubOrFunctionStatement.WithTrailingEol
                    End If
                    Dim propertyBlock As VBS.PropertyBlockSyntax = TryCast(converted, VBS.PropertyBlockSyntax)
                    If propertyBlock IsNot Nothing Then
                        Return propertyBlock.PropertyStatement.WithTrailingEol
                    End If
                End If
                Return FlagUnsupportedStatements(member, "default interface members", commentOutOriginalStatements:=True)
            End Function

            Private Shared Function WithImplementation(modifiers As SyntaxTokenList) As SyntaxTokenList
                Dim kept As IEnumerable(Of SyntaxToken) = modifiers.Where(Function(t As SyntaxToken) Not t.IsKind(VB.SyntaxKind.PublicKeyword, VB.SyntaxKind.PrivateKeyword, VB.SyntaxKind.ProtectedKeyword, VB.SyntaxKind.FriendKeyword))
                Return Factory.TokenList(New SyntaxToken() {Factory.Token(VB.SyntaxKind.PublicKeyword).WithTrailingTrivia(SpaceTrivia)}.Concat(kept))
            End Function

            ''' <summary>
            ''' A class gets what the interface does by default for every member it doesn't implement itself:
            ''' the body of the default interface member is copied into the class as an implementation of the member
            ''' </summary>
            Private Function GetDefaultInterfaceMemberImplementations(node As CSS.TypeDeclarationSyntax) As List(Of VBS.StatementSyntax)
                Dim result As New List(Of VBS.StatementSyntax)
                Dim typeSymbol As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol)
                If typeSymbol Is Nothing Then
                    Return result
                End If
                For Each interfaceType As INamedTypeSymbol In typeSymbol.AllInterfaces
                    If interfaceType.IsGenericType OrElse (typeSymbol.BaseType IsNot Nothing AndAlso typeSymbol.BaseType.AllInterfaces.Contains(interfaceType, SymbolEqualityComparer.Default)) Then
                        Continue For
                    End If
                    For Each interfaceMember As ISymbol In interfaceType.GetMembers()
                        If interfaceMember.IsStatic OrElse interfaceMember.IsAbstract OrElse interfaceMember.DeclaredAccessibility <> Accessibility.Public Then
                            Continue For
                        End If
                        Dim interfaceMethod As IMethodSymbol = TryCast(interfaceMember, IMethodSymbol)
                        If Not (TypeOf interfaceMember Is IPropertySymbol OrElse (interfaceMethod IsNot Nothing AndAlso interfaceMethod.MethodKind = MethodKind.Ordinary)) Then
                            Continue For
                        End If
                        Dim implementation As ISymbol = typeSymbol.FindImplementationForInterfaceMember(interfaceMember)
                        If implementation IsNot Nothing AndAlso implementation.ContainingType.TypeKind <> TypeKind.Interface Then
                            Continue For
                        End If
                        Dim declaration As CSS.MemberDeclarationSyntax = interfaceMember.DeclaringSyntaxReferences.Select(Function(r As SyntaxReference) r.GetSyntax()).OfType(Of CSS.MemberDeclarationSyntax).FirstOrDefault(Function(d As CSS.MemberDeclarationSyntax) d.SyntaxTree Is node.SyntaxTree)
                        If declaration Is Nothing OrElse Not HasInterfaceMemberBody(declaration) OrElse Not IsDefaultMemberEligible(declaration) Then
                            Continue For
                        End If
                        Dim converted As VBS.StatementSyntax = TryCast(declaration.Accept(Me), VBS.StatementSyntax)
                        Dim methodBlock As VBS.MethodBlockSyntax = TryCast(converted, VBS.MethodBlockSyntax)
                        Dim propertyBlock As VBS.PropertyBlockSyntax = TryCast(converted, VBS.PropertyBlockSyntax)
                        If methodBlock IsNot Nothing Then
                            Dim statement As VBS.MethodStatementSyntax = methodBlock.SubOrFunctionStatement
                            statement = statement.WithoutTrailingTrivia.WithModifiers(WithImplementation(statement.Modifiers)).WithImplementsClause(CreateImplementsClauseSyntax({interfaceMember}, statement.Identifier).WithLeadingTrivia(SpaceTrivia))
                            result.Add(methodBlock.WithSubOrFunctionStatement(statement.WithTrailingEol).WithTrailingEol.WithPrependedLeadingTrivia(VbEolTrivia))
                        ElseIf propertyBlock IsNot Nothing Then
                            Dim statement As VBS.PropertyStatementSyntax = propertyBlock.PropertyStatement
                            statement = statement.WithoutTrailingTrivia.WithModifiers(WithImplementation(statement.Modifiers)).WithImplementsClause(CreateImplementsClauseSyntax({interfaceMember}, statement.Identifier).WithLeadingTrivia(SpaceTrivia))
                            result.Add(propertyBlock.WithPropertyStatement(statement.WithTrailingEol).WithTrailingEol.WithPrependedLeadingTrivia(VbEolTrivia))
                        End If
                    Next
                Next
                Return result
            End Function

            Private Shared Function RemovePrivateModifier(stmt As VBS.EventStatementSyntax) As VBS.StatementSyntax
                Dim returnTokenList As New SyntaxTokenList
                If stmt.Modifiers.Any Then
                    For Each token As SyntaxToken In stmt.Modifiers
                        If token.IsKind(VB.SyntaxKind.PrivateKeyword) Then
                            stmt=stmt.WithLeadingTrivia(token.LeadingTrivia)
                            Continue For
                        End If
                        returnTokenList = returnTokenList.Add(token)
                    Next
                End If
                Return stmt.WithModifiers(returnTokenList)
            End Function

            Private Shared Function TrimStart(name As VBS.NameSyntax, trimString As String) As String
                Dim input As String = name.ToString
                If Not input.StartsWith(trimString, StringComparison.OrdinalIgnoreCase) Then
                    Return input
                End If
                Return input.Substring(trimString.Length)
            End Function

            ''' <summary>
            ''' struct S : A, B
            ''' #if X
            '''     , C
            ''' #endif
            ''' is an Implements statement for A and B, and another for C that is inside #If X ... #End If.
            ''' False when the base list has no such group (or one that is not that simple).
            ''' </summary>
            Private Function TryConvertStructBaseListWithDirectives(baseType As CSS.BaseTypeDeclarationSyntax, [implements] As List(Of VBS.ImplementsStatementSyntax)) As Boolean
                Dim baseTypes As SeparatedSyntaxList(Of CSS.BaseTypeSyntax) = If(baseType.BaseList Is Nothing, Nothing, baseType.BaseList.Types)
                If baseType.BaseList Is Nothing OrElse baseTypes.Count < 2 Then
                    Return False
                End If
                Dim separators As List(Of SyntaxToken) = baseTypes.GetSeparators.ToList
                Dim isIf As Func(Of SyntaxTrivia, Boolean) = Function(t As SyntaxTrivia) t.IsKind(CS.SyntaxKind.IfDirectiveTrivia)
                Dim isEndIf As Func(Of SyntaxTrivia, Boolean) = Function(t As SyntaxTrivia) t.IsKind(CS.SyntaxKind.EndIfDirectiveTrivia)
                If Not separators.Any(Function(t As SyntaxToken) t.LeadingTrivia.Any(isIf)) OrElse
                   separators.Any(Function(t As SyntaxToken) t.LeadingTrivia.Any(isIf) AndAlso t.LeadingTrivia.Any(isEndIf)) Then
                    Return False
                End If
                Dim segmentTypes As New List(Of VBS.TypeSyntax)
                Dim segmentLeading As New SyntaxTriviaList
                Dim statements As New List(Of VBS.ImplementsStatementSyntax)
                Dim finishSegment As Action(Of SyntaxTriviaList) = Sub(trailing As SyntaxTriviaList)
                                                                       If segmentTypes.Count > 0 Then
                                                                           statements.Add(Factory.ImplementsStatement(segmentTypes.ToArray()).WithLeadingTrivia(segmentLeading).WithTrailingTrivia(Factory.TriviaList(VbEolTrivia).AddRange(trailing)))
                                                                       End If
                                                                       segmentTypes.Clear()
                                                                       segmentLeading = New SyntaxTriviaList
                                                                   End Sub
                For index As Integer = 0 To baseTypes.Count - 1
                    If index > 0 Then
                        Dim separatorTrivia As SyntaxTriviaList = separators(index - 1).LeadingTrivia
                        If separatorTrivia.Any(isIf) Then
                            finishSegment(New SyntaxTriviaList)
                            segmentLeading = separatorTrivia.ConvertTriviaListKeepingDirectives()
                        ElseIf separatorTrivia.Any(isEndIf) Then
                            finishSegment(separatorTrivia.ConvertTriviaListKeepingDirectives())
                        End If
                    End If
                    segmentTypes.Add(DirectCast(baseTypes(index).Type.Accept(Me), VBS.TypeSyntax).WithoutTrivia)
                Next
                finishSegment(New SyntaxTriviaList)
                [implements].AddRange(statements)
                Return statements.Count > 0
            End Function

            Private Sub ConvertBaseList(baseType As CSS.BaseTypeDeclarationSyntax, [inherits] As List(Of VBS.InheritsStatementSyntax), [implements] As List(Of VBS.ImplementsStatementSyntax), ByRef movedFinalTrivia As SyntaxTriviaList, ByRef Optional implementedMembers As ImmutableArray(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol))) = Nothing)
                Dim typeSyntaxArray As VBS.TypeSyntax()
                Dim startImplementsIndex As Integer
                Select Case baseType.Kind()
                    Case CS.SyntaxKind.ClassDeclaration
                        Dim classOrInterface As CSS.TypeSyntax = baseType.BaseList?.Types.FirstOrDefault()?.Type
                        If classOrInterface Is Nothing Then
                            Exit Sub
                        End If
                        Dim classOrInterfaceSymbol As ISymbol = _semanticModel.GetSymbolInfo(classOrInterface).Symbol
                        Dim typesHaveComments As Boolean = False
                        ' a first base type that can not be resolved (its package is not referenced) and is named like an interface, IName, is one
                        Dim unresolvedName As String = If(TypeOf classOrInterface Is CSS.GenericNameSyntax OrElse TypeOf classOrInterface Is CSS.IdentifierNameSyntax, DirectCast(classOrInterface, CSS.SimpleNameSyntax).Identifier.ValueText, Nothing)
                        Dim isUnresolvedInterface As Boolean = (classOrInterfaceSymbol Is Nothing OrElse TypeOf classOrInterfaceSymbol Is IErrorTypeSymbol) AndAlso Not baseType.BaseList.ContainsDirectives AndAlso Not baseType.OpenBraceToken.LeadingTrivia.Any(Function(t As SyntaxTrivia) t.IsDirective) AndAlso unresolvedName IsNot Nothing AndAlso unresolvedName.Length > 1 AndAlso unresolvedName(0) = "I"c AndAlso Char.IsUpper(unresolvedName(1))
                        If classOrInterfaceSymbol?.IsInterfaceType() OrElse isUnresolvedInterface Then
                            Dim typeSyntaxList As New List(Of VBS.TypeSyntax)

                            FilterLeadingTrivia(baseType.BaseList.ColonToken.LeadingTrivia.ConvertTriviaList(), movedFinalTrivia)
                            For Each e As IndexClass(Of CSS.BaseTypeSyntax) In baseType.BaseList?.Types.WithIndex
                                Dim item1 As VBS.TypeSyntax = DirectCast(e.Value.Type.Accept(Me), VBS.TypeSyntax)
                                item1 = item1.WithLeadingTrivia(FilterLeadingTrivia(item1.GetLeadingTrivia, movedFinalTrivia))
                                item1 = item1.WithTrailingTrivia(FilterTrailingTrivia(item1.GetTrailingTrivia, movedFinalTrivia))
                                If item1.ContainsCommentOrDirectiveTrivia Then
                                    typesHaveComments = True
                                End If
                                If e.IsLast Then
                                    item1 = item1.WithTrailingEol
                                End If
                                typeSyntaxList.Add(item1)
                            Next
                            typeSyntaxArray = typeSyntaxList.ToArray
                            startImplementsIndex = 0
                        Else
                            Dim typeNode As VB.VisualBasicSyntaxNode = classOrInterface.Accept(Me)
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
                            startImplementsIndex = 1
                            Dim typeSyntaxList As New List(Of VBS.TypeSyntax)
                            Dim separatorList As List(Of SyntaxToken) = baseType.BaseList.Types.GetSeparators.ToList
                            For Each e As IndexClass(Of CSS.BaseTypeSyntax) In baseType.BaseList.Types.WithIndex
                                If e.Index < separatorList.Count Then
                                    FilterLeadingTrivia(separatorList(e.Index).LeadingTrivia.ConvertTriviaList(), movedFinalTrivia)
                                End If
                                If e.IsFirst Then
                                    Continue For
                                End If
                                typeSyntaxList.Add(DirectCast(e.Value.Type.Accept(Me).WithTrailingTrivia(SpaceTrivia), VBS.TypeSyntax))
                            Next
                            typeSyntaxArray = typeSyntaxList.ToArray()
                        End If
                        If typeSyntaxArray.Any Then
                            Dim implKeyword As SyntaxToken = ImplementsKeyword
                            If typesHaveComments Then
                                implKeyword = implKeyword.WithTrailingTrivia(SpaceLineContinueEOL)
                            End If
                            [implements].Add(Factory.ImplementsStatement(implKeyword, Factory.SeparatedList(typeSyntaxArray)))
                            Dim implementsClauses As IEnumerable(Of CSS.TypeSyntax) = baseType.BaseList?.Types.Skip(startImplementsIndex).Select(Function(t As CSS.BaseTypeSyntax) t.Type)
                            For Each implementsClause As CSS.TypeSyntax In implementsClauses
                                Dim classOrStructDecl As SyntaxNode = Nothing
                                Dim classOrStructType As INamedTypeSymbol = Nothing
                                Dim interfaceTypes As IEnumerable(Of INamedTypeSymbol) = Nothing

                                If implementsClause.TryInitializeState(_semanticModel, classOrStructDecl, classOrStructType, interfaceTypes, _originalRequest.CancelToken) Then
                                    Dim items As ImmutableArray(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol))) = classOrStructType.GetAllImplementedMembers(interfaceTypes, _originalRequest.CancelToken)
                                    implementedMembers = implementedMembers.AddRange(items)
                                End If
                            Next
                        End If

                    Case CS.SyntaxKind.StructDeclaration
                        If Me.TryConvertStructBaseListWithDirectives(baseType, [implements]) Then
                            Exit Sub
                        End If
                        typeSyntaxArray = baseType.BaseList?.Types.Select(Function(t As CSS.BaseTypeSyntax) DirectCast(t.Type.Accept(Me), VBS.TypeSyntax)).ToArray()
                        If typeSyntaxArray?.Any Then
                            [implements].Add(Factory.ImplementsStatement(typeSyntaxArray))
                        End If
                    Case CS.SyntaxKind.InterfaceDeclaration
                        Dim baseList As New List(Of VBS.TypeSyntax)
                        Dim newLeadingTrivia As New SyntaxTriviaList
                        If baseType.BaseList IsNot Nothing Then
                            newLeadingTrivia = baseType.BaseList.ColonToken.LeadingTrivia.ConvertTriviaList()
                            Dim csSeparators As List(Of SyntaxToken) = baseType.BaseList.Types.GetSeparators.ToList
                            For Each e As IndexClass(Of CSS.BaseTypeSyntax) In baseType.BaseList.Types.WithIndex
                                Dim item As VBS.TypeSyntax = DirectCast(e.Value.Type.Accept(Me), VBS.TypeSyntax)
                                If item.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                                    newLeadingTrivia = newLeadingTrivia.AddRange(item.GetLeadingTrivia)
                                    item = item.WithLeadingTrivia(SpaceTrivia)
                                End If
                                If Not e.IsLast Then
                                    If csSeparators(e.Index).LeadingTrivia.ContainsDirectiveTrivia Then
                                        newLeadingTrivia = newLeadingTrivia.Add(Factory.CommentTrivia($"' TODO: Visual Basic does not support directives in inherits lists. Directive moved!"))
                                        newLeadingTrivia = newLeadingTrivia.Add(VbEolTrivia)
                                        newLeadingTrivia = newLeadingTrivia.AddRange(csSeparators(e.Index).LeadingTrivia.ConvertTriviaList())
                                    ElseIf csSeparators(e.Index).LeadingTrivia.ContainsCommentTrivia Then
                                        newLeadingTrivia = newLeadingTrivia.AddRange(csSeparators(e.Index).LeadingTrivia.ConvertTriviaList())
                                    End If
                                    If item.GetTrailingTrivia.ContainsCommentTrivia Then
                                        baseList.Add(item)
                                    Else
                                        baseList.Add(item.WithTrailingTrivia(SpaceTrivia))
                                    End If
                                Else
                                    Dim constraintClauses As SyntaxList(Of CSS.TypeParameterConstraintClauseSyntax) = CType(baseType, CSS.InterfaceDeclarationSyntax).ConstraintClauses
                                    If constraintClauses.Count > 0 AndAlso constraintClauses(0).WhereKeyword.LeadingTrivia.ContainsDirectiveTrivia Then
                                        item = item.WithAppendedEol()
                                        item = item.WithAppendedTrailingTrivia(constraintClauses(0).WhereKeyword.LeadingTrivia.ConvertTriviaList())
                                    End If
                                    baseList.Add(item)
                                End If
                            Next
                        End If
                        If baseList.Any Then
                            [inherits].Add(Factory.InheritsStatement(baseList.ToArray).WithLeadingTrivia(newLeadingTrivia))
                        End If
                End Select
                If [implements].Any Then
                    [implements]([implements].Count - 1) = [implements].Last.WithTrailingEol
                End If
                If [inherits].Any Then
                    [inherits]([inherits].Count - 1) = [inherits].Last.WithTrailingEol
                End If
            End Sub

            ''' <summary>
            ''' Methods that were moved out of a body while the last member was converted have no later member to go before.
            ''' </summary>
            Private Sub AddRemainingMarkedMethods(node As CSS.BaseTypeDeclarationSyntax, members As List(Of VBS.StatementSyntax))
                Dim index As Integer
                If Not s_statementDictionary.TryGetValue(node, index) Then
                    Return
                End If
                Dim insertionPoint As Integer = 0
                For Each stmtTuple As StatementHandling In s_statementHandlingList
                    If stmtTuple.Index = index Then
                        members.Insert(insertionPoint, stmtTuple.Statement)
                        insertionPoint += 1
                    End If
                Next
                s_statementDictionary.Remove(node)
                If s_statementDictionary.Count = 0 Then
                    s_statementHandlingList.Clear()
                End If
            End Sub

            Private Iterator Function PatchInlineHelpers(node As CSS.BaseTypeDeclarationSyntax, localIsModule As Boolean) As IEnumerable(Of VBS.StatementSyntax)
                If _inlineAssignHelperMarkers.Contains(node) Then
                    _inlineAssignHelperMarkers.Remove(node)
                    Yield TryCast(Factory.ParseSyntaxTree(InlineAssignHelperCode.Replace("Shared ", If(localIsModule, "", "Shared "), StringComparison.Ordinal)).GetRoot().ChildNodes().FirstOrDefault(), VBS.StatementSyntax)
                End If
                If _inlineCompoundHelperMarkers.Contains(node) Then
                    _inlineCompoundHelperMarkers.Remove(node)
                    Yield TryCast(Factory.ParseSyntaxTree(InlineCompoundHelperCode.Replace("Shared ", If(localIsModule, "", "Shared "), StringComparison.Ordinal)).GetRoot().ChildNodes().FirstOrDefault(), VBS.StatementSyntax)
                End If
                If _inlineNullableHelperMarkers.Contains(node) Then
                    _inlineNullableHelperMarkers.Remove(node)
                    Yield TryCast(Factory.ParseSyntaxTree(InlineNullableHelperCode.Replace("Shared ", If(localIsModule, "", "Shared "), StringComparison.Ordinal)).GetRoot().ChildNodes().FirstOrDefault(), VBS.StatementSyntax)
                End If
                If _inlinePostfixHelperMarkers.Contains(node) Then
                    _inlinePostfixHelperMarkers.Remove(node)
                    Yield TryCast(Factory.ParseSyntaxTree(InlinePostfixHelperCode.Replace("Shared ", If(localIsModule, "", "Shared "), StringComparison.Ordinal)).GetRoot().ChildNodes().FirstOrDefault(), VBS.StatementSyntax)
                End If
                If _asyncStreamHelperMarkers.Contains(node) Then
                    _asyncStreamHelperMarkers.Remove(node)
                    For Each helperClass As VBS.StatementSyntax In Factory.ParseSyntaxTree(AsyncStreamHelperCode).GetRoot().ChildNodes().OfType(Of VBS.StatementSyntax)()
                        Yield helperClass
                    Next
                End If
                If _discardHelperMarkers.Contains(node) Then
                    _discardHelperMarkers.Remove(node)
                    Yield TryCast(Factory.ParseSyntaxTree(DiscardHelperCode.Replace("Shared ", If(localIsModule, "", "Shared "), StringComparison.Ordinal)).GetRoot().ChildNodes().FirstOrDefault(), VBS.StatementSyntax)
                End If
            End Function

            ''' <summary>
            ''' C# lets a member of a base class implement an interface that the class lists, VB wants the class itself to have a member that implements it.
            ''' </summary>
            Private Function BuildForwardersToInheritedInterfaceMembers(node As CSS.TypeDeclarationSyntax) As List(Of VBS.StatementSyntax)
                Dim result As New List(Of VBS.StatementSyntax)
                Dim typeSymbol As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol)
                If typeSymbol Is Nothing OrElse typeSymbol.BaseType Is Nothing OrElse typeSymbol.TypeKind <> TypeKind.Class Then
                    Return result
                End If
                Dim newInterfaces As IEnumerable(Of INamedTypeSymbol) = typeSymbol.AllInterfaces.Where(Function(i As INamedTypeSymbol) Not typeSymbol.BaseType.AllInterfaces.Contains(i, SymbolEqualityComparer.Default))
                For Each interfaceSymbol As INamedTypeSymbol In newInterfaces
                    For Each interfaceMember As ISymbol In interfaceSymbol.GetMembers()
                        If interfaceMember.IsStatic OrElse interfaceMember.Kind = SymbolKind.NamedType Then
                            Continue For
                        End If
                        Dim implementation As ISymbol = typeSymbol.FindImplementationForInterfaceMember(interfaceMember)
                        If implementation Is Nothing OrElse SymbolEqualityComparer.Default.Equals(implementation.ContainingType, typeSymbol) OrElse implementation.ExplicitInterfaceImplementations().Any OrElse implementation.ContainingType.TypeKind = TypeKind.Interface Then
                            Continue For
                        End If
                        Dim interfaceName As String = interfaceSymbol.GetFullyQualifiedNameSyntax().ToString
                        If interfaceName.StartsWith("System.", StringComparison.Ordinal) Then
                            interfaceName = interfaceName.WithoutLeadingSystemDot
                        End If
                        Dim memberName As String = MakeVbSafeName(interfaceMember.Name)
                        Dim forwarderName As String = $"{interfaceSymbol.Name}_{interfaceMember.Name}"
                        Dim propertySymbol As IPropertySymbol = TryCast(interfaceMember, IPropertySymbol)
                        Dim methodSymbol As IMethodSymbol = TryCast(interfaceMember, IMethodSymbol)
                        Dim text As String = Nothing
                        If propertySymbol IsNot Nothing AndAlso Not propertySymbol.IsIndexer AndAlso propertySymbol.RefKind = RefKind.None Then
                            Dim typeText As String = propertySymbol.Type.ConvertToType.ToString
                            Dim accessors As String = ""
                            If propertySymbol.GetMethod IsNot Nothing Then
                                accessors &= $"    Get{vbCrLf}        Return Me.{memberName}{vbCrLf}    End Get{vbCrLf}"
                            End If
                            If propertySymbol.SetMethod IsNot Nothing Then
                                accessors &= $"    Set(value As {typeText}){vbCrLf}        Me.{memberName} = value{vbCrLf}    End Set{vbCrLf}"
                            End If
                            text = $"Private {If(propertySymbol.SetMethod Is Nothing, "ReadOnly ", If(propertySymbol.GetMethod Is Nothing, "WriteOnly ", ""))}Property {forwarderName} As {typeText} Implements {interfaceName}.{memberName}{vbCrLf}{accessors}End Property{vbCrLf}"
                        ElseIf methodSymbol IsNot Nothing AndAlso methodSymbol.MethodKind = MethodKind.Ordinary AndAlso Not methodSymbol.IsGenericMethod AndAlso methodSymbol.Parameters.All(Function(p As IParameterSymbol) p.RefKind = RefKind.None AndAlso Not p.IsParams AndAlso Not p.HasExplicitDefaultValue) AndAlso methodSymbol.RefKind = RefKind.None Then
                            Dim parameterText As String = String.Join(", ", methodSymbol.Parameters.Select(Function(p As IParameterSymbol) $"{MakeVbSafeName(p.Name)} As {p.Type.ConvertToType}"))
                            Dim argumentText As String = String.Join(", ", methodSymbol.Parameters.Select(Function(p As IParameterSymbol) MakeVbSafeName(p.Name)))
                            If methodSymbol.ReturnsVoid Then
                                text = $"Private Sub {forwarderName}({parameterText}) Implements {interfaceName}.{memberName}{vbCrLf}    Me.{memberName}({argumentText}){vbCrLf}End Sub{vbCrLf}"
                            Else
                                text = $"Private Function {forwarderName}({parameterText}) As {methodSymbol.ReturnType.ConvertToType} Implements {interfaceName}.{memberName}{vbCrLf}    Return Me.{memberName}({argumentText}){vbCrLf}End Function{vbCrLf}"
                            End If
                        End If
                        If text IsNot Nothing Then
                            Dim parsed As VBS.StatementSyntax = Factory.ParseCompilationUnit(text).Members.FirstOrDefault()
                            If parsed IsNot Nothing Then
                                result.Add(parsed.WithLeadingTrivia(VbEolTrivia))
                            End If
                        End If
                    Next
                Next
                Return result
            End Function

            ''' <summary>
            ''' True if a type nested in the class has the name of a type that is seen from where the class is, and the class has no extension methods that need a Module.
            ''' </summary>
            Private Function NestedTypeHidesAnotherType(node As CSS.ClassDeclarationSyntax) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.NestedTypeNameClash) Then
                    Return False
                End If
                If node.DescendantNodes().OfType(Of CSS.ParameterSyntax).Any(Function(prm As CSS.ParameterSyntax) prm.Modifiers.Any(CS.SyntaxKind.ThisKeyword)) OrElse
                   node.Members.Any(Function(m As CSS.MemberDeclarationSyntax) m.Kind.ToString.Contains("Extension", StringComparison.Ordinal)) Then
                    Return False
                End If
                For Each nested As CSS.MemberDeclarationSyntax In node.Members
                    Dim name As String = TryCast(nested, CSS.BaseTypeDeclarationSyntax)?.Identifier.ValueText
                    If name Is Nothing AndAlso TypeOf nested Is CSS.DelegateDeclarationSyntax Then
                        name = DirectCast(nested, CSS.DelegateDeclarationSyntax).Identifier.ValueText
                    End If
                    If name Is Nothing Then
                        Continue For
                    End If
                    Dim declared As ISymbol = _semanticModel.GetDeclaredSymbol(nested)
                    If _semanticModel.LookupNamespacesAndTypes(node.SpanStart, name:=name).Any(Function(found As ISymbol) Not SymbolEqualityComparer.Default.Equals(found, declared)) Then
                        Return True
                    End If
                Next
                Return False
            End Function

            Public Overrides Function VisitClassDeclaration(node As CSS.ClassDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim saveUsedIdentifiers As Dictionary(Of String, SymbolTableEntry) = _usedIdentifiers
                SyncLock _originalRequest.UsedStacks
                    If _usedIdentifiers.Any Then
                        _originalRequest.UsedStacks.Push(_usedIdentifiers)
                        _usedIdentifiers.Clear()
                    End If
                    ' a static class inside of another type can't be a Module, its members stay Shared
                    ' static on one part of a partial class makes every part static, the parts that do not say it are the Module too
                    Dim isStaticClass As Boolean = node.Modifiers.Contains(CS.SyntaxKind.StaticKeyword)
                    If Not isStaticClass AndAlso node.Modifiers.Contains(CS.SyntaxKind.PartialKeyword) AndAlso _semanticModel.SyntaxTree Is node.SyntaxTree Then
                        Dim declared As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol)
                        isStaticClass = declared IsNot Nothing AndAlso declared.IsStatic
                    End If
                    ' a type nested in a Module can be named from the whole namespace of it (a nested String hides System.String), so a static class that has nested types stays a class
                    If isStaticClass AndAlso node.SyntaxTree Is _semanticModel.SyntaxTree AndAlso Me.NestedTypeHidesAnotherType(node) Then
                        isStaticClass = False
                    End If
                    _isModuleStack.Push(isStaticClass And node.TypeParameterList Is Nothing And Not TypeOf node.Parent Is CSS.TypeDeclarationSyntax)
                    If _originalRequest.ImplementedMembers.Any Then
                        _originalRequest.ImplementedMembersStack.Push(_originalRequest.ImplementedMembers)
                        _originalRequest.ImplementedMembers = (New List(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol)))).ToImmutableArray
                    End If
                End SyncLock
                Dim members As New List(Of VBS.StatementSyntax)
                Dim [inherits] As New List(Of VBS.InheritsStatementSyntax)()
                Dim [implements] As New List(Of VBS.ImplementsStatementSyntax)()

                Dim finalTrailingTrivia As SyntaxTriviaList

                Dim id As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node).WithConvertedTriviaFrom(node.Identifier)
                id = id.AdjustTokenLeadingTrivia()
                Me.ConvertBaseList(node, [inherits], [implements], finalTrailingTrivia, _originalRequest.ImplementedMembers)
                members.AddRange(Me.BuildPrimaryConstructorMembers(node))
                Dim staticMethodCount As Integer = 0
                Dim methodCount As Integer = 0
                For Each e As IndexClass(Of CSS.MemberDeclarationSyntax) In node.Members.WithIndex
                    _originalRequest.CancelToken.ThrowIfCancellationRequested()
                    Dim m As CSS.MemberDeclarationSyntax = e.Value
                    ' a blank line the source has before a member is kept
                    Dim hadBlankLine As Boolean = Not e.IsFirst AndAlso m.GetLeadingTrivia.Any AndAlso m.GetLeadingTrivia(0).IsKind(CS.SyntaxKind.EndOfLineTrivia)
                    Dim firstMemberIndex As Integer = members.Count
                    Dim statement As VBS.StatementSyntax = DirectCast(m.Accept(Me), VBS.StatementSyntax).RemoveExtraLeadingEol.WithTrailingEol

                    ' Cases below are handled by RestructureAttributesAndModifiers
                    If statement.IsKind(VB.SyntaxKind.FieldDeclaration) Then
                        members.Add(statement)
                        members.AddRange(AddFinalTriviaToField(m))
                    ElseIf statement.IsKind(VB.SyntaxKind.ClassBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.EmptyStatement) OrElse
                        statement.IsKind(VB.SyntaxKind.EnumBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.FunctionBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.InterfaceBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.ModuleBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.StructureBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.SubStatement) Then
                        members.Add(statement.WithTrailingEol)
                    ElseIf statement.IsKind(VB.SyntaxKind.FunctionStatement) OrElse
                        statement.IsKind(VB.SyntaxKind.SubBlock) Then
                        Dim modifiers As List(Of SyntaxToken)
                        If s_statementDictionary.ContainsKey(node) Then
                            Dim index As Integer = s_statementDictionary(node)

                            Dim insertionPoint As Integer = 0
                            For Each stmtTuple As StatementHandling In s_statementHandlingList
                                If stmtTuple.Index = index Then
                                    members.Insert(insertionPoint, stmtTuple.Statement)
                                    insertionPoint += 1
                                End If
                            Next
                        End If
                        s_statementDictionary.Remove(node)
                        If s_statementDictionary.Count = 0 Then
                            s_statementHandlingList.Clear()
                        End If
                        If TypeOf statement Is VBS.MethodBlockSyntax Then
                            Dim block As VBS.MethodBlockSyntax = CType(statement, VBS.MethodBlockSyntax)
                            modifiers = block.BlockStatement.Modifiers.ToList
                        ElseIf TypeOf statement Is VBS.MethodStatementSyntax Then
                            Dim block As VBS.MethodStatementSyntax = CType(statement, VBS.MethodStatementSyntax)
                            modifiers = block.Modifiers.ToList
                        Else
                            modifiers = New List(Of SyntaxToken)
                        End If
                        methodCount += 1
                        If modifiers.Contains(VB.SyntaxKind.SharedKeyword) Then
                            staticMethodCount += 1
                        End If
                        members.Add(statement.WithTrailingEol)
                    ElseIf statement.IsKind(VB.SyntaxKind.PropertyBlock) Then
                        If TypeOf m Is CSS.PropertyDeclarationSyntax Then
                            If CType(m, CSS.PropertyDeclarationSyntax).ExpressionBody Is Nothing Then
                                members.AddRange(ReplaceOneStatementWithMarkedStatements(m, statement.WithTrailingEol))
                            Else
                                members.AddRange(ReplaceOneStatementWithMarkedStatements(CType(m, CSS.PropertyDeclarationSyntax).ExpressionBody, statement.WithTrailingEol))
                            End If
                        Else
                            members.AddRange(ReplaceOneStatementWithMarkedStatements(m, statement.WithTrailingEol))
                        End If

                        ' Cases below are handled in-line
                    ElseIf statement.IsKind(VB.SyntaxKind.ConstructorBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.DelegateFunctionStatement) OrElse
                        statement.IsKind(VB.SyntaxKind.DelegateSubStatement) OrElse
                        statement.IsKind(VB.SyntaxKind.EventBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.EventStatement) OrElse
                        statement.IsKind(VB.SyntaxKind.OperatorBlock) OrElse
                        statement.IsKind(VB.SyntaxKind.PropertyStatement) Then
                        members.Add(statement.WithConvertedTriviaFrom(m).WithTrailingEol)
                    Else
                        members.Add(statement.WithConvertedTriviaFrom(m).WithTrailingEol)
                    End If
                    If hadBlankLine AndAlso members.Count > firstMemberIndex Then
                        Dim blankLineMember As VBS.StatementSyntax = members(firstMemberIndex)
                        If Not blankLineMember.GetLeadingTrivia.FirstOrDefault.IsKind(VB.SyntaxKind.EndOfLineTrivia) Then
                            members(firstMemberIndex) = blankLineMember.WithLeadingTrivia(blankLineMember.GetLeadingTrivia.Insert(0, VbEolTrivia))
                        End If
                    End If
                    If e.IsFirst Then
                        If members.Any Then
                            members(0) = members(0).WithPrependedLeadingTrivia(node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False))
                        Else
                            Stop
                        End If
                    End If
                Next

                For Each nestedMember As CSS.MemberDeclarationSyntax In node.Members
                    Me.AddInterfaceStaticsClass(nestedMember, members)
                Next
                Me.AddRemainingMarkedMethods(node, members)
                members.AddRange(Me.GetDefaultInterfaceMemberImplementations(node))
                members.AddRange(Me.BuildForwardersToInheritedInterfaceMembers(node))
                members.AddRange(Me.PatchInlineHelpers(node, Me.IsModule))

                Dim listOfAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim typeParameterList As VBS.TypeParameterListSyntax = DirectCast(node.TypeParameterList?.Accept(Me), VBS.TypeParameterListSyntax)
                If typeParameterList IsNot Nothing Then
                    If id.TrailingTrivia.ContainsCommentTrivia Then
                        Stop
                    End If
                    id = id.WithTrailingTrivia(SpaceTrivia)
                End If
                Dim notInsideClassOrStruct As Boolean = _isModuleStack.Count < 2 AndAlso node.IsNotInStructure

                If Me.IsModule AndAlso notInsideClassOrStruct Then
                    Dim moduleModifiers As SyntaxTokenList = Factory.TokenList(ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.InterfaceOrModule))
                    Dim moduleKeywordWithTrivia As SyntaxToken = ModuleKeyword.WithConvertedLeadingTriviaFrom(node.Keyword).WithTrailingTrivia(SpaceTrivia)
                    Dim prependedTrivia As SyntaxTriviaList = node.DedupLeadingTrivia(ModuleKeyword, listOfAttributes.ToList, moduleModifiers)
                    Dim moduleStmt As VBS.ModuleStatementSyntax = DirectCast(Factory.ModuleStatement(listOfAttributes,
                                                                                                     moduleModifiers,
                                                                                                     moduleKeywordWithTrivia,
                                                                                                     id,
                                                                                                     typeParameterList
                                                                                                    ).WithPrependedLeadingTrivia(prependedTrivia) _
                                                                                                     .RestructureAttributesAndModifiers(listOfAttributes.Any, moduleModifiers.Any),
                                                                                VBS.ModuleStatementSyntax).WithTrailingEol

                    moduleStmt = DirectCast(PrependStatementWithMarkedStatementTrivia(node, moduleStmt), VBS.ModuleStatementSyntax)
                    Dim endModule As VBS.EndBlockStatementSyntax = FactoryEndBlockStatement(VB.SyntaxKind.EndModuleStatement, ModuleKeyword, node.CloseBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                    Dim moduleBlock As VBS.ModuleBlockSyntax = Factory.ModuleBlock(moduleStmt,
                                                                               Factory.List([inherits]),
                                                                               Factory.List([implements]),
                                                                               Factory.List(members),
                                                                               endModule
                                                                               ).WithAppendedTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList())
                    SyncLock _originalRequest.UsedStacks
                        _isModuleStack.Pop()
                        If _originalRequest.UsedStacks.Count > 0 Then
                            _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                        End If
                        If _originalRequest.ImplementedMembersStack.Count > 0 Then
                            _originalRequest.ImplementedMembers = DirectCast(_originalRequest.ImplementedMembersStack.Pop, ImmutableArray(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol))))
                        End If
                    End SyncLock
                    Return moduleBlock
                Else
                    Dim classModifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, isModule:=False, If(Me.IsModule, TokenContext.InterfaceOrModule, TokenContext.Global)).ToList
                    Dim classKeywordWithTrivia As SyntaxToken = ClassKeyWord.WithConvertedTriviaFrom(node.Keyword)
                    If classKeywordWithTrivia.TrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                        Stop
                    Else
                        classKeywordWithTrivia = classKeywordWithTrivia.WithTrailingTrivia(SpaceTrivia)
                    End If
                    Dim prependedTrivia As SyntaxTriviaList = node.DedupLeadingTrivia(classKeywordWithTrivia, listOfAttributes.ToList, classModifiers)
                    Dim classStmt As VBS.ClassStatementSyntax = DirectCast(Factory.ClassStatement(
                                                                            listOfAttributes,
                                                                            Factory.TokenList(classModifiers),
                                                                            classKeywordWithTrivia,
                                                                            id,
                                                                            typeParameterList
                                                                            ).WithPrependedLeadingTrivia(prependedTrivia).
                                                                            RestructureAttributesAndModifiers(listOfAttributes.Any, classModifiers.Any), VBS.ClassStatementSyntax)
                    classStmt = DirectCast(PrependStatementWithMarkedStatementTrivia(node, classStmt), VBS.ClassStatementSyntax)
                    If [inherits].Count = 0 AndAlso [implements].Count = 0 Then
                        classStmt = classStmt.WithTrailingEol
                    Else
                        Dim movedTrailingTrivia As SyntaxTriviaList
                        If classStmt.GetTrailingTrivia.ContainsCommentOrDirectiveTrivia Then
                            Dim initialTriviaList As SyntaxTriviaList = classStmt.GetTrailingTrivia
                            classStmt = classStmt.WithTrailingTrivia(FilterTrailingTrivia(initialTriviaList, movedTrailingTrivia)).WithTrailingEol
                        End If
                        If movedTrailingTrivia.Any Or finalTrailingTrivia.Any Then
                            If [inherits].Any Then
                                For Each e As IndexClass(Of VBS.InheritsStatementSyntax) In [inherits].WithIndex
                                    [inherits](e.Index) = [inherits](e.Index).WithLeadingTrivia(FilterLeadingTrivia(e.Value.GetLeadingTrivia, movedTrailingTrivia))
                                    [inherits](e.Index) = [inherits](e.Index).WithTrailingTrivia(FilterTrailingTrivia(e.Value.GetLeadingTrivia, movedTrailingTrivia)).WithTrailingEol
                                Next
                            End If
                            If [implements].Any Then
                                For Each e As IndexClass(Of VBS.ImplementsStatementSyntax) In [implements].WithIndex
                                    [implements](e.Index) = [implements](e.Index).WithLeadingTrivia(FilterLeadingTrivia(e.Value.GetLeadingTrivia, movedTrailingTrivia))
                                    [implements](e.Index) = [implements](e.Index).WithTrailingTrivia(FilterTrailingTrivia(e.Value.GetLeadingTrivia, movedTrailingTrivia)).WithTrailingEol
                                Next
                                movedTrailingTrivia = movedTrailingTrivia.AddRange(finalTrailingTrivia)
                                [implements]([implements].Count - 1) = [implements].Last.WithAppendedTrailingTrivia(movedTrailingTrivia).WithTrailingEol
                            Else
                                movedTrailingTrivia = movedTrailingTrivia.AddRange(finalTrailingTrivia)
                                [inherits]([inherits].Count - 1) = [inherits].Last.WithAppendedTrailingTrivia(movedTrailingTrivia).WithTrailingEol
                            End If
                        End If
                    End If
                    Dim endClass As VBS.EndBlockStatementSyntax = FactoryEndBlockStatement(VB.SyntaxKind.EndClassStatement,
                                                                                       ClassKeyWord,
                                                                                       node.CloseBraceToken.TrailingTrivia.ConvertTriviaList).WithLeadingTrivia(node.CloseBraceToken.LeadingTrivia.ConvertTriviaList)
                    If node.Members.Count = 0 AndAlso node.OpenBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        ' what is before the open brace (the #endif of a header written once for each branch) has no member to go before
                        endClass = endClass.WithPrependedLeadingTrivia(node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False))
                    End If
                    Dim classBlock As VBS.ClassBlockSyntax = Factory.ClassBlock(
                                                                                classStmt.WithTrailingEol,
                                                                                Factory.List([inherits]),
                                                                                Factory.List([implements]),
                                                                                Factory.List(members),
                                                                                endClass
                                                                                ).WithAppendedTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList)
                    _usedIdentifiers = saveUsedIdentifiers
                    SyncLock _originalRequest.UsedStacks
                        _isModuleStack.Pop()
                        If _originalRequest.UsedStacks.Count > 0 Then
                            _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                        End If
                        If _originalRequest.ImplementedMembersStack.Count > 0 Then
                            _originalRequest.ImplementedMembers = DirectCast(_originalRequest.ImplementedMembersStack.Pop, ImmutableArray(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol))))
                        End If
                    End SyncLock
                    Return classBlock
                End If
            End Function

            Public Overrides Function VisitDelegateDeclaration(node As CSS.DelegateDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim identifier As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node)
                Dim methodInfo As INamedTypeSymbol = TryCast(_semanticModel.GetDeclaredSymbol(node), INamedTypeSymbol)
                Dim listOfAttrLists As New List(Of VBS.AttributeListSyntax)
                For Each e As IndexClass(Of CSS.AttributeListSyntax) In node.AttributeLists.WithIndex
                    If e.IsFirst Then
                        listOfAttrLists.Add(DirectCast(e.Value.Accept(Me), VBS.AttributeListSyntax))
                    Else
                        If e.Value.GetLeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                            listOfAttrLists(e.Index - 1) = listOfAttrLists(e.Index - 1).WithTrailingTrivia(listOfAttrLists(e.Index - 1).GetLeadingTrivia.WithLastLineContinuation)
                            listOfAttrLists.Add(DirectCast(e.Value.Accept(Me).WithPrependedLeadingTrivia(SpaceLineContinue.ToArray), VBS.AttributeListSyntax))
                        Else
                            listOfAttrLists.Add(DirectCast(e.Value.Accept(Me), VBS.AttributeListSyntax))
                        End If
                    End If
                Next
                Dim attrLists As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(listOfAttrLists)
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Global).ToList
                Dim typeParamList As VBS.TypeParameterListSyntax = DirectCast(node.TypeParameterList?.Accept(Me), VBS.TypeParameterListSyntax)?.WithoutTrailingTrivia
                Dim paramList As VBS.ParameterListSyntax = DirectCast(node.ParameterList?.Accept(Me), VBS.ParameterListSyntax)?.WithoutTrailingTrivia
                If paramList IsNot Nothing AndAlso paramList.Parameters.Any(Function(p As VBS.ParameterSyntax) p.Default IsNot Nothing) Then
                    ' the parameters of a delegate can't be optional in VB
                    paramList = paramList.WithParameters(Factory.SeparatedList(paramList.Parameters.Select(Function(p As VBS.ParameterSyntax) p.WithDefault(Nothing).WithModifiers(Factory.TokenList(p.Modifiers.Where(Function(m As SyntaxToken) Not m.IsKind(VB.SyntaxKind.OptionalKeyword))))), paramList.Parameters.GetSeparators))
                End If
                If methodInfo.DelegateInvokeMethod.GetReturnType()?.SpecialType = SpecialType.System_Void Then
                    Return Factory.DelegateSubStatement(attrLists, Factory.TokenList(modifiers), identifier, typeParamList, paramList, asClause:=Nothing).WithConvertedTriviaFrom(node)
                Else
                    Dim vbNode As VB.VisualBasicSyntaxNode = node.ReturnType.Accept(Me)
                    Dim returnType As VBS.TypeSyntax = DirectCast(vbNode, VBS.TypeSyntax)
                    Dim asClause As VBS.SimpleAsClauseSyntax = Factory.SimpleAsClause(returnType.WithLeadingTrivia(SpaceTrivia))
                    Return Factory.DelegateFunctionStatement(attrLists, Factory.TokenList(modifiers), identifier, typeParamList, paramList, asClause).WithConvertedTriviaFrom(node)
                End If
            End Function

            Private Shared Function ApplyLastMemberTrivia(member As VBS.StatementSyntax, trailingTrivia As SyntaxTriviaList?) As VBS.StatementSyntax
                If trailingTrivia.HasValue Then
                    Return member.WithTrailingTrivia(trailingTrivia.Value.ConvertTriviaList())
                End If
                Return member
            End Function

            Public Overrides Function VisitEnumDeclaration(node As CSS.EnumDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim members As New List(Of VBS.StatementSyntax)
                Dim csMembers As SeparatedSyntaxList(Of CSS.EnumMemberDeclarationSyntax) = node.Members
                If csMembers.Any Then
                    Dim csSeparators As New List(Of SyntaxToken)
                    csSeparators.AddRange(node.Members.GetSeparators)

                    Dim csIdentifierTrailingTrivia As SyntaxTriviaList
                    Dim csSeparatorTrailingTrivia As SyntaxTriviaList
                    Dim csMovedTrailingSpace As SyntaxTriviaList
                    csMovedTrailingSpace = csMovedTrailingSpace.Add(s_csEmptySpaceTrivia)
                    Dim vbEnumStatement As VBS.StatementSyntax
                    Dim leadingTrivia As SyntaxTriviaList = node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False)
                    For Each e As IndexClass(Of CSS.EnumMemberDeclarationSyntax) In csMembers.WithIndex
                        If e.IsLast Then
                            Exit For
                        End If
                        csIdentifierTrailingTrivia = e.Value.Identifier.TrailingTrivia
                        If csIdentifierTrailingTrivia.Count = 1 AndAlso csIdentifierTrailingTrivia(0).IsWhitespace Then
                            csMovedTrailingSpace = csMovedTrailingSpace.AddRange({csIdentifierTrailingTrivia(0), CS.SyntaxFactory.Space})
                        ElseIf csIdentifierTrailingTrivia.Count = 0 Then
                            csMovedTrailingSpace = csMovedTrailingSpace.Add(CS.SyntaxFactory.Space)
                        End If
                        vbEnumStatement = DirectCast(e.Value.Accept(Me), VBS.StatementSyntax)
                        csSeparatorTrailingTrivia = csSeparators(e.Index).TrailingTrivia
                        If csSeparatorTrailingTrivia.Any Then
                            If csSeparatorTrailingTrivia(0).IsKind(CS.SyntaxKind.WhitespaceTrivia) Then
                                csMovedTrailingSpace = csMovedTrailingSpace.Add(csSeparatorTrailingTrivia(0))
                                csSeparatorTrailingTrivia = csSeparatorTrailingTrivia.RemoveAt(0)
                                csSeparatorTrailingTrivia = csSeparatorTrailingTrivia.InsertRange(0, csMovedTrailingSpace)
                            ElseIf csSeparatorTrailingTrivia(0).IsWhitespace Then
                            End If
                        End If
                        If e.IsFirst Then
                            members.Add(vbEnumStatement.WithPrependedLeadingTrivia(leadingTrivia).WithTrailingTrivia(csSeparatorTrailingTrivia.ConvertTriviaList()))
                        Else
                            members.Add(vbEnumStatement.WithTrailingTrivia(csSeparatorTrailingTrivia.ConvertTriviaList()))
                        End If
                        csMovedTrailingSpace = New SyntaxTriviaList
                        csMovedTrailingSpace = csMovedTrailingSpace.Add(CS.SyntaxFactory.Space)
                    Next
                    If csSeparators.Count = 0 OrElse csSeparators.Count <> csMembers.Count Then
                        csSeparatorTrailingTrivia = New SyntaxTriviaList
                    Else
                        csSeparatorTrailingTrivia = csSeparators.Last.TrailingTrivia
                    End If
                    If csIdentifierTrailingTrivia.Any AndAlso csIdentifierTrailingTrivia(0).IsWhitespace Then
                        csMovedTrailingSpace = csMovedTrailingSpace.Add(csIdentifierTrailingTrivia(0))
                    ElseIf csIdentifierTrailingTrivia.Count = 0 Then
                    Else
                        Stop
                    End If
                    ' The last member is visited as is, a copy would no longer be part of the tree the semantic model knows
                    Dim lastMemberTrailingTrivia As SyntaxTriviaList? = Nothing
                    If csMovedTrailingSpace.Any Then
                        Dim memberLastTrailingTrivia As SyntaxTriviaList = csMembers.Last.GetTrailingTrivia
                        If csSeparatorTrailingTrivia.Any AndAlso csSeparatorTrailingTrivia(0).IsKind(CS.SyntaxKind.WhitespaceTrivia) Then
                            csMovedTrailingSpace = csMovedTrailingSpace.Add(csSeparatorTrailingTrivia(0))
                            csSeparatorTrailingTrivia = csSeparatorTrailingTrivia.RemoveAt(0)
                            csSeparatorTrailingTrivia = csSeparatorTrailingTrivia.InsertRange(0, csMovedTrailingSpace)
                        ElseIf csMembers.Last.HasTrailingTrivia Then
                            If memberLastTrailingTrivia(0).IsKind(CS.SyntaxKind.WhitespaceTrivia) Then
                                csMovedTrailingSpace = csMovedTrailingSpace.Add(memberLastTrailingTrivia(0))
                                memberLastTrailingTrivia = memberLastTrailingTrivia.RemoveAt(0)
                                memberLastTrailingTrivia = memberLastTrailingTrivia.InsertRange(0, csMovedTrailingSpace)
                                lastMemberTrailingTrivia = memberLastTrailingTrivia
                            End If
                        End If
                    End If

                    If csMembers.Count = 1 Then
                        members.Add(ApplyLastMemberTrivia(DirectCast(csMembers.Last.Accept(Me), VBS.StatementSyntax), lastMemberTrailingTrivia).WithPrependedLeadingTrivia(leadingTrivia).WithAppendedTrailingTrivia(csSeparatorTrailingTrivia.ConvertTriviaList()))
                    Else
                        members.Add(ApplyLastMemberTrivia(DirectCast(csMembers.Last.Accept(Me), VBS.StatementSyntax), lastMemberTrailingTrivia).WithAppendedTrailingTrivia(csSeparatorTrailingTrivia.ConvertTriviaList()))
                    End If
                End If

                Dim baseType As VBS.TypeSyntax = DirectCast(node.BaseList?.Types.Single().Accept(Me), VBS.TypeSyntax)
                Dim listOfAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim modifiers As SyntaxTokenList = Factory.TokenList(ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Global))
                Dim underlyingType As VBS.SimpleAsClauseSyntax = If(baseType Is Nothing, Nothing, Factory.SimpleAsClause(baseType))
                Dim enumStatement As VBS.EnumStatementSyntax = DirectCast(Factory.EnumStatement(listOfAttributes,
                                                                                                modifiers,
                                                                                                EnumKeyword.WithConvertedTriviaFrom(node.EnumKeyword),
                                                                                                identifier:=Me.GenerateSafeVbToken(id:=node.Identifier, node:=node),
                                                                                                underlyingType).
                                                                                       RestructureAttributesAndModifiers(listOfAttributes.Any, modifiers.Any), VBS.EnumStatementSyntax)

                Dim endBlockStmt As VBS.EndBlockStatementSyntax = FactoryEndBlockStatement(VB.SyntaxKind.EndEnumStatement, EnumKeyword, node.CloseBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                Dim enumBlock As VBS.EnumBlockSyntax = Factory.EnumBlock(enumStatement.WithTrailingEol,
                                                                           Factory.List(members),
                                                                           endBlockStmt
                                                                           )
                Return PrependStatementWithMarkedStatementTrivia(node, enumBlock)
            End Function

            Public Overrides Function VisitEnumMemberDeclaration(node As CSS.EnumMemberDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim initializer As VBS.ExpressionSyntax = DirectCast(node.EqualsValue?.Value.Accept(Me), VBS.ExpressionSyntax)
                Dim attributeLists As New SyntaxList(Of VBS.AttributeListSyntax)
                For Each e As IndexClass(Of CSS.AttributeListSyntax) In node.AttributeLists.WithIndex
                    Dim attributeList As VBS.AttributeListSyntax = DirectCast(e.Value.Accept(Me), VBS.AttributeListSyntax)
                    If e.IsFirst AndAlso Not attributeList.ContainsCommentOrDirectiveTrivia Then
                        attributeList = attributeList.WithPrependedLeadingTrivia(VbEolTrivia)
                    End If
                    If Not e.IsLast Then
                        attributeList = attributeList.WithTrailingTrivia(attributeList.GetTrailingTrivia.WithLastLineContinuation)
                    End If
                    attributeLists = attributeLists.Add(attributeList)
                Next
                Return Factory.EnumMemberDeclaration(attributeLists, Me.GenerateSafeVbToken(node.Identifier, node), initializer:=If(initializer Is Nothing, Nothing, Factory.EqualsValue(initializer))).WithConvertedTriviaFrom(node)
            End Function

            Public Overrides Function VisitExplicitInterfaceSpecifier(node As CSS.ExplicitInterfaceSpecifierSyntax) As VB.VisualBasicSyntaxNode
                Return node.Name.Accept(Me)
            End Function

            Public Overrides Function VisitExternAliasDirective(node As CSS.ExternAliasDirectiveSyntax) As VB.VisualBasicSyntaxNode
                Return FlagUnsupportedStatements(node, "Extern Alias", commentOutOriginalStatements:=True)
            End Function

            Public Overrides Function VisitInterfaceDeclaration(node As CSS.InterfaceDeclarationSyntax) As VB.VisualBasicSyntaxNode
                SyncLock _originalRequest.UsedStacks
                    If _originalRequest.ImplementedMembers.Any Then
                        _originalRequest.ImplementedMembersStack.Push(_originalRequest.ImplementedMembers)
                        _originalRequest.ImplementedMembers = (New List(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol)))).ToImmutableArray
                    End If
                End SyncLock
                Dim listOfAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim modifiers As List(Of SyntaxToken) = ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.InterfaceOrModule).ToList
                If node.Modifiers.Contains(CS.SyntaxKind.UnsafeKeyword) Then
                    Return FlagUnsupportedStatements(node, "unsafe interfaces", commentOutOriginalStatements:=True)
                End If
                Dim members As New List(Of VBS.StatementSyntax)
                For Each e As IndexClass(Of CSS.MemberDeclarationSyntax) In node.Members.WithIndex
                    Dim statementNode As VBS.StatementSyntax
                    If IsInterfaceStaticMember(e.Value) Then
                        ' moved to the class that holds the static members of the interface
                        Continue For
                    ElseIf HasInterfaceMemberBody(e.Value) Then
                        ' VB interfaces can't contain implementations
                        statementNode = Me.ConvertDefaultInterfaceMember(e.Value)
                    Else
                        statementNode = DirectCast(e.Value.Accept(Me), VBS.StatementSyntax)
                    End If
                    Dim eventStatement As VBS.EventStatementSyntax = TryCast(statementNode, VBS.EventStatementSyntax)
                    If eventStatement IsNot Nothing Then
                        statementNode = RemovePrivateModifier(eventStatement)
                    End If
                    Dim propertyStatement As VBS.PropertyStatementSyntax = TryCast(statementNode, VBS.PropertyStatementSyntax)
                    If propertyStatement IsNot Nothing AndAlso propertyStatement.Modifiers.Any(VB.SyntaxKind.PrivateKeyword) Then
                        ' Interface members are always public
                        statementNode = propertyStatement.WithModifiers(Factory.TokenList(propertyStatement.Modifiers.Where(Function(t As SyntaxToken) Not t.IsKind(VB.SyntaxKind.PrivateKeyword))))
                    End If
                    If e.IsFirst AndAlso node.OpenBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                        members.Add(statementNode.WithPrependedLeadingTrivia(node.OpenBraceToken.LeadingTrivia.ConvertTriviaList()))
                    Else
                        members.Add(statementNode)
                    End If
                Next
                Dim staticsClass As VBS.StatementSyntax = Me.BuildInterfaceStaticsClass(node, modifiers)
                If staticsClass IsNot Nothing Then
                    _interfaceCompanions(node) = staticsClass
                End If
                Dim identifier As SyntaxToken = Me.GenerateSafeVbToken(node.Identifier, node)
                Dim typeParameterList As VBS.TypeParameterListSyntax = DirectCast(node.TypeParameterList?.Accept(Me), VBS.TypeParameterListSyntax)
                Dim statementLeadingTrivia As SyntaxTriviaList
                If node.Modifiers.Any AndAlso modifiers.Count = 0 Then
                    Return FlagUnsupportedStatements(node, "Directive within statement", commentOutOriginalStatements:=True)
                Else
                    statementLeadingTrivia = statementLeadingTrivia.Add(SpaceTrivia)
                End If
                Dim interfaceStatement As VBS.InterfaceStatementSyntax = DirectCast(
                                    Factory.InterfaceStatement(listOfAttributes,
                                                                    Factory.TokenList(modifiers),
                                                                    InterfaceKeyword.WithLeadingTrivia(statementLeadingTrivia),
                                                                    identifier,
                                                                    typeParameterList).RestructureAttributesAndModifiers(listOfAttributes.Any, modifiers.Any),
                                                                    VBS.InterfaceStatementSyntax
                                                               ).WithTrailingEol
                Dim [inherits] As New List(Of VBS.InheritsStatementSyntax)()
                Dim [implements] As New List(Of VBS.ImplementsStatementSyntax)()
                Dim movedTrailingTrivia As SyntaxTriviaList
                Me.ConvertBaseList(node, [inherits], [implements], movedTrailingTrivia)
                If movedTrailingTrivia.Any Then
                    Stop
                End If
                Dim inheritsStatementList As SyntaxList(Of VBS.InheritsStatementSyntax) = Factory.List([inherits])
                Dim implementsStatementList As SyntaxList(Of VBS.ImplementsStatementSyntax) = Factory.List([implements])
                Dim statementList As SyntaxList(Of VBS.StatementSyntax) = Factory.List(members)
                Dim endInterfaceStatement As VBS.EndBlockStatementSyntax = FactoryEndBlockStatement(VB.SyntaxKind.EndInterfaceStatement, InterfaceKeyword, node.CloseBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True))
                If node.Members.Count = 0 AndAlso node.OpenBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    ' what is before the open brace (the #endif of a header written once for each branch) has no member to go before
                    endInterfaceStatement = endInterfaceStatement.WithPrependedLeadingTrivia(node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False))
                End If

                Return Factory.InterfaceBlock(interfaceStatement,
                                              inheritsStatementList,
                                              implementsStatementList,
                                              statementList,
                                              endInterfaceStatement
                                             ).WithConvertedLeadingTriviaFrom(node)
            End Function

            Public Overrides Function VisitNamespaceDeclaration(node As CSS.NamespaceDeclarationSyntax) As VB.VisualBasicSyntaxNode
                SyncLock _originalRequest.UsedStacks
                    If _originalRequest.UsedStacks.Count > 0 Then
                        _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                    End If
                End SyncLock

                For Each [using] As CSS.UsingDirectiveSyntax In node.Usings
                    [using].Accept(Me)
                Next

                For Each extern As CSS.ExternAliasDirectiveSyntax In node.Externs
                    extern.Accept(Me)
                Next

                Dim newOpenBraceTrivia As SyntaxTriviaList = node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=True)
                Dim members As New List(Of VBS.StatementSyntax)

                For Each e As IndexClass(Of CSS.MemberDeclarationSyntax) In node.Members.WithIndex
                    _originalRequest.CancelToken.ThrowIfCancellationRequested()
                    Dim item As VBS.StatementSyntax = DirectCast(e.Value.Accept(Me), VBS.StatementSyntax)
                    If e.IsFirst AndAlso newOpenBraceTrivia.Any AndAlso newOpenBraceTrivia.ContainsCommentOrDirectiveTrivia Then
                        item = item.WithPrependedLeadingTrivia(newOpenBraceTrivia)
                    End If
                    members.Add(item)
                    Me.AddInterfaceStaticsClass(e.Value, members)
                    If e.IsLast Then
                        members(members.Count - 1) = members.Last.
                            WithAppendedTrailingTrivia(node.CloseBraceToken.LeadingTrivia.ConvertTriviaList()).
                            WithAppendedTrailingTrivia(node.CloseBraceToken.TrailingTrivia.ConvertTriviaList())
                    End If
                Next

                Return Factory.NamespaceBlock(Factory.NamespaceStatement(NamespaceKeyword,
                                                                         DirectCast(node.Name.Accept(Me), VBS.NameSyntax)
                                                                        ).WithTrailingEol(),
                                              Factory.List(members),
                                              Factory.EndNamespaceStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), NamespaceKeyword)
                                             ) _
                                            .WithConvertedLeadingTriviaFrom(node.NamespaceKeyword) _
                                            .WithUniqueLeadingTrivia(_vbHeaderLeadingTrivia) _
                                            .WithTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList)
            End Function

            ''' <summary>
            ''' C# 10 file-scoped namespace (namespace Foo;). Everything after it in the file belongs to the namespace.
            ''' </summary>
            Public Overrides Function VisitFileScopedNamespaceDeclaration(node As CSS.FileScopedNamespaceDeclarationSyntax) As VB.VisualBasicSyntaxNode
                SyncLock _originalRequest.UsedStacks
                    If _originalRequest.UsedStacks.Count > 0 Then
                        _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                    End If
                End SyncLock

                For Each [using] As CSS.UsingDirectiveSyntax In node.Usings
                    [using].Accept(Me)
                Next

                For Each extern As CSS.ExternAliasDirectiveSyntax In node.Externs
                    extern.Accept(Me)
                Next

                Dim members As New List(Of VBS.StatementSyntax)
                For Each m As CSS.MemberDeclarationSyntax In node.Members
                    _originalRequest.CancelToken.ThrowIfCancellationRequested()
                    Dim item As VBS.StatementSyntax = DirectCast(m.Accept(Me), VBS.StatementSyntax)
                    If item Is Nothing Then
                        members.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(m))
                    Else
                        members.AddRange(ReplaceOneStatementWithMarkedStatements(m, item))
                        Me.AddInterfaceStaticsClass(m, members)
                    End If
                Next

                Return Factory.NamespaceBlock(Factory.NamespaceStatement(NamespaceKeyword,
                                                                         DirectCast(node.Name.Accept(Me), VBS.NameSyntax)
                                                                        ).WithTrailingEol(),
                                              Factory.List(members),
                                              Factory.EndNamespaceStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), NamespaceKeyword).WithTrailingEol()
                                             ) _
                                            .WithConvertedLeadingTriviaFrom(node.NamespaceKeyword) _
                                            .WithUniqueLeadingTrivia(_vbHeaderLeadingTrivia)
            End Function

            ''' <summary>
            ''' #if SYSTEM_PRIVATE_CORELIB public #else internal #endif readonly struct S: the directives are put around the statement of the declaration,
            ''' the branch that is in use is the statement and the others are comments (a conversion with other symbols fills them in), as VB has no
            ''' directives in the middle of a statement. False when the modifiers have no such group.
            ''' </summary>
            Private Shared Function TryGetHeaderDirectives(modifiers As SyntaxTokenList, keyword As SyntaxToken, ByRef before As SyntaxTriviaList, ByRef after As SyntaxTriviaList) As Boolean
                Dim tokens As List(Of SyntaxToken) = modifiers.Concat({keyword}).ToList()
                Dim isIf As Func(Of SyntaxTrivia, Boolean) = Function(t As SyntaxTrivia) t.IsKind(CS.SyntaxKind.IfDirectiveTrivia)
                Dim isEndIf As Func(Of SyntaxTrivia, Boolean) = Function(t As SyntaxTrivia) t.IsKind(CS.SyntaxKind.EndIfDirectiveTrivia)
                If tokens.Count < 2 OrElse Not tokens(0).LeadingTrivia.Any(isIf) Then
                    Return False
                End If
                Dim ifCount As Integer = tokens.Sum(Function(t As SyntaxToken) t.LeadingTrivia.Where(isIf).Count())
                Dim endIfCount As Integer = tokens.Sum(Function(t As SyntaxToken) t.LeadingTrivia.Where(isEndIf).Count())
                ' the group begins before the first token and ends before a later one
                If ifCount <> endIfCount OrElse tokens(0).LeadingTrivia.Any(isEndIf) Then
                    Return False
                End If
                before = tokens(0).LeadingTrivia.ConvertTriviaListKeepingDirectives()
                after = New SyntaxTriviaList
                For index As Integer = 1 To tokens.Count - 1
                    If tokens(index).LeadingTrivia.Any(Function(t As SyntaxTrivia) t.IsKind(CS.SyntaxKind.IfDirectiveTrivia) OrElse t.IsKind(CS.SyntaxKind.ElseDirectiveTrivia) OrElse t.IsKind(CS.SyntaxKind.ElifDirectiveTrivia) OrElse t.IsKind(CS.SyntaxKind.EndIfDirectiveTrivia)) Then
                        after = after.AddRange(tokens(index).LeadingTrivia.ConvertTriviaListKeepingDirectives())
                    End If
                Next
                Return after.Any
            End Function

            Public Overrides Function VisitStructDeclaration(node As CSS.StructDeclarationSyntax) As VB.VisualBasicSyntaxNode
                Dim [inherits] As New List(Of VBS.InheritsStatementSyntax)
                Dim [implements] As New List(Of VBS.ImplementsStatementSyntax)
                If _originalRequest.ImplementedMembers.Any Then
                    _originalRequest.ImplementedMembersStack.Push(_originalRequest.ImplementedMembers)
                    _originalRequest.ImplementedMembers = (New List(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol)))).ToImmutableArray
                End If
                Dim movedTrailingTrivia As SyntaxTriviaList
                Me.ConvertBaseList(node, [inherits], [implements], movedTrailingTrivia, _originalRequest.ImplementedMembers)
                ' a structure in a Module is not one, its members stay Shared
                _isModuleStack.Push(False)
                Dim members As New List(Of VBS.StatementSyntax)
                members.AddRange(Me.BuildPrimaryConstructorMembers(node))
                For Each m As CSS.MemberDeclarationSyntax In node.Members
                    Dim item As VBS.StatementSyntax = DirectCast(m.Accept(Me), VBS.StatementSyntax)
                    If item Is Nothing Then
                        members.Add(Factory.EmptyStatement.WithConvertedTriviaFrom(m))
                    Else
                        members.AddRange(ReplaceOneStatementWithMarkedStatements(m, item))
                    End If
                Next
                Me.AddRemainingMarkedMethods(node, members)
                members.AddRange(Me.GetDefaultInterfaceMemberImplementations(node))
                SyncLock _originalRequest.UsedStacks
                    If _originalRequest.ImplementedMembersStack.Count > 0 Then
                        _originalRequest.ImplementedMembers = DirectCast(_originalRequest.ImplementedMembersStack.Pop, ImmutableArray(Of (type As INamedTypeSymbol, members As ImmutableArray(Of ISymbol))))
                    End If
                End SyncLock
                If members.Any Then
                    members(0) = members(0).WithPrependedLeadingTrivia(node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False))
                End If
                Dim listOfAttributes As SyntaxList(Of VBS.AttributeListSyntax) = Factory.List(node.AttributeLists.Select(Function(a As CSS.AttributeListSyntax) DirectCast(a.Accept(Me), VBS.AttributeListSyntax)))
                Dim typeParameterList As VBS.TypeParameterListSyntax = DirectCast(node.TypeParameterList?.Accept(Me), VBS.TypeParameterListSyntax)
                Dim modifiers As SyntaxTokenList = Factory.TokenList(ConvertModifiers(node.Modifiers, Me.IsModule, TokenContext.Struct))
                ' a modifier that has no VB equivalent (readonly) leaves its trivia on an empty token: it belongs before the whole declaration
                Dim droppedModifierTrivia As New List(Of SyntaxTrivia)
                For Each emptyToken As SyntaxToken In modifiers.Where(Function(t As SyntaxToken) t.IsKind(VB.SyntaxKind.EmptyToken))
                    droppedModifierTrivia.AddRange(emptyToken.LeadingTrivia)
                Next
                If droppedModifierTrivia.Count > 0 Then
                    modifiers = Factory.TokenList(modifiers.Where(Function(t As SyntaxToken) Not t.IsKind(VB.SyntaxKind.EmptyToken)))
                End If
                Dim structureStmt As VBS.StructureStatementSyntax
                structureStmt = DirectCast(Factory.StructureStatement(listOfAttributes,
                                                                            Factory.TokenList(modifiers),
                                                                            StructureKeyword.WithConvertedTriviaFrom(node.Keyword),
                                                                            Me.GenerateSafeVbToken(node.Identifier, node),
                                                                            typeParameterList
                                                                            ).RestructureAttributesAndModifiers(listOfAttributes.Any, modifiers.Any), VBS.StructureStatementSyntax).WithTrailingEol
                Dim headerBefore As SyntaxTriviaList
                Dim headerAfter As SyntaxTriviaList
                If TryGetHeaderDirectives(node.Modifiers, node.Keyword, headerBefore, headerAfter) Then
                    structureStmt = structureStmt.WithPrependedLeadingTrivia(headerBefore).WithTrailingTrivia(structureStmt.GetTrailingTrivia.AddRange(headerAfter))
                ElseIf droppedModifierTrivia.Count > 0 Then
                    structureStmt = structureStmt.WithPrependedLeadingTrivia(Factory.TriviaList(droppedModifierTrivia))
                End If

                Dim endStructure As VBS.EndBlockStatementSyntax = Factory.EndStructureStatement(EndKeyword.WithTrailingTrivia(SpaceTrivia), StructureKeyword).WithConvertedTriviaFrom(node.CloseBraceToken)
                If node.Members.Count = 0 AndAlso node.OpenBraceToken.LeadingTrivia.ContainsCommentOrDirectiveTrivia Then
                    ' what is before the open brace (the #endif of a header written once for each branch) has no member to go before
                    endStructure = endStructure.WithPrependedLeadingTrivia(node.OpenBraceToken.CollectConvertedTokenTrivia(getLeading:=True, getTrailing:=False))
                End If
                Dim structureBlock As VBS.StructureBlockSyntax = Factory.StructureBlock(
                                                    structureStmt,
                                                    Factory.List([inherits]),
                                                    Factory.List([implements]),
                                                    Factory.List(members),
                                                    endStructure
                                                    )
                Dim errorModifiers As New List(Of String)
                For Each t As SyntaxToken In node.Modifiers
                    Select Case t.Text
                        Case "unsafe"
                            errorModifiers.Add("unsafe")
                        Case "ref"
                            errorModifiers.Add("unsafe")
                    End Select
                Next

                ' These errors are handled elsewhere just ignore
                ReplaceOneStatementWithMarkedStatements(node, structureBlock)
                If errorModifiers.Any AndAlso (Not Me.IsRewriterOn(RewriterOptions.RefStructAsStructure) OrElse HasRefOrFixedFields(node)) Then
                    structureBlock = structureBlock.WithPrependedLeadingTrivia(Factory.CommentTrivia($"' TODO TASK: VB has no direct equivalent to C# {String.Join(" or ", errorModifiers)} Structure"))
                End If
                _isModuleStack.Pop()
                Return structureBlock
            End Function

            ''' <summary>The name of a type with its namespaces and containing types, and the type arguments in VB form. Nothing for a type that is not a plain named type.</summary>
            Private Shared Function QualifiedVbTypeName(type As INamedTypeSymbol, spansAreShims As Boolean) As String
                If type.IsTupleType OrElse type.SpecialType = SpecialType.System_Nullable_T OrElse type.IsAnonymousType Then
                    Return Nothing
                End If
                Dim prefix As String
                If spansAreShims AndAlso type.ContainingNamespace?.ToDisplayString() = "System" AndAlso (type.Name = "Span" OrElse type.Name = "ReadOnlySpan") AndAlso type.TypeArguments.Length = 1 Then
                    ' the Span of the project is the one that is written beside the converted code, in the root namespace, which an Imports reads first
                    prefix = ""
                ElseIf type.ContainingType IsNot Nothing Then
                    prefix = QualifiedVbTypeName(type.ContainingType, spansAreShims)
                    If prefix Is Nothing Then
                        Return Nothing
                    End If
                ElseIf type.ContainingNamespace IsNot Nothing AndAlso Not type.ContainingNamespace.IsGlobalNamespace Then
                    prefix = type.ContainingNamespace.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)
                Else
                    prefix = ""
                End If
                Dim name As String = type.Name
                If VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(name)) Then
                    name = $"[{name}]"
                End If
                If type.IsGenericType AndAlso type.TypeArguments.Length > 0 Then
                    Dim arguments As New List(Of String)
                    For Each argument As ITypeSymbol In type.TypeArguments
                        Dim named As INamedTypeSymbol = TryCast(argument, INamedTypeSymbol)
                        If named Is Nothing Then
                            Return Nothing
                        End If
                        Dim argumentText As String = QualifiedVbTypeName(named, spansAreShims)
                        If argumentText Is Nothing Then
                            Return Nothing
                        End If
                        arguments.Add(argumentText)
                    Next
                    name &= $"(Of {String.Join(", ", arguments)})"
                End If
                Return If(prefix.Length = 0, name, $"{prefix}.{name}")
            End Function

            Public Overrides Function VisitUsingDirective(node As CSS.UsingDirectiveSyntax) As VB.VisualBasicSyntaxNode
                If node.Alias IsNot Nothing AndAlso (TypeOf node.NamespaceOrType Is CSS.TupleTypeSyntax OrElse TypeOf node.NamespaceOrType Is CSS.ArrayTypeSyntax OrElse
                                                     TypeOf node.NamespaceOrType Is CSS.PointerTypeSyntax OrElse TypeOf node.NamespaceOrType Is CSS.NullableTypeSyntax OrElse
                                                     TypeOf node.NamespaceOrType Is CSS.FunctionPointerTypeSyntax) Then
                    Return FlagUnsupportedStatements(node, "using alias of a tuple, array, pointer or nullable type", commentOutOriginalStatements:=True)
                End If
                SyncLock _originalRequest.UsedStacks
                    If _usedIdentifiers.Any Then
                        _originalRequest.UsedStacks.Push(_usedIdentifiers)
                        _usedIdentifiers.Clear()
                    End If
                End SyncLock
                Dim importsName As VBS.NameSyntax
                Dim [alias] As VBS.ImportAliasClauseSyntax = Nothing
                Dim identifier As SyntaxToken
                If node.Alias IsNot Nothing Then
                    Dim aliasName As CSS.IdentifierNameSyntax = node.Alias.Name
                    identifier = Me.GenerateSafeVbToken(aliasName.Identifier, node, isQualifiedName:=False, isTypeName:=True)
                    If VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(aliasName.Identifier.ValueText)) Then
                        ' An alias named like a keyword is written in brackets, as its uses are
                        identifier = Factory.Identifier($"[{aliasName.Identifier.ValueText}]")
                    End If
                    [alias] = Factory.ImportAliasClause(identifier)
                End If
                importsName = DirectCast(node.Name.Accept(Me), VBS.NameSyntax)
                ' a using static inside a namespace names a type of it, the Imports above the namespace needs the whole name
                Dim staticInNamespace As Boolean = node.StaticKeyword.IsKind(CS.SyntaxKind.StaticKeyword) AndAlso TypeOf node.Parent Is CSS.BaseNamespaceDeclarationSyntax
                If (node.Alias IsNot Nothing OrElse staticInNamespace) AndAlso Me.IsRewriterOn(RewriterOptions.UsingAliasQualification) AndAlso (TypeOf node.Parent Is CSS.BaseNamespaceDeclarationSyntax OrElse _originalRequest.IsProjectConversion) Then
                    ' the alias is written above the namespace in VB, where the names of the namespace are not seen
                    Dim aliasedType As INamedTypeSymbol = TryCast(_semanticModel.GetSymbolInfo(node.NamespaceOrType).Symbol, INamedTypeSymbol)
                    Dim qualified As String = If(aliasedType Is Nothing OrElse aliasedType.TypeKind = TypeKind.Error, Nothing, QualifiedVbTypeName(aliasedType, _originalRequest.IsProjectConversion AndAlso Me.IsRewriterOn(RewriterOptions.SpanShim)))
                    If qualified IsNot Nothing Then
                        importsName = Factory.ParseName(qualified)
                    End If
                End If
                Dim importsNameString As String = importsName.ToString
                If [alias] Is Nothing AndAlso importsNameString.StartsWith("Global.", StringComparison.OrdinalIgnoreCase) Then
                    ' using global::System.Text: Imports starts from the root already
                    importsName = Factory.ParseName(importsNameString.Substring("Global.".Length))
                    importsNameString = importsName.ToString
                End If
                If importsName.IsKind(VB.SyntaxKind.IdentifierName) AndAlso
                        VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(importsNameString)) Then
                    importsName = Factory.IdentifierName($"[{importsNameString}]")
                ElseIf importsName.IsKind(VB.SyntaxKind.QualifiedName) AndAlso Not importsNameString.Contains("("c, StringComparison.Ordinal) Then
                    ' Imports Lib.Logging: only the first part can't be a keyword (after a dot one is fine, and Global stays as it is)
                    Dim parts() As String = importsNameString.Split("."c)
                    If Not parts(0).Equals("Global", StringComparison.OrdinalIgnoreCase) AndAlso VB.SyntaxFacts.IsKeywordKind(VB.SyntaxFacts.GetKeywordKind(parts(0))) Then
                        parts(0) = $"[{parts(0)}]"
                        importsName = Factory.ParseName(String.Join(".", parts))
                        importsNameString = importsName.ToString
                    End If
                End If

                Dim clause As VBS.ImportsClauseSyntax = Factory.SimpleImportsClause([alias], importsName)

                Dim import As VBS.ImportsStatementSyntax
                If _allImports.Any Then
                    import = Factory.ImportsStatement(Factory.SingletonSeparatedList(clause)).WithConvertedTriviaFrom(node)
                Else
                    import = Factory.ImportsStatement(Factory.SingletonSeparatedList(clause)) _
                                                    .WithConvertedLeadingTriviaFrom(node) _
                                                    .WithUniqueLeadingTrivia(_vbHeaderLeadingTrivia) _
                                                    .WithTrailingTrivia(node.GetTrailingTrivia.ConvertTriviaList)
                End If
                Dim matchNotFound As Boolean = True
                If _allImports.Any Then
                    For Each importStmt As VBS.ImportsStatementSyntax In _allImports
                        Dim importsClause As VBS.SimpleImportsClauseSyntax = DirectCast(importStmt.ImportsClauses(0), VBS.SimpleImportsClauseSyntax)
                        If importsClause.Alias IsNot Nothing AndAlso importsClause.Alias.ToString = [alias]?.ToString Then
                            matchNotFound = False
                            Exit For
                        ElseIf (importsClause.Alias Is Nothing) <> ([alias] Is Nothing) Then
                            ' an import with an alias and one without it are two imports, even for the same name
                            Continue For
                        Else
                            If importsClause.Name.ToString.RemoveBrackets = importsNameString.RemoveBrackets Then
                                matchNotFound = False
                                Exit For
                            End If
                            Dim namespaceDeclaration As CSS.NamespaceDeclarationSyntax = TryCast(node.Parent, CSS.NamespaceDeclarationSyntax)
                            If namespaceDeclaration IsNot Nothing Then
                                If TrimStart(importsClause.Name, $"{namespaceDeclaration.Name}.") = importsNameString.RemoveBrackets Then
                                    matchNotFound = False
                                End If
                            End If
                        End If
                    Next
                End If
                If matchNotFound Then
                    _allImports.Add(import)
                End If

                SyncLock _originalRequest.UsedStacks
                    If _originalRequest.UsedStacks.Count > 0 Then
                        _usedIdentifiers = DirectCast(_originalRequest.UsedStacks.Pop, Dictionary(Of String, SymbolTableEntry))
                    End If
                End SyncLock
                Return Nothing
            End Function

        End Class

    End Class

End Namespace
