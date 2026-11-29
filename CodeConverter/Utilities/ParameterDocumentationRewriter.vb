' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.RegularExpressions
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory

''' <summary>
''' A parameter that is renamed (value is _value1, as it would hide the field _value and be a keyword-like name) is named by
''' the documentation comment of its member with the name it had in C#, which the new name has to replace in param and paramref.
''' </summary>
Friend Class ParameterDocumentationRewriter
    Inherits VisualBasicSyntaxRewriter

    Public Overrides Function VisitMethodStatement(node As MethodStatementSyntax) As SyntaxNode
        Return Renamed(MyBase.VisitMethodStatement(node), node.ParameterList)
    End Function

    Public Overrides Function VisitSubNewStatement(node As SubNewStatementSyntax) As SyntaxNode
        Return Renamed(MyBase.VisitSubNewStatement(node), node.ParameterList)
    End Function

    Public Overrides Function VisitOperatorStatement(node As OperatorStatementSyntax) As SyntaxNode
        Return Renamed(MyBase.VisitOperatorStatement(node), node.ParameterList)
    End Function

    Public Overrides Function VisitDelegateStatement(node As DelegateStatementSyntax) As SyntaxNode
        Return Renamed(MyBase.VisitDelegateStatement(node), node.ParameterList)
    End Function

    Public Overrides Function VisitPropertyStatement(node As PropertyStatementSyntax) As SyntaxNode
        Return Renamed(MyBase.VisitPropertyStatement(node), node.ParameterList)
    End Function

    Public Overrides Function VisitEventStatement(node As EventStatementSyntax) As SyntaxNode
        Return Renamed(MyBase.VisitEventStatement(node), node.ParameterList)
    End Function

    Private Shared Function Renamed(visited As SyntaxNode, parameterList As ParameterListSyntax) As SyntaxNode
        If visited Is Nothing OrElse parameterList Is Nothing OrElse parameterList.Parameters.Count = 0 Then
            Return visited
        End If
        Dim first As SyntaxToken = visited.GetFirstToken
        Dim leading As SyntaxTriviaList = first.LeadingTrivia
        Dim index As Integer = leading.IndexOf(SyntaxKind.DocumentationCommentTrivia)
        If index < 0 Then
            Return visited
        End If
        Dim names As List(Of String) = parameterList.Parameters.Select(Function(p As ParameterSyntax) p.Identifier.Identifier.ValueText).ToList
        Dim text As String = leading(index).ToFullString
        Dim changed As Boolean = False
        Dim newText As String = s_nameAttribute.Replace(text, Function(m As Match) As String
                                                                    Dim old As String = m.Groups(2).Value
                                                                    If names.Contains(old, StringComparer.OrdinalIgnoreCase) Then
                                                                        Return m.Value
                                                                    End If
                                                                    ' the parameter that is the old name with the underscore in front or a number after
                                                                    Dim candidates As List(Of String) = names.Where(Function(n As String) n.Trim("_"c).TrimEnd("0"c, "1"c, "2"c, "3"c, "4"c, "5"c, "6"c, "7"c, "8"c, "9"c).Equals(old, StringComparison.OrdinalIgnoreCase)).ToList
                                                                    If candidates.Count <> 1 Then
                                                                        Return m.Value
                                                                    End If
                                                                    changed = True
                                                                    Return m.Groups(1).Value & candidates(0) & m.Groups(3).Value
                                                                End Function)
        If Not changed Then
            Return visited
        End If
        Dim parsed As SyntaxTriviaList = Factory.ParseLeadingTrivia(newText)
        Return visited.ReplaceToken(first, first.WithLeadingTrivia(leading.Take(index).Concat(parsed).Concat(leading.Skip(index + 1))))
    End Function

    Private Shared ReadOnly s_nameAttribute As New Regex("(<param(?:ref)?\s+name\s*=\s*"")([^""]*)(""\s*/?>)", RegexOptions.CultureInvariant)
End Class
