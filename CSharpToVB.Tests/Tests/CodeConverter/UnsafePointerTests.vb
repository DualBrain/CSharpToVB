' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' The pointer into a locked buffer of an unsafe method is written with an IntPtr and the Marshal methods.
    ''' </summary>
    Public Class UnsafePointerTests

        Private Shared Function Convert(code As String) As String
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Return result.ConvertedCode
        End Function

        Private Const BitmapCode As String = "using System.Drawing; using System.Drawing.Imaging;
class C {
    Bitmap image = new Bitmap(7, 7, PixelFormat.Format32bppArgb);
    int[] bits = new int[49];
    unsafe private void Fill() {
        BitmapData data = image.LockBits(new Rectangle(0, 0, 7, 7), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        byte* dataPtr = (byte*)data.Scan0;
        int index = 0;
        for (int y = 0; y < 7; y++) {
            for (int x = 0; x < 7; x++) {
                dataPtr[0] = (byte)(0xFF & (bits[index] * 0xFF));
                dataPtr[3] = 255;
                index++;
                dataPtr += 4;
            }
        }
        image.UnlockBits(data);
    }
}"

        <Fact>
        Public Shared Sub PixelBufferPointerBecomesIntPtr()
            Dim converted As String = Convert(BitmapCode)
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains("As IntPtr = data.Scan0", converted, StringComparison.Ordinal)
            Assert.Contains("Marshal.WriteByte(dataPtr, 0,", converted, StringComparison.Ordinal)
            Assert.Contains("Marshal.WriteByte(dataPtr, 3, CByte(255))", converted, StringComparison.Ordinal)
            Assert.Contains("dataPtr = IntPtr.Add(dataPtr, CInt(4))", converted, StringComparison.Ordinal)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(converted).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & converted)
        End Sub

        <Fact>
        Public Shared Sub PointerThatIsNotJustWalkedStaysFlagged()
            Dim converted As String = Convert("unsafe class C { void M(int x) { int* p = &x; *p = 3; } }")
            Assert.Contains("TODO", converted, StringComparison.Ordinal)
        End Sub

    End Class

End Namespace
