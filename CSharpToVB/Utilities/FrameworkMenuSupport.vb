' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices

Friend Module FrameworkMenuSupport

    <Extension>
    Friend Sub AddDropDownMenuItem(dropDownItems As ToolStripItemCollection, itemName As String)
        dropDownItems.Add(New ToolStripMenuItem With {
            .AutoSize = True,
            .CheckOnClick = True,
            .ImageScaling = ToolStripItemImageScaling.None,
            .Name = $"{itemName}ToolStripMenuItem",
            .Text = itemName
        })
    End Sub

End Module
