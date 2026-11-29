Imports Helpers
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>
    ''' The undocumented typed reference keywords have no Visual Basic form, they are flagged and the rest of the file still converts.
    ''' </summary>
    <TestClass()> Public Class TypedRefTests
        Inherits ConverterTestBase

        <Fact>
        Public Shared Sub CSharpToVbMakeRefRefTypeAndRefValue()
            TestConversionCSharpToVisualBasic("using System;
class C {
    void F(int c) {
        TypedReference tr = __makeref(c);
        Type t = __reftype(tr);
        int j = __refvalue(tr, int);
    }
}",
"Class C

    Private Sub F(c1 As Integer)
        ' TODO: Visual Basic does not support MakeRef Expressions.
        Dim tr As TypedReference = __makeref(c1)
        Dim t As Type = tr
        ' TODO: Visual Basic does not support RefValue Expressions.
        Dim j As Integer = __refvalue(tr, Integer)
    End Sub
End Class")
        End Sub

    End Class
End Namespace
