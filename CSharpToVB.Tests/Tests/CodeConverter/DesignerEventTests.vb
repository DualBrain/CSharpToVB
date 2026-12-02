' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' The event hookups of a designer (this.button1.Click += ...) are WithEvents fields and Handles clauses, though the field and
    ''' the handler are in different files.
    ''' </summary>
    Public Class DesignerEventTests

        Private Const Designer As String = "namespace App { partial class Form1 {
    private System.Windows.Forms.Button button1;
    private System.Windows.Forms.TextBox textBox1;
    private System.Windows.Forms.CheckBox checkBox1;
    private void InitializeComponent() {
        this.button1 = new System.Windows.Forms.Button();
        this.textBox1 = new System.Windows.Forms.TextBox();
        this.checkBox1 = new System.Windows.Forms.CheckBox();
        this.button1.Text = ""Go"";
        this.button1.Click += new System.EventHandler(this.button1_Click);
        this.textBox1.Text = ""x"";
        this.textBox1.TextChanged += new System.EventHandler(this.textBox1_TextChanged);
        this.checkBox1.CheckedChanged += this.checkBox1_Changed;
    }
} }"
        Private Const Handlers As String = "namespace App { partial class Form1 : System.Windows.Forms.Form {
    private void button1_Click(object sender, System.EventArgs e) { }
    private void textBox1_TextChanged(object sender, System.EventArgs e) { }
    private void checkBox1_Changed(object sender, System.EventArgs e) { }
} }"

        Private Shared Function Convert(code As String, wirings As DesignerWirings) As String
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code, .DesignerWirings = wirings}
            Dim references As MetadataReference() = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success)
            Dim errors As String = String.Join(" | ", VisualBasicSyntaxTree.ParseText(result.ConvertedCode).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & result.ConvertedCode)
            Return result.ConvertedCode
        End Function

        <Fact>
        Public Shared Sub HookupsBecomeWithEventsAndHandles()
            Dim wirings As DesignerWirings = DesignerWirings.FromTrees({CSharp.CSharpSyntaxTree.ParseText(Designer), CSharp.CSharpSyntaxTree.ParseText(Handlers)})
            Dim designerCode As String = Convert(Designer, wirings)
            Dim handlerCode As String = Convert(Handlers, wirings)
            Assert.Contains("WithEvents button1", designerCode, StringComparison.Ordinal)
            Assert.Contains("WithEvents checkBox1", designerCode, StringComparison.Ordinal)
            Assert.DoesNotContain("AddHandler button1.Click", designerCode.Replace("Me.", "", StringComparison.Ordinal), StringComparison.Ordinal)
            Assert.Contains("Handles button1.Click", handlerCode, StringComparison.Ordinal)
            Assert.Contains("Handles checkBox1.CheckedChanged", handlerCode, StringComparison.Ordinal)
            ' Text is set before TextChanged is hooked up, which would raise the event while the form is built
            Assert.DoesNotContain("WithEvents textBox1", designerCode, StringComparison.Ordinal)
            Assert.Contains("AddHandler", designerCode, StringComparison.Ordinal)
            Assert.DoesNotContain("Handles textBox1", handlerCode, StringComparison.Ordinal)
        End Sub


        <Fact>
        Public Shared Sub HandlesFollowsTheParametersWhenTheBraceIsOnTheNextLine()
            Dim brace As String = "namespace App { partial class Form1 : System.Windows.Forms.Form {
    private void button1_Click(object sender, System.EventArgs e)
    {
    }
    private void textBox1_TextChanged(object sender, System.EventArgs e) // a comment
    {
    }
    private void checkBox1_Changed(object sender, System.EventArgs e)
    {
        int x = 1;
    }
} }"
            Dim wirings As DesignerWirings = DesignerWirings.FromTrees({CSharp.CSharpSyntaxTree.ParseText(Designer), CSharp.CSharpSyntaxTree.ParseText(brace)})
            Dim handlerCode As String = Convert(brace, wirings)
            Assert.Contains("Handles button1.Click", handlerCode, StringComparison.Ordinal)
            Assert.True(handlerCode.Contains(") Handles checkBox1.CheckedChanged", StringComparison.Ordinal), handlerCode)
        End Sub

    End Class

End Namespace
