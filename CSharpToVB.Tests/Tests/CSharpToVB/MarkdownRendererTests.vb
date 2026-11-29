' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Threading
Imports System.Windows.Forms
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.CSharpToVB

    Public Class MarkdownRendererTests

        Private Const Sample As String = "# Title" & vbLf &
            vbLf &
            "Some **bold** and _italic_ and `code` and SOME_NAME." & vbLf &
            vbLf &
            "1. first" & vbLf &
            "- second" & vbLf &
            vbLf &
            "| Error | Times |" & vbLf &
            "|---|---:|" & vbLf &
            "| BC30451 | 12 |" & vbLf &
            "| BC1 | 3 |" & vbLf &
            vbLf &
            "```" & vbLf &
            "line 3: TODO: x" & vbLf &
            "```" & vbLf

        Private Shared Function RenderOnSta(markdown As String) As String
            Dim rendered As String = Nothing
            Dim failure As Exception = Nothing
            Dim worker As New Thread(Sub()
                                         Try
                                             Using box As New RichTextBox
                                                 MarkdownRenderer.Render(box, markdown)
                                                 rendered = box.Text
                                             End Using
                                         Catch ex As Exception
                                             failure = ex
                                         End Try
                                     End Sub)
            worker.SetApartmentState(ApartmentState.STA)
            worker.Start()
            worker.Join()
            If failure IsNot Nothing Then
                Throw New InvalidOperationException("The rendering failed.", failure)
            End If
            Return rendered
        End Function

        <Fact>
        Public Shared Sub TheMarksAreNotShownButTheTextIs()
            Dim text As String = RenderOnSta(Sample)
            Assert.Contains("Title", text)
            Assert.DoesNotContain("# ", text)
            Assert.DoesNotContain("**", text)
            Assert.DoesNotContain("`", text)
            Assert.Contains("Some bold and italic and code and SOME_NAME.", text)
            Assert.Contains("1. first", text)
            Assert.Contains(ChrW(&H2022) & "  second", text)
            Assert.Contains("line 3: TODO: x", text)
        End Sub

        <Fact>
        Public Shared Sub TableColumnsAreLinedUp()
            Dim lines As String() = RenderOnSta(Sample).Split({vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries)
            Dim first As String = lines.Single(Function(line As String) line.Contains("BC30451", StringComparison.Ordinal))
            Dim second As String = lines.Single(Function(line As String) line.Contains("BC1", StringComparison.Ordinal))
            ' the right aligned column ends where the other one does
            Assert.Equal(first.Length, second.Length)
            Assert.EndsWith("12", first)
            Assert.EndsWith(" 3", second)
        End Sub

    End Class

End Namespace
