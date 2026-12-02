' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Threading

''' <summary>
''' What a conversion of many files keeps while it runs: what it did, what had a problem, where it is, and how to cancel it. It has nothing of
''' a window in it, so any front end can hold one.
''' </summary>
Public NotInheritable Class ConversionSession

    Friend Property CancellationTokenSource As New CancellationTokenSource

    ''' <summary>The files of the conversion of many files that have a problem, for the report at its end.</summary>
    Friend ReadOnly Property ConversionProblems As New List(Of ConversionProblem)

    ''' <summary>The TODO comments the converter left in the converted files: what is left to do by hand.</summary>
    Friend ReadOnly Property WorkList As New List(Of ConversionProblem)

    ''' <summary>The number of files the conversion of many files left alone: on the ignore list, empty, or skipped by the converter (auto-generated).</summary>
    Friend Property SkippedCount As Integer

    ''' <summary>What the conversion of many files did, for the summary of the report.</summary>
    Friend ReadOnly Property Summary As New ConversionSummary

    ''' <summary>The folder the paths of the report are shown relative to.</summary>
    ''' <summary>What was done with the old contents of the target folder, for the report; Nothing when nothing was.</summary>
    Friend Property TargetNote As String

    ''' <summary>What the user chose to do with the old contents of the target folder before the conversion began (a zip is converted before the folder is dealt with).</summary>
    Friend Property TargetActionOverride As ExistingTargetAction?

    Friend Property ReportRoot As String

    ''' <summary>The framework picked for the projects that target several, kept for the rest of the conversion.</summary>
    Friend Property FrameworkChoice As String

    ''' <summary>When set, the paths in the progress panel are shown relative to it (the zip conversion works in a temporary folder).</summary>
    Friend Property ProgressPathRoot As String

    ' the title of the progress panel while a zip is converted, and where it is in its projects
    Friend Property ProgressTitleBase As String

    Friend Property ProgressProjectNumber As Integer

    Friend Property ProgressProjectCount As Integer

    Friend Property RequestToConvert As ConvertRequest

    Friend Property ResultOfConversion As ConversionResult

End Class
