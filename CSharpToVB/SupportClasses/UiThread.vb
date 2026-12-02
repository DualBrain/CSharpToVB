' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Threading

''' <summary>
''' The thread of the window. A conversion runs on another thread so that the window stays alive, and what it wants to show goes through here. Where
''' there is no window (a command line, the unit tests) the work is simply done on the thread that asks.
''' </summary>
Friend Module UiThread

    Private _context As SynchronizationContext
    Private _threadId As Integer

    ''' <summary>Remembers the thread that calls it as the thread of the window.</summary>
    Friend Sub Initialize()
        _context = SynchronizationContext.Current
        _threadId = Environment.CurrentManagedThreadId
    End Sub

    Friend ReadOnly Property IsUiThread As Boolean
        Get
            Return _context Is Nothing OrElse Environment.CurrentManagedThreadId = _threadId
        End Get
    End Property

    ''' <summary>Does the action on the thread of the window and waits until it is done.</summary>
    Friend Sub Run(action As Action)
        If IsUiThread Then
            action()
        Else
            _context.Send(Sub(state As Object) action(), Nothing)
        End If
    End Sub

    ''' <summary>Does the work on the thread of the window and gives what it returns.</summary>
    Friend Function Run(Of T)(work As Func(Of T)) As T
        If IsUiThread Then
            Return work()
        End If
        Dim result As T
        _context.Send(Sub(state As Object) result = work(), Nothing)
        Return result
    End Function

    ''' <summary>Does the action on the thread of the window without waiting for it; the actions are done in the order they were given.</summary>
    Friend Sub Post(action As Action)
        If IsUiThread Then
            action()
        Else
            _context.Post(Sub(state As Object) action(), Nothing)
        End If
    End Sub

End Module
