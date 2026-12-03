Option Explicit On
Option Strict On
Option Infer On

Namespace ConsoleGUI

  ''' <summary>The numbers of the lines of a <see cref="TextBufferView"/>, in a column to the left of it. It follows the view as it scrolls.</summary>
  Public NotInheritable Class LineNumberGutter
    Inherits Control

    Private ReadOnly _view As TextBufferView

    Public Sub New(view As TextBufferView)
      Me._view = view
    End Sub

    ''' <summary>The columns the numbers need, with a column between them and the text.</summary>
    Public Function RequiredWidth() As Integer
      Dim count = If(Me._view.Buffer IsNot Nothing, Me._view.Buffer.Lines.Count, 0)
      Return Math.Max(3, count.ToString().Length) + 1
    End Function

    Public Overrides Sub Render(screen As Screen)

      If Not Me.Visible OrElse Me.Width < 1 Then
        Return
      End If

      Dim count = If(Me._view.Buffer IsNot Nothing, Me._view.Buffer.Lines.Count, 0)
      For row = 0 To Me.Height - 1
        Dim number = Me._view.WindowTop + row + 1
        Dim text = If(number <= count, number.ToString().PadLeft(Me.Width - 1) & " ", New String(" "c, Me.Width))
        screen.DrawString(Me.ScreenLeft, Me.ScreenTop + row, text, Me.ForegroundColor, Me.BackgroundColor)
      Next

    End Sub

  End Class

End Namespace
