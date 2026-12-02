' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports ProgressReportLibrary

''' <summary>
''' Where the progress of a conversion is shown: the progress panel of the window, or the line of a console.
''' </summary>
Public Interface IProgressDisplay

    ReadOnly Property IsBusy As Boolean

    ReadOnly Property ProgressText As String

    Property Title As String

    Sub Begin()

    Sub Finish()

    Sub SetPass(current As Integer, total As Integer)

    Sub SetStatus(text As String)

    Sub SetOverall(current As Long, maximum As Long, description As String)

    Sub ReportStep(report As ProgressReport)

    Sub SetIndeterminate()

End Interface
