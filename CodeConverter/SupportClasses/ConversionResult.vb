' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Formatting
Imports Microsoft.CodeAnalysis.Options
Imports Microsoft.CodeAnalysis.Text
Imports VB = Microsoft.CodeAnalysis.VisualBasic

Public Class ConversionResult

    Private _filteredListOfFailures As List(Of Diagnostic)

    ''' <summary>
    ''' The number of spaces of one level of indentation in the generated Visual Basic. The converter itself indents by 4.
    ''' </summary>
    Public Shared Property IndentationSize As Integer = 4

    Friend Sub New(convertedTree As SyntaxNode, inputLanguage As String, outputLanguage As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)))
        Me.Build(convertedTree, inputLanguage, outputLanguage, vbPreprocessorSymbols)
        If IndentationSize <> 4 AndAlso IndentationSize > 0 AndAlso Not String.IsNullOrEmpty(Me.ConvertedCode) Then
            Try
                Me.ConvertedCode = ReindentCode(Me.ConvertedCode, IndentationSize)
                    Catch ex As Exception
                        ' the code is left as it was formatted
            End Try
        End If
    End Sub

    ''' <summary>
    ''' Changes the width of the indentation of the code. Lines that continue a multi-line literal are left as they are.
    ''' </summary>
    Public Shared Function ReindentCode(code As String, spacesPerLevel As Integer) As String
        Dim tree As SyntaxTree = VB.VisualBasicSyntaxTree.ParseText(code)
        Dim text As SourceText = tree.GetText()
        Dim protectedLines As New HashSet(Of Integer)
        For Each token As SyntaxToken In tree.GetRoot().DescendantTokens()
            Dim span As TextSpan = token.Span
            If span.IsEmpty Then Continue For
            Dim firstLine As Integer = text.Lines.GetLineFromPosition(span.Start).LineNumber
            Dim lastLine As Integer = text.Lines.GetLineFromPosition(span.End - 1).LineNumber
            For line As Integer = firstLine + 1 To lastLine
                protectedLines.Add(line)
            Next
        Next
        Dim builder As New System.Text.StringBuilder(code.Length)
        For Each line As TextLine In text.Lines
            Dim lineText As String = text.ToString(line.SpanIncludingLineBreak)
            Dim content As String = lineText.TrimStart(" "c, ChrW(9))
            If protectedLines.Contains(line.LineNumber) OrElse content.Length = 0 OrElse content.StartsWith(vbCr, StringComparison.Ordinal) OrElse content.StartsWith(vbLf, StringComparison.Ordinal) Then
                builder.Append(lineText)
                Continue For
            End If
            Dim indent As String = lineText.Substring(0, lineText.Length - content.Length)
            Dim width As Integer = 0
            For Each c As Char In indent
                width += If(c = ChrW(9), 4, 1)
            Next
            builder.Append(New String(" "c, (width * spacesPerLevel + 2) \ 4)).Append(content)
        Next
        Return builder.ToString()
    End Function

    Private Sub Build(convertedTree As SyntaxNode, inputLanguage As String, outputLanguage As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)))
        Me.BuildCore(convertedTree, inputLanguage, outputLanguage, vbPreprocessorSymbols)
        If Me.ConvertedCode IsNot Nothing Then
            Me.ConvertedCode = RemoveUnbalancedDirectives(Me.ConvertedCode)
        End If
    End Sub

    ''' <summary>
    ''' A directive of the C# whose other half was dropped with the code it was attached to (the #if of the body
    ''' of an interface member, for one) leaves #End If, #Else or #If on their own, which VB does not compile.
    ''' </summary>
    Friend Shared Function RemoveUnbalancedDirectives(code As String) As String
        If code.IndexOf("#"c) < 0 Then
            Return code
        End If
        Dim lines As String() = code.Split({vbCrLf, vbLf}, StringSplitOptions.None)
        Dim separator As String = If(code.Contains(vbCrLf, StringComparison.Ordinal), vbCrLf, vbLf)
        Dim drop As New HashSet(Of Integer)
        Dim open As New Stack(Of Integer)
        For index As Integer = 0 To lines.Length - 1
            Dim text As String = lines(index).TrimStart()
            If Not text.StartsWith("#", StringComparison.Ordinal) Then
                Continue For
            End If
            If text.StartsWith("#If ", StringComparison.OrdinalIgnoreCase) Then
                open.Push(index)
            ElseIf text.StartsWith("#ElseIf ", StringComparison.OrdinalIgnoreCase) OrElse
                   text.Equals("#Else", StringComparison.OrdinalIgnoreCase) OrElse
                   text.StartsWith("#Else ", StringComparison.OrdinalIgnoreCase) OrElse
                   text.StartsWith("#Else'", StringComparison.OrdinalIgnoreCase) Then
                If open.Count = 0 Then
                    drop.Add(index)
                End If
            ElseIf text.StartsWith("#End If", StringComparison.OrdinalIgnoreCase) Then
                If open.Count = 0 Then
                    drop.Add(index)
                Else
                    open.Pop()
                End If
            End If
        Next
        For Each unclosed As Integer In open
            drop.Add(unclosed)
        Next
        If drop.Count = 0 Then
            Return code
        End If
        Return String.Join(separator, lines.Where(Function(__ As String, index As Integer) Not drop.Contains(index)))
    End Function

    Private Sub BuildCore(convertedTree As SyntaxNode, inputLanguage As String, outputLanguage As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object)))
        Me.Exceptions = New List(Of Exception)
        Me.SourceLanguage = inputLanguage
        Me.ResultStatus = ResultTriState.Success
        Me.TargetLanguage = outputLanguage
        Using workspace As New AdhocWorkspace()
            Dim project As Project = workspace.CurrentSolution.AddProject("Project", "Project.dll", outputLanguage).WithParseOptions(GetVbParseOptions(vbPreprocessorSymbols))
            Dim syntaxTree As SyntaxTree = project.AddDocument("Document", convertedTree).GetSyntaxTreeAsync().Result
            Dim root As SyntaxNode = syntaxTree.GetRootAsync().GetAwaiter.GetResult
            Dim snippetOfStatements As VB.Syntax.CompilationUnitSyntax = TryCast(root, VB.Syntax.CompilationUnitSyntax)
            If snippetOfStatements IsNot Nothing AndAlso snippetOfStatements.Members.OfType(Of VB.Syntax.ExecutableStatementSyntax).Any Then
                ' Statements outside of a method are only a snippet, the formatter flattens their indentation
                Me.ConvertedCode = root.ToFullString
                Me.ConvertedTree = DirectCast(root, VB.VisualBasicSyntaxNode)
                Exit Sub
            End If
            Try
                Me.ConvertedCode = WorkspaceFormat(workspace, root, spans:=Nothing, workspace.Options, project.AddDocument("Document", convertedTree).GetTextAsync().GetAwaiter.GetResult)
                Me.ConvertedTree = DirectCast(root, VB.VisualBasicSyntaxNode)
                Exit Sub
            Catch ex As Exception
            End Try

            Dim tree As SyntaxTree = VB.VisualBasicSyntaxTree.ParseText(root.NormalizeWhitespaceEx(useDefaultCasing:=True).ToFullString)
            Dim root1 As SyntaxNode = tree.GetRootAsync().GetAwaiter.GetResult
            Try
                Me.ConvertedCode = WorkspaceFormat(workspace, root1, spans:=Nothing, workspace.Options, project.AddDocument("Document", convertedTree).GetTextAsync().GetAwaiter.GetResult)
                Me.ConvertedTree = DirectCast(root1, VB.VisualBasicSyntaxNode)
            Catch ex As Exception
                Me.ConvertedCode = DirectCast(root, VB.VisualBasicSyntaxNode).ToFullString
            End Try
            Me.ConvertedTree = DirectCast(root1, VB.VisualBasicSyntaxNode)
        End Using
    End Sub

    Friend Sub New(ParamArray exceptions() As Exception)
        Me.ResultStatus = If(exceptions.Any, ResultTriState.Failure, ResultTriState.Ignore)
        Me.Exceptions = exceptions
    End Sub

    ''' <summary>
    ''' Indicates File Conversion succeeded, failed or wasn't attempted (ignored)
    ''' </summary>
    Public Enum ResultTriState

        '     This file was ignored setting.
        Ignore = -2

        '     Conversion succeeded.
        Success = -1

        '     Conversion failed.
        Failure = 0

    End Enum

    Public Property ConvertedCode As String

    Public Property ConvertedTree As VB.VisualBasicSyntaxNode

    Public Property Exceptions As IReadOnlyList(Of Exception)
    Public Property ResultStatus As ResultTriState

    Public Property SourceLanguage As String

    Public Property TargetLanguage As String

    Protected Shared Function WorkspaceFormat(workspace As Workspace, root As SyntaxNode, spans As IEnumerable(Of TextSpan), pOptionSet As OptionSet, pSourceText As SourceText) As String
        Dim result As IList(Of TextChange) = Formatter.GetFormattedTextChanges(root, spans, workspace, pOptionSet)
        Return pSourceText?.WithChanges(result).ToString()
    End Function

    Public Function GetFilteredListOfFailures() As List(Of Diagnostic)
        If _filteredListOfFailures IsNot Nothing Then
            For Each d As Diagnostic In _filteredListOfFailures
                If d.Id = "BC30689" Then
                    Return New List(Of Diagnostic)
                End If
            Next
        End If
        Return _filteredListOfFailures
    End Function

    Public Sub SetFilteredListOfFailures(autoPropertyValue As List(Of Diagnostic))
        _filteredListOfFailures = autoPropertyValue
    End Sub

End Class
