' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>
''' Where a conversion finds its settings and its prompts. A front end sets the defaults once when it starts; a piece of work (a task, a test) can set its
''' own, which follow the work that is started after it and are not seen by other work that runs at the same time.
''' </summary>
Public Module ConversionContext

    Private ReadOnly _settings As New Threading.AsyncLocal(Of IConversionSettings)
    Private ReadOnly _prompts As New Threading.AsyncLocal(Of IConversionPrompts)

    ''' <summary>What the conversion uses when no other is set for the work: the front end sets it when it starts, plain values until it does.</summary>
    Public Property DefaultSettings As IConversionSettings = New PlainConversionSettings

    ''' <summary>What the conversion uses when no other is set for the work: set by the front end when it starts.</summary>
    Public Property DefaultPrompts As IConversionPrompts = New NonInteractivePrompts

    Public Property CurrentSettings As IConversionSettings
        Get
            Return If(_settings.Value, If(DefaultSettings, New PlainConversionSettings))
        End Get
        Set(value As IConversionSettings)
            _settings.Value = value
        End Set
    End Property

    Public Property CurrentPrompts As IConversionPrompts
        Get
            Return If(_prompts.Value, If(DefaultPrompts, New NonInteractivePrompts))
        End Get
        Set(value As IConversionPrompts)
            _prompts.Value = value
        End Set
    End Property

End Module
