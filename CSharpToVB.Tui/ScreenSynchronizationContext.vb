' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ConsoleGUI

Namespace CSharpToVB.Tui

    ''' <summary>
    ''' Makes the screen the "thread of the window" for the conversion: what the conversion thread wants to show is posted to the thread that runs the
    ''' screen, and <see cref="Send"/> waits until it is done there.
    ''' </summary>
    Friend NotInheritable Class ScreenSynchronizationContext
        Inherits SynchronizationContext

        Private ReadOnly _screen As Screen

        Friend Sub New(screen As Screen)
            _screen = screen
        End Sub

        Public Overrides Sub Post(d As SendOrPostCallback, state As Object)
            _screen.Post(Sub() d(state))
        End Sub

        Public Overrides Sub Send(d As SendOrPostCallback, state As Object)
            Using done As New ManualResetEventSlim(False)
                Dim failure As Exception = Nothing
                _screen.Post(Sub()
                                 Try
                                     d(state)
                                 Catch ex As Exception
                                     failure = ex
                                 Finally
                                     done.Set()
                                 End Try
                             End Sub)
                done.Wait()
                If failure IsNot Nothing Then
                    Throw New InvalidOperationException(failure.Message, failure)
                End If
            End Using
        End Sub

    End Class

End Namespace
