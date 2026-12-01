' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CSharpToVBApp
Imports Xunit

Namespace Tests.ProjectFile

    ''' <summary>
    ''' A converted project that uses Span or ReadOnlySpan gets the file with the two types of those names.
    ''' </summary>
    Public Class SpanCompatTests

        Private Shared Function NewFolder() As String
            Dim folder As String = Path.Combine(Path.GetTempPath(), "SpanCompat" & Guid.NewGuid().ToString("N"))
            Directory.CreateDirectory(folder)
            Return folder
        End Function

        <Fact>
        Public Shared Sub ProjectThatUsesASpanGetsTheFile()
            Dim folder As String = NewFolder()
            Try
                File.WriteAllText(Path.Combine(folder, "A.vb"), "Class A" & vbCrLf & "    Dim s As ReadOnlySpan(Of Byte)" & vbCrLf & "End Class" & vbCrLf)
                Assert.True(SpanCompatUtilities.WriteSpanCompatIfUsed(folder))
                Dim written As String = File.ReadAllText(Path.Combine(folder, "SpanCompat.vb"))
                Assert.Contains("Public Structure Span(Of T)", written, StringComparison.Ordinal)
                Assert.Contains("Public Structure ReadOnlySpan(Of T)", written, StringComparison.Ordinal)
            Finally
                Directory.Delete(folder, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub FilesOfSwitchedOffRewritersAreNotWritten()
            For Each off As String In {RewriterOptions.SpanShim, RewriterOptions.RefHandles}
                Dim folder As String = NewFolder()
                Try
                    File.WriteAllText(Path.Combine(folder, "A.vb"), "Class A" & vbCrLf & "    Dim s As ReadOnlySpan(Of Byte)" & vbCrLf & "    Dim r As RefCompat(Of Integer)" & vbCrLf & "End Class" & vbCrLf)
                    SpanCompatUtilities.WriteCompatFilesIfUsed(folder, New RewriterOptions({off}))
                    Assert.Equal(off <> RewriterOptions.SpanShim, File.Exists(Path.Combine(folder, "SpanCompat.vb")))
                    Assert.Equal(off <> RewriterOptions.RefHandles, File.Exists(Path.Combine(folder, "RefCompat.vb")))
                Finally
                    Directory.Delete(folder, True)
                End Try
            Next
            Dim all As String = NewFolder()
            Try
                File.WriteAllText(Path.Combine(all, "A.vb"), "Class A" & vbCrLf & "    Dim s As ReadOnlySpan(Of Byte)" & vbCrLf & "    Dim r As RefCompat(Of Integer)" & vbCrLf & "End Class" & vbCrLf)
                SpanCompatUtilities.WriteCompatFilesIfUsed(all, New RewriterOptions())
                Assert.True(File.Exists(Path.Combine(all, "SpanCompat.vb")) AndAlso File.Exists(Path.Combine(all, "RefCompat.vb")))
            Finally
                Directory.Delete(all, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ProjectWithoutASpanGetsNothing()
            Dim folder As String = NewFolder()
            Try
                File.WriteAllText(Path.Combine(folder, "A.vb"), "Class A" & vbCrLf & "End Class" & vbCrLf)
                Assert.False(SpanCompatUtilities.WriteSpanCompatIfUsed(folder))
                Assert.False(File.Exists(Path.Combine(folder, "SpanCompat.vb")))
            Finally
                Directory.Delete(folder, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ProjectThatUsesARefCompatGetsTheFile()
            Dim folder As String = NewFolder()
            Try
                File.WriteAllText(Path.Combine(folder, "A.vb"), "Class A" & vbCrLf & "    Function F() As RefCompat(Of Integer)" & vbCrLf & "    End Function" & vbCrLf & "End Class" & vbCrLf)
                Assert.True(SpanCompatUtilities.WriteRefCompatIfUsed(folder))
                Assert.Contains("Class RefCompat(Of T)", File.ReadAllText(Path.Combine(folder, "RefCompat.vb")), StringComparison.Ordinal)
            Finally
                Directory.Delete(folder, True)
            End Try
        End Sub

    End Class

End Namespace
