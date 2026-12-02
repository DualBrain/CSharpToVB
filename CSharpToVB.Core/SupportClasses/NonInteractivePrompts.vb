' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>
''' Prompts for a conversion that nobody watches: what is only told is told, a question is answered so that the conversion goes on (the first option,
''' Yes), and every message is kept.
''' </summary>
Public NotInheritable Class NonInteractivePrompts
    Implements IConversionPrompts

    ''' <summary>What the conversion told or asked, in order.</summary>
    Public ReadOnly Property Messages As New List(Of String)

    Public Function Ask(message As String, title As String, buttons As PromptButtons, icon As PromptIcon) As PromptAnswer Implements IConversionPrompts.Ask
        SyncLock Me.Messages
            Me.Messages.Add(message)
        End SyncLock
        Return If(buttons = PromptButtons.Ok, PromptAnswer.Ok, PromptAnswer.Yes)
    End Function

    Public Function Choose(prompt As String, title As String, options As IReadOnlyList(Of String)) As String Implements IConversionPrompts.Choose
        SyncLock Me.Messages
            Me.Messages.Add(prompt)
        End SyncLock
        Return If(options Is Nothing OrElse options.Count = 0, Nothing, options(0))
    End Function

End Class
