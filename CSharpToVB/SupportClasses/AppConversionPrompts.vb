' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>The prompts of the Windows Forms app: its themed dialogs.</summary>
Friend NotInheritable Class AppConversionPrompts
    Implements IConversionPrompts

    Public Function Ask(message As String, title As String, buttons As PromptButtons, icon As PromptIcon) As PromptAnswer Implements IConversionPrompts.Ask
        Dim style As MsgBoxStyle = MsgBoxStyle.MsgBoxSetForeground
        Select Case buttons
            Case PromptButtons.YesNo
                style = style Or MsgBoxStyle.YesNo
            Case PromptButtons.YesNoCancel
                style = style Or MsgBoxStyle.YesNoCancel
            Case Else
                style = style Or MsgBoxStyle.OkOnly
        End Select
        Select Case icon
            Case PromptIcon.Question
                style = style Or MsgBoxStyle.Question
            Case PromptIcon.Error
                style = style Or MsgBoxStyle.Critical
            Case Else
                style = style Or MsgBoxStyle.Information
        End Select
        Select Case ThemedMsgBox(message, style, title)
            Case MsgBoxResult.Yes
                Return PromptAnswer.Yes
            Case MsgBoxResult.No
                Return PromptAnswer.No
            Case MsgBoxResult.Cancel
                Return PromptAnswer.Cancel
            Case Else
                Return PromptAnswer.Ok
        End Select
    End Function

    Public Function Choose(prompt As String, title As String, options As IReadOnlyList(Of String)) As String Implements IConversionPrompts.Choose
        Return ThemedChoice(prompt, title, options)
    End Function

End Class
