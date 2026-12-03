' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text
Imports System.Text.RegularExpressions

Namespace CSharpToVB.Tui

    ''' <summary>Turns the Markdown of a report into plain text for a terminal: headings underlined, no emphasis marks, tables with aligned columns.</summary>
    Friend NotInheritable Class ConsoleReport

        Private Shared ReadOnly s_bold As New Regex("\*\*(.+?)\*\*", RegexOptions.Compiled)
        Private Shared ReadOnly s_italic As New Regex("(?<![\w])_(?!_)(.+?)(?<!_)_(?![\w])", RegexOptions.Compiled)
        Private Shared ReadOnly s_code As New Regex("`([^`]*)`", RegexOptions.Compiled)
        Private Shared ReadOnly s_link As New Regex("\[([^\]]+)\]\(([^)]+)\)", RegexOptions.Compiled)
        Private Shared ReadOnly s_separator As New Regex("^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$", RegexOptions.Compiled)

        Private Sub New()
        End Sub

        Friend Shared Function ToText(markdown As String) As String
            Dim lines As String() = markdown.Replace(vbCrLf, vbLf).Split(vbLf)
            Dim result As New StringBuilder
            Dim i As Integer = 0
            While i < lines.Length
                Dim line As String = lines(i)
                If IsTableRow(line) Then
                    Dim rows As New List(Of String())
                    While i < lines.Length AndAlso IsTableRow(lines(i))
                        If Not s_separator.IsMatch(lines(i)) Then
                            rows.Add(Cells(lines(i)))
                        End If
                        i += 1
                    End While
                    AppendTable(result, rows)
                    Continue While
                End If
                Dim heading As Match = Regex.Match(line, "^(#{1,6})\s+(.*)$")
                If heading.Success Then
                    Dim text As String = Inline(heading.Groups(2).Value)
                    result.AppendLine(text)
                    result.AppendLine(New String(If(heading.Groups(1).Length = 1, "="c, "-"c), Math.Max(3, text.Length)))
                Else
                    result.AppendLine(Inline(line))
                End If
                i += 1
            End While
            Return result.ToString().TrimEnd() & Environment.NewLine
        End Function

        Private Shared Function Inline(text As String) As String
            text = s_link.Replace(text, "$1 ($2)")
            text = s_bold.Replace(text, "$1")
            text = s_code.Replace(text, "$1")
            text = s_italic.Replace(text, "$1")
            Return text.Replace("\|", "|")
        End Function

        Private Shared Function IsTableRow(line As String) As Boolean
            Dim trimmed As String = line.Trim()
            Return trimmed.Length > 1 AndAlso trimmed(0) = "|"c AndAlso trimmed.EndsWith("|"c)
        End Function

        Private Shared Function Cells(line As String) As String()
            Dim trimmed As String = line.Trim().Trim("|"c)
            Return Regex.Split(trimmed, "(?<!\\)\|").Select(Function(cell As String) Inline(cell.Trim())).ToArray()
        End Function

        Private Shared Sub AppendTable(result As StringBuilder, rows As List(Of String()))
            If rows.Count = 0 Then
                Return
            End If
            Dim columns As Integer = rows.Max(Function(row As String()) row.Length)
            Dim widths(columns - 1) As Integer
            For Each row As String() In rows
                For c As Integer = 0 To row.Length - 1
                    widths(c) = Math.Max(widths(c), row(c).Length)
                Next
            Next
            For r As Integer = 0 To rows.Count - 1
                Dim row As String() = rows(r)
                Dim line As New StringBuilder("  ")
                For c As Integer = 0 To columns - 1
                    line.Append(If(c < row.Length, row(c), "").PadRight(widths(c)))
                    If c < columns - 1 Then line.Append("  ")
                Next
                result.AppendLine(line.ToString().TrimEnd())
                If r = 0 AndAlso rows.Count > 1 Then
                    result.AppendLine("  " & String.Join("  ", widths.Select(Function(w As Integer) New String("-"c, w))))
                End If
            Next
        End Sub

    End Class

End Namespace
