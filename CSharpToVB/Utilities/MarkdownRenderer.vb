' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>
''' Shows the Markdown of a report as rich text: headings, bold, italic, code, lists, code blocks and tables (as aligned
''' columns). It knows only what the report uses; the Markdown itself is what is copied.
''' </summary>
Friend Module MarkdownRenderer

    Private ReadOnly s_cellSplit As New Regex("(?<!\\)\|", RegexOptions.Compiled)

    Friend Sub Render(box As RichTextBox, markdown As String)
        Dim baseFont As Font = New Font("Segoe UI", 10.0!)
        Dim codeFont As Font = New Font("Consolas", 9.5!)
        Dim fonts As New FontCache(baseFont, codeFont)
        box.SuspendLayout()
        box.Clear()
        Try
            Dim lines As String() = markdown.Replace(vbCrLf, vbLf, StringComparison.Ordinal).Split(vbLf(0))
            Dim inCode As Boolean = False
            Dim index As Integer = 0
            While index < lines.Length
                Dim line As String = lines(index)
                If line.StartsWith("```", StringComparison.Ordinal) Then
                    inCode = Not inCode
                    index += 1
                    Continue While
                End If
                If inCode Then
                    AppendRun(box, "    " & line & vbLf, fonts.Code(FontStyle.Regular))
                    index += 1
                    Continue While
                End If
                If line.StartsWith("|", StringComparison.Ordinal) Then
                    Dim last As Integer = index
                    While last + 1 < lines.Length AndAlso lines(last + 1).StartsWith("|", StringComparison.Ordinal)
                        last += 1
                    End While
                    AppendTable(box, lines.Skip(index).Take(last - index + 1).ToList(), fonts)
                    index = last + 1
                    Continue While
                End If
                AppendLine(box, line, fonts)
                index += 1
            End While
            box.Select(0, 0)
        Finally
            box.ResumeLayout()
            fonts.Dispose()
            baseFont.Dispose()
            codeFont.Dispose()
        End Try
    End Sub

    Private Sub AppendLine(box As RichTextBox, line As String, fonts As FontCache)
        Dim heading As Integer = 0
        While heading < line.Length AndAlso line(heading) = "#"c
            heading += 1
        End While
        If heading > 0 AndAlso heading <= 3 AndAlso heading < line.Length AndAlso line(heading) = " "c Then
            Dim size As Single = fonts.BaseSize + If(heading = 1, 6.0!, If(heading = 2, 3.0!, 1.0!))
            AppendInline(box, line.Substring(heading + 1), fonts, FontStyle.Bold, size)
            AppendRun(box, vbLf, fonts.Base(FontStyle.Regular))
            Return
        End If
        Dim text As String = line
        If line.StartsWith("  - ", StringComparison.Ordinal) Then
            AppendRun(box, "        " & ChrW(&H25E6) & "  ", fonts.Base(FontStyle.Regular))
            text = line.Substring(4)
        ElseIf line.StartsWith("- ", StringComparison.Ordinal) Then
            AppendRun(box, "   " & ChrW(&H2022) & "  ", fonts.Base(FontStyle.Regular))
            text = line.Substring(2)
        ElseIf Regex.IsMatch(line, "^\d+\. ") Then
            Dim dot As Integer = line.IndexOf(". ", StringComparison.Ordinal)
            AppendRun(box, "   " & line.Substring(0, dot + 2), fonts.Base(FontStyle.Regular))
            text = line.Substring(dot + 2)
        End If
        AppendInline(box, text, fonts, FontStyle.Regular, fonts.BaseSize)
        AppendRun(box, vbLf, fonts.Base(FontStyle.Regular))
    End Sub

    ''' <summary>
    ''' Bold, italic and code in a line of text. A backslash makes the next character what it is.
    ''' </summary>
    Private Sub AppendInline(box As RichTextBox, text As String, fonts As FontCache, baseStyle As FontStyle, size As Single)
        Dim bold As Boolean = (baseStyle And FontStyle.Bold) <> 0
        Dim italic As Boolean = False
        Dim run As New StringBuilder
        Dim index As Integer = 0
        While index < text.Length
            Dim c As Char = text(index)
            If c = "\"c AndAlso index + 1 < text.Length AndAlso "|*_`\".IndexOf(text(index + 1)) >= 0 Then
                run.Append(text(index + 1))
                index += 2
                Continue While
            End If
            If c = "`"c Then
                Dim close As Integer = text.IndexOf("`"c, index + 1)
                If close > index Then
                    Flush(box, run, fonts, bold, italic, size)
                    AppendRun(box, text.Substring(index + 1, close - index - 1), fonts.Code(If(bold, FontStyle.Bold, FontStyle.Regular)))
                    index = close + 1
                    Continue While
                End If
            ElseIf c = "*"c AndAlso index + 1 < text.Length AndAlso text(index + 1) = "*"c Then
                Flush(box, run, fonts, bold, italic, size)
                bold = Not bold
                index += 2
                Continue While
            ElseIf c = "*"c OrElse c = "_"c Then
                ' a single marker is italic when it opens a word or closes one, so that SOME_NAME stays as it is
                Dim opens As Boolean = Not italic AndAlso (index = 0 OrElse Not Char.IsLetterOrDigit(text(index - 1))) AndAlso index + 1 < text.Length AndAlso Not Char.IsWhiteSpace(text(index + 1))
                Dim closes As Boolean = italic AndAlso (index + 1 = text.Length OrElse Not Char.IsLetterOrDigit(text(index + 1)))
                If opens OrElse closes Then
                    Flush(box, run, fonts, bold, italic, size)
                    italic = Not italic
                    index += 1
                    Continue While
                End If
            End If
            run.Append(c)
            index += 1
        End While
        Flush(box, run, fonts, bold, italic, size)
    End Sub

    Private Sub Flush(box As RichTextBox, run As StringBuilder, fonts As FontCache, bold As Boolean, italic As Boolean, size As Single)
        If run.Length = 0 Then
            Return
        End If
        Dim style As FontStyle = If(bold, FontStyle.Bold, FontStyle.Regular) Or If(italic, FontStyle.Italic, FontStyle.Regular)
        AppendRun(box, run.ToString(), fonts.Base(style, size))
        run.Clear()
    End Sub

    ''' <summary>
    ''' A table, as columns lined up with spaces in the code font.
    ''' </summary>
    Private Sub AppendTable(box As RichTextBox, tableLines As List(Of String), fonts As FontCache)
        Dim rows As New List(Of String())
        Dim rightAligned As New List(Of Boolean)
        For Each line As String In tableLines
            Dim cells As String() = s_cellSplit.Split(line.Trim().Trim("|"c)).Select(Function(cell As String) PlainText(cell)).ToArray()
            If cells.All(Function(cell As String) cell.Length > 0 AndAlso cell.All(Function(ch As Char) ch = "-"c OrElse ch = ":"c)) Then
                rightAligned = cells.Select(Function(cell As String) cell.EndsWith(":", StringComparison.Ordinal) AndAlso Not cell.StartsWith(":", StringComparison.Ordinal)).ToList()
                Continue For
            End If
            rows.Add(cells)
        Next
        If rows.Count = 0 Then
            Return
        End If
        Dim columns As Integer = rows.Max(Function(row As String()) row.Length)
        Dim widths(columns - 1) As Integer
        For Each row As String() In rows
            For column As Integer = 0 To row.Length - 1
                widths(column) = Math.Max(widths(column), row(column).Length)
            Next
        Next
        For rowIndex As Integer = 0 To rows.Count - 1
            Dim builder As New StringBuilder("   ")
            For column As Integer = 0 To columns - 1
                Dim value As String = If(column < rows(rowIndex).Length, rows(rowIndex)(column), "")
                Dim right As Boolean = column < rightAligned.Count AndAlso rightAligned(column)
                builder.Append(If(right, value.PadLeft(widths(column)), value.PadRight(widths(column))))
                If column < columns - 1 Then
                    builder.Append("   ")
                End If
            Next
            AppendRun(box, builder.ToString().TrimEnd() & vbLf, fonts.Code(If(rowIndex = 0, FontStyle.Bold, FontStyle.Regular)))
            If rowIndex = 0 Then
                AppendRun(box, "   " & New String(ChrW(&H2500), widths.Sum() + 3 * (columns - 1)) & vbLf, fonts.Code(FontStyle.Regular))
            End If
        Next
    End Sub

    ''' <summary>
    ''' The text of a table cell without the Markdown marks.
    ''' </summary>
    Private Function PlainText(cell As String) As String
        Return cell.Trim().Replace("\|", "|", StringComparison.Ordinal).Replace("`", "", StringComparison.Ordinal).Replace("**", "", StringComparison.Ordinal)
    End Function

    Private Sub AppendRun(box As RichTextBox, text As String, font As Font)
        box.SelectionStart = box.TextLength
        box.SelectionLength = 0
        box.SelectionFont = font
        box.SelectedText = text
    End Sub

    ''' <summary>
    ''' The fonts of a rendering, one for each style and size.
    ''' </summary>
    Private NotInheritable Class FontCache
        Implements IDisposable

        Private ReadOnly _base As Font
        Private ReadOnly _code As Font
        Private ReadOnly _fonts As New Dictionary(Of (Family As String, Style As FontStyle, Size As Single), Font)

        Friend Sub New(baseFont As Font, codeFont As Font)
            _base = baseFont
            _code = codeFont
        End Sub

        Friend ReadOnly Property BaseSize As Single
            Get
                Return _base.Size
            End Get
        End Property

        Friend Function Base(style As FontStyle, Optional size As Single = 0.0!) As Font
            Return Me.Get(_base.FontFamily.Name, style, If(size > 0.0!, size, _base.Size))
        End Function

        Friend Function Code(style As FontStyle) As Font
            Return Me.Get(_code.FontFamily.Name, style, _code.Size)
        End Function

        Private Function [Get](family As String, style As FontStyle, size As Single) As Font
            Dim key As (Family As String, Style As FontStyle, Size As Single) = (family, style, size)
            Dim font As Font = Nothing
            If Not _fonts.TryGetValue(key, font) Then
                font = New Font(family, size, style)
                _fonts(key) = font
            End If
            Return font
        End Function

        Public Sub Dispose() Implements IDisposable.Dispose
            For Each font As Font In _fonts.Values
                font.Dispose()
            Next
            _fonts.Clear()
        End Sub

    End Class

End Module
