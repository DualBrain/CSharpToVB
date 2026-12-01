' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Public Class DefaultVbOptions

    Public Sub New(optionCompare As String, optionCompareInclude As Boolean, optionExplicit As String, optionExplicitInclude As Boolean, optionInfer As String, optionInferInclude As Boolean, optionStrict As String, optionStrictInclude As Boolean, Optional wrapOverflow As Boolean = False, Optional rewriters As RewriterOptions = Nothing)
        Me.OptionCompare = optionCompare
        Me.OptionCompareInclude = optionCompareInclude
        Me.OptionExplicit = optionExplicit
        Me.OptionExplicitInclude = optionExplicitInclude
        Me.OptionInfer = optionInfer
        Me.OptionInferInclude = optionInferInclude
        Me.OptionStrict = optionStrict
        Me.OptionStrictInclude = optionStrictInclude
        Me.WrapOverflow = wrapOverflow
        Me.Rewriters = If(rewriters, New RewriterOptions)
    End Sub

    Public Sub New()

    End Sub

    Public ReadOnly Property OptionCompare As String = "Binary"
    Public ReadOnly Property OptionCompareInclude As Boolean
    Public ReadOnly Property OptionExplicit As String = "Off"
    Public ReadOnly Property OptionExplicitInclude As Boolean = True
    Public ReadOnly Property OptionInfer As String = "On"
    Public ReadOnly Property OptionInferInclude As Boolean = True
    Public ReadOnly Property OptionStrict As String = "Off"
    Public ReadOnly Property OptionStrictInclude As Boolean = True

    ''' <summary>
    ''' C# wraps around on overflow unless it is in a checked context, VB throws. When this is on, integer math outside checked(...)
    ''' is written out so that it wraps around, the way it already is inside unchecked(...). It makes the code longer.
    ''' </summary>
    Public ReadOnly Property WrapOverflow As Boolean

    ''' <summary>Which of the rewriters that go beyond a straight translation are on. All are on unless they are switched off.</summary>
    Public ReadOnly Property Rewriters As RewriterOptions = New RewriterOptions
End Class
