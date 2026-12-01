' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>
''' The rewriters that go beyond a straight translation of C# to VB, each can be switched off. They are all on by default.
''' </summary>
Friend NotInheritable Class RewritersDialog
    Inherits Form

    Private ReadOnly _boxes As New Dictionary(Of String, CheckBox)(StringComparer.Ordinal)

    Friend Sub New()
        Me.Text = "Rewriters"
        Me.FormBorderStyle = FormBorderStyle.FixedDialog
        Me.StartPosition = FormStartPosition.CenterParent
        Me.MaximizeBox = False
        Me.MinimizeBox = False
        Me.ShowInTaskbar = False
        Me.AutoScaleMode = AutoScaleMode.Font
        Me.ClientSize = New Size(620, 470)

        Dim intro As New Label With {
            .Text = "These conversions go beyond a straight translation of C# to Visual Basic. Switch one off when it is not wanted, for example when a newer Visual Basic does what it stands in for.",
            .Location = New Point(12, 10),
            .Size = New Size(596, 36)
        }
        Me.Controls.Add(intro)

        Dim panel As New FlowLayoutPanel With {
            .Location = New Point(12, 52),
            .Size = New Size(596, 360),
            .FlowDirection = FlowDirection.TopDown,
            .WrapContents = False,
            .AutoScroll = True
        }
        Dim current As RewriterOptions = CurrentRewriters()
        For Each info As RewriterInfo In RewriterOptions.Catalog
            Dim box As New CheckBox With {
                .Text = info.Title,
                .Checked = current.IsEnabled(info.Key),
                .AutoSize = True,
                .Font = New Font(Me.Font, FontStyle.Bold),
                .Margin = New Padding(3, 8, 3, 0)
            }
            Dim description As New Label With {
                .Text = info.Description,
                .AutoSize = False,
                .Size = New Size(560, 34),
                .Margin = New Padding(22, 0, 3, 0)
            }
            _boxes(info.Key) = box
            panel.Controls.Add(box)
            panel.Controls.Add(description)
        Next
        Me.Controls.Add(panel)

        Dim allOn As New Button With {.Text = "All on", .Location = New Point(12, 428), .Size = New Size(80, 27)}
        AddHandler allOn.Click, Sub()
                                    For Each box As CheckBox In _boxes.Values
                                        box.Checked = True
                                    Next
                                End Sub
        Dim ok As New Button With {.Text = "OK", .Location = New Point(442, 428), .Size = New Size(80, 27), .DialogResult = DialogResult.OK}
        Dim cancel As New Button With {.Text = "Cancel", .Location = New Point(528, 428), .Size = New Size(80, 27), .DialogResult = DialogResult.Cancel}
        AddHandler ok.Click, AddressOf Me.Save
        Me.Controls.Add(allOn)
        Me.Controls.Add(ok)
        Me.Controls.Add(cancel)
        Me.AcceptButton = ok
        Me.CancelButton = cancel
    End Sub

    Private Sub Save(sender As Object, e As EventArgs)
        My.Settings.DisabledRewriters = New RewriterOptions(_boxes.Where(Function(kv As KeyValuePair(Of String, CheckBox)) Not kv.Value.Checked).Select(Function(kv As KeyValuePair(Of String, CheckBox)) kv.Key)).ToSetting()
        My.Settings.Save()
    End Sub

End Class
