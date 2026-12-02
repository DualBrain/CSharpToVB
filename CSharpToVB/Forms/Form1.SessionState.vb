' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Partial Public Class Form1

    ' the state of the conversion lives in the session; these keep the names the window has always used for it

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property _cancellationTokenSource As Threading.CancellationTokenSource
        Get
            Return Me.Session.CancellationTokenSource
        End Get
        Set(value As Threading.CancellationTokenSource)
            Me.Session.CancellationTokenSource = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend ReadOnly Property ConversionProblems As List(Of ConversionProblem)
        Get
            Return Me.Session.ConversionProblems
        End Get
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend ReadOnly Property WorkList As List(Of ConversionProblem)
        Get
            Return Me.Session.WorkList
        End Get
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property SkippedCount As Integer
        Get
            Return Me.Session.SkippedCount
        End Get
        Set(value As Integer)
            Me.Session.SkippedCount = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend ReadOnly Property Summary As ConversionSummary
        Get
            Return Me.Session.Summary
        End Get
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property ReportRoot As String
        Get
            Return Me.Session.ReportRoot
        End Get
        Set(value As String)
            Me.Session.ReportRoot = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property FrameworkChoice As String
        Get
            Return Me.Session.FrameworkChoice
        End Get
        Set(value As String)
            Me.Session.FrameworkChoice = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property ProgressPathRoot As String
        Get
            Return Me.Session.ProgressPathRoot
        End Get
        Set(value As String)
            Me.Session.ProgressPathRoot = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property ProgressTitleBase As String
        Get
            Return Me.Session.ProgressTitleBase
        End Get
        Set(value As String)
            Me.Session.ProgressTitleBase = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property ProgressProjectNumber As Integer
        Get
            Return Me.Session.ProgressProjectNumber
        End Get
        Set(value As Integer)
            Me.Session.ProgressProjectNumber = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property ProgressProjectCount As Integer
        Get
            Return Me.Session.ProgressProjectCount
        End Get
        Set(value As Integer)
            Me.Session.ProgressProjectCount = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property _requestToConvert As ConvertRequest
        Get
            Return Me.Session.RequestToConvert
        End Get
        Set(value As ConvertRequest)
            Me.Session.RequestToConvert = value
        End Set
    End Property

    <System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)>
    Friend Property _resultOfConversion As ConversionResult
        Get
            Return Me.Session.ResultOfConversion
        End Get
        Set(value As ConversionResult)
            Me.Session.ResultOfConversion = value
        End Set
    End Property

End Class
