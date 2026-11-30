Imports Helpers
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>
    ''' Gaps found by compiling the converted Roslyn samples: a method group of an object that is a plain argument needs AddressOf, and
    ''' a named params argument is an array in Visual Basic.
    ''' </summary>
    <TestClass()> Public Class MethodGroupAndParamsTests
        Inherits ConverterTestBase

        <Fact>
        Public Shared Sub CSharpToVbConversionToBooleanInLogicalOperators()
            TestConversionCSharpToVisualBasic("class Setting { public static implicit operator bool(Setting s) => true; }
class C {
    Setting a; Setting b;
    bool F(bool x) {
        if (a || x) return !b;
        return a && b;
    }
}",
"Class Setting

    Public Shared Widening Operator CType(s As Setting) As Boolean
        Return True
    End Operator
End Class

Class C

    Private a As Setting

    Private b As Setting

    Private Function F(x As Boolean) As Boolean
        If CBool(a) OrElse x Then
            Return Not CBool(b)
        End If

        Return CBool(a) AndAlso CBool(b)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOutVarOfAnIntPtr()
            TestConversionCSharpToVisualBasic("using System;
class C {
    static bool F(out IntPtr h) { h = IntPtr.Zero; return true; }
    void M() {
        F(out var h);
    }
}",
"Imports System.Runtime.InteropServices

Class C

    Private Shared Function F(<Out> ByRef h As IntPtr) As Boolean
        h = IntPtr.Zero
        Return True
    End Function

    Private Sub M()
        Dim h As IntPtr = Nothing
        F(h)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAwaitInFinallyWithAReturnInANestedTry()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;
class C {
    static async Task<int> Run() {
        try {
            try {
                return await Task.FromResult(1);
            }
            finally {
                Console.WriteLine(""inner"");
            }
        }
        catch (Exception) {
            return 2;
        }
        finally {
            await Task.Delay(1);
        }
    }
}",
"Imports System.Threading.Tasks

Class C

    Private Shared Async Function Run() As Task(Of Integer)
        Dim returned As Boolean = False
        Dim result As Integer = Nothing
        Dim pending As Exception = Nothing
        Try
            Try
                Try
                    result = Await Task.FromResult(1)
                    returned = True
                    GoTo leaveTry
                Finally
                    Console.WriteLine(""inner"")
                End Try
            Catch __unusedException1__ As Exception
                result = 2
                returned = True
                Exit Try
            End Try
        Catch failure As Exception
            pending = failure
        End Try

leaveTry:
        Await Task.Delay(1)
        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        If returned Then
            Return result
        End If
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbMethodGroupOfAnObjectAsArgument()
            TestConversionCSharpToVisualBasic("using System;
class Worker { public void Run(int x) { } }
class C {
    static void Register(Action<int> a) { }
    void F(Worker w) {
        Register(w.Run);
    }
}",
"Class Worker

    Public Sub Run(x As Integer)
    End Sub
End Class

Class C

    Private Shared Sub Register(a As Action(Of Integer))
    End Sub

    Private Sub F(w As Worker)
        Register(AddressOf w.Run)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNamedParamsArgumentIsAnArray()
            TestConversionCSharpToVisualBasic("class C {
    static void Tag(string name, params string[] tags) { }
    void F() {
        Tag(""a"", tags: ""b"");
        Tag(""a"", tags: new[] { ""b"", ""c"" });
    }
}",
"Class C

    Private Shared Sub Tag(name As String, ParamArray tags As String())
    End Sub

    Private Sub F()
        Tag(""a"", {""b""})
        Tag(""a"", {""b"", ""c""})
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPartialClassStaticInOnePartIsAModuleInAll()
            TestConversionCSharpToVisualBasic("public static partial class Helpers { public static void A() { } }
public partial class Helpers { public static void B() { } }",
"Public Partial Module Helpers

    Public Sub A()
    End Sub

End Module

Public Partial Module Helpers

    Public Sub B()
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbThisFieldKeepsTheNameOfItsDeclaration()
            TestConversionCSharpToVisualBasic("class SemanticModel { }
class P {
    private readonly SemanticModel semanticModel;
    public P(SemanticModel semanticModel) { this.semanticModel = semanticModel; }
}",
"Class SemanticModel
End Class

Class P

    Private ReadOnly semanticModel As SemanticModel

    Public Sub New(semanticModel1 As SemanticModel)
        Me.semanticModel = semanticModel1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNamedArgumentOfALibraryMethodKeepsTheNameOfItsParameter()
            TestConversionCSharpToVisualBasic("using System.Threading;
using System.Threading.Tasks;
class P {
    async Task F(CancellationToken cancellationToken) { await Task.Delay(1, cancellationToken: cancellationToken); }
}",
"Imports System.Threading
Imports System.Threading.Tasks

Class P

    Private Async Function F(cancellationToken1 As CancellationToken) As Task
        Await Task.Delay(1, cancellationToken:=cancellationToken1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAsyncMainWaitsForAnAsyncMethod()
            TestConversionCSharpToVisualBasic("using System.Threading.Tasks;
class Program {
    static async Task Main(string[] args) { await Task.Delay(1); }
}",
"Imports System.Threading.Tasks

Class Program

    Private Shared Async Function MainAsync(args As String()) As Task
        Await Task.Delay(1)
    End Function

    Public Shared Sub Main(args As String())
        MainAsync(args).GetAwaiter().GetResult()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPartOfAStaticClassInAnotherFileIsAModule()
            Dim peer As Microsoft.CodeAnalysis.SyntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("public static partial class Helpers { public static void A() { } }", path:="Helpers.A.cs")
            Dim request As New ConvertRequest(False, True, Nothing, Threading.CancellationToken.None) With {
                .SourceCode = "public partial class Helpers { public static void B() { } }",
                .PeerTrees = {peer}}
            Dim references As Microsoft.CodeAnalysis.MetadataReference() = CSharpReferences(Reflection.Assembly.Load("System.Windows.Forms").Location, Nothing).ToArray
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.Contains("Module Helpers", result.ConvertedCode)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAliasOfANamespaceThatIsAlsoImportedIsKept()
            TestConversionCSharpToVisualBasic("using System.Text;
using T = System.Text;
class C { T.StringBuilder B; }",
"Imports System.Text
Imports T = System.Text

Class C

    Private B As T.StringBuilder
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNamedParamsArgumentAfterOptionalOnesIsPositional()
            TestConversionCSharpToVisualBasic("class C {
    static void Make(string id, bool enabled = false, string help = null, params string[] tags) { }
    void F() {
        Make(""a"", enabled: true, tags: ""t"");
    }
}",
"Class C

    Private Shared Sub Make(id As String, Optional enabled As Boolean = False, Optional help As String = Nothing, ParamArray tags As String())
    End Sub

    Private Sub F()
        Make(""a"", True, Nothing, {""t""})
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFieldKeepsTheNameOfItsDeclarationInMemberAccessAndInitializer()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using Tokens = System.Collections.Generic.IEnumerable<string>;
static class P {
    public static string Parse(Tokens tokens) {
        var en = tokens.GetEnumerator();
        var ctx = new Context { tokens = en };
        return Next(ctx);
    }
    private struct Context { public IEnumerator<string> tokens; }
    private static string Next(Context ctx) { ctx.tokens.MoveNext(); return ctx.tokens.Current; }
}",
"Imports System.Collections.Generic
Imports Tokens = System.Collections.Generic.IEnumerable(Of String)

Module P

    Public Function Parse(tokens1 As Tokens) As String
        Dim en = tokens1.GetEnumerator()
        Dim ctx As New Context With
            {.tokens1 = en}
        Return [Next](ctx)
    End Function
    Private Structure Context

        Public tokens1 As IEnumerator(Of String)

    End Structure
    Private Function [Next](ctx As Context) As String
        ctx.tokens1.MoveNext()
        Return ctx.tokens1.Current
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTypeOfANamespaceHiddenByAClassOfTheSameNameIsGlobalQualified()
            TestConversionCSharpToVisualBasic("namespace Gen {
    public enum TokenType { A, B }
    public class Gen {
        static (TokenType, string)[] items = { (TokenType.A, ""x"") };
        public void F() {
            foreach (var (type, rule) in items) { System.Console.WriteLine(type); }
        }
    }
}",
"Namespace Gen

    Public Enum TokenType
        A
        B
    End Enum

    Public Class Gen

        Shared items As (TokenType, String)() = {(TokenType.A, ""x"")}

        Public Sub F()
            For Each tempTuple In items
                Dim type As Global.Gen.TokenType = tempTuple.Item1
                Dim rule As String = tempTuple.Item2
                Console.WriteLine(CObj(type))
            Next
        End Sub
    End Class
End Namespace")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbParameterNamedLikeAnInvokedMethodIsRenamed()
            TestConversionCSharpToVisualBasic("class C {
    static int List(int x) { return x; }
    int F(int list) { return List(list); }
}",
"Class C

    Private Shared Function List(x As Integer) As Integer
        Return x
    End Function

    Private Function F(list1 As Integer) As Integer
        Return List(list1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbParameterNamedLikeAMethodOfAnOuterTypeIsRenamed()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
static class Outer {
    static int List<T>(IEnumerable<T> x) { return 0; }
    class Inner {
        int F(IEnumerable<int> list) { return List(list); }
    }
}",
"Imports System.Collections.Generic

Module Outer

    Private Function List(Of T)(x As IEnumerable(Of T)) As Integer
        Return 0
    End Function
    Private Class Inner

        Private Function F(list1 As IEnumerable(Of Integer)) As Integer
            Return List(list1)
        End Function
    End Class

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExtensionMethodWithTypeArgumentsIsAStaticCall()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using System.Linq;
class C {
    void F(List<int> n) {
        foreach (var g in n.GroupBy<int, string>(x => x.ToString(), System.StringComparer.Ordinal)) { }
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Class C

    Private Sub F(n As List(Of Integer))
        For Each g In System.Linq.Enumerable.GroupBy(Of Integer, String)(n, Function(x) x.ToString(), System.StringComparer.Ordinal)
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSystemThreadingKeepsSystemWhenSystemWindowsIsImported()
            TestConversionCSharpToVisualBasic("using System;
using System.Windows;
class P {
    private System.Threading.Tasks.Task Other() { return null; }
}",
"Imports System.Windows

Class P

    Private Function Other() As System.Threading.Tasks.Task
        Return Nothing
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLocalFunctionUsedAboveItsDeclarationIsMovedUp()
            TestConversionCSharpToVisualBasic("using System;
class C {
    event EventHandler Done;
    void F(object o, bool add) {
        var c = o as C;
        if (c != null) {
            if (add) c.Done += OnDone;
            else c.Done -= OnDone;
            void OnDone(object sender, EventArgs e) { Console.WriteLine(c); }
        }
    }
}",
"Class C

    Private Event Done As EventHandler

    Private Sub F(o As Object, add As Boolean)
        Dim c1 = TryCast(o, C)
        If c1 IsNot Nothing Then
            Dim OnDone As Action(Of Object, EventArgs) = Sub(sender As Object, e As EventArgs)
                                                             Console.WriteLine(c1)
                                                         End Sub
            If add Then
                AddHandler c1.Done, AddressOf OnDone.Invoke
            Else
                RemoveHandler c1.Done, AddressOf OnDone.Invoke
            End If
        End If
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLocalFunctionPassedAsAnotherDelegateTypeIsAnAddressOfInvoke()
            TestConversionCSharpToVisualBasic("using System;
class C {
    static void Take(EventHandler h) { }
    void F() {
        void OnX(object sender, EventArgs e) { }
        Take(OnX);
    }
}",
"Class C

    Private Shared Sub Take(h As EventHandler)
    End Sub

    Private Sub F()
        Dim OnX As Action(Of Object, EventArgs) = Sub(sender As Object, e As EventArgs)
                                                  End Sub
        Take(AddressOf OnX.Invoke)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAwaitedSystemThreadingKeepsSystemWhenSystemWindowsIsImported()
            TestConversionCSharpToVisualBasic("using System;
using System.Windows;
class P {
    async void F() { await System.Threading.Tasks.Task.Delay(1); }
}",
"Imports System.Windows

Class P

    Private Async Sub F()
        Await System.Threading.Tasks.Task.Delay(1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCommentInTheBoundOfAForLoopGoesAboveIt()
            TestConversionCSharpToVisualBasic("class C {
    void F(string input) {
        for (int i = 0; i < input.Length /*&& more*/; i++) { System.Console.Write(i); }
    }
}",
"Class C

    Private Sub F(input As String)
        ' && more
        For i As Integer = 0 To input.Length - 1
            Console.Write(i)
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUnresolvedBaseTypeNamedLikeAnInterfaceIsImplemented()
            TestConversionCSharpToVisualBasic("class OutputLogger : ILogger { }",
"Class OutputLogger
    Implements ILogger

End Class")
        End Sub

    End Class
End Namespace
