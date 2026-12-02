' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CSharpToVBApp
Imports ProgressReportLibrary
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>The conversion of a folder runs without a window: a host that only keeps what it is told is enough.</summary>
    Public Class HeadlessConversionTests

        <Fact>
        Public Shared Async Function AFolderIsConvertedOnAnotherThreadWithoutAWindow() As Task
            Dim tempDirectory As String = IO.Path.GetTempPath() & "Headless" & Guid.NewGuid().ToString()
            Dim sourceDirectory As String = IO.Path.Combine(tempDirectory, "Source")
            Dim targetDirectory As String = IO.Path.Combine(tempDirectory, "Source_vb")
            Dim saved As IConversionSettings = CurrentSettings
            Try
                IO.Directory.CreateDirectory(sourceDirectory)
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "A.cs"), "public class A { public int F() { return 1; } }")
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "B.cs"), "public class B { public string G() { return ""x""; } }")
                CurrentSettings = New FixedConversionSettings
                Dim host As New RecordingHost
                Dim stats As New ProcessingStats("")
                Dim finished As Boolean = Await Task.Run(Function() ProcessFilesAsync(host, sourceDirectory, targetDirectory, "cs", stats, host.Session.CancellationTokenSource.Token))
                Assert.True(finished)
                Assert.True(IO.File.Exists(IO.Path.Combine(targetDirectory, "A.vb")))
                Assert.True(IO.File.Exists(IO.Path.Combine(targetDirectory, "B.vb")))
                Assert.Equal(2, host.Session.Summary.FilesConverted)
                Assert.NotEmpty(host.Statuses)
            Finally
                CurrentSettings = saved
                If IO.Directory.Exists(tempDirectory) Then
                    IO.Directory.Delete(tempDirectory, recursive:=True)
                End If
            End Try
        End Function


        <Fact>
        Public Shared Sub ExistingTargetFolderIsAskedAboutThroughThePrompts()
            Dim tempDirectory As String = IO.Path.GetTempPath() & "Prompts" & Guid.NewGuid().ToString()
            Dim sourceDirectory As String = IO.Path.Combine(tempDirectory, "Proj")
            Dim savedPrompts As IConversionPrompts = CurrentPrompts
            Dim savedSettings As IConversionSettings = CurrentSettings
            Try
                IO.Directory.CreateDirectory(sourceDirectory)
                IO.Directory.CreateDirectory(sourceDirectory & "_vb")
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory & "_vb", "Old.vb"), "old")
                CurrentSettings = New FixedConversionSettings With {.ExistingTargetAction = "Abort"}
                IO.File.WriteAllText(IO.Path.Combine(sourceDirectory, "A.cs"), "public class A { }")
                Dim prompts As New AnsweringPrompts(PromptAnswer.Cancel)
                CurrentPrompts = prompts
                Dim host As New RecordingHost
                Dim result As (SolutionRoot As String, ProjectRelativePath As String) = host.GetSavePath(sourceDirectory, promptIfDirExists:=True)
                Assert.Equal(String.Empty, result.SolutionRoot)
                Assert.Single(prompts.Messages)
                Assert.Contains("already has files", prompts.Messages(0), StringComparison.Ordinal)
            Finally
                CurrentPrompts = savedPrompts
                CurrentSettings = savedSettings
                If IO.Directory.Exists(tempDirectory) Then
                    IO.Directory.Delete(tempDirectory, recursive:=True)
                End If
            End Try
        End Sub
    End Class

    ''' <summary>Prompts with no one to ask: they give the same answer and keep what they were asked.</summary>
    Friend NotInheritable Class AnsweringPrompts
        Implements IConversionPrompts

        Private ReadOnly _answer As PromptAnswer

        Friend Sub New(answer As PromptAnswer)
            _answer = answer
        End Sub

        Public ReadOnly Property Messages As New List(Of String)

        Public Function Ask(message As String, title As String, buttons As PromptButtons, icon As PromptIcon) As PromptAnswer Implements IConversionPrompts.Ask
            Messages.Add(message)
            Return _answer
        End Function

        Public Function Choose(prompt As String, title As String, options As IReadOnlyList(Of String)) As String Implements IConversionPrompts.Choose
            Messages.Add(prompt)
            Return options(0)
        End Function

    End Class

    ''' <summary>A host with no window: it keeps what the conversion shows.</summary>
    Friend NotInheritable Class RecordingHost
        Implements IConversionHost

        Private ReadOnly _progress As New RecordingProgress

        Public ReadOnly Property Session As New ConversionSession Implements IConversionHost.Session

        Public ReadOnly Property Progress As RecordingProgress
            Get
                Return _progress
            End Get
        End Property

        Private ReadOnly Property IConversionHost_Progress As IProgressDisplay Implements IConversionHost.Progress
            Get
                Return _progress
            End Get
        End Property

        Public ReadOnly Property Statuses As New List(Of String)

        Public Property StatusText As String Implements IConversionHost.StatusText
            Get
                Return If(Statuses.Count = 0, "", Statuses(Statuses.Count - 1))
            End Get
            Set(value As String)
                SyncLock Statuses
                    Statuses.Add(value)
                End SyncLock
            End Set
        End Property

        Public Property BusyCursor As Boolean Implements IConversionHost.BusyCursor

        Public Sub RunOnUi(action As Action) Implements IConversionHost.RunOnUi
            action()
        End Sub

        Public Sub ClearFileLists() Implements IConversionHost.ClearFileLists
        End Sub

        Public Sub ClearBuffers() Implements IConversionHost.ClearBuffers
        End Sub

        Public Sub ResizeBuffers() Implements IConversionHost.ResizeBuffers
        End Sub

        Public Sub SetEditingEnabled(enabled As Boolean) Implements IConversionHost.SetEditingEnabled
        End Sub

        Public Sub ShowLastSolution(solutionFile As String) Implements IConversionHost.ShowLastSolution
        End Sub

        Public Sub ShowLastProject(projectFile As String) Implements IConversionHost.ShowLastProject
        End Sub

        Public Sub NoteRecentFile(path As String) Implements IConversionHost.NoteRecentFile
        End Sub

        Public Sub ShowConvertedCode(convertedCode As String, vbPreprocessorSymbols As List(Of KeyValuePair(Of String, Object))) Implements IConversionHost.ShowConvertedCode
        End Sub

        Public Sub ShowConversionFailure(message As String) Implements IConversionHost.ShowConversionFailure
        End Sub

        Public Sub ClearConvertedCode() Implements IConversionHost.ClearConvertedCode
        End Sub

        Public Sub ShowResult(headline As String, Optional failed As Boolean = False, Optional actions As ReportActions = Nothing, Optional targetFolder As String = Nothing) Implements IConversionHost.ShowResult
        End Sub

    End Class

    Friend NotInheritable Class RecordingProgress
        Implements IProgressDisplay

        Public ReadOnly Property Began As Boolean
            Get
                Return _began
            End Get
        End Property

        Public ReadOnly Property Finished As Boolean
            Get
                Return _finished
            End Get
        End Property

        Private _began As Boolean
        Private _finished As Boolean
        Private _busy As Boolean

        Public ReadOnly Property IsBusy As Boolean Implements IProgressDisplay.IsBusy
            Get
                Return _busy
            End Get
        End Property

        Public ReadOnly Property ProgressText As String Implements IProgressDisplay.ProgressText
            Get
                Return ""
            End Get
        End Property

        Public Property Title As String Implements IProgressDisplay.Title

        Public Sub Begin() Implements IProgressDisplay.Begin
            _busy = True
            _began = True
        End Sub

        Public Sub Finish() Implements IProgressDisplay.Finish
            _busy = False
            _finished = True
        End Sub

        Public Sub SetPass(current As Integer, total As Integer) Implements IProgressDisplay.SetPass
        End Sub

        Public Sub SetStatus(text As String) Implements IProgressDisplay.SetStatus
        End Sub

        Public Sub SetOverall(current As Long, maximum As Long, description As String) Implements IProgressDisplay.SetOverall
        End Sub

        Public Sub ReportStep(report As ProgressReport) Implements IProgressDisplay.ReportStep
        End Sub

        Public Sub SetIndeterminate() Implements IProgressDisplay.SetIndeterminate
        End Sub

    End Class

End Namespace
