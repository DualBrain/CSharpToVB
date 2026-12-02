' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public Enum PromptButtons
    Ok
    YesNo
    YesNoCancel
End Enum

Public Enum PromptIcon
    Information
    Question
    [Error]
End Enum

Public Enum PromptAnswer
    Ok
    Yes
    No
    Cancel
End Enum

''' <summary>
''' What a conversion asks the person who runs it: a question with buttons, or a pick from a list. The Windows Forms app shows dialogs; a command line
''' asks on the console, or answers from its options when it runs without anyone.
''' </summary>
Public Interface IConversionPrompts

    ''' <summary>Tells something or asks a question; gives the button that was chosen.</summary>
    Function Ask(message As String, title As String, buttons As PromptButtons, icon As PromptIcon) As PromptAnswer

    ''' <summary>Asks for one of the options; gives Nothing when none is chosen.</summary>
    Function Choose(prompt As String, title As String, options As IReadOnlyList(Of String)) As String

End Interface
