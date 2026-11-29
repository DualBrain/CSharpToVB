' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' What the converter is still asked to do: each of these is a C# that has a Visual Basic equivalent that works.
    ''' </summary>
    Public Class OpenItemTests

        Private Shared Function Convert(code As String, Optional symbols As List(Of String) = Nothing, Optional alternates As List(Of List(Of String)) = Nothing, Optional wirings As DesignerWirings = Nothing) As String
            symbols = If(symbols, New List(Of String))
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code, .DesignerWirings = wirings}
            Dim references() As MetadataReference = CSharpReferences(GetType(System.Windows.Forms.Form).Assembly.Location, Nothing).ToArray
            Dim vbSymbols As New List(Of KeyValuePair(Of String, Object))(symbols.Select(Function(s As String) KeyValuePair.Create(Of String, Object)(s, True)))
            Dim result As ConversionResult = ConvertInputRequestWithVariants(request, New DefaultVbOptions, symbols, vbSymbols, references, Nothing, Nothing, alternates)
            If result.ConvertedCode Is Nothing Then
                Throw New InvalidOperationException(String.Join(Environment.NewLine, If(result.Exceptions, New List(Of Exception)).Select(Function(e As Exception) e.ToString())))
            End If
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        Private Shared Sub AssertParses(vb As String)
            Dim errors As String = String.Join(" | ", VisualBasic.VisualBasicSyntaxTree.ParseText(vb).GetDiagnostics().Where(Function(d As Diagnostic) d.Severity = DiagnosticSeverity.Error).Select(Function(d As Diagnostic) d.ToString()))
            Assert.True(errors.Length = 0, errors & vbLf & vb)
        End Sub

        <Fact>
        Public Shared Sub FieldKeywordIsABackingField()
            Dim vb As String = Convert("class C { public int X { get => field; set => field = value; } }")
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.DoesNotContain("field", vb, StringComparison.OrdinalIgnoreCase)
            Assert.Contains("Property X As Integer", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub FieldKeywordWithAnInitializerStartsWithIt()
            Dim vb As String = Convert("class C { public string Name { get; set => field = value ?? """"; } = ""n""; }")
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("""n""", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ClassHeaderInAnIfGivesBothHeaders()
            Dim vb As String = Convert("using System;
namespace N {
#if NET6_0_OR_GREATER
public sealed class C : IDisposable
#else
public class C
#endif
{
    public void Dispose() { }
}
}
", New List(Of String), New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("NotInheritable Class C", vb, StringComparison.Ordinal)
            Assert.Contains("Implements IDisposable", vb, StringComparison.Ordinal)
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub InterfaceHeaderInAnIfGivesBothHeaders()
            Dim vb As String = Convert("using System;
namespace N {
#if NET6_0_OR_GREATER
public interface I : IDisposable
#else
public interface I
#endif
{
    void M();
}
}
", New List(Of String), New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("Inherits IDisposable", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub StructPropertyInitializerIsSetByTheConstructors()
            Dim vb As String = Convert("struct S { public int P { get; set; } = 5; public S(int a) { P = a; } }")
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("Me.P = 5", vb, StringComparison.Ordinal)
            Assert.True(vb.IndexOf("Me.P = 5", StringComparison.Ordinal) < vb.IndexOf("P = a", StringComparison.Ordinal))
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub CommentAfterACallBeforeTheNextOneIsKept()
            Dim vb As String = Convert("class B { public B A() => this; public B C() => this; }
class D { B M() { return new B() // the note
        .A().C(); } }")
            Assert.True(vb.Contains("the note", StringComparison.Ordinal), vb)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub CommentsBeforeTheFirstTypeAreKeptWhenTheOnlyUsingIsSystem()
            Dim vb As String = Convert("using System;|// first|// second|class C { }".Replace("|", vbLf))
            Assert.Contains("' first" & vbLf & "' second" & vbLf & "Class C", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub DocumentationCommentBeforeTheFirstTypeIsKeptWhenTheOnlyUsingIsSystem()
            Dim vb As String = Convert("using System;|/// <summary>doc</summary>|class C { }".Replace("|", vbLf))
            Assert.Contains("''' <summary>doc</summary>", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub EmptyStructHeaderInAnIfKeepsItsEndIf()
            Dim vb As String = Convert("namespace N {|#if NET6_0_OR_GREATER|public struct S : System.IDisposable|#else|public struct S|#endif|{|}|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb.Replace("inactive branch", ""), StringComparison.Ordinal)
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            Assert.True(vb.IndexOf("#End If", StringComparison.Ordinal) < vb.IndexOf("End Structure", StringComparison.Ordinal), vb)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub EmptyInterfaceHeaderInAnIfKeepsItsEndIf()
            Dim vb As String = Convert("namespace N {|#if NET6_0_OR_GREATER|public interface I : System.IDisposable|#else|public interface I|#endif|{|}|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            Assert.True(vb.IndexOf("#End If", StringComparison.Ordinal) < vb.IndexOf("End Interface", StringComparison.Ordinal), vb)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ParameterlessStructConstructorIsAFunctionThatNewIsReplacedBy()
            Dim vb As String = Convert("struct S { public int X; public S() { X = 5; } static S Make() { return new S(); } static void Use() { var a = new S(); S b = new S(); } }")
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("Public Function CreateDefault() As S", vb, StringComparison.Ordinal)
            Assert.Contains("Return Me", vb, StringComparison.Ordinal)
            Assert.Equal(3, vb.Split({"(New S).CreateDefault()"}, StringSplitOptions.None).Length - 1)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ParameterlessStructConstructorFunctionAvoidsTheNamesOfMembers()
            Dim vb As String = Convert("struct S { public int X; public int CreateDefault; public S() { X = 5; } }")
            Assert.Contains("Function CreateDefault1()", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ParameterlessStructConstructorWithAFieldInitializerSetsItInTheFunction()
            Dim vb As String = Convert("struct S { public int X = 1; public S() { } public S(int a) { X = a; } }")
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.True(vb.IndexOf("Me.X = 1", StringComparison.Ordinal) > vb.IndexOf("CreateDefault", StringComparison.Ordinal), vb)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub CommentsBetweenTheCallsOfAChainAreAboveTheStatementInOrder()
            Dim vb As String = Convert("class C { string M(string s) {|if (s != null) {|return (s.Trim() // a|// b|.ToUpper() // c|// d|.ToLower());|}|return null; } }".Replace("|", vbLf))
            Dim positions As Integer() = {vb.IndexOf("' a", StringComparison.Ordinal), vb.IndexOf("' b", StringComparison.Ordinal), vb.IndexOf("' c", StringComparison.Ordinal), vb.IndexOf("' d", StringComparison.Ordinal), vb.IndexOf("Return s.Trim()", StringComparison.Ordinal)}
            Assert.True(positions(0) >= 0 AndAlso positions(0) < positions(1) AndAlso positions(1) < positions(2) AndAlso positions(2) < positions(3) AndAlso positions(3) < positions(4), vb)
            For Each line As String In vb.Split(vbLf)
                If line.TrimStart().StartsWith("' ", StringComparison.Ordinal) Then
                    Assert.True(line.StartsWith("        ", StringComparison.Ordinal), "a comment line is not indented: " & line)
                End If
            Next
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub TwoCommentsBetweenCallsOutsideParenthesesAreOnLinesOfTheirOwn()
            Dim vb As String = Convert("class C { string M(string s) {|return s.Trim() // a|// b|.ToUpper(); } }".Replace("|", vbLf))
            Assert.Contains("' a" & vbLf, vb, StringComparison.Ordinal)
            Assert.Contains("' b" & vbLf, vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub HoistedCommentsAreNotPrecededByABlankLine()
            Dim vb As String = Convert("class C { int M(bool f) {|if (f) {|return (1 // a|// b|+ 2);|}|return 0; } }".Replace("|", vbLf))
            Dim lines As String() = vb.Split(vbLf)
            Dim first As Integer = Array.FindIndex(lines, Function(l As String) l.Trim() = "' a")
            Assert.True(first > 0, vb)
            Assert.True(lines(first - 1).Trim().Length > 0, "a blank line is above the comments" & vbLf & vb)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ParameterlessStructConstructorOfAnotherFileIsAFunctionToo()
            Dim folder As String = IO.Path.Combine(IO.Path.GetTempPath(), "dsg" & Guid.NewGuid().ToString("N"))
            IO.Directory.CreateDirectory(folder)
            Try
                Dim structCode As String = "namespace N { public struct S { public int X; public S() { X = 5; } } }"
                Dim user As String = "namespace N { class U { S Make() { return new S(); } } }"
                IO.File.WriteAllText(IO.Path.Combine(folder, "S.cs"), structCode)
                IO.File.WriteAllText(IO.Path.Combine(folder, "U.cs"), user)
                Dim wirings As DesignerWirings = DesignerWirings.Scan(folder, False, Threading.CancellationToken.None)
                Dim vb As String = Convert(user, wirings:=wirings)
                Assert.True(vb.Contains("(New S).CreateDefault()", StringComparison.Ordinal), vb)
                Assert.True(Convert(structCode, wirings:=wirings).Contains("Public Function CreateDefault() As ", StringComparison.Ordinal), Convert(structCode, wirings:=wirings))
            Finally
                IO.Directory.Delete(folder, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ConstraintsInAnIfGiveBothHeaders()
            Dim vb As String = Convert("namespace N {|public class C<T>|#if NET6_0_OR_GREATER| where T : class|#endif|{|public void M() { }|}|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("#If NET6_0_OR_GREATER", vb, StringComparison.Ordinal)
            Assert.Contains("Of T As Class", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub EnumHeaderInAnIfGivesBothHeaders()
            Dim vb As String = Convert("namespace N {|#if NET6_0_OR_GREATER|public enum E : byte|#else|public enum E|#endif|{|A|}|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb.Replace("inactive branch", ""), StringComparison.Ordinal)
            Assert.Contains("Enum E As Byte", vb, StringComparison.Ordinal)
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub RecordHeaderInAnIfGivesBothHeaders()
            Dim vb As String = Convert("namespace N {|public record R(int A)|#if NET6_0_OR_GREATER| : System.IComparable|#endif|{|public int CompareTo(object o) => 0;|}|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("#If NET6_0_OR_GREATER", vb, StringComparison.Ordinal)
            Assert.Contains("Implements System.IComparable", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ParameterNamedLikeAMemberUsedByItsSimpleNameIsRenamed()
            Dim vb As String = Convert("class C { public int Value { get; } int M(int value) { return Value + value; } }")
            Assert.Contains("value1 As Integer", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub IfWithModifiersThatEndsRightBeforeTheClosingBraceConverts()
            Dim vb As String = Convert("class C { public int Count { get; }|#if X|static int M(C c) { return c.Count; }|#else|static int M(C c) { return 1; }|#endif|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"X"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("#If X", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub StructsWithTheSameNameInOtherNamespacesAreNotMixedUp()
            Dim folder As String = IO.Path.Combine(IO.Path.GetTempPath(), "dsg" & Guid.NewGuid().ToString("N"))
            IO.Directory.CreateDirectory(folder)
            Try
                Dim withConstructor As String = "namespace N1 { public struct S { public int X; public S() { X = 5; } } }"
                Dim without As String = "namespace N2 { public struct S { public int Y; } }"
                Dim userOfN2 As String = "namespace N2 { class U { object Make() { return new S(); } object Other() { return new N1.S(); } } }"
                Dim userOfN1 As String = "namespace N1 { class V { object Make() { return new S(); } } }"
                IO.File.WriteAllText(IO.Path.Combine(folder, "A.cs"), withConstructor)
                IO.File.WriteAllText(IO.Path.Combine(folder, "B.cs"), without)
                IO.File.WriteAllText(IO.Path.Combine(folder, "C.cs"), userOfN2)
                IO.File.WriteAllText(IO.Path.Combine(folder, "D.cs"), userOfN1)
                Dim wirings As DesignerWirings = DesignerWirings.Scan(folder, False, Threading.CancellationToken.None)
                Dim n2 As String = Convert(userOfN2, wirings:=wirings)
                Assert.Contains("Return New S", n2, StringComparison.Ordinal)
                Assert.DoesNotContain("(New S).CreateDefault()", n2, StringComparison.Ordinal)
                Assert.Contains("(New N1.S).CreateDefault()", n2, StringComparison.Ordinal)
                Assert.Contains("(New S).CreateDefault()", Convert(userOfN1, wirings:=wirings), StringComparison.Ordinal)
                Assert.DoesNotContain("CreateDefault", Convert(without, wirings:=wirings), StringComparison.Ordinal)
            Finally
                IO.Directory.Delete(folder, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub RecordHeaderInAnIfIsNotRepeatedWithTheMembers()
            Dim vb As String = Convert("namespace N {|public record R(int A)|#if NET6_0_OR_GREATER| : System.IComparable|#endif|{|public int CompareTo(object o) => 0;|}|}".Replace("|", vbLf), Nothing, New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.Equal(1, vb.Split({"Function CompareTo"}, StringSplitOptions.None).Length - 1)
            Assert.Equal(1, vb.Split({"Property A "}, StringSplitOptions.None).Length - 1)
            Assert.Contains("Implements System.IComparable", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub DeclaratorsStayInTheirOrder()
            Dim vb As String = Convert("class C { int A = 2, B; }")
            Assert.True(vb.IndexOf("A As", StringComparison.Ordinal) < vb.IndexOf("B As", StringComparison.Ordinal), vb)
        End Sub

        <Fact>
        Public Shared Sub ConstantByteTableIsNotAllocatedOnEveryRead()
            Dim vb As String = Convert("using System; class C { static ReadOnlySpan<byte> Table => new byte[] { 1, 2, 3 }; }")
            Assert.DoesNotContain("Return New Byte()", vb, StringComparison.Ordinal)
            Assert.Contains("Private Shared ReadOnly", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub DesignerHookupsOfAScannedFolderAreHandles()
            Dim folder As String = IO.Path.Combine(IO.Path.GetTempPath(), "dsg" & Guid.NewGuid().ToString("N"))
            IO.Directory.CreateDirectory(folder)
            Try
                Dim designer As String = "namespace App { partial class Form1 : System.Windows.Forms.Form {
    private System.Windows.Forms.Button button1;
    private void InitializeComponent() {
        this.button1 = new System.Windows.Forms.Button();
        this.button1.Click += new System.EventHandler(this.button1_Click);
    }
} }"
                Dim handlers As String = "namespace App { partial class Form1 { private void button1_Click(object sender, System.EventArgs e) { } } }"
                IO.File.WriteAllText(IO.Path.Combine(folder, "Form1.Designer.cs"), designer)
                IO.File.WriteAllText(IO.Path.Combine(folder, "Form1.cs"), handlers)
                Dim wirings As DesignerWirings = DesignerWirings.Scan(folder, False, Threading.CancellationToken.None)
                Assert.Contains("WithEvents button1", Convert(designer, wirings:=wirings), StringComparison.Ordinal)
                Assert.Contains("Handles button1.Click", Convert(handlers, wirings:=wirings), StringComparison.Ordinal)
            Finally
                IO.Directory.Delete(folder, True)
            End Try
        End Sub

        <Fact>
        Public Shared Sub FieldKeywordBackingFieldAvoidsTheNamesOfMembers()
            Dim vb As String = Convert("class C { int _x; public int X { get => field; set => field = value; } public static int S { get => field; set => field = value; } }")
            Assert.Contains("Private _x1 As Integer", vb, StringComparison.Ordinal)
            Assert.Contains("Private Shared _s As Integer", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub StructFieldKeywordPropertyWithAnInitializerIsSetByTheConstructors()
            Dim vb As String = Convert("struct S { public int P { get => field; set => field = value; } = 5; public S(int a) { P = a; } }")
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("Me._p = 5", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub BaseListInAnIfGivesBothHeaders()
            Dim vb As String = Convert("using System;
namespace N {
public class C
#if NET6_0_OR_GREATER
    : IDisposable
#endif
{
    public void Dispose() { }
}
}
", New List(Of String), New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("#If NET6_0_OR_GREATER", vb, StringComparison.Ordinal)
            Assert.Contains("Implements IDisposable", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub ModifiersInAnIfGiveBothHeaders()
            Dim vb As String = Convert("namespace N {
#if NET6_0_OR_GREATER
public sealed
#endif
class C
{
    public void M() { }
}
}
", New List(Of String), New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("NotInheritable Class C", vb, StringComparison.Ordinal)
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

        <Fact>
        Public Shared Sub HeaderInAnIfAfterAUsingOutsideANamespaceKeepsItsDirectives()
            Dim vb As String = Convert("using System;
#if NET6_0_OR_GREATER
public interface I : IDisposable
#else
public interface I
#endif
{
    void M();
}
", New List(Of String), New List(Of List(Of String)) From {New List(Of String) From {"NET6_0_OR_GREATER"}})
            Assert.DoesNotContain("TODO", vb, StringComparison.Ordinal)
            Assert.Contains("#If NET6_0_OR_GREATER", vb, StringComparison.Ordinal)
            Assert.Contains("Inherits IDisposable", vb, StringComparison.Ordinal)
            Assert.Contains("#End If", vb, StringComparison.Ordinal)
            AssertParses(vb)
        End Sub

    End Class
End Namespace
