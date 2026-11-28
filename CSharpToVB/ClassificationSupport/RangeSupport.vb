' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Classification
Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.CSharp.Syntax
Imports VBK = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Microsoft.CodeAnalysis.Formatting
Imports Microsoft.CodeAnalysis.Text

Public Module RangeSupport

    <Extension>
    Private Function AdjustAdditiveSpans(spans As IEnumerable(Of ClassifiedSpan)) As List(Of ClassifiedSpan)
        Dim newSpans As New List(Of ClassifiedSpan)
        If Not spans.Any Then Return newSpans
        Dim currentSpan As ClassifiedSpan = spans(0)
        Dim i As Integer = 0
        While i <= spans.Count - 1
            Try
                ' ReSharper disable once PossibleMultipleEnumeration
                Dim nextSpan As ClassifiedSpan = spans.GetForwardItem(i, 1)
                If ClassificationTypeNames.AdditiveTypeNames.Contains(currentSpan.ClassificationType) Then
                    i += 1
                    currentSpan = nextSpan
                    Continue While
                End If
                Dim newSpan As ClassifiedSpan

                If i = spans.Count - 1 Then
                    If spans(i).TextSpan.End < currentSpan.TextSpan.End Then
                        newSpans.Add(currentSpan)
                    Else
                        newSpans.Add(spans(i))
                    End If
                    Exit While
                End If
                If currentSpan.TextSpan.Length = 0 OrElse
                currentSpan.TextSpan.End <= nextSpan.TextSpan.Start Then
                    newSpans.Add(currentSpan)
                    currentSpan = nextSpan
                    i += 1
                    Continue While
                End If
                newSpan = New ClassifiedSpan(currentSpan.ClassificationType, New TextSpan(currentSpan.TextSpan.Start, nextSpan.TextSpan.Start - currentSpan.TextSpan.Start))
                newSpans.Add(newSpan)
                newSpans.Add(nextSpan)
                Dim length As Integer = currentSpan.TextSpan.Length - (newSpan.TextSpan.Length + nextSpan.TextSpan.Length)
                If length < 0 Then
                    currentSpan = nextSpan
                Else
                    currentSpan = New ClassifiedSpan(currentSpan.ClassificationType, New TextSpan(nextSpan.TextSpan.End, length))
                End If
                i += 1
            Catch ex As ObjectDisposedException
                End
            Catch ex As Exception
                Stop
            End Try
        End While
        Return newSpans
    End Function

    Private Iterator Function FillGaps(text As SourceText, ranges As IEnumerable(Of Range)) As IEnumerable(Of Range)
        Const whitespaceClassification As String = Nothing

        Dim current As Integer = 0
        Dim previous As Range = Nothing

        For Each range As Range In ranges
            Dim start As Integer = range.TextSpan.Start
            If start > current Then
                Yield New Range(whitespaceClassification, TextSpan.FromBounds(current, start), text)
            End If

            If previous Is Nothing OrElse range.TextSpan <> previous.TextSpan Then
                Yield range
            End If

            previous = range
            current = range.TextSpan.End
        Next

        If current < text.Length Then
            Yield New Range(whitespaceClassification, TextSpan.FromBounds(current, text.Length), text)
        End If
    End Function

    <Extension>
    Friend Function GetForwardItem(Of T)(listOfT As IEnumerable(Of T), index As Integer, lookAhead As Integer) As T
        Dim finalIndex As Integer = index + lookAhead
        If finalIndex < 0 Then
            Return Nothing
        End If
        Return If(finalIndex < listOfT.Count, listOfT(finalIndex), Nothing)
    End Function

    ''' <summary>
    ''' Names that could not be resolved (their assembly is not known here) are left as plain identifiers by the classifier.
    ''' The syntax still says what most of them are, which is what an editor shows for them.
    ''' </summary>
    Private Function RefineIdentifiers(root As SyntaxNode, spans As List(Of ClassifiedSpan)) As List(Of ClassifiedSpan)
        Dim refined As New List(Of ClassifiedSpan)(spans.Count)
        For Each span As ClassifiedSpan In spans
            If span.ClassificationType = ClassificationTypeNames.Keyword Then
                Dim keywordKind As SyntaxKind = root.FindToken(span.TextSpan.Start).Kind()
                Select Case keywordKind
                    Case SyntaxKind.UsingKeyword
                        refined.Add(New ClassifiedSpan(ClassificationTypeNames.ControlKeyword, span.TextSpan))
                        Continue For
                    Case SyntaxKind.NamespaceKeyword, SyntaxKind.ClassKeyword, SyntaxKind.StructKeyword, SyntaxKind.InterfaceKeyword,
                         SyntaxKind.EnumKeyword, SyntaxKind.RecordKeyword, SyntaxKind.DelegateKeyword, SyntaxKind.VoidKeyword
                        refined.Add(New ClassifiedSpan("keyword - declaration", span.TextSpan))
                        Continue For
                    Case Else
                        If SyntaxFacts.IsPredefinedType(keywordKind) Then
                            refined.Add(New ClassifiedSpan("keyword - declaration", span.TextSpan))
                            Continue For
                        End If
                End Select
            End If
            ' only where a name is declared does it stand out, where it is used it is plain text
            If span.ClassificationType = ClassificationTypeNames.FieldName OrElse
               span.ClassificationType = ClassificationTypeNames.LocalName OrElse
               span.ClassificationType = ClassificationTypeNames.ParameterName OrElse
               span.ClassificationType = ClassificationTypeNames.PropertyName Then
                If TypeOf root.FindToken(span.TextSpan.Start).Parent Is IdentifierNameSyntax Then
                    refined.Add(New ClassifiedSpan(ClassificationTypeNames.Identifier, span.TextSpan))
                    Continue For
                End If
            End If
            If span.ClassificationType = ClassificationTypeNames.Identifier Then
                Dim name As String = GetSyntacticClassification(root.FindToken(span.TextSpan.Start).Parent)
                If name IsNot Nothing Then
                    refined.Add(New ClassifiedSpan(name, span.TextSpan))
                    Continue For
                End If
            End If
            refined.Add(span)
        Next
        Return refined
    End Function

    ''' <summary>
    ''' The same refinement for Visual Basic: declaration keywords, used names as plain text and the names the classifier could not resolve.
    ''' </summary>
    Private Function RefineVisualBasic(root As SyntaxNode, spans As List(Of ClassifiedSpan)) As List(Of ClassifiedSpan)
        Dim refined As New List(Of ClassifiedSpan)(spans.Count)
        For Each span As ClassifiedSpan In spans
            Dim token As SyntaxToken = root.FindToken(span.TextSpan.Start)
            Dim kind As VBK.SyntaxKind = CType(token.RawKind, VBK.SyntaxKind)
            If span.ClassificationType = ClassificationTypeNames.Keyword Then
                Select Case kind
                    Case VBK.SyntaxKind.ImportsKeyword
                        refined.Add(New ClassifiedSpan(ClassificationTypeNames.ControlKeyword, span.TextSpan))
                        Continue For
                    Case VBK.SyntaxKind.NamespaceKeyword, VBK.SyntaxKind.ClassKeyword, VBK.SyntaxKind.StructureKeyword, VBK.SyntaxKind.InterfaceKeyword,
                         VBK.SyntaxKind.EnumKeyword, VBK.SyntaxKind.ModuleKeyword, VBK.SyntaxKind.DelegateKeyword, VBK.SyntaxKind.SubKeyword,
                         VBK.SyntaxKind.BooleanKeyword, VBK.SyntaxKind.ByteKeyword, VBK.SyntaxKind.SByteKeyword, VBK.SyntaxKind.CharKeyword,
                         VBK.SyntaxKind.DateKeyword, VBK.SyntaxKind.DecimalKeyword, VBK.SyntaxKind.DoubleKeyword, VBK.SyntaxKind.IntegerKeyword,
                         VBK.SyntaxKind.LongKeyword, VBK.SyntaxKind.ObjectKeyword, VBK.SyntaxKind.ShortKeyword, VBK.SyntaxKind.SingleKeyword,
                         VBK.SyntaxKind.StringKeyword, VBK.SyntaxKind.UIntegerKeyword, VBK.SyntaxKind.ULongKeyword, VBK.SyntaxKind.UShortKeyword
                        refined.Add(New ClassifiedSpan("keyword - declaration", span.TextSpan))
                        Continue For
                End Select
            End If
            If span.ClassificationType = ClassificationTypeNames.FieldName OrElse
               span.ClassificationType = ClassificationTypeNames.LocalName OrElse
               span.ClassificationType = ClassificationTypeNames.ParameterName OrElse
               span.ClassificationType = ClassificationTypeNames.PropertyName Then
                If TypeOf token.Parent Is VBS.IdentifierNameSyntax Then
                    refined.Add(New ClassifiedSpan(ClassificationTypeNames.Identifier, span.TextSpan))
                    Continue For
                End If
            End If
            If span.ClassificationType = ClassificationTypeNames.Identifier Then
                Dim name As String = GetVisualBasicClassification(token.Parent)
                If name IsNot Nothing Then
                    refined.Add(New ClassifiedSpan(name, span.TextSpan))
                    Continue For
                End If
            End If
            refined.Add(span)
        Next
        Return refined
    End Function

    Private Function GetVisualBasicClassification(node As SyntaxNode) As String
        Dim identifier As VBS.SimpleNameSyntax = TryCast(node, VBS.SimpleNameSyntax)
        If identifier Is Nothing Then Return Nothing
        Dim parent As SyntaxNode = identifier.Parent
        If TypeOf parent Is VBS.QualifiedNameSyntax Then
            Dim top As SyntaxNode = parent
            While TypeOf top.Parent Is VBS.QualifiedNameSyntax
                top = top.Parent
            End While
            If TypeOf top.Parent Is VBS.SimpleImportsClauseSyntax OrElse TypeOf top.Parent Is VBS.NamespaceStatementSyntax Then
                Return ClassificationTypeNames.NamespaceName
            End If
            Return ClassificationTypeNames.ClassName
        End If
        If TypeOf parent Is VBS.SimpleImportsClauseSyntax OrElse TypeOf parent Is VBS.NamespaceStatementSyntax Then
            Return ClassificationTypeNames.NamespaceName
        End If
        If TypeOf parent Is VBS.MemberAccessExpressionSyntax Then
            Dim access As VBS.MemberAccessExpressionSyntax = DirectCast(parent, VBS.MemberAccessExpressionSyntax)
            If access.Name Is identifier Then
                If TypeOf access.Parent Is VBS.InvocationExpressionSyntax AndAlso DirectCast(access.Parent, VBS.InvocationExpressionSyntax).Expression Is access Then
                    Return ClassificationTypeNames.MethodName
                End If
                Return Nothing
            End If
            Return If(Char.IsUpper(identifier.Identifier.ValueText(0)), ClassificationTypeNames.ClassName, Nothing)
        End If
        If TypeOf parent Is VBS.InvocationExpressionSyntax AndAlso DirectCast(parent, VBS.InvocationExpressionSyntax).Expression Is identifier Then
            Return ClassificationTypeNames.MethodName
        End If
        If TypeOf parent Is VBS.SimpleAsClauseSyntax OrElse
           TypeOf parent Is VBS.TypeArgumentListSyntax OrElse
           TypeOf parent Is VBS.InheritsStatementSyntax OrElse
           TypeOf parent Is VBS.ImplementsStatementSyntax OrElse
           TypeOf parent Is VBS.ArrayTypeSyntax OrElse
           TypeOf parent Is VBS.NullableTypeSyntax OrElse
           TypeOf parent Is VBS.TypeConstraintSyntax OrElse
           TypeOf parent Is VBS.GetTypeExpressionSyntax Then
            Return ClassificationTypeNames.ClassName
        End If
        If TypeOf parent Is VBS.ObjectCreationExpressionSyntax AndAlso DirectCast(parent, VBS.ObjectCreationExpressionSyntax).Type Is identifier Then
            Return ClassificationTypeNames.ClassName
        End If
        If TypeOf parent Is VBS.TypeOfExpressionSyntax AndAlso DirectCast(parent, VBS.TypeOfExpressionSyntax).Type Is identifier Then
            Return ClassificationTypeNames.ClassName
        End If
        If (TypeOf parent Is VBS.CTypeExpressionSyntax AndAlso DirectCast(parent, VBS.CTypeExpressionSyntax).Type Is identifier) OrElse
           (TypeOf parent Is VBS.DirectCastExpressionSyntax AndAlso DirectCast(parent, VBS.DirectCastExpressionSyntax).Type Is identifier) OrElse
           (TypeOf parent Is VBS.TryCastExpressionSyntax AndAlso DirectCast(parent, VBS.TryCastExpressionSyntax).Type Is identifier) Then
            Return ClassificationTypeNames.ClassName
        End If
        Return Nothing
    End Function

    ''' <summary>
    ''' Brackets take the colour of their depth, three colours in turn, as an editor with bracket pair colorization shows them.
    ''' </summary>
    Private Function ColorizeBrackets(text As SourceText, spans As List(Of ClassifiedSpan), genericOpeners As HashSet(Of Integer), genericClosers As HashSet(Of Integer)) As List(Of ClassifiedSpan)
        Dim colored As New List(Of ClassifiedSpan)(spans.Count)
        Dim depth As Integer = 0
        For Each span As ClassifiedSpan In spans
            If span.TextSpan.Length = 1 AndAlso
               (span.ClassificationType = ClassificationTypeNames.Punctuation OrElse span.ClassificationType = ClassificationTypeNames.Operator) Then
                Dim c As Char = text(span.TextSpan.Start)
                If c = "("c OrElse c = "{"c OrElse c = "["c OrElse (c = "<"c AndAlso genericOpeners.Contains(span.TextSpan.Start)) Then
                    colored.Add(New ClassifiedSpan("bracket level " & (depth Mod 3 + 1), span.TextSpan))
                    depth += 1
                    Continue For
                ElseIf c = ")"c OrElse c = "}"c OrElse c = "]"c OrElse (c = ">"c AndAlso genericClosers.Contains(span.TextSpan.Start)) Then
                    depth = Math.Max(0, depth - 1)
                    colored.Add(New ClassifiedSpan("bracket level " & (depth Mod 3 + 1), span.TextSpan))
                    Continue For
                End If
            End If
            colored.Add(span)
        Next
        Return colored
    End Function

    Private Function GetSyntacticClassification(node As SyntaxNode) As String
        Dim identifier As SimpleNameSyntax = TryCast(node, SimpleNameSyntax)
        If identifier Is Nothing Then Return Nothing
        Dim parent As SyntaxNode = identifier.Parent
        ' the name of a generic type is a GenericName, its parent decides
        If TypeOf parent Is QualifiedNameSyntax Then
            Dim qualified As QualifiedNameSyntax = DirectCast(parent, QualifiedNameSyntax)
            Dim top As SyntaxNode = qualified
            While TypeOf top.Parent Is QualifiedNameSyntax
                top = top.Parent
            End While
            If TypeOf top.Parent Is UsingDirectiveSyntax OrElse TypeOf top.Parent Is BaseNamespaceDeclarationSyntax Then
                Return ClassificationTypeNames.NamespaceName
            End If
            Return ClassificationTypeNames.ClassName
        End If
        If TypeOf parent Is UsingDirectiveSyntax OrElse TypeOf parent Is BaseNamespaceDeclarationSyntax Then
            Return ClassificationTypeNames.NamespaceName
        End If
        If TypeOf parent Is MemberAccessExpressionSyntax Then
            Dim access As MemberAccessExpressionSyntax = DirectCast(parent, MemberAccessExpressionSyntax)
            If access.Name Is identifier Then
                If TypeOf access.Parent Is InvocationExpressionSyntax AndAlso DirectCast(access.Parent, InvocationExpressionSyntax).Expression Is access Then
                    Return ClassificationTypeNames.MethodName
                End If
                Return Nothing
            End If
            ' the left side of a dot: a type when it starts with a capital letter, as the naming rules have it
            Return If(Char.IsUpper(identifier.Identifier.ValueText(0)), ClassificationTypeNames.ClassName, Nothing)
        End If
        If TypeOf parent Is InvocationExpressionSyntax AndAlso DirectCast(parent, InvocationExpressionSyntax).Expression Is identifier Then
            Return ClassificationTypeNames.MethodName
        End If
        If identifier.IsVar Then Return ClassificationTypeNames.Keyword
        If TypeOf parent Is TypeArgumentListSyntax OrElse
           TypeOf parent Is VariableDeclarationSyntax OrElse
           TypeOf parent Is ParameterSyntax OrElse
           TypeOf parent Is ObjectCreationExpressionSyntax OrElse
           TypeOf parent Is BaseTypeSyntax OrElse
           TypeOf parent Is SimpleBaseTypeSyntax OrElse
           TypeOf parent Is TypeOfExpressionSyntax OrElse
           TypeOf parent Is CastExpressionSyntax OrElse
           TypeOf parent Is ArrayTypeSyntax OrElse
           TypeOf parent Is NullableTypeSyntax OrElse
           TypeOf parent Is TypeConstraintSyntax OrElse
           TypeOf parent Is TypeParameterConstraintClauseSyntax OrElse
           TypeOf parent Is DefaultExpressionSyntax OrElse
           TypeOf parent Is CatchDeclarationSyntax OrElse
           TypeOf parent Is DeclarationPatternSyntax OrElse
           TypeOf parent Is ForEachStatementSyntax OrElse
           TypeOf parent Is MethodDeclarationSyntax OrElse
           TypeOf parent Is PropertyDeclarationSyntax OrElse
           TypeOf parent Is FieldDeclarationSyntax OrElse
           TypeOf parent Is EventFieldDeclarationSyntax OrElse
           TypeOf parent Is ConversionOperatorDeclarationSyntax OrElse
           TypeOf parent Is DelegateDeclarationSyntax Then
            ' a declaration's own name is not a type, only the one in the type position
            If TypeOf parent Is MethodDeclarationSyntax AndAlso DirectCast(parent, MethodDeclarationSyntax).ReturnType IsNot identifier Then Return Nothing
            If TypeOf parent Is PropertyDeclarationSyntax AndAlso DirectCast(parent, PropertyDeclarationSyntax).Type IsNot identifier Then Return Nothing
            If TypeOf parent Is ForEachStatementSyntax AndAlso DirectCast(parent, ForEachStatementSyntax).Type IsNot identifier Then Return Nothing
            If TypeOf parent Is DelegateDeclarationSyntax AndAlso DirectCast(parent, DelegateDeclarationSyntax).ReturnType IsNot identifier Then Return Nothing
            If TypeOf parent Is ParameterSyntax AndAlso DirectCast(parent, ParameterSyntax).Type IsNot identifier Then Return Nothing
            If TypeOf parent Is VariableDeclarationSyntax AndAlso DirectCast(parent, VariableDeclarationSyntax).Type IsNot identifier Then Return Nothing
            If TypeOf parent Is CatchDeclarationSyntax AndAlso DirectCast(parent, CatchDeclarationSyntax).Type IsNot identifier Then Return Nothing
            Return ClassificationTypeNames.ClassName
        End If
        Return Nothing
    End Function

    Private _references As List(Of MetadataReference)

    ''' <summary>
    ''' The framework assemblies the running application uses. With them the classifier can tell methods, properties and
    ''' types of the framework from plain identifiers, as an editor with a loaded project does.
    ''' </summary>
    Private Function GetFrameworkReferences() As List(Of MetadataReference)
        If _references Is Nothing Then
            Dim references As New List(Of MetadataReference)
            Dim trusted As String = TryCast(AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"), String)
            If trusted IsNot Nothing Then
                For Each path As String In trusted.Split(System.IO.Path.PathSeparator)
                    Dim name As String = System.IO.Path.GetFileName(path)
                    If name.StartsWith("System.", StringComparison.OrdinalIgnoreCase) OrElse
                       name.StartsWith("Microsoft.VisualBasic", StringComparison.OrdinalIgnoreCase) OrElse
                       name.Equals("netstandard.dll", StringComparison.OrdinalIgnoreCase) OrElse
                       name.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase) Then
                        Try
                            references.Add(MetadataReference.CreateFromFile(path))
                        Catch ex As Exception
                            ' not a usable assembly, it is left out
                        End Try
                    End If
                Next
            End If
            _references = references
        End If
        Return _references
    End Function

    Public Function GetClassifiedRanges(sourceCode As String, language As String) As IEnumerable(Of Range)
        Using workspace As New AdhocWorkspace()
            Dim solution As Solution = workspace.CurrentSolution
            Dim document As Document
            If language = LanguageNames.CSharp Then
                Dim project As Project = solution.AddProject("projectName", "assemblyName", LanguageNames.CSharp).AddMetadataReferences(GetFrameworkReferences())
                document = project.AddDocument("name.cs", sourceCode)
            Else
                Dim project As Project = solution.AddProject("projectName", "assemblyName", LanguageNames.VisualBasic).AddMetadataReferences(GetFrameworkReferences())
                document = project.AddDocument("name.vb", sourceCode)
            End If

            ' converted Visual Basic is already formatted, formatting it again would undo its indentation
            If language = LanguageNames.CSharp Then
                document = Formatter.FormatAsync(document).Result
            End If
            Dim text As SourceText = document.GetTextAsync().Result
            Dim classifiedSpans As List(Of ClassifiedSpan) = Classifier.GetClassifiedSpansAsync(document, TextSpan.FromBounds(0, text.Length)).Result.AdjustAdditiveSpans()
            If language = LanguageNames.CSharp Then
                classifiedSpans = RefineIdentifiers(document.GetSyntaxRootAsync().Result, classifiedSpans)
            Else
                classifiedSpans = RefineVisualBasic(document.GetSyntaxRootAsync().Result, classifiedSpans)
            End If
            ' the angle brackets of type arguments and type parameters are brackets too, the others are operators
            Dim genericOpeners As New HashSet(Of Integer)
            Dim genericClosers As New HashSet(Of Integer)
            If language = LanguageNames.CSharp Then
                For Each node As SyntaxNode In document.GetSyntaxRootAsync().Result.DescendantNodes()
                    Dim typeArguments As TypeArgumentListSyntax = TryCast(node, TypeArgumentListSyntax)
                    If typeArguments IsNot Nothing Then
                        genericOpeners.Add(typeArguments.LessThanToken.SpanStart)
                        genericClosers.Add(typeArguments.GreaterThanToken.SpanStart)
                    End If
                    Dim typeParameters As TypeParameterListSyntax = TryCast(node, TypeParameterListSyntax)
                    If typeParameters IsNot Nothing Then
                        genericOpeners.Add(typeParameters.LessThanToken.SpanStart)
                        genericClosers.Add(typeParameters.GreaterThanToken.SpanStart)
                    End If
                Next
            End If
            classifiedSpans = ColorizeBrackets(text, classifiedSpans, genericOpeners, genericClosers)
            Dim ranges As IEnumerable(Of Range) = From span As ClassifiedSpan In classifiedSpans
                                                  Select New Range(span, text.GetSubText(span.TextSpan).ToString())
            ' Whitespace isn't classified so fill in ranges for whitespace.
            Return FillGaps(text, ranges)
        End Using
    End Function

End Module
