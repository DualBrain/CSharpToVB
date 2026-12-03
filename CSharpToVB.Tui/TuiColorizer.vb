' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI
Imports CSharpToVBApp
Imports Microsoft.CodeAnalysis

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' Colours the code of an editor of the screen as the window colours its code: the code is classified (keywords, strings, comments, the names of types ...) and
    ''' each kind is given one of the sixteen colours of the terminal that reads on the blue of the editors.
    ''' </summary>
    Friend NotInheritable Class TuiColorizer

        Private Const MaximumLength As Integer = 400000

        Private Sub New()
        End Sub

        ''' <summary>The colour of one kind of code, the text colour when it is plain.</summary>
        Friend Shared Function ColorOf(classification As String, plain As ConsoleColor) As ConsoleColor
            Dim name As String = If(classification, "")
            If name.StartsWith(VisualBasicPrefix, StringComparison.Ordinal) Then
                name = name.Substring(VisualBasicPrefix.Length)
            End If
            name = name.ToLowerInvariant()
            ' comments, and the tags of the documentation in them
            If name.StartsWith("xml doc comment - delimiter", StringComparison.Ordinal) OrElse name.StartsWith("xml doc comment - name", StringComparison.Ordinal) OrElse
               name.StartsWith("xml doc comment - attribute", StringComparison.Ordinal) OrElse name.StartsWith("xml doc comment - entity", StringComparison.Ordinal) Then
                Return ConsoleColor.DarkCyan
            End If
            If name.Contains("comment", StringComparison.Ordinal) Then
                Return ConsoleColor.Green
            End If
            If name.StartsWith("xml", StringComparison.Ordinal) Then
                Return ConsoleColor.DarkCyan
            End If
            ' the keywords that decide what the code does stand apart from the ones that say what it is
            If name = "keyword - control" Then
                Return ConsoleColor.Magenta
            End If
            If name = "preprocessor keyword" OrElse name = "preprocessor text" Then
                Return ConsoleColor.DarkGray
            End If
            If name.Contains("keyword", StringComparison.Ordinal) Then
                Return ConsoleColor.White
            End If
            If name = "string - escape character" OrElse name.StartsWith("regex", StringComparison.Ordinal) Then
                Return ConsoleColor.DarkYellow
            End If
            If name.StartsWith("string", StringComparison.Ordinal) Then
                Return ConsoleColor.Yellow
            End If
            If name = "number" Then
                Return ConsoleColor.Magenta
            End If
            If name = "excluded code" Then
                Return ConsoleColor.DarkGray
            End If
            Select Case name
                Case "class name", "record class name", "struct name", "record struct name", "interface name", "enum name", "delegate name", "type parameter name", "module name"
                    Return ConsoleColor.Cyan
                Case "method name", "extension method name"
                    Return ConsoleColor.DarkYellow
                Case "constant name", "enum member name", "label name"
                    Return ConsoleColor.DarkCyan
                Case "namespace name"
                    Return ConsoleColor.Gray
                Case "operator", "operator - overloaded", "punctuation"
                    Return ConsoleColor.DarkGray
            End Select
            Return plain
        End Function

        ''' <summary>Classifies the code (on a worker) and colours the lines of the buffer when it still holds that code. Call it from the thread of the screen.</summary>
        Friend Shared Sub Apply(buffer As TextBuffer, language As String, plain As ConsoleColor, background As ConsoleColor, screen As Screen, Optional marks As Func(Of List(Of (Row As Integer, Column As Integer, Length As Integer))) = Nothing)
            Dim code As String = buffer.Text
            If code.Length = 0 OrElse code.Length > MaximumLength Then
                Return
            End If
            Task.Run(Sub()
                         Dim ranges As List(Of CSharpToVBApp.Range)
                         Try
                             ranges = GetClassifiedRanges(code, language, format:=False).ToList()
                         Catch ex As Exception When Not TypeOf ex Is OutOfMemoryException
                             Return
                         End Try
                         screen.Post(Sub()
                                         If String.Equals(buffer.Text, code, StringComparison.Ordinal) Then
                                             Paint(buffer, ranges, plain, background, marks?.Invoke())
                                             screen.Invalidate()
                                         End If
                                     End Sub)
                     End Sub)
        End Sub

        Private Shared Sub Paint(buffer As TextBuffer, ranges As List(Of CSharpToVBApp.Range), plain As ConsoleColor, background As ConsoleColor, marks As List(Of (Row As Integer, Column As Integer, Length As Integer)))
            Dim lines As IReadOnlyList(Of TextBufferLine) = buffer.Lines
            ' where each line starts in the text, which separates its lines with a carriage return and a line feed
            Dim starts(lines.Count - 1) As Integer
            Dim position As Integer = 0
            For i As Integer = 0 To lines.Count - 1
                starts(i) = position
                position += lines(i).Text.Length + 2
                lines(i).ColorSpans.Clear()
            Next
            Dim row As Integer = 0
            For Each range As CSharpToVBApp.Range In ranges
                Dim color As ConsoleColor = ColorOf(range.ClassificationType, plain)
                If color = plain Then
                    Continue For
                End If
                Dim at As Integer = range.TextSpan.Start
                Dim last As Integer = range.TextSpan.End
                While row > 0 AndAlso starts(row) > at
                    row -= 1
                End While
                While at < last AndAlso row < lines.Count
                    If row + 1 < lines.Count AndAlso starts(row + 1) <= at Then
                        row += 1
                        Continue While
                    End If
                    Dim lineEnd As Integer = starts(row) + lines(row).Text.Length
                    If at < lineEnd Then
                        Dim stopAt As Integer = Math.Min(last, lineEnd)
                        lines(row).ColorSpans.Add(New ColorSpan With {.Start = at - starts(row), .Length = stopAt - at, .ForegroundColor = color, .BackgroundColor = background})
                        at = stopAt
                    Else
                        ' the line break: on to the start of the next line
                        at = lineEnd + 2
                    End If
                End While
            Next
            ' what the compiler objects to, on top of the colours of the code
            If marks IsNot Nothing Then
                For Each mark As (Row As Integer, Column As Integer, Length As Integer) In marks
                    If mark.Row >= 0 AndAlso mark.Row < lines.Count Then
                        Dim length As Integer = Math.Max(1, Math.Min(mark.Length, lines(mark.Row).Text.Length - mark.Column))
                        If mark.Column >= 0 AndAlso mark.Column < Math.Max(1, lines(mark.Row).Text.Length) Then
                            lines(mark.Row).ColorSpans.Add(New ColorSpan With {.Start = mark.Column, .Length = length, .ForegroundColor = ConsoleColor.White, .BackgroundColor = ConsoleColor.DarkRed})
                        End If
                    End If
                Next
            End If
        End Sub

    End Class

End Namespace
