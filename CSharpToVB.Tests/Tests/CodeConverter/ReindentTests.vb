' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CodeConverter
Imports Xunit

Namespace Tests.CodeConverter

    <TestClass()> Public NotInheritable Class ReindentTests

        <Fact>
        Public Sub IndentationIsNarrowedAndLiteralsAreKept()
            Dim code As String = "Class C" & vbCrLf &
                                 "    Sub M()" & vbCrLf &
                                 "        Dim s = ""a" & vbCrLf & "        b""" & vbCrLf &
                                 "        Call N(1," & vbCrLf &
                                 "               2)" & vbCrLf &
                                 "    End Sub" & vbCrLf &
                                 "End Class" & vbCrLf
            Dim expected As String = "Class C" & vbCrLf &
                                     "  Sub M()" & vbCrLf &
                                     "    Dim s = ""a" & vbCrLf & "        b""" & vbCrLf &
                                     "    Call N(1," & vbCrLf &
                                     "        2)" & vbCrLf &
                                     "  End Sub" & vbCrLf &
                                     "End Class" & vbCrLf
            Assert.Equal(expected, ConversionResult.ReindentCode(code, 2))
        End Sub

    End Class

End Namespace
