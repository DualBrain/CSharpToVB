' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Threading
Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax

''' <summary>
''' The event hookups a WinForms designer writes in InitializeComponent (this.button1.Click += new EventHandler(this.button1_Click))
''' are written in Visual Basic as WithEvents fields and Handles clauses, as the Visual Basic designer does. The field is in one file
''' (Form1.Designer.cs) and the handler in another (Form1.cs), and every file is converted on its own, so the hookups of a whole
''' project are collected first, and both files are converted from what was found.
''' </summary>
Public NotInheritable Class DesignerWirings

    Private ReadOnly _fields As New HashSet(Of String)(StringComparer.Ordinal)
    Private ReadOnly _handlers As New Dictionary(Of String, List(Of (Field As String, [Event] As String)))(StringComparer.Ordinal)
    Private ReadOnly _wirings As New HashSet(Of String)(StringComparer.Ordinal)

    ''' <summary>The numbers a method or constructor of the project takes, by name: one list of parameter types for each declaration.</summary>
    Private ReadOnly _signatures As New Dictionary(Of String, List(Of SpecialType()))(StringComparer.Ordinal)

    ''' <summary>The structures of the project that have a constructor without parameters, by name: the name of the function that Visual Basic has instead of it.</summary>
    Private ReadOnly _structInitializers As New Dictionary(Of String, List(Of (Key As String, Name As String)))(StringComparer.Ordinal)

    ''' <summary>The folders whose files are left out, as when converting.</summary>
    Private Shared ReadOnly s_leftOut As String() = {"bin", "obj", "node_modules"}

    ''' <summary>Whether there is nothing found in the project that the conversion of a file needs.</summary>
    Public ReadOnly Property IsEmpty As Boolean
        Get
            Return _wirings.Count = 0 AndAlso _signatures.Count = 0 AndAlso _structInitializers.Count = 0
        End Get
    End Property

    ''' <summary>
    ''' The number type that every method or constructor of the project with this name and this many parameters takes at the position,
    ''' for a call the file's own compilation can't resolve because the method is in another file. None when the declarations
    ''' disagree, the parameter is not a number, or there is no such method.
    ''' </summary>
    Public Function ParameterNumberType(name As String, parameterCount As Integer, index As Integer) As SpecialType
        Dim declarations As List(Of SpecialType()) = Nothing
        If Not _signatures.TryGetValue(name, declarations) Then
            Return SpecialType.None
        End If
        Dim found As SpecialType = SpecialType.None
        Dim any As Boolean = False
        For Each parameters As SpecialType() In declarations
            If parameters.Length <> parameterCount Then
                Continue For
            End If
            If any AndAlso parameters(index) <> found Then
                Return SpecialType.None
            End If
            found = parameters(index)
            any = True
        Next
        Return found
    End Function

    Private Shared Function NumberType(type As CSS.TypeSyntax) As SpecialType
        Dim predefined As CSS.PredefinedTypeSyntax = TryCast(type, CSS.PredefinedTypeSyntax)
        If predefined Is Nothing Then
            Return SpecialType.None
        End If
        Select Case CS.CSharpExtensions.Kind(predefined.Keyword)
            Case CS.SyntaxKind.SByteKeyword : Return SpecialType.System_SByte
            Case CS.SyntaxKind.ByteKeyword : Return SpecialType.System_Byte
            Case CS.SyntaxKind.ShortKeyword : Return SpecialType.System_Int16
            Case CS.SyntaxKind.UShortKeyword : Return SpecialType.System_UInt16
            Case CS.SyntaxKind.IntKeyword : Return SpecialType.System_Int32
            Case CS.SyntaxKind.UIntKeyword : Return SpecialType.System_UInt32
            Case CS.SyntaxKind.LongKeyword : Return SpecialType.System_Int64
            Case CS.SyntaxKind.ULongKeyword : Return SpecialType.System_UInt64
            Case CS.SyntaxKind.FloatKeyword : Return SpecialType.System_Single
            Case CS.SyntaxKind.DoubleKeyword : Return SpecialType.System_Double
            Case CS.SyntaxKind.DecimalKeyword : Return SpecialType.System_Decimal
            Case Else : Return SpecialType.None
        End Select
    End Function

    Private Sub AddSignature(name As String, parameters As CSS.ParameterListSyntax)
        If parameters Is Nothing Then
            Return
        End If
        Dim types As SpecialType() = parameters.Parameters.Select(Function(p As CSS.ParameterSyntax) If(p.Modifiers.Count = 0, NumberType(p.Type), SpecialType.None)).ToArray
        Dim list As List(Of SpecialType()) = Nothing
        If Not _signatures.TryGetValue(name, list) Then
            list = New List(Of SpecialType())
            _signatures.Add(name, list)
        End If
        list.Add(types)
    End Sub

    ''' <summary>Whether the field of the type is declared WithEvents.</summary>
    ''' <summary>
    ''' The name of the function that is the constructor without parameters of the structure of the project that a type name in a
    ''' node means: the one of the namespace it is written in or an outer one, or the one the qualified name says. Nothing when the
    ''' structure has none, or it is not known which structure the name means.
    ''' </summary>
    Public Function StructInitializerName(typeName As CSS.TypeSyntax, useSite As SyntaxNode) As String
        Dim qualified As CSS.QualifiedNameSyntax = TryCast(typeName, CSS.QualifiedNameSyntax)
        Dim simple As String = If(qualified IsNot Nothing, qualified.Right.Identifier.ValueText, TryCast(typeName, CSS.IdentifierNameSyntax)?.Identifier.ValueText)
        Dim candidates As List(Of (Key As String, Name As String)) = Nothing
        If simple Is Nothing OrElse Not _structInitializers.TryGetValue(simple, candidates) Then
            Return Nothing
        End If
        If candidates.Count = 1 Then
            Return candidates(0).Name
        End If
        Dim useSiteKey As String = TypeKey(useSite)
        Dim best As (Key As String, Name As String) = Nothing
        Dim bestLength As Integer = -1
        Dim ties As Integer = 0
        For Each candidate As (Key As String, Name As String) In candidates
            Dim container As String = candidate.Key.Substring(0, Math.Max(0, candidate.Key.Length - simple.Length - 1))
            Dim matches As Boolean
            If qualified IsNot Nothing Then
                Dim written As String = qualified.Left.ToString()
                matches = container = written OrElse container.EndsWith("." & written, StringComparison.Ordinal)
            Else
                matches = container.Length = 0 OrElse useSiteKey = container OrElse useSiteKey.StartsWith(container & ".", StringComparison.Ordinal)
            End If
            If Not matches Then
                Continue For
            End If
            If container.Length > bestLength Then
                best = candidate
                bestLength = container.Length
                ties = 1
            ElseIf container.Length = bestLength Then
                ties += 1
            End If
        Next
        Return If(ties = 1, best.Name, Nothing)
    End Function

    ''' <summary>The name of the structure with its namespaces and the types it is nested in.</summary>
    Private Shared Function StructKey(declaration As CSS.StructDeclarationSyntax) As String
        Dim container As String = TypeKey(declaration)
        Return If(container.Length = 0, declaration.Identifier.ValueText, container & "." & declaration.Identifier.ValueText)
    End Function

    ''' <summary>The name of the function of a structure that is its constructor without parameters.</summary>
    Public Shared Function InitializerFunctionName(declaration As CSS.StructDeclarationSyntax) As String
        Dim members As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each member As CSS.MemberDeclarationSyntax In declaration.Members
            Select Case True
                Case TypeOf member Is CSS.FieldDeclarationSyntax
                    For Each variable As CSS.VariableDeclaratorSyntax In DirectCast(member, CSS.FieldDeclarationSyntax).Declaration.Variables
                        members.Add(variable.Identifier.ValueText)
                    Next
                Case TypeOf member Is CSS.MethodDeclarationSyntax
                    members.Add(DirectCast(member, CSS.MethodDeclarationSyntax).Identifier.ValueText)
                Case TypeOf member Is CSS.PropertyDeclarationSyntax
                    members.Add(DirectCast(member, CSS.PropertyDeclarationSyntax).Identifier.ValueText)
                Case TypeOf member Is CSS.EventFieldDeclarationSyntax
                    For Each variable As CSS.VariableDeclaratorSyntax In DirectCast(member, CSS.EventFieldDeclarationSyntax).Declaration.Variables
                        members.Add(variable.Identifier.ValueText)
                    Next
            End Select
        Next
        Dim name As String = "CreateDefault"
        Dim number As Integer = 1
        Do While members.Contains(name)
            name = $"CreateDefault{number}"
            number += 1
        Loop
        Return name
    End Function

    Public Function IsWithEventsField(typeKey As String, fieldName As String) As Boolean
        Return _fields.Contains($"{typeKey}|{fieldName}")
    End Function

    ''' <summary>The events a method of the type handles, as (field, event) pairs.</summary>
    Public Function HandledEvents(typeKey As String, methodName As String) As IReadOnlyList(Of (Field As String, [Event] As String))
        Dim found As List(Of (Field As String, [Event] As String)) = Nothing
        If _handlers.TryGetValue($"{typeKey}|{methodName}", found) Then
            Return found
        End If
        Return Array.Empty(Of (Field As String, [Event] As String))()
    End Function

    ''' <summary>Whether the statement is a hookup that is written as Handles, and so is left out of InitializeComponent.</summary>
    Public Function IsHandledWiring(statement As CSS.ExpressionStatementSyntax) As Boolean
        Dim field As String = Nothing
        Dim eventName As String = Nothing
        Dim method As String = Nothing
        If Not TryParseWiring(statement, field, eventName, method) Then
            Return False
        End If
        Dim owner As CSS.MethodDeclarationSyntax = statement.Ancestors().OfType(Of CSS.MethodDeclarationSyntax).FirstOrDefault
        If owner Is Nothing OrElse owner.Identifier.ValueText <> "InitializeComponent" OrElse owner.Body Is Nothing OrElse Not owner.Body.Statements.Contains(statement) Then
            Return False
        End If
        Return _wirings.Contains($"{TypeKey(statement)}|{field}|{eventName}|{method}")
    End Function

    ''' <summary>
    ''' The name of the type a node is in, with its namespaces and the types it is nested in. Nothing is known about the
    ''' types, so a type that is written in two files has the same key in both.
    ''' </summary>
    Public Shared Function TypeKey(node As SyntaxNode) As String
        Dim parts As New List(Of String)
        For Each ancestor As SyntaxNode In node.Ancestors()
            Dim typeDeclaration As CSS.BaseTypeDeclarationSyntax = TryCast(ancestor, CSS.BaseTypeDeclarationSyntax)
            If typeDeclaration IsNot Nothing Then
                parts.Add(typeDeclaration.Identifier.ValueText)
                Continue For
            End If
            Dim namespaceDeclaration As CSS.BaseNamespaceDeclarationSyntax = TryCast(ancestor, CSS.BaseNamespaceDeclarationSyntax)
            If namespaceDeclaration IsNot Nothing Then
                parts.Add(namespaceDeclaration.Name.ToString())
            End If
        Next
        parts.Reverse()
        Return String.Join(".", parts)
    End Function

    ''' <summary>this.button1.Click += new EventHandler(this.button1_Click), also written without this and without new EventHandler.</summary>
    Public Shared Function TryParseWiring(statement As CSS.ExpressionStatementSyntax, ByRef field As String, ByRef eventName As String, ByRef method As String) As Boolean
        field = Nothing
        eventName = Nothing
        method = Nothing
        Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(statement.Expression, CSS.AssignmentExpressionSyntax)
        If assignment Is Nothing OrElse Not assignment.IsKind(CS.SyntaxKind.AddAssignmentExpression) Then
            Return False
        End If
        Dim target As CSS.MemberAccessExpressionSyntax = TryCast(assignment.Left, CSS.MemberAccessExpressionSyntax)
        If target Is Nothing OrElse Not target.IsKind(CS.SyntaxKind.SimpleMemberAccessExpression) OrElse Not TypeOf target.Name Is CSS.IdentifierNameSyntax Then
            Return False
        End If
        field = OwnMemberName(target.Expression)
        If field Is Nothing Then
            Return False
        End If
        eventName = target.Name.Identifier.ValueText
        Dim handler As CSS.ExpressionSyntax = assignment.Right
        Dim creation As CSS.ObjectCreationExpressionSyntax = TryCast(handler, CSS.ObjectCreationExpressionSyntax)
        If creation IsNot Nothing Then
            If creation.ArgumentList Is Nothing OrElse creation.ArgumentList.Arguments.Count <> 1 OrElse creation.Initializer IsNot Nothing Then
                Return False
            End If
            handler = creation.ArgumentList.Arguments(0).Expression
        End If
        method = OwnMemberName(handler)
        Return method IsNot Nothing
    End Function

    ''' <summary>x or this.x, the name of a member of the type itself.</summary>
    Private Shared Function OwnMemberName(expression As CSS.ExpressionSyntax) As String
        Dim simple As CSS.IdentifierNameSyntax = TryCast(expression, CSS.IdentifierNameSyntax)
        If simple IsNot Nothing Then
            Return simple.Identifier.ValueText
        End If
        Dim access As CSS.MemberAccessExpressionSyntax = TryCast(expression, CSS.MemberAccessExpressionSyntax)
        If access IsNot Nothing AndAlso access.IsKind(CS.SyntaxKind.SimpleMemberAccessExpression) AndAlso
           TypeOf access.Expression Is CSS.ThisExpressionSyntax AndAlso TypeOf access.Name Is CSS.IdentifierNameSyntax Then
            Return access.Name.Identifier.ValueText
        End If
        Return Nothing
    End Function

    ''' <summary>
    ''' Finds the hookups in the C# files of a folder (the files that are not left out when converting).
    ''' </summary>
    Public Shared Function Scan(folder As String, skipAutoGenerated As Boolean, cancelToken As CancellationToken) As DesignerWirings
        Dim files As New List(Of String)
        Try
            For Each csFile As String In Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
                Dim relative As String() = Path.GetRelativePath(folder, csFile).Split(Path.DirectorySeparatorChar)
                If relative.Take(relative.Length - 1).Any(Function(part As String) s_leftOut.Contains(part, StringComparer.OrdinalIgnoreCase) OrElse (part.Length > 1 AndAlso part(0) = "."c)) Then
                    Continue For
                End If
                files.Add(csFile)
            Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            ' what can't be read has no hookups
        End Try
        Dim trees As New List(Of SyntaxTree)
        For Each csFile As String In files
            cancelToken.ThrowIfCancellationRequested()
            Try
                Dim tree As SyntaxTree = CS.CSharpSyntaxTree.ParseText(File.ReadAllText(csFile))
                ' a file that is not converted does not get its fields declared WithEvents
                If skipAutoGenerated AndAlso tree.IsGeneratedCode(Function(t As SyntaxTrivia) As Boolean
                                                                      Return t.IsComment OrElse t.IsRegularOrDocComment
                                                                  End Function, cancelToken) Then
                    Continue For
                End If
                trees.Add(tree)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                ' skipped
            End Try
        Next
        Return FromTrees(trees)
    End Function

    ''' <summary>Finds the hookups in syntax trees, which are all the files of one project.</summary>
    Private Function StructEntries(owner As CSS.StructDeclarationSyntax) As List(Of (Key As String, Name As String))
        Dim entries As List(Of (Key As String, Name As String)) = Nothing
        If Not _structInitializers.TryGetValue(owner.Identifier.ValueText, entries) Then
            entries = New List(Of (Key As String, Name As String))
            _structInitializers(owner.Identifier.ValueText) = entries
        End If
        Dim key As String = StructKey(owner)
        If Not entries.Any(Function(e As (Key As String, Name As String)) e.Key = key) Then
            entries.Add((key, Nothing))
        End If
        Return entries
    End Function

    Public Shared Function FromTrees(trees As IEnumerable(Of SyntaxTree)) As DesignerWirings
        Dim result As New DesignerWirings
        Dim fieldCounts As New Dictionary(Of String, Integer)(StringComparer.Ordinal)
        Dim eligibleFields As New HashSet(Of String)(StringComparer.Ordinal)
        Dim methodCounts As New Dictionary(Of String, Integer)(StringComparer.Ordinal)
        Dim eligibleMethods As New HashSet(Of String)(StringComparer.Ordinal)
        Dim initializers As New List(Of CSS.MethodDeclarationSyntax)
        For Each tree As SyntaxTree In trees
            For Each member As SyntaxNode In tree.GetRoot().DescendantNodes()
                Dim fieldDeclaration As CSS.FieldDeclarationSyntax = TryCast(member, CSS.FieldDeclarationSyntax)
                If fieldDeclaration IsNot Nothing Then
                    Dim key As String = TypeKey(fieldDeclaration)
                    For Each variable As CSS.VariableDeclaratorSyntax In fieldDeclaration.Declaration.Variables
                        Dim name As String = $"{key}|{variable.Identifier.ValueText}"
                        fieldCounts(name) = fieldCounts.GetValueOrDefault(name) + 1
                        If CanBeWithEvents(fieldDeclaration) Then
                            eligibleFields.Add(name)
                        End If
                    Next
                    Continue For
                End If
                Dim structDeclaration As CSS.StructDeclarationSyntax = TryCast(member, CSS.StructDeclarationSyntax)
                If structDeclaration IsNot Nothing Then
                    result.StructEntries(structDeclaration)
                    Continue For
                End If
                Dim constructorDeclaration As CSS.ConstructorDeclarationSyntax = TryCast(member, CSS.ConstructorDeclarationSyntax)
                If constructorDeclaration IsNot Nothing Then
                    result.AddSignature(constructorDeclaration.Identifier.ValueText, constructorDeclaration.ParameterList)
                    Dim owner As CSS.StructDeclarationSyntax = TryCast(constructorDeclaration.Parent, CSS.StructDeclarationSyntax)
                    If owner IsNot Nothing AndAlso constructorDeclaration.ParameterList.Parameters.Count = 0 AndAlso Not constructorDeclaration.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.StaticKeyword)) AndAlso
                       constructorDeclaration.Body IsNot Nothing AndAlso constructorDeclaration.Initializer Is Nothing AndAlso Not constructorDeclaration.Body.DescendantNodes().OfType(Of CSS.ReturnStatementSyntax).Any Then
                        Dim entries As List(Of (Key As String, Name As String)) = result.StructEntries(owner)
                        Dim index As Integer = entries.FindIndex(Function(e As (Key As String, Name As String)) e.Key = StructKey(owner))
                        entries(index) = (entries(index).Key, InitializerFunctionName(owner))
                    End If
                    Continue For
                End If
                Dim methodDeclaration As CSS.MethodDeclarationSyntax = TryCast(member, CSS.MethodDeclarationSyntax)
                If methodDeclaration IsNot Nothing Then
                    result.AddSignature(methodDeclaration.Identifier.ValueText, methodDeclaration.ParameterList)
                    Dim name As String = $"{TypeKey(methodDeclaration)}|{methodDeclaration.Identifier.ValueText}"
                    methodCounts(name) = methodCounts.GetValueOrDefault(name) + 1
                    If CanHandle(methodDeclaration) Then
                        eligibleMethods.Add(name)
                    End If
                    If methodDeclaration.Identifier.ValueText = "InitializeComponent" AndAlso methodDeclaration.Body IsNot Nothing Then
                        initializers.Add(methodDeclaration)
                    End If
                End If
            Next
        Next
        For Each initializer As CSS.MethodDeclarationSyntax In initializers
            Dim typeKey1 As String = TypeKey(initializer)
            Dim statements As SyntaxList(Of CSS.StatementSyntax) = initializer.Body.Statements
            For index As Integer = 0 To statements.Count - 1
                Dim statement As CSS.ExpressionStatementSyntax = TryCast(statements(index), CSS.ExpressionStatementSyntax)
                Dim field As String = Nothing
                Dim eventName As String = Nothing
                Dim method As String = Nothing
                If statement Is Nothing OrElse Not TryParseWiring(statement, field, eventName, method) Then
                    Continue For
                End If
                Dim fieldKey As String = $"{typeKey1}|{field}"
                Dim methodKey As String = $"{typeKey1}|{method}"
                If fieldCounts.GetValueOrDefault(fieldKey) <> 1 OrElse Not eligibleFields.Contains(fieldKey) OrElse
                   methodCounts.GetValueOrDefault(methodKey) <> 1 OrElse Not eligibleMethods.Contains(methodKey) Then
                    Continue For
                End If
                If SetsPropertyThatRaises(statements, index, field, eventName) Then
                    Continue For
                End If
                If Not result._wirings.Add($"{typeKey1}|{field}|{eventName}|{method}") Then
                    Continue For
                End If
                result._fields.Add(fieldKey)
                Dim list As List(Of (Field As String, [Event] As String)) = Nothing
                If Not result._handlers.TryGetValue(methodKey, list) Then
                    list = New List(Of (Field As String, [Event] As String))
                    result._handlers.Add(methodKey, list)
                End If
                list.Add((field, eventName))
            Next
        Next
        Return result
    End Function

    Private Shared Function CanBeWithEvents(field As CSS.FieldDeclarationSyntax) As Boolean
        If field.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.StaticKeyword) OrElse m.IsKind(CS.SyntaxKind.ReadOnlyKeyword) OrElse
                                                         m.IsKind(CS.SyntaxKind.ConstKeyword) OrElse m.IsKind(CS.SyntaxKind.VolatileKeyword) OrElse
                                                         m.IsKind(CS.SyntaxKind.FixedKeyword) OrElse m.IsKind(CS.SyntaxKind.UnsafeKeyword)) Then
            Return False
        End If
        Return TypeOf field.Declaration.Type Is CSS.IdentifierNameSyntax OrElse TypeOf field.Declaration.Type Is CSS.QualifiedNameSyntax OrElse
               TypeOf field.Declaration.Type Is CSS.GenericNameSyntax OrElse TypeOf field.Declaration.Type Is CSS.AliasQualifiedNameSyntax
    End Function

    Private Shared Function CanHandle(method As CSS.MethodDeclarationSyntax) As Boolean
        Dim returnsVoid As Boolean = TypeOf method.ReturnType Is CSS.PredefinedTypeSyntax AndAlso DirectCast(method.ReturnType, CSS.PredefinedTypeSyntax).Keyword.IsKind(CS.SyntaxKind.VoidKeyword)
        Return returnsVoid AndAlso method.TypeParameterList Is Nothing AndAlso method.ExplicitInterfaceSpecifier Is Nothing AndAlso method.Body IsNot Nothing AndAlso
               Not method.Modifiers.Any(Function(m As SyntaxToken) m.IsKind(CS.SyntaxKind.PartialKeyword) OrElse m.IsKind(CS.SyntaxKind.AbstractKeyword) OrElse
                                                                  m.IsKind(CS.SyntaxKind.ExternKeyword) OrElse m.IsKind(CS.SyntaxKind.UnsafeKeyword))
    End Function

    ''' <summary>
    ''' A field that is WithEvents has its handlers from the moment it is assigned, where the designer of C# hooks them up after the
    ''' properties of the control are set. A property that raises the event when it is set (Text raises TextChanged) would then call
    ''' the handler while the form is still being built, so such a hookup stays as it is.
    ''' </summary>
    Private Shared Function SetsPropertyThatRaises(statements As SyntaxList(Of CSS.StatementSyntax), wiringIndex As Integer, field As String, eventName As String) As Boolean
        Dim raisedBy As New List(Of String)
        If eventName.EndsWith("Changed", StringComparison.Ordinal) AndAlso eventName.Length > "Changed".Length Then
            raisedBy.Add(eventName.Substring(0, eventName.Length - "Changed".Length))
        End If
        Select Case eventName
            Case "Resize", "SizeChanged", "ClientSizeChanged"
                raisedBy.AddRange({"Size", "ClientSize", "Width", "Height", "MinimumSize", "MaximumSize"})
            Case "Move", "LocationChanged"
                raisedBy.AddRange({"Location", "Left", "Top"})
        End Select
        If raisedBy.Count = 0 Then
            Return False
        End If
        For index As Integer = 0 To wiringIndex - 1
            Dim expression As CSS.ExpressionStatementSyntax = TryCast(statements(index), CSS.ExpressionStatementSyntax)
            Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(expression?.Expression, CSS.AssignmentExpressionSyntax)
            Dim target As CSS.MemberAccessExpressionSyntax = TryCast(assignment?.Left, CSS.MemberAccessExpressionSyntax)
            If target IsNot Nothing AndAlso OwnMemberName(target.Expression) = field AndAlso raisedBy.Contains(target.Name.Identifier.ValueText) Then
                Return True
            End If
        Next
        Return False
    End Function

End Class
