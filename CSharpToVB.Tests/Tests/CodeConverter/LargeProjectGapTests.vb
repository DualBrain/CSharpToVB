' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' Gaps found by converting a large project and compiling the result.
    ''' </summary>
    Public Class LargeProjectGapTests

        Private Shared Function Convert(code As String, ParamArray switchedOff() As String) As String
            Return ConvertWith(code, False, switchedOff)
        End Function

        Private Shared Function ConvertAsProject(code As String, ParamArray switchedOff() As String) As String
            Return ConvertWith(code, True, switchedOff)
        End Function

        Private Shared Function ConvertWith(code As String, isProject As Boolean, switchedOff() As String) As String
            Dim request As New ConvertRequest(True, isProject, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location), MetadataReference.CreateFromFile(GetType(System.Linq.Enumerable).Assembly.Location), MetadataReference.CreateFromFile(GetType(List(Of Integer)).Assembly.Location), MetadataReference.CreateFromFile(GetType(System.Linq.Expressions.Expression).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions("Binary", False, "Off", True, "On", True, "Off", True, False, New RewriterOptions(switchedOff)), New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success, result.Exceptions?.FirstOrDefault()?.ToString())
            Return result.ConvertedCode.Replace(vbCrLf, vbLf)
        End Function

        <Fact>
        Public Shared Sub LambdaBodyBeforeTheClosingParenthesisIsNotAContinuedLine()
            Dim converted As String = Convert("using System;
class C
{
    static void Sort2(int[] a, Func<int, int, int> c) { }
    static int Z(int a) => a;
    static void M(int[] arr) {
        Sort2(
            arr,
            (t1, t2) => Z(t1) - Z(t2)
        );
    }
}
")
            Assert.Contains("Return Z(t1) - Z(t2)" & vbLf, converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MinimumOfALongFromAnUncheckedCastIsLongMinValue()
            Dim converted As String = Convert("class C
{
    private const long Bit = unchecked((long)0x8000000000000000L);
}
")
            Assert.Contains("Long.MinValue", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("-9223372036854775808L", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub TupleAssignmentToMembersTypesTheTemporaryByTheMembers()
            Dim converted As String = Convert("class C
{
    string uri, prefix;
    C(string u) {
        if (u == null) { (this.uri, this.prefix) = (null, null); }
    }
}
")
            Assert.Contains("TupleTempVar As (String, String)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ArrayOfTuplesWithAGenericElementKeepsItsType()
            Dim converted As String = Convert("using System;
using System.Collections.Generic;
class C
{
    void M() {
        var withLength = new (uint, Dictionary<uint, int>)[] { (1, null), (2, null) };
    }
}
")
            Assert.Contains("(UInteger, Collections.Generic.Dictionary(Of UInteger, Integer))()", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("> As", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ImplicitArrayOfArraysIsCreatedAsAnArrayOfArrays()
            Dim converted As String = Convert("using System;
class C
{
    static object[] M() {
        var props1 = new int[0];
        var props2 = new int[0];
        return new object[] {1, new[] {props1, props2}};
    }
}
")
            Assert.Contains("New Integer()() {props1, props2}", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub OneLineLambdaInATupleIsInParentheses()
            Dim converted As String = Convert("using System;
class T { public void m(int a) {} }
class C
{
    static void M() {
        var a = new (Action, string)[] { (() => new T().m(0), ""x"") };
    }
}
")
            Assert.Contains("(Sub()", converted, StringComparison.Ordinal)
            Assert.Contains("((Sub()", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefLocalOfAnElementWithAChangingIndexIsEvaluatedOnce()
            Dim converted As String = Convert("class C
{
    static void N(int[] arr) {
        int j = 3;
        ref int x = ref arr[--j];
        x = 1;
    }
}
")
            Assert.Contains("Dim refIndex = j", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ArrayInAnObjectInitializerStaysAnArray()
            Dim converted As String = Convert("using System.Collections.Generic;
class C
{
    public struct Mutation {
        public int key;
        public IEnumerable<(int, int, bool)> state;
    }
    static Mutation[] M() {
        return new Mutation[] { new Mutation { key = 0, state = new[] {(0, 0, true)} } };
    }
}
")
            Assert.Contains(".state = {(0, 0, True)}", converted, StringComparison.Ordinal)
            Assert.DoesNotContain(" From ", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub SubLambdaThatStartsWithAParenthesisIsACall()
            Dim converted As String = Convert("using System;
class T { public void m(int a) {} }
class C
{
    static void M() {
        Action a = () => (new T()).m(0);
    }
}
")
            Assert.Contains("Sub() Call (New T", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub JaggedArrayOfNamedTuplesWithABound()
            Dim converted As String = Convert("class C
{
    static void M(int n) {
        var a = new (int value, bool isEnum)[n][];
    }
}
")
            Assert.Contains("ValueTuple(Of Integer, Boolean)", converted, StringComparison.Ordinal)
            Assert.Contains("As (value As Integer, isEnum As Boolean)()()", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub IndexerThatImplementsAnInterfaceMemberIsNotTheDefaultOne()
            Dim converted As String = Convert("using System.Collections.Generic;
public readonly struct V<T> : IReadOnlyList<T> {
    private readonly T[] a;
    public T this[int index] { get { return a[index]; } }
    T IReadOnlyList<T>.this[int index] => this[index];
    public int Count => a.Length;
    public IEnumerator<T> GetEnumerator() { return null; }
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() { return null; }
}")
            Assert.Equal(1, converted.Split({"Default "}, StringSplitOptions.None).Length - 1)
            Assert.DoesNotContain("ReadOnly Structure", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub InOverloadOfAMethodThatTakesTheValueIsOmitted()
            Dim converted As String = Convert("class L<T> {
    public void add(T item) { }
    public void add(in T item) { }
    public void other(in int a) { }
}")
            Assert.Equal(1, converted.Split({"Sub add("}, StringSplitOptions.None).Length - 1)
            Assert.Contains("Sub other(", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MemberNamedLikeAMethodOfAnotherTypeKeepsItsName()
            Dim converted As String = Convert("using System;
class L<T> {
    private T[] m_array = new T[4];
    private int m_length;
    public L(T[] initial) { m_array = initial; initial.AsSpan(1).Clear(); }
    public void clear() {
        if (m_length > 0) {
            asSpan().Clear();
            m_array.AsSpan(0, 1).Clear();
            m_length = 0;
        }
    }
    public Span<T> asSpan() => new Span<T>(m_array, 0, m_length);
    public void reset() { clear(); }
}
class U {
    void M(L<int> l) { l.clear(); }
}")
            Assert.DoesNotContain("clear1", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NullableClassConstraintOfAStructIsKept()
            Dim converted As String = Convert("using System;
public readonly struct W<T> : IEquatable<W<T>>, IEquatable<T> where T : class? {
    public readonly T value;
    public bool Equals(W<T> other) => value == other.value;
    public bool Equals(T other) => value == other;
    public static bool operator ==(W<T> x, W<T> y) => x.value == y.value;
    public static bool operator !=(W<T> x, W<T> y) => x.value != y.value;
}")
            Assert.True(converted.Contains("As Class", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionInsideALocalFunctionIsKept()
            Dim converted As String = Convert("using System;
class C
{
    public static void Sort<T>(T[] a)
    {
        void worker(T[] arr, int n)
        {
            static void swap(ref T x, ref T y) => (x, y) = (y, x);
            if (n > 1) swap(ref arr[0], ref arr[1]);
        }
        worker(a, a.Length);
    }
}")
            Assert.True(converted.Contains("swap", StringComparison.Ordinal) AndAlso converted.Split({"swap"}, StringSplitOptions.None).Length > 2, converted)
        End Sub

        <Fact>
        Public Shared Sub ExpressionBodiedTupleSwapIsWrittenOnce()
            Dim converted As String = Convert("class C
{
    static void Swap<T>(ref T x, ref T y) => (x, y) = (y, x);
    static void B(ref int p, ref int q) { (p, q) = (q, p); }
    static void M(ref int a, ref int b) {
        void local(ref int x, ref int y) => (x, y) = (y, x);
        local(ref a, ref b);
    }
}")
            Assert.True(converted.Split({"Dim TupleTempVar"}, StringSplitOptions.None).Length - 1 = 3, converted)
        End Sub

        <Fact>
        Public Shared Sub DefaultOfAGenericTypeKeepsItsTypeArguments()
            Dim converted As String = Convert("using System;
using System.Collections.Generic;
class C
{
    public static List<T> A<T>(int n, out List<T> list) { if (n == 0) { list = default; return default; } list = new List<T>(); return list; }
    public static T D<T>(System.Reflection.MethodInfo m) where T : Delegate { return (T)Delegate.CreateDelegate(typeof(T), m); }
}")
            Assert.True(Not converted.Contains("CType(Nothing, List)", StringComparison.Ordinal) AndAlso converted.Contains("CType(CObj(", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RefReturnsOfSeveralStatementsGiveAHandle()
            Dim converted As String = Convert("using System;
public struct Seg { public int bucketId; public int length; }
public struct DA<T> {
    private T[] m_array;
    public ref T this[int index] { get { return ref m_array[index]; } }
    public ref T first => ref m_array[0];
}
public class Dict<TKey, TValue> {
    private struct Slot { public TKey key; public TValue value; public int next; }
    private Slot[] m_slots = new Slot[4];
    public TValue this[TKey key] {
        get => getValueRef(key);
        set => getValueRef(key, true) = value;
    }
    public ref TValue getValueRef(TKey key, bool create = false) {
        for (int i = 0; i < m_slots.Length; i++) {
            ref Slot slot = ref m_slots[i];
            if (slot.key.Equals(key)) return ref slot.value;
        }
        if (!create) throw new ArgumentException();
        ref Slot s2 = ref m_slots[0];
        s2.key = key;
        return ref s2.value;
    }
}
public class U {
    DA<Seg> segs;
    void M(int id, int n) {
        segs[id - 1].bucketId = n;
        segs[id].length += 2;
        segs[0].length++;
        int x = segs[1].length;
        ref Seg r = ref segs[2];
        r.length = 5;
        Seg c = segs[3];
    }
}
public class H {
    Seg[] a = new Seg[4]; Seg[] b = new Seg[4];
    public ref Seg Pick(bool left, int i) {
        if (i < 0) throw new ArgumentException();
        return ref (left ? ref a[i] : ref b[i]);
    }
    public ref int Len(int i) { if (i < 0) i = 0; return ref a[i].length; }
    void W() {
        Pick(true, 1).bucketId = 7;
        Pick(false, 2).length += 3;
        Pick(true, 0) = new Seg();
        ref Seg p = ref Pick(true, 3);
        p.length = 9;
        ref int l = ref Len(1);
        l = 4;
        int v = Len(2) + p.length;
    }
}")
            Assert.True(converted.Contains("Function Pick(left As Boolean, i As Integer) As RefCompat(Of Seg)", StringComparison.Ordinal) AndAlso
                        converted.Contains("Return If(left, New RefCompat(Of Seg)(Function() a(i), Sub(refValue) a(i) = refValue)", StringComparison.Ordinal) AndAlso
                        converted.Contains("Dim refTemp = refHandle.Value", StringComparison.Ordinal) AndAlso
                        converted.Contains("refHandle.Value = refTemp", StringComparison.Ordinal) AndAlso
                        converted.Contains("Pick(True, 0).Value = New Seg", StringComparison.Ordinal) AndAlso
                        converted.Contains("pHandle.Value", StringComparison.Ordinal) AndAlso
                        converted.Contains("lHandle.Value = 4", StringComparison.Ordinal) AndAlso
                        converted.Contains("Len(2).Value + pHandle.Value.length", StringComparison.Ordinal) AndAlso
                        converted.Contains("Dim refTemp = segs(id - 1)", StringComparison.Ordinal) AndAlso
                        converted.Contains("segs(id - 1) = refTemp", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RefParameterThatIsHandedOutIsAHandle()
            Dim converted As String = Convert("public struct Node { public int flags; public int next; }
public class W {
    Node[] nodes = new Node[8];
    ref Node Get(int i) { return ref nodes[i]; }
    ref Node Walk(ref Node node) {
        while (true) {
            if ((node.flags & 1) != 0) break;
            node.flags |= 1;
            node = ref Get(node.next);
        }
        return ref node;
    }
    void Use() {
        ref Node local = ref Get(0);
        local = ref Walk(ref local);
        local.flags = 2;
    }
}")
            Assert.True(converted.Contains("Function Walk(node1 As RefCompat(Of Node)) As RefCompat(Of Node)", StringComparison.Ordinal) AndAlso
                        converted.Contains("Return node1", StringComparison.Ordinal) AndAlso
                        converted.Contains("Dim refArg = node1.Value.[next]", StringComparison.Ordinal) AndAlso
                        converted.Contains("node1.Value = refTemp", StringComparison.Ordinal) AndAlso
                        converted.Contains("Walk(localRef)", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RefToAMemberOfAStructureInASpanStoresTheElement()
            Dim converted As String = Convert("using System;
public struct Data { public int token; public int other; }
public struct Instr { public int op; public Data data; }
public class C {
    void M(Span<Instr> instrs, int i) {
        ref Instr instr = ref instrs[i];
        ref int t = ref (instr.op == 1 ? ref instr.data.token : ref instr.data.other);
        t = 5;
    }
}")
            Assert.True(converted.Contains("Dim refElement = instrs(i)", StringComparison.Ordinal) AndAlso
                        converted.Contains("refElement.data.token = refValue", StringComparison.Ordinal) AndAlso
                        converted.Contains("instrs(i) = refElement", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub ExpressionTreeOfAnActionIsOneLine()
            Dim converted As String = Convert("using System;
using System.Linq.Expressions;
public class C {
    public void Set(string k, int v) { }
    void M() {
        Expression<Action<C, string, int>> e = (x, k, v) => { x.Set(k, v); };
    }
}")
            Assert.Contains("= Sub(x, k, v) x.[Set](k, v)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ExpressionTreeOfAnActionWithAnExpressionBodyIsOneLine()
            Dim converted As String = Convert("using System;
using System.Linq.Expressions;
public class C {
    public void Set(string k, int v) { }
    static MemberInfo2 Get<T>(Expression<T> e) { return null; }
    class MemberInfo2 { }
    static MemberInfo2 f =
        Get<Action<C, string, int>>(
            (x, k, v) => x.Set(k, v)
        );
}")
            Assert.Contains("Sub(x, k, v) x.[Set](k, v)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LambdaParameterNamedLikeTheVariableOfALaterForLoopIsRenamed()
            Dim converted As String = Convert("using System.Linq;
public class C {
    void M(int n) {
        var q = Enumerable.Range(0, n).Select(i => i * 2).ToList();
        bool ok = true;
        for (int i = 0; i < n && ok; i++)
            ok &= i == q[i];
    }
}")
            Assert.DoesNotContain("Function(i)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MemberNamedLikeALambdaParameterKeepsItsName()
            Dim converted As String = Convert("using System;
using System.Linq.Expressions;
namespace TEST {
    public class X { }
    public class C4 { public int bar(int a, int b) => 0; public int bar(int a, string b) => 0; }
    public class C6<T> { public T x; }
}
namespace Other {
    public class K {
        static Type t = typeof(TEST.X);
        void M() {
            Expression<Func<TEST.C6<int>, int>> e = x => x.x;
            Expression<Func<TEST.C4, Func<int, int, int>>> g = x => x.bar;
        }
    }
}")
            Assert.True(converted.Contains("Function(x1) x1.x", StringComparison.Ordinal) AndAlso Not converted.Contains("x1.x1", StringComparison.Ordinal) AndAlso converted.Contains("AddressOf x1.bar", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub HoistedLocalFunctionsOfTheSameNameKeepTheirOwnParameters()
            Dim converted As String = Convert("using System;
public class C {
    void M(int n) {
        {
            void check(Func<int, bool> f, Func<int, int> g, int expected = 1) { Console.WriteLine(g(n) + expected); f(n); }
            check(x => true, x => x);
        }
        {
            void check(Func<int, int, int> set, Func<int, bool> del, int expected = 3) {
                void inner(int b) { Console.WriteLine(set(b, n) + expected); del(b); }
                inner(1);
            }
            check((a, b) => a, a => true);
        }
    }
}")
            Assert.Contains("Sub check1([set] As Func(Of Integer, Integer, Integer), del As Func(Of Integer, Boolean), n As Integer, Optional expected As Integer = 3)", converted, StringComparison.Ordinal)
            Assert.Contains("inner(1, [set], n, expected, del)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub HoistedLocalFunctionsOfAPartialTypeAreNamedByTheirPlace()
            Dim converted As String = Convert("using System;
public partial class C {
    void A(int n) { void add(int x, int y = 1) { Console.WriteLine(x + y); } add(n); }
}
public partial class C {
    void B(int n) { void add(int x, int y = 2) { Console.WriteLine(x - y); } add(n); }
}")
            Assert.Contains("Private Sub add(x As Integer, Optional y As Integer = 1)", converted, StringComparison.Ordinal)
            Assert.Contains("Private Sub add1(x As Integer, Optional y As Integer = 2)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub HoistedLocalFunctionsOfAPartialTypeInTwoFilesAreNamedByTheirFile()
            Dim peerFirst As SyntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("using System;
public partial class C { void A(int n) { void add(int x, int y = 1) { Console.WriteLine(x + y); } add(n); } }", path:="A.cs")
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {
                .SourceCode = "using System;
public partial class C { void B(int n) { void add(int x, int y = 2) { Console.WriteLine(x - y); } add(n); } }",
                .SourcePath = "B.cs",
                .PeerTrees = {peerFirst}}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location), MetadataReference.CreateFromFile(GetType(Console).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.Contains("Sub add1(", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EventOfAnotherFileOfTheFolderIsSubscribedWithAddHandler()
            Dim peer As SyntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("using System;
public class Dial { public event EventHandler Changed; }", path:="Controls.cs")
            Dim request As New ConvertRequest(True, False, Nothing, Threading.CancellationToken.None) With {
                .SourceCode = "using System;
public class Studio { void M(Dial dial) { dial.Changed += (s, e) => Console.WriteLine(1); } }",
                .SourcePath = "Studio.cs",
                .PeerTrees = {peer}}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location), MetadataReference.CreateFromFile(GetType(Console).Assembly.Location)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions, New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.Contains("AddHandler dial1.Changed", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EventComparedWithNullIsTheFieldOfTheEvent()
            Dim code As String = "using System;
class C {
    public event Action<int> Seek;
    bool M(bool d) { if (d && Seek != null) { Seek(1); } return Seek == null; }
}"
            Dim converted As String = Convert(code)
            Assert.Contains("SeekEvent IsNot Nothing", converted, StringComparison.Ordinal)
            Assert.Contains("SeekEvent Is Nothing", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("SeekEvent", Convert(code, RewriterOptions.EventNullCheck), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ChainedAssignmentOfPropertiesIsStatements()
            Dim code As String = "class P { public bool Enabled { get; set; } public decimal Value { get; set; } }
class C {
    P a, b, c;
    void M(bool on, decimal d) {
        a.Enabled = b.Enabled = on;
        a.Enabled = b.Enabled = c.Enabled = on && true;
        a.Value = b.Value = 0;
        a.Value = b.Value = d;
    }
}"
            Dim converted As String = Convert(code)
            Assert.True(Not converted.Contains("__InlineAssignHelper", StringComparison.Ordinal), converted)
            Assert.Contains("__InlineAssignHelper", Convert(code, RewriterOptions.ChainedPropertyAssignment), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub FieldThatOnlyDiffersByCaseFromAnInheritedMemberIsShadows()
            Dim code As String = "class B { public int Layout; protected int other; }
class D : B { int layout; int other2; }"
            Dim converted As String = Convert(code)
            Assert.Contains("Private Shadows layout As Integer", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Shadows other2", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Shadows", Convert(code, RewriterOptions.FieldNamedLikeInheritedMember), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub BaseGetHashCodeInAStructureUsesTheFields()
            Dim converted As String = Convert("public struct P { public double X; public double Y; public override int GetHashCode() { return base.GetHashCode(); } }")
            Assert.DoesNotContain("MyBase", converted, StringComparison.Ordinal)
            Assert.Contains("[X].GetHashCode() Xor Me.[Y].GetHashCode()", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionWithParamsIsAMethod()
            Dim converted As String = Convert("using System;
public class C {
    static int Sum(params int[] v) => v.Length;
    void M() {
        int Count(int first, params int[] rest) => rest.Length + first;
        Console.WriteLine(Count(1, 2, 3));
    }
}")
            Assert.Contains("ParamArray", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Function(first", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub HoistedLocalFunctionWithParamsTakesWhatItReadsBeforeTheParams()
            Dim converted As String = Convert("using System;
public class C {
    void M(int k) {
        int Count(int first, params int[] rest) => rest.Length + first + k;
        Console.WriteLine(Count(1, 2, 3));
        Console.WriteLine(Count(1));
    }
}")
            Assert.Contains("Count(first As Integer, k As Integer, ParamArray rest As Integer())", converted, StringComparison.Ordinal)
            Assert.Contains("Count(1, k, 2, 3)", converted, StringComparison.Ordinal)
            Assert.Contains("Count(1, k)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionUsedByAnotherLocalFunctionIsWrittenBeforeIt()
            Dim converted As String = Convert("using System;
public class C {
    void M(int k) {
        Run();
        void Outer(int a) { Inner(a); Console.WriteLine(k); }
        void Inner(int b) { Console.WriteLine(b + k); }
        void Run() { Outer(1); }
    }
}")
            Dim inner As Integer = converted.IndexOf("Inner As", StringComparison.Ordinal)
            Dim outer As Integer = converted.IndexOf("Outer As", StringComparison.Ordinal)
            Assert.True(inner >= 0 AndAlso outer > inner, converted)
        End Sub

        <Fact>
        Public Shared Sub MethodGroupInATupleElementIsADelegate()
            Dim converted As String = Convert("using System;
using System.Collections.Generic;
public static class Helper { public static void method1() { } }
public class C {
    public static IEnumerable<object[]> Data(params (Action, string)[] items) => null;
    public static IEnumerable<object[]> d = Data(
        (Helper.method1, ""a""),
        (() => { }, ""b""));
}")
            Assert.Contains("(AddressOf Helper.method1)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LoopVariableNamedLikeAVisualBasicRuntimeFunctionHasAType()
            Dim converted As String = Convert("using System.Collections.Generic;
public class C {
    public static IEnumerable<object> M(int[] spaces) {
        foreach (var space in spaces) yield return space;
    }
}")
            Assert.Contains("For Each space As Integer In", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionCalledWithNamedArgumentsIsAMethod()
            Dim converted As String = Convert("using System;
public class C {
    void M(int k) {
        void Add(int data, string name) { Console.WriteLine(data + k + name); }
        Add(name: ""a"", data: 1);
    }
}")
            Assert.Contains("Sub Add(", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Action(Of", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NullGivenToOneOfOverloadsOfTheSameCountHasItsType()
            Dim converted As String = Convert("public struct R { }
public class C {
    public C(string a, string b, string c) { }
    public C(string a, string b, R c) { }
    public static C Make() => new C(""x"", ""y"", null);
}")
            Assert.Contains("CType(Nothing, String)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub VolatileFieldIsReadAndWrittenThroughVolatile()
            Dim converted As String = Convert("public class Klass { }
public class C {
    private volatile Klass m_class;
    private volatile int m_count;
    public Klass Get() { if (m_class == null) m_class = new Klass(); return m_class; }
    public int Next() { m_count = 5; return m_count; }
}")
            Assert.Contains("System.Threading.Volatile.Write(m_class, New Klass)", converted, StringComparison.Ordinal)
            Assert.Contains("System.Threading.Volatile.Read(m_class)", converted, StringComparison.Ordinal)
            Assert.Contains("System.Threading.Volatile.Write(m_count, 5)", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("volatile modifier", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub VolatileEnumFieldGoesThroughMethodsWithABarrier()
            Dim converted As String = Convert("public enum St { A, B }
public struct C {
    private volatile St m_state;
    public St Current => m_state;
    public void Set() { m_state = St.B; }
}")
            Assert.Contains("VolatileRead(m_state)", converted, StringComparison.Ordinal)
            Assert.Contains("VolatileWrite(m_state, St.B)", converted, StringComparison.Ordinal)
            Assert.Contains("MemoryBarrier", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub VolatileFieldPassedByReferenceStaysAField()
            Dim converted As String = Convert("using System.Threading;
public class C {
    private volatile int m_n;
    public void Bump() { Interlocked.Increment(ref m_n); m_n++; }
}")
            Assert.Contains("Interlocked.Increment(m_n)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ForEachWithANestedDeconstructionTakesTheParts()
            Dim converted As String = Convert("using System;
using System.Collections.Generic;
public class C {
    void M(Dictionary<string, (int, bool)> d) {
        foreach (var (key, (val, flag)) in d)
            Console.WriteLine(key + val + flag);
    }
}")
            Assert.DoesNotContain("For Each Variable", converted, StringComparison.Ordinal)
            Assert.Contains("Deconstruct(", converted, StringComparison.Ordinal)
            Assert.Contains("As Integer", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub UncheckedConstantIsWrittenAsItsValue()
            Dim converted As String = Convert("public class C {
    const long signMask = unchecked(1L << 63);
    const int top = unchecked((int)0x80000000);
    const uint wrapped = unchecked(0u - 1);
}")
            Assert.Contains("Long.MinValue", converted, StringComparison.Ordinal)
            Assert.Contains("Integer.MinValue", converted, StringComparison.Ordinal)
            Assert.Contains("4294967295UI", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefStructWithoutRefFieldsHasNoRemark()
            Dim converted As String = Convert("public readonly ref struct R { private readonly int m; public R(int a) { m = a; } }")
            Assert.DoesNotContain("TODO", converted, StringComparison.Ordinal)
            Assert.Contains("Structure R", converted, StringComparison.Ordinal)
            Assert.Contains("TODO", Convert("public readonly ref struct R { private readonly int m; public R(int a) { m = a; } }", RewriterOptions.RefStructAsStructure), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub TupleElementNamedLikeATypeDoesNotRenameTheType()
            Dim converted As String = Convert("using System;
public class C {
    static void Add((int a, Func<int[], int> func, int argCount)[] items, int x) { }
    static void M() {
        Add(new (int a, Func<int[], int> func, int argCount)[] { (1, v => v[0], 1) }, 0);
    }
}")
            Assert.True(Not converted.Contains("Func1", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub UncheckedCastOfANegativeConstantToAByteEnumIsTheWrappedValue()
            Dim converted As String = Convert("public enum Kind : byte { A, B }
public class C {
    public Kind k = unchecked((Kind)(-1));
}")
            Assert.Contains("CType(255, Kind)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub HoistedLocalFunctionInAModuleIsNotShared()
            Dim converted As String = Convert("static class U
{
    public static void Sort<T>(T[] a)
    {
        static void swap(ref T x, ref T y) { T t = x; x = y; y = t; }
        swap(ref a[0], ref a[1]);
    }
}")
            Assert.True(converted.Contains("Sub swap(", StringComparison.Ordinal) AndAlso Not converted.Contains("Private Shared Sub swap", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub ReadOnlyRefLocalIsACopy()
            Dim converted As String = Convert("struct N { public int v; public int Get() => v; }
class C
{
    N a, b;
    int M(bool left) {
        ref readonly N pick = ref (left ? ref a : ref b);
        ref N other = ref b;
        int total = pick.v + other.v;
        return total;
    }
    void W(bool left) {
        ref N pick = ref (left ? ref a : ref b);
        pick.v = 4;
    }
}")
            Assert.True(converted.Contains("Dim pick As N = If(left, a, b)", StringComparison.Ordinal) AndAlso converted.Contains("b.v", StringComparison.Ordinal) AndAlso converted.Contains("pickRef.Value", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub MemberOfASpanElementInALoopWithoutBraces()
            Dim converted As String = Convert("using System;
struct Ins { public int blockId; public int flags; }
class C
{
    Ins[] arr = new Ins[3];
    Span<Ins> Get() => arr;
    void M()
    {
        var instructions = Get();
        for (int i = 0; i < instructions.Length; i++)
            instructions[i].blockId = -1;
        for (int i = 0; i < instructions.Length; i++)
            instructions[i].flags &= ~1;
    }
}")
            Assert.True(converted.Contains("blockId = -1", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RepointedRefLocalsAreHandles()
            Dim converted As String = Convert("using System;
struct N { public int v; }
class C
{
    static void Swap(ref int x, ref int y) { int t = x; x = y; y = t; }
    static void Sort(int[] span)
    {
        for (int i = 1; i < span.Length; i++)
        {
            ref int y = ref span[i];
            int j = i;
            while (j > 0)
            {
                ref int x = ref span[--j];
                if (x > y) Swap(ref x, ref y);
                y = ref x;
            }
        }
    }
}")
            Assert.True(converted.Contains("Dim yRef As RefCompat(Of Integer) = New RefCompat(Of Integer)(Function() span(refIndex)", StringComparison.Ordinal) AndAlso
                        converted.Contains("yRef = xRef", StringComparison.Ordinal) AndAlso
                        converted.Contains("Swap(xRef.Value, yRef.Value)", StringComparison.Ordinal) AndAlso
                        Not converted.Contains("Ref local", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub PointerChasingRefLocalsAreHandles()
            Dim converted As String = Convert("using System;
class Node { public Node next; public int v; }
struct Link { public int next; public int head; }
class C
{
    Node first; Link[] links = new Link[4]; int[] chains = new int[4];
    void Append(Node n)
    {
        ref Node tail = ref first;
        while (tail != null) tail = ref tail.next;
        tail = n;
    }
    void Unlink(int prevIndex, int chain, int target)
    {
        ref int prevRef = ref ((prevIndex != -1) ? ref links[prevIndex].next : ref chains[chain]);
        prevRef = target;
        int k = chains[0];
        ref int h = ref chains[chain];
        h = k;
    }
}")
            Assert.True(converted.Contains("Dim refObject = tailRef.Value", StringComparison.Ordinal) AndAlso
                        converted.Contains("tailRef = New RefCompat(Of Node)(Function() refObject.[next]", StringComparison.Ordinal) AndAlso
                        converted.Contains("Dim prevRefRef As RefCompat(Of Integer) = refHandle", StringComparison.Ordinal) AndAlso
                        Not converted.Contains("Ref local", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub MemberOfAStructReturnedByARefMethodIsStoredThroughItsSetter()
            Dim converted As String = Convert("struct S { public int f; }
class C
{
    S[] a = new S[4];
    public ref S Get(int i) => ref a[i];
    void M(int i) { Get(i + 1).f = 5; }
}")
            Assert.True(converted.Contains("Get_Set(", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RefLocalOfASingleTargetRefMethodStoresThroughItsSetter()
            Dim converted As String = Convert("struct Node { public int v; }
class C
{
    Node[] nodes = new Node[4];
    public ref Node Get(int id) => ref nodes[id];
    void M(int id, bool second)
    {
        ref Node n = ref Get(id);
        if (second) n = ref Get(id + 1);
        n.v = 3;
    }
}")
            Assert.True(converted.Contains("Get_Set(", StringComparison.Ordinal) AndAlso Not converted.Contains("Function() Get(id), Sub(refValue) Get(", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RefConditionalConditionKeepsItsSpaces()
            Dim converted As String = Convert("class P { static P a, b; string s;
    void M(string str, P x) {
        ref P inst = ref ((str != null && str.Length > 80) ? ref a : ref b);
        inst.s = str;
    }
}")
            Assert.Contains("str IsNot Nothing AndAlso str.Length > 80", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub SpanComparedWithNullIsTheDefault()
            Dim converted As String = Convert("using System;
class C {
    void M(ReadOnlySpan<int> arg, Span<int> other) {
        if (arg == null || arg.Length == 0) return;
        if (other != null) return;
    }
}")
            Assert.True(converted.Contains("arg.IsDefault", StringComparison.Ordinal) AndAlso converted.Contains("Not other.IsDefault", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub IndexInitializerOfATypeWithoutAddIsExpanded()
            Dim converted As String = Convert("using System;
public sealed class Table<TKey, TValue> where TKey : class {
    public TValue this[TKey key] { get => default; set { } }
}
class C {
    static readonly Table<Type, string> s_names = new Table<Type, string> {
        [typeof(bool)] = ""b"",
        [typeof(int)] = ""i"",
    };
}")
            Assert.True(converted.Contains("created(GetType(Boolean)) = ""b""", StringComparison.Ordinal) AndAlso Not converted.Contains("From {", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub PatternVariableInConstructorInitializerIsWrittenWhereItIsUsed()
            Dim converted As String = Convert("using System;
using System.Reflection;
class M {
    public M(int a, bool b) { }
    public M(MethodBase method) : this(method.GetParameters().Length, method is MethodInfo mi && mi.ReturnType != typeof(void)) { }
}")
            Dim newIndex As Integer = converted.IndexOf("Me.New(", StringComparison.Ordinal)
            Dim dimIndex As Integer = converted.IndexOf("Dim mi", StringComparison.Ordinal)
            Assert.True(newIndex > 0 AndAlso dimIndex < 0 AndAlso converted.Contains("GetType(System.Void)", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub MemberNamedLikeANestedTypeIsRenamed()
            Dim converted As String = Convert("class C {
    public enum Kind { A }
    public Kind kind => Kind.A;
    int _error() => 1;
    enum _Error { X }
    int M() => _error();
}")
            Assert.True(converted.Contains("Property kind1", StringComparison.Ordinal) AndAlso converted.Contains("_error1()", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub AttributeKeepsItsNameAfterAVariableOfAnotherCase()
            Dim converted As String = Convert("using System;
class C { int flags; }
[Flags]
enum E { A = 1, B = 2 }")
            Assert.True(converted.Contains("<Flags>", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub OperatorOfAStructInAStaticClassIsShared()
            Dim converted As String = Convert("static class H {
    public readonly struct T {
        public readonly int v;
        public static bool operator ==(T x, T y) => x.v == y.v;
        public static bool operator !=(T x, T y) => x.v != y.v;
        public override bool Equals(object o) => false;
        public override int GetHashCode() => 0;
    }
}")
            Assert.True(converted.Contains("Public Shared Operator =", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub OverrideWritesTheDefaultsOfTheBaseMethod()
            Dim converted As String = Convert("enum Lv { None, All }
class B { public virtual int F(string n, Lv level = Lv.All, bool flg = true) => 0; }
class D : B { public override int F(string n, Lv level, bool flg) => 1; }")
            Assert.True(converted.Contains("Optional level As Lv = ", StringComparison.Ordinal) AndAlso converted.Contains("Optional flg As Boolean = True", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub OverloadOfAShadowingMethodShadowsToo()
            Dim converted As String = Convert("class B { public virtual bool V() => true; }
class D : B {
    public new bool V() => false;
    public static bool V(bool b) => b;
}")
            Assert.False(converted.Contains("Overloads", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub AliasInANamespaceNamesItsTypeInFull()
            Dim converted As String = Convert("using System.Collections.Generic;
namespace N.Inner {
    using Pair = KeyValuePair<string, int>;
    class C { Pair p; }
}")
            Assert.True(converted.Contains("Imports Pair = System.Collections.Generic.KeyValuePair(Of", StringComparison.Ordinal) AndAlso Not converted.Contains("Global.", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub NamedArgumentIsNotACaptureOfALocalFunction()
            Dim converted As String = Convert("class C {
    bool T(int n, bool isStatic) => isStatic;
    int M(int a) {
        return F(a);
        int F(int x) { return T(x, isStatic: true) ? x : 0; }
    }
}")
            Assert.False(converted.Contains("isStatic As Boolean, isStatic", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub RewriterOptionsRoundTripThroughTheSetting()
            Dim options As New RewriterOptions({RewriterOptions.SpanShim, RewriterOptions.RefHandles})
            Dim again As RewriterOptions = RewriterOptions.FromSetting(options.ToSetting())
            Assert.False(again.IsEnabled(RewriterOptions.SpanShim))
            Assert.False(again.IsEnabled(RewriterOptions.RefHandles))
            Assert.True(again.IsEnabled(RewriterOptions.LocalFunctionHoisting))
            Assert.True(RewriterOptions.FromSetting("").IsEnabled(RewriterOptions.SpanShim))
            Assert.Equal(RewriterOptions.Catalog.Count, RewriterOptions.Catalog.Select(Function(i As RewriterInfo) i.Key).Distinct().Count())
        End Sub

        <Fact>
        Public Shared Sub ConstructorInitializerInliningCanBeSwitchedOff()
            Dim code As String = "using System;
using System.Reflection;
class M {
    public M(int a, bool b) { }
    public M(MethodBase method) : this(method.GetParameters().Length, method is MethodInfo mi && mi.ReturnType != typeof(void)) { }
}"
            Assert.DoesNotContain("Dim mi", Convert(code), StringComparison.Ordinal)
            Assert.Contains("Dim mi", Convert(code, RewriterOptions.ConstructorInitializerInlining), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub IndexInitializerExpansionCanBeSwitchedOff()
            Dim code As String = "using System;
public sealed class Table<TKey, TValue> where TKey : class {
    public TValue this[TKey key] { get => default; set { } }
}
class C {
    static readonly Table<Type, string> s_names = new Table<Type, string> { [typeof(bool)] = ""b"" };
}"
            Assert.Contains("created(GetType(Boolean)) = ""b""", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("created(GetType(Boolean)) = ""b""", Convert(code, RewriterOptions.IndexInitializerExpansion), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefHandlesCanBeSwitchedOff()
            Dim code As String = "class C {
    int[] a = new int[4];
    int[] b = new int[4];
    ref int Pick(bool first, int i) {
        if (first) { return ref a[i]; }
        return ref b[i];
    }
}"
            Assert.Contains("RefCompat(Of Integer)", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("RefCompat(Of Integer)", Convert(code, RewriterOptions.RefHandles), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub SpanShimCanBeSwitchedOff()
            Dim code As String = "using System;
class C {
    bool M(Span<int> s) { return s == null; }
}"
            Assert.Contains(".IsDefault", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain(".IsDefault", Convert(code, RewriterOptions.SpanShim), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefStoreThroughASetterCanBeSwitchedOff()
            Dim code As String = "struct S { public int f; }
class C
{
    S[] a = new S[4];
    public ref S Get(int i) => ref a[i];
    void M(int i) { Get(i + 1).f = 5; }
}"
            Assert.Contains("Get_Set(", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("Get_Set(", Convert(code, RewriterOptions.RefHandles), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefConditionalExpansionCanBeSwitchedOff()
            Dim code As String = "class C {
    int[] a = new int[4];
    int[] b = new int[4];
    void M(bool first, int i) {
        ref int x = ref (first ? ref a[i] : ref b[i]);
        x = 3;
    }
}"
            Dim withIt As String = Convert(code)
            Dim off As String = Convert(code, RewriterOptions.RefConditionalExpansion)
            Assert.NotEqual(withIt, off)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionHoistingCanBeSwitchedOff()
            Dim code As String = "class C {
    int M(int x) {
        return Twice(x);
        T Twice<T>(T n) { return n; }
    }
}"
            Assert.Contains("Function Twice(Of T)", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("Private Function Twice", Convert(code, RewriterOptions.LocalFunctionHoisting), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub UncheckedWrappingCanBeSwitchedOff()
            Dim code As String = "class C {
    int M(int a, int b) { return unchecked(a * b); }
}"
            Assert.NotEqual(Convert(code), Convert(code, RewriterOptions.UncheckedWrapping))
        End Sub

        <Fact>
        Public Shared Sub ControlCharsAsChrWCanBeSwitchedOff()
            Dim code As String = "class C {
    char M() { return '\n'; }
}"
            Assert.Contains("ChrW(10)", ConvertAsProject(code), StringComparison.Ordinal)
            Assert.DoesNotContain("ChrW(10)", ConvertAsProject(code, RewriterOptions.ControlCharsAsChrW), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ExpressionTreeLambdasCanBeSwitchedOff()
            Dim code As String = "using System;
using System.Linq.Expressions;
class P { public int A; }
class C {
    Expression<Func<int, P>> M() { return a => new P { A = a }; }
}"
            Assert.NotEqual(Convert(code), Convert(code, RewriterOptions.ExpressionTreeLambdas))
        End Sub

        <Fact>
        Public Shared Sub InheritedDefaultsCanBeSwitchedOff()
            Dim code As String = "class B { public virtual void M(int a = 5) { } }
class D : B { public override void M(int a) { } }"
            Assert.Contains("Optional a As Integer = 5", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("Optional a As Integer = 5" & vbLf & "", Convert(code, RewriterOptions.InheritedDefaults).Split({"Class D"}, StringSplitOptions.None)(1), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NestedTypeNameClashCanBeSwitchedOff()
            Dim code As String = "class C {
    public enum Kind { A }
    public Kind kind => Kind.A;
}"
            Assert.Contains("Property kind1", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("Property kind1", Convert(code, RewriterOptions.NestedTypeNameClash), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionPlacementCanBeSwitchedOff()
            Dim code As String = "class K { public int current; }
class C {
    void M() {
        K ctr;
        ctr = new K();
        doTest(10);
        ctr = new K();
        doTest(20);
        void doTest(int n) { ctr.current += n; }
    }
}"
            Assert.NotEqual(Convert(code), Convert(code, RewriterOptions.LocalFunctionPlacement))
        End Sub

        <Fact>
        Public Shared Sub ExpressionTreeOfACallIsOneLine()
            Dim converted As String = Convert("using System;
using System.Linq.Expressions;
class Scope { public int Get(string q, int start) => 0; }
class C {
    static T Make<TD, T>(Expression<TD> e) => default;
    static readonly int s_x = Make<Func<Scope, string, int, int>, int>(
        (scope, q, start) => scope.Get(q, start)
    );
}")
            Assert.True(converted.Contains("Function(scope2, q, start) scope2.[Get](q, start))", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub ByRefParameterUsedInALambdaIsCopied()
            Dim code As String = "class C {
    void M(ref int a) {
        void Inc() { a++; }
        Inc();
        Inc();
    }
}"
            Dim converted As String = Convert(code)
            Assert.Contains("ByRef a_Ref As Integer", converted, StringComparison.Ordinal)
            Assert.Contains("Dim a As Integer = a_Ref", converted, StringComparison.Ordinal)
            Assert.True(converted.Contains("a_Ref = a", StringComparison.Ordinal), converted)
            Dim off As String = Convert(code, RewriterOptions.ByRefParameterCopy)
            Assert.DoesNotContain("a_Ref", off, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodKeepsItsNameWhenAParameterHasIt()
            Dim converted As String = Convert("struct DA { public int length; }
class C {
    static int First(int[] a) => a.Length;
    DA m_items;
    public int length() => m_items.length;
    void Init(int[] items, int length) { if (length < 0) length = items.Length; }
}")
            Assert.True(converted.Contains("Function length()", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionOfAConstructorIsDeclared()
            Dim converted As String = Convert("using System;
class C {
    string a; string b;
    public C(string prefix) {
        string define(string name, bool upper = true) {
            return prefix + (upper ? name.ToUpper() : name);
        }
        a = define(""x"");
        b = define(""y"", false);
    }
}")
            Assert.Contains("Function define(name As String, prefix As String, Optional upper As Boolean = True)", converted, StringComparison.Ordinal)
            Assert.Contains("define(""y"", upper:=False, prefix:=prefix)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DeconstructionTargetDoesNotNameItsElements()
            Dim converted As String = Convert("enum ILOp { brfalse, brtrue }
class C {
    static bool Neg(int x) => x < 0;
    void M(int x) {
        ILOp ilOp, invIlOp;
        (ilOp, invIlOp) = Neg(x) ? (ILOp.brfalse, ILOp.brtrue) : (ILOp.brtrue, ILOp.brfalse);
    }
}")
            Assert.DoesNotContain("ilOp:=", converted, StringComparison.Ordinal)
            Assert.True(converted.Contains("ilOp1", StringComparison.Ordinal), converted)
            End Sub

        <Fact>
        Public Shared Sub NameOfARenamedMemberGivesTheNameOfC()
            Dim converted As String = Convert("class A {
    public class Settings { }
    public string settings() => nameof(settings);
}")
            Assert.Contains("""settings""", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("NameOf(settings1)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ControlCharInAConstantIsItsNumber()
            Dim code As String = "class A {
    static bool M(int d) {
        const int mask = 1 << ('\n' - 5) | 1 << ('\t' - 5);
        return ((1 << d) & mask) != 0;
    }
}"
            Dim converted As String = ConvertAsProject(code)
            Assert.DoesNotContain("ControlChars", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("AscW(10)", converted, StringComparison.Ordinal)
            Assert.Contains("AscW(", ConvertAsProject("class B { static int M(char c) { return c - 'a'; } }"), StringComparison.Ordinal)
            Assert.Contains("ControlChars", ConvertAsProject(code, RewriterOptions.ControlCharsAsChrW), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub StringCreateUsesTheSpanActionOfTheShim()
            Dim code As String = "using System;
using System.Buffers;
class A {
    static string M(string s) => string.Create(s.Length, s, (dest, state) => state.AsSpan().CopyTo(dest));
    static SpanAction<char, string> D = new SpanAction<char, string>(F);
    static SpanAction<char, string> E = new(F);
    static string G(string s) => string.Create(s.Length, s, F);
    static void F(Span<char> d, string s) { }
}"
            Dim converted As String = ConvertAsProject(code)
            Assert.Contains("CreateString(", converted, StringComparison.Ordinal)
            Assert.Contains("SpanCompatAction(Of Char, String)", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Buffers.SpanAction", converted, StringComparison.Ordinal)
            Dim off As String = ConvertAsProject(code, RewriterOptions.SpanShim)
            Assert.DoesNotContain("CreateString(", off, StringComparison.Ordinal)
            Assert.DoesNotContain("SpanCompatAction", off, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefReadOnlyPropertyOfAReadOnlyFieldHasNoSetter()
            Dim converted As String = Convert("struct Q { }
class T {
    private readonly Q m_name;
    private int m_count;
    public ref readonly Q name => ref m_name;
    public ref int count => ref m_count;
}")
            Assert.DoesNotContain("m_name = value", converted, StringComparison.Ordinal)
            Assert.Contains("m_count = value", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DelegateHeldByAPropertyIsInvoked()
            Dim converted As String = Convert("using System;
class T {
    public Func<int, int> F { get; set; }
    public Func<int, int> G;
    public int M() { return F(1) + G(2); }
}")
            Assert.Contains("F.Invoke(1)", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("G.Invoke", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DefaultOfANestedTypeInAConditionalKeepsTheOuterType()
            Dim converted As String = Convert("class B { public struct Local { } }
class T {
    B.Local M(bool b, B.Local x) { B.Local r = b ? x : default; return r; }
}")
            Assert.Contains("CType(Nothing, B.Local)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub GotoDefaultAfterANestedSwitchFindsItsLabel()
            Dim converted As String = Convert("class T {
    int M(int a, int b) {
        switch (a) {
            case 1:
                switch (b) { case 1: return 1; default: break; }
                goto default;
            case 2:
                return 2;
            default:
                return 3;
        }
    }
}")
            Dim jump As Integer = converted.IndexOf("GoTo _Select", StringComparison.Ordinal)
            Dim name As String = converted.Substring(jump + 5, converted.IndexOf(vbLf, jump, StringComparison.Ordinal) - jump - 5).Trim()
            Assert.Contains(name & ":", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionThatAnotherUsesIsWrittenFirst()
            Dim code As String = "using System;
class T {
    static int M(int[] a) {
        int x = Outer(a);
        int j = 5;
        return x + j;

        int Outer(int[] sp) { return Inner(sp, 1) ? 1 : 0; }
        bool Inner(int[] sp, int count) { return sp[count] > 0; }
    }
}"
            Dim converted As String = Convert(code)
            Assert.True(converted.IndexOf("Dim Inner As", StringComparison.Ordinal) < converted.IndexOf("Dim Outer As", StringComparison.Ordinal), converted)
            Dim unordered As String = Convert(code, RewriterOptions.LocalFunctionPlacement)
            Assert.True(unordered.IndexOf("Dim Outer As", StringComparison.Ordinal) < unordered.IndexOf("Dim Inner As", StringComparison.Ordinal), unordered)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionNamedLikeAParameterIsCalledByItsNewName()
            Dim converted As String = Convert("class T {
    static int N(int[] a) {
        int A(int[] sp) { return sp[0]; }
        return A(a);
    }
}")
            Assert.Contains("Dim A1 ", converted, StringComparison.Ordinal)
            Assert.Contains("Return A1(a)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub TypeNamedLikeAMemberIsQualified()
            Dim converted As String = Convert("namespace N { public class Ns { public static int AS3 = 1; } }
namespace M {
using N;
public class A {
    public int ns() { return 0; }
    public int Use() { return Ns.AS3; }
}}")
            Assert.Contains("Global.N.Ns.AS3", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalNamedLikeAKeywordAndAMemberHasOneNameAsAnArgument()
            Dim converted As String = Convert("class NS { }
class A {
    public NS @namespace() => null;
    void F(NS n) { }
    public void M() {
        var nameSpace = @namespace();
        F(nameSpace);
    }
}")
            Assert.Contains("F(nameSpace1)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AsToAnotherInstanceOfAGenericTypeGoesThroughObject()
            Dim converted As String = Convert("class V<T> {
    public static V<T> From<U>(V<U> other) {
        V<T> same = other as V<T>;
        return same;
    }
}")
            Assert.Contains("TryCast(CObj(other), V(Of T))", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DefaultOfAGenericTypeInAConditionalKeepsItsArguments()
            Dim converted As String = Convert("using System.Collections.Generic;
class T {
    List<int> M(bool b, List<int> x) { return b ? x : default; }
}")
            Assert.Matches("CType\(Nothing, [A-Za-z.]*List\(Of Integer\)\)", converted)
        End Sub

        <Fact>
        Public Shared Sub MethodGroupForOverloadsOfDelegatesNamesItsDelegate()
            Dim converted As String = Convert("using System;
delegate int ByIn(in int a, in int b);
class U {
    public static void Sort(int[] a, Comparison<int> c) { }
    public static void Sort(int[] a, ByIn c) { }
}
class T {
    int Cmp(in int a, in int b) => a - b;
    void M(int[] a) { U.Sort(a, this.Cmp); }
}")
            Assert.Contains("New ByIn(AddressOf Me.Cmp)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodGroupForAGenericMethodNamesItsDelegate()
            Dim converted As String = Convert("delegate int ByIn<T>(in T a, in T b);
class U { public static void Perm<T>(T[] a, ByIn<T> c) { } }
class T {
    int Cmp(in int a, in int b) => a - b;
    void M(int[] a) { U.Perm(a, this.Cmp); }
}")
            Assert.Contains("New ByIn(Of Integer)(AddressOf Me.Cmp)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ArrayGivenForASpanOfTHasItsTypeArgumentWritten()
            Dim code As String = "using System;
class T {
    static bool Check<E>(ReadOnlySpan<E> keys) => keys.Length > 0;
    static bool M(double[] a) => Check(a);
}"
            Assert.Contains("Check(Of Double)(a)", ConvertAsProject(code), StringComparison.Ordinal)
            Assert.DoesNotContain("Check(Of Double)", ConvertAsProject(code, RewriterOptions.SpanShim), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LambdaForOverloadsOfDelegatesNamesItsDelegate()
            Dim converted As String = Convert("using System;
delegate int ByIn<T>(in T a, in T b);
class U {
    public static void Sort<T>(T[] a, Comparison<T> c) { }
    public static void Sort<T>(T[] a, ByIn<T> c) { }
}
class T {
    void M(int[] a) { U.Sort(a, (x, y) => x - y); }
}")
            Assert.Contains("New Comparison(Of Integer)(Function(", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ExtensionOnAnArrayTakingASpanOfTHasNoTypeArguments()
            Dim converted As String = ConvertAsProject("using System;
class T {
    void M(byte[] a, Span<byte> s) { a.CopyTo(s); }
}")
            Assert.DoesNotContain("CopyTo(Of", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionWithRefCallingAnotherLocalFunctionIsAMethod()
            Dim converted As String = Convert("class T {
    long M(int[] data, int n) {
        int e = 3;
        return Round(data, n, ref e);
        long Round(int[] sp, int size, ref int exp) {
            return IsSet(sp, size) ? exp++ : exp;
        }
        bool IsSet(int[] sp, int index) => (sp[index] & 1) != 0;
    }
}")
            Assert.DoesNotContain("Local function was replaced with Lambda", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionWithRefCallingAnotherThatReadsTheMethodPassesItsVariables()
            Dim converted As String = Convert("class T {
    int M(int[] data, int k) {
        int e = 3;
        return Round(data, ref e);
        int Round(int[] sp, ref int exp) {
            return Mark(sp, 0) ? exp++ : exp;
        }
        bool Mark(int[] sp, int index) => (sp[index] & k) != 0;
    }
}")
            Assert.DoesNotContain("Local function was replaced with Lambda", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub PatternToAnotherInstanceOfAGenericTypeGoesThroughObject()
            Dim converted As String = Convert("class V<T> { }
class U<T> {
    V<T> M<X>(V<X> v) {
        if (v is V<T> same) { return same; }
        return null;
    }
}")
            Assert.Contains("TryCast(CObj(v1), V(Of T))", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub PatternVariableNamedLikeItsClassHasOneNameInAndOutsideOfTheTest()
            Dim converted As String = ConvertAsProject("class ASQName { public string uri; public string localName; }
struct QName {
    public QName(string a, string b) { }
    public override bool Equals(object o) => o is QName qname && this.Equals(qname);
    public bool Equals(QName other) => true;
    public static QName FromASQName(ASQName qname) => qname == null ? default : new QName(qname.uri, qname.localName);
    public static QName FromObject(object obj) {
        if (obj is ASQName qName)
            return new QName(qName.uri, qName.localName);
        return default(QName);
    }
}")
            Assert.Contains("qName2.uri", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalNamedLikeItsRenamedMethodGetsAnotherName()
            Dim converted As String = ConvertAsProject("class X {
    class Settings { public bool a; }
    public static Settings Current => null;
    public static void Other() {
        var settings = Current;
    }
    public static object settings() {
        var settings = Current;
        return settings.a;
    }
}")
            Assert.True(converted.Contains("Dim settings1_1 = Current"), converted)
            Assert.True(converted.Contains("Return settings1_1.a"), converted)
        End Sub

        <Fact>
        Public Shared Sub NamedDelegateOfALambdaKeepsTheSpacesOfItsBody()
            Dim converted As String = Convert("using System;
class U {
    public static void Throws(Action a) { }
    public static void Throws(Func<object> a) { }
}
class T {
    void M() { U.Throws(() => new T()); U.Throws(() => { M(); }); }
}")
            Assert.DoesNotContain("ReturnNew", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Returnarray", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionWithOutParameterIsAMethodWhenTheMethodAssignsWhatItReads()
            Dim code As String = "class T {
    int M(string s) {
        if (s == null) s = ""x"";
        Run(1, out int r);
        return r;
        void Run(int a, out int r) { r = s.Length + a; }
    }
}"
            Dim converted As String = Convert(code)
            Assert.DoesNotContain("Local function was replaced with Lambda", converted, StringComparison.Ordinal)
            Assert.Contains("Run(1, r, s)", converted.Replace("ByRef ", "").Replace("out ", ""), StringComparison.OrdinalIgnoreCase)
        End Sub

        <Fact>
        Public Shared Sub MemberKeepsItsNameWhenAParameterWasRenamed()
            Dim converted As String = Convert("using System;
public class A {
    static int First(int[] a) => a.Length;
    public A(int length) { }
    public int M() { int length = this.length; return length; }
    public virtual int length { get; set; }
}")
            Assert.Contains("= Me.length" & vbLf, converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ExpressionBodiedConstructorHasNoReturn()
            Dim converted As String = Convert("class R {
    public R(string a) => _init(a);
    void _init(string a) { }
}")
            Assert.DoesNotContain("Return _init", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CastOfACallToADelegateIsNotAnAddressOf()
            Dim converted As String = Convert("using System;
using System.Reflection;
delegate void D(int x);
class S {
    D m;
    void F(MethodInfo mi) { m = (D)mi.CreateDelegate(typeof(D)); }
}")
            Assert.DoesNotContain("AddressOf", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LoopVariableNamedLikeAnIndexerHasAType()
            Dim converted As String = Convert("using System.Collections.Generic;
class V<T> {
    public T this[int index] { get => default; set { } }
    public static void F(IEnumerable<T> data) { foreach (var item in data) { } }
}")
            Assert.Contains("For Each item As T In data", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub WriteThroughARefLocalOfACallUsesTheSnapshotAndTheSetter()
            Dim converted As String = Convert("public struct DN { public int dataType; public int flags; }
public class C {
    DN[] nodes = new DN[4];
    public ref DN getDataNode(int id) => ref nodes[id];
    void M(int[] nodeIds, int argsEndIndex) {
        ref DN argsOrRestNode = ref getDataNode(nodeIds[argsEndIndex]);
        argsOrRestNode.dataType = 3;
        argsOrRestNode.flags |= 4;
        argsEndIndex++;
    }
}")
            Assert.Contains("getDataNode_Set(nodeIds(argsEndIndexSnapshot), refTemp)", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("getDataNode(nodeIds(argsEndIndexSnapshot)) = ", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub WriteThroughARefLocalOfAnIndexerUsesTheSnapshot()
            Dim converted As String = Convert("public struct EH { public int parentId; public int tryEnd; }
public struct DA<T> { T[] m; public ref T this[int i] => ref m[i]; }
public class C {
    DA<EH> m_ehRegions;
    void M(int curIndex, int nextIndex) {
        ref EH nextRegion = ref m_ehRegions[nextIndex];
        nextIndex++;
        nextRegion.parentId = curIndex;
    }
}")
            Assert.Contains("m_ehRegions(nextIndexSnapshot) = refTemp", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ArgumentsOfAWrittenCallAreWorkedOutOnce()
            Dim converted As String = Convert("public struct DN { public int onPush; }
public class C {
    DN[] nodes = new DN[4];
    public ref DN getDataNode(int id) => ref nodes[id];
    int popped(int a) => a;
    void M(int pushId) { getDataNode(popped(pushId + 1)).onPush = 7; }
}")
            Assert.Contains("Dim refArg = popped(pushId + 1)", converted, StringComparison.Ordinal)
            Assert.Contains("getDataNode_Set(refArg, refTemp)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub UsingAliasQualificationCanBeSwitchedOff()
            Dim code As String = "using System.Collections.Generic;
namespace N.Inner {
    using Pair = KeyValuePair<string, int>;
    class C { Pair p; }
}"
            Assert.Contains("Imports Pair = System.Collections.Generic.KeyValuePair", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("Imports Pair = System.Collections.Generic.KeyValuePair", Convert(code, RewriterOptions.UsingAliasQualification), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionStaysBelowTheDeclarationOfWhatItUses()
            Dim converted As String = Convert("class K { public int current; }
class C {
    void M() {
        K ctr;
        ctr = new K();
        doTest(10);
        ctr = new K();
        doTest(20);
        void doTest(int n) { ctr.current += n; }
    }
}")
            Assert.True(converted.IndexOf("Dim ctr", StringComparison.Ordinal) < converted.IndexOf("Dim doTest", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub ArrayOfNamedTuplesKeepsTheNames()
            Dim converted As String = Convert("using System.Linq;
class C {
    static object[][] d = new (int a, int b)[] { (1, 2), (3, 4) }.Select(x => new object[] { x.a, x.b }).ToArray();
}")
            Assert.True(converted.Contains("New(a As Integer, b As Integer)()", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub ExpressionTreeOfANewIsOneLine()
            Dim converted As String = Convert("using System;
using System.Linq.Expressions;
class K { }
class C {
    static void Make(Expression<Func<K>> e) { }
    static void M() { Make(() => new K()); }
}")
            Assert.False(converted.Contains("End Function", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub NullCastToADelegateIsNotAnAddressOf()
            Dim converted As String = Convert("using System;
class C {
    static void F(Comparison<int> c) { }
    static void M() { F((Comparison<int>)null); }
}")
            Assert.False(converted.Contains("AddressOf", StringComparison.Ordinal), converted)
        End Sub

        <Fact>
        Public Shared Sub TupleElementKeepsTheNameOfARenamedVariable()
            Dim converted As String = Convert("enum Op { A }
class C {
    int M(Op op, bool u) {
        var t = (op, u);
        return t.op == Op.A ? 1 : 0;
    }
}")
            Assert.Contains("op:=", converted, StringComparison.OrdinalIgnoreCase)
        End Sub

        <Fact>
        Public Shared Sub TupleReturnedAsAnUnnamedTupleHasNoElementNames()
            Dim converted As String = Convert("enum Op { A }
class C {
    (int, Op) M(Op op) {
        int value = 1;
        return (value, op);
    }
}")
            Assert.DoesNotContain(":=", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NamedTupleGivenToAnUnnamedTupleTypeHasNoElementNames()
            Dim converted As String = Convert("class C {
    static void F(params (int, int)[] items) { }
    static void M() { F((x: 1, y: 2), (x: 3, y: 4)); }
}")
            Assert.DoesNotContain(":=", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LoopVariableUsedByALambdaIsCopiedInTheIteration()
            Dim converted As String = Convert("using System;
class C {
    static void Run(Func<int> f) { }
    static void M(int n) {
        for (int i = 0; i < n; i++) { Run(() => i + 1); }
    }
}")
            Assert.Contains("As Integer = i", converted, StringComparison.Ordinal)
            Assert.Contains("Function() iCopy + 1", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("iCopy", Convert("using System;
class C {
    static void Run(Func<int> f) { }
    static void M(int n) {
        for (int i = 0; i < n; i++) { Run(() => i + 1); }
    }
}", RewriterOptions.LoopVariableCopy), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AssignmentChainInAnEmbeddedStatementIsTwoStatements()
            Dim converted As String = Convert("using System.Text;
class C {
    StringBuilder m_sb;
    void M(StringBuilder sb, bool c) {
        if (c)
            sb = m_sb = new StringBuilder();
    }
}")
            Assert.DoesNotContain("__InlineAssignHelper", converted, StringComparison.Ordinal)
            Assert.Contains("sb = m_sb", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LocalThatACallAssignsIsDeclaredWithNothing()
            Dim converted As String = Convert("class C {
    static bool Look(string n, out string o) { o = null; return true; }
    static string M() {
        string found;
        Look(""a"", out found);
        return found;
    }
}")
            Assert.Contains("Dim found As String = Nothing", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub PropertyGivenAsAnArgumentIsNotRenamedForAParameterOfAnotherMethod()
            Dim converted As String = Convert("using System;
class C {
    int m_length;
    public int length => m_length;
    public Span<int> AsSpan(int start, int length) => default;
    Span<int> Add(int[] arr, int count) { return arr.AsSpan(length, count); }
}")
            Assert.DoesNotContain("AsSpan(length1", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub WhileTrueWithoutABreakIsADoLoop()
            Dim converted As String = Convert("class C {
    static int M(int n) {
        while (true) {
            if (n > 3) { return n; }
            n++;
            if (n == 1) continue;
        }
    }
}")
            Assert.Contains("Do", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("While True", converted, StringComparison.Ordinal)
            Assert.Contains("Continue Do", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub SpanEqualsWithAComparisonIsTheExtensionNotObjectEquals()
            Dim converted As String = Convert("using System;
class C {
    static bool M(ReadOnlySpan<char> span, string s) { return span.Equals(s, StringComparison.Ordinal); }
}")
            Assert.Contains("MemoryExtensions.Equals(span", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodNamedLikeAnObjectMethodInAnotherCaseIsOverloads()
            Dim converted As String = Convert("class C {
    public static string toString(int x) { return x.ToString(); }
}")
            Assert.Contains("Overloads", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub LoopVariableOfARefLocalThatARefConditionalChoosesIsCopied()
            Dim converted As String = Convert("struct D { public int a; public int b; }
struct I { public bool f; public D data; }
class C {
    static void M(I[] items) {
        for (int i = 0; i < items.Length; i++) {
            ref var instr = ref items[i];
            ref var chosen = ref (instr.f ? ref instr.data.a : ref instr.data.b);
            chosen = 1;
        }
    }
}")
            Assert.Contains("iCopy", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub UsingStaticInsideANamespaceIsImportedByItsWholeName()
            Dim converted As String = Convert("namespace A.B {
    using static Helper;
    internal static class Helper { public const int K = 1; }
    class C { int M() { return K; } }
}")
            Assert.Contains("Imports A.B.Helper", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub DebuggerHiddenOnAPropertyIsWrittenOnItsAccessors()
            Dim converted As String = Convert("using System.Diagnostics;
class C {
    int m;
    [DebuggerHidden]
    public int Value { get { return m; } set { m = value; } }
}")
            Assert.Equal(2, converted.Split(New String() {"<DebuggerHidden>"}, StringSplitOptions.None).Length - 1)
        End Sub

        <Fact>
        Public Shared Sub LambdaThatIsAnAssignmentReturnsWhatItAssigned()
            Dim converted As String = Convert("using System;
class C {
    static void Run(Func<object> f) { }
    static void M(object[] array, object[] values) { Run(() => array[2] = values[0]); }
}")
            Assert.DoesNotContain("__InlineAssignHelper", converted, StringComparison.Ordinal)
            Assert.Contains("Return array(2)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub PatternVariableThatReadsAnEarlierPatternVariableIsOnlySetWhenItMatched()
            Dim converted As String = Convert("using System;
using System.Linq.Expressions;
class C {
    static object M(MethodCallExpression e) {
        if (e.Object is ConstantExpression c && c.Value is System.Reflection.MethodInfo m)
            return m;
        return null;
    }
}")
            Assert.Contains("If(c1 IsNot Nothing, TryCast(c1.Value", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodCalledOnARefLocalOfARefIndexerElementIsCalledThroughAHandle()
            Dim converted As String = Convert("using System;
struct Bucket { int n; public int Next() { return n++; } }
struct Arr<E> { E[] a; public ref E this[int i] { get { return ref a[i]; } } }
class Pool {
    Arr<Bucket> buckets;
    int Use(int k) { ref Bucket b = ref buckets[k]; return b.Next(); }
}")
            Assert.Contains("RefCompat.Make(Function() buckets(k), Sub(refValue) buckets(k) = refValue).Eval(", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ControlCharacterStringIsNotTakenForBackspace()
            Dim converted As String = Convert("class C { string a = ""\u0080""; string b = ""\b""; }")
            Assert.DoesNotContain("vbBack = ", converted, StringComparison.Ordinal)
            Assert.Contains("a As String = ChrW(128)", converted, StringComparison.Ordinal)
            Assert.Contains("b As String = Microsoft.VisualBasic.vbBack", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefLocalKeepsTheValueOfAFieldThatChangesAfterIt()
            Dim converted As String = Convert("using System;
struct Slot { public string value; }
class Pool {
    Slot[] slots = new Slot[8];
    int count;
    string Add(string s) {
        ref Slot slot = ref slots[count];
        slot.value = s;
        count++;
        return slot.value;
    }
}")
            Assert.Contains("Return slots(countSnapshot).value", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ObjectConvertedByAnImplicitOperatorCallsTheOperator()
            Dim code As String = "using System;
struct W<T> { public T v; public static implicit operator W<T>(T value) { return new W<T> { v = value }; } }
class C { W<object> M(object o) { W<object> w = o; return w; } }"
            Assert.Contains("W(Of Object).op_Implicit(o)", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("op_Implicit", Convert(code, RewriterOptions.ObjectToUserConversion), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub PostIncrementValueInAProjectIsTheNewValueLessOne()
            Dim code As String = "class C { int n; int Next() => n++; }"
            Assert.Contains("Threading.Interlocked.Increment(n) - 1", ConvertAsProject(code), StringComparison.Ordinal)
            Assert.Contains("Math.Min(", Convert(code), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MemberRenamedForANestedTypeKeepsItsNameInTheAttribute()
            Dim code As String = "using System;
class ExportAttribute : Attribute { public string name; public string nsUri; }
class C {
    class Settings { }
    [Export(nsUri = ""x"")]
    public static object settings() => null;
}"
            Dim converted As String = Convert(code)
            Assert.Contains("Function settings1()", converted, StringComparison.Ordinal)
            Assert.Contains("name:=""settings""", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("name:=""settings""", Convert(code, RewriterOptions.RenamedMemberNameAttribute), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RandomNextBytesOfASpanFillsTheSpan()
            Dim code As String = "using System;
class C {
    uint M(Random rng) {
        Span<byte> bytes = stackalloc byte[4];
        rng.NextBytes(bytes);
        return bytes[0];
    }
}"
            Assert.Contains("SpanCompatExtensions.NextBytes(rng, bytes)", ConvertAsProject(code), StringComparison.Ordinal)
            Assert.DoesNotContain("SpanCompatExtensions.NextBytes", ConvertAsProject(code, RewriterOptions.SpanFrameworkCalls), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NullGivenToObjectAmongOverloadsThatTakeAStructureIsTypedAsObject()
            Dim code As String = "struct Q { public bool Equals(object o) => false; public bool Equals(Q q) => true; }
class C { bool M(Q q) => q.Equals(null); void N() { Check(default(Q).Equals(null)); Check((new Q()).Equals(null)); } void Check(bool b) { } }"
            Assert.Contains("q1.Equals(CType(Nothing, Object))", Convert(code), StringComparison.Ordinal)
            Assert.Equal(3, ConvertAsProject(code).Split(New String() {"CType(Nothing, Object)"}, StringSplitOptions.None).Length - 1)
            Assert.DoesNotContain("CType(Nothing, Object)", Convert(code, RewriterOptions.ObjectNullAmongStructureOverloads), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub CharCastOfAnIntKeepsTheLower16Bits()
            Dim code As String = "class C { char M(int n) => (char)n; }"
            Assert.Contains("ChrW(CInt((n) And &HFFFF))", ConvertAsProject(code), StringComparison.Ordinal)
            Assert.DoesNotContain("&HFFFF", ConvertAsProject(code, RewriterOptions.CharCastWrapping), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub StringsThatMayBeNullAreComparedWithStringEqualsInAProject()
            Dim code As String = "class C { bool M(string a, string b) => a == b; bool N(string a) => a == ""x""; }"
            Dim converted As String = ConvertAsProject(code)
            Assert.Contains("String.Equals(a, b)", converted, StringComparison.Ordinal)
            Assert.Contains("a = ""x""", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("String.Equals", ConvertAsProject(code, RewriterOptions.StringNullVersusEmpty), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EqualsOfNullInANullableContextIsTypedAsObject()
            Dim code As String = "#nullable enable
using System;
public readonly struct Q : IEquatable<Q> { public override bool Equals(object? o) => o is Q q && this == q; public bool Equals(Q o) => true; public static bool operator ==(Q a, Q b) => true; public static bool operator !=(Q a, Q b) => false; public override int GetHashCode() => 0; }
class Assert { public static void False(bool b) { } }
class C { void N() { Assert.False(default(Q).Equals(null)); } }"
            Assert.Contains("Equals(CType(Nothing, Object))", Convert(code), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EqualsOfNullOnATypeThatIsNotKnownIsTypedAsObject()
            Dim code As String = "class C { bool M(Elsewhere.Q q) => q.Equals(null); bool N() => default(Elsewhere.Q).Equals(null) && (new Elsewhere.Q(1)).Equals(null); }"
            Assert.Contains("Equals(CType(Nothing, Object))", ConvertAsProject(code), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EqualsOfNullInAnUnresolvedAssertIsTypedAsObject()
            Dim code As String = "using Mariana.AVM2.Core;
using Xunit;
public class QNameTest {
    [Fact]
    public void equalsMethodTest_withNonQNameObject() {
        Assert.False(default(QName).Equals(null));
        Assert.False((new QName("""", ""a"")).Equals(null));
        Assert.False((new QName("""", ""a"")).Equals(new object()));
    }
}"
            Dim converted As String = ConvertAsProject(code)
            Assert.DoesNotContain("Equals(Nothing)", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub EqualsOfNullOnAStructureFromAReferencedAssemblyIsTypedAsObject()
            Dim library As String = "using System;
namespace Mariana.AVM2.Core {
    public readonly struct QName : IEquatable<QName> {
        public override bool Equals(object obj) => obj is QName q && this == q;
        public bool Equals(QName obj) => this == obj;
        public override int GetHashCode() => 0;
        public static bool operator ==(QName a, QName b) => true;
        public static bool operator !=(QName a, QName b) => false;
    }
}"
            Dim compilation As Microsoft.CodeAnalysis.CSharp.CSharpCompilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("Lib",
                {Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(library)},
                {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location), MetadataReference.CreateFromFile(IO.Path.Combine(IO.Path.GetDirectoryName(GetType(Object).Assembly.Location), "System.Runtime.dll")), MetadataReference.CreateFromFile(IO.Path.Combine(IO.Path.GetDirectoryName(GetType(Object).Assembly.Location), "netstandard.dll"))},
                New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            Dim stream As New IO.MemoryStream
            Dim emitted As Microsoft.CodeAnalysis.Emit.EmitResult = compilation.Emit(stream)
            Assert.True(emitted.Success, String.Join(vbLf, emitted.Diagnostics.Select(Function(d) d.ToString())))
            stream.Position = 0
            Dim code As String = "using Mariana.AVM2.Core;
public class T { public bool M() => default(QName).Equals(null); public bool N() => (new QName()).Equals(null); }"
            Dim request As New ConvertRequest(True, True, Nothing, Threading.CancellationToken.None) With {.SourceCode = code}
            Dim references() As MetadataReference = {MetadataReference.CreateFromFile(GetType(Object).Assembly.Location), MetadataReference.CreateFromFile(GetType(System.Linq.Enumerable).Assembly.Location), MetadataReference.CreateFromFile(GetType(List(Of Integer)).Assembly.Location), MetadataReference.CreateFromStream(stream)}
            Dim result As ConversionResult = ConvertInputRequest(request, New DefaultVbOptions("Binary", False, "Off", True, "On", True, "Off", True, False, New RewriterOptions()), New List(Of String), New List(Of KeyValuePair(Of String, Object)), references, Nothing, Nothing)
            Assert.True(result.ResultStatus = ConversionResult.ResultTriState.Success, result.Exceptions?.FirstOrDefault()?.ToString())
            Assert.DoesNotContain("Equals(Nothing)", result.ConvertedCode, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub NullGivenToAStructureWithAnOperatorFromAReferenceTypeCallsTheOperator()
            Dim code As String = "struct Q { public static implicit operator Q(string s) => new Q(); public bool Equals(Q q) => true; }
class C { bool M(Q q) => q.Equals(null); }"
            Assert.Contains("Q.op_Implicit(CType(Nothing, String))", Convert(code), StringComparison.Ordinal)
            Assert.DoesNotContain("op_Implicit", Convert(code, RewriterOptions.NullThroughUserConversion), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub SpanShimReversesAndCopiesOverlappingSpansInPlace()
            Dim folder As String = AppContext.BaseDirectory
            While Not IO.File.Exists(IO.Path.Combine(folder, "CSharpToVB.Core", "Resources", "SpanCompat.vb.txt"))
                folder = IO.Path.GetDirectoryName(folder)
            End While
            Dim source As String = IO.File.ReadAllText(IO.Path.Combine(folder, "CSharpToVB.Core", "Resources", "SpanCompat.vb.txt"))
            ' Without its own Reverse a span binds to the LINQ method that returns a new sequence and changes nothing
            Assert.Contains("Public Sub Reverse()", source, StringComparison.Ordinal)
            Assert.Contains("Array.Copy(_array, _start, destination._array, destination._start, _length)", source.Substring(source.IndexOf("Public Structure ReadOnlySpan", StringComparison.Ordinal)), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AreSameOfArrayAndSpanElementsComparesThePlaces()
            Dim code As String = "using System;
using System.Runtime.CompilerServices;
class C {
    bool M(int[] arr) {
        Span<int> s = arr;
        ref int first = ref s[0];
        return Unsafe.AreSame(ref first, ref arr[0]);
    }
}"
            Assert.Contains("SpanCompatExtensions.SameElement(", ConvertAsProject(code), StringComparison.Ordinal)
            Assert.DoesNotContain("SameElement", ConvertAsProject(code, RewriterOptions.ElementIdentity), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AreSameOfARefLocalOfACallsElementComparesThePlaces()
            Dim code As String = "using System;
using System.Runtime.CompilerServices;
class C {
    int[] a = new int[4];
    Span<int> Get() => a;
    bool M() {
        ref int first = ref Get()[0];
        return Unsafe.AreSame(ref first, ref Get()[0]);
    }
}"
            Assert.Contains("SpanCompatExtensions.SameElement(", ConvertAsProject(code), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodOnARefElementInAStructureIsLeftAlone()
            Dim converted As String = Convert("using System;
struct Bucket { int n; public void Reset() { n = 0; } }
struct Arr<E> { E[] a; public ref E this[int i] { get { return ref a[i]; } } }
struct Holder {
    Arr<Bucket> buckets;
    void Use(int k) { buckets[k].Reset(); }
}")
            Assert.DoesNotContain("RefCompat.Make", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ForWithTwoVariablesAndContinueRunsTheIncrement()
            Dim converted As String = Convert("class C {
    int M(int[] a) {
        int s = 0;
        for (int i = 0, n = a.Length; i < n; i++) {
            if (a[i] == 0) continue;
            s += a[i];
        }
        return s;
    }
}")
            Assert.Matches("i \+= 1\s+Continue While", converted)
            Assert.DoesNotMatch("i \+= 1\s+Continue While", Convert("class C { int M(int[] a) { int s = 0; for (int i = 0, n = a.Length; i < n; i++) { if (a[i] == 0) continue; s += a[i]; } return s; } }", RewriterOptions.ContinueRunsIncrement))
        End Sub

        <Fact>
        Public Shared Sub StringEqualityInAnExpressionTreeCallsTheOperatorMethod()
            Dim code As String = "using System;
using System.Linq.Expressions;
class C {
    Expression<Func<string, string, bool>> e = (x, y) => x == y;
    Func<string, string, bool> f = (x, y) => x == y;
}"
            Dim converted As String = Convert(code)
            Assert.Contains("Function(x, y) String.op_Equality(x, y)", converted, StringComparison.Ordinal)
            Assert.Contains("Function(x, y) x = y", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("op_Equality", Convert(code, RewriterOptions.ExpressionTreeStringEquality), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ThrowInTheDefaultArmOfASwitchExpressionOnlyRunsForThatArm()
            Dim converted As String = Convert("using System;
class C {
    static object M(object o, int tag) {
        return tag switch {
            1 => (int)o,
            2 => (string)o,
            _ => (o == null || o is int) ? o : throw new InvalidOperationException()
        };
    }
}")
                        Assert.Matches("(?s)Case Else\s+If .*Throw", converted)
            Assert.DoesNotMatch("(?s)Function M.*?Throw.*?Select tag", converted)
        End Sub

        <Fact>
        Public Shared Sub StaticClassWithANestedTypeNamedLikeAnotherTypeStaysAClass()
            Dim converted As String = Convert("using System;
static class Comparers {
    public sealed class String { public static int X; }
    public static int Y;
}")
            Assert.DoesNotContain("Module", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub ElseWhoseFirstStatementIsOnlyAMarkerKeepsItsOtherStatements()
            Dim converted As String = Convert("using System;
static class C {
    public static void Sort<T>(Span<T> span, Comparison<T> comparer) {
        worker(span, comparer, new Random());
        static void worker(Span<T> _span, Comparison<T> _comparer, Random rng) {
            static void swap(ref T x, ref T y) => (x, y) = (y, x);
            if (_span.Length <= 16) {
                for (int i = 1; i < _span.Length; i++) { }
            }
            else {
                ref T pivot = ref _span[^1];
                int pivotIndex = rng.Next(_span.Length);
                if (pivotIndex != _span.Length - 1)
                    swap(ref _span[pivotIndex], ref pivot);
                int j = 0;
                for (int i = 0; i < _span.Length - 1; i++) {
                    ref T current = ref _span[i];
                    if (_comparer(current, pivot) >= 0)
                        continue;
                    if (i != j)
                        swap(ref current, ref _span[j]);
                    j++;
                }
                worker(_span.Slice(0, j), _comparer, rng);
            }
        }
    }
}")
            Assert.Contains("pivotIndex", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodThatChangesAStructureOfARefIndexerIsCalledThroughAHandle()
            Dim code As String = "using System;
struct Bucket { int n; public int Next() { return n++; } public void Reset() { n = 0; } }
class Store {
    Bucket[] items = new Bucket[4];
    public ref Bucket this[int i] { get { return ref items[i]; } }
    int Use(int k) { this[k].Reset(); return this[k].Next(); }
}"
            Dim converted As String = Convert(code)
                        Assert.Contains("RefCompat.Make(", converted, StringComparison.Ordinal)
            Assert.Contains(".Run(Sub(ByRef refTarget) refTarget.Reset())", converted, StringComparison.Ordinal)
            Assert.Contains(".Eval(Function(ByRef refTarget2) refTarget2.[Next]())", converted, StringComparison.Ordinal)
            Dim plain As String = Convert(code, RewriterOptions.RefElementCall)
            Assert.DoesNotContain(".Run(", plain, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodThatChangesAStructureCalledThroughARefLocalOfARefIndexerIsCalledThroughAHandle()
            Dim code As String = "using System;
struct Item { int n; public int Next() { return n++; } }
class Store {
    Item[] items = new Item[4];
    public int length = 4;
    public ref Item this[int i] { get { return ref items[i]; } }
    int Use() {
        ref Item top = ref this[length - 1];
        if (top.Next() > 3) return 1;
        object o = top.Next();
        var x = top.Next();
        return x;
    }
}"
            Dim converted As String = Convert(code)
            Assert.DoesNotContain("Dim x = Me(length - 1).Next()", converted, StringComparison.Ordinal)
            Assert.Contains("Dim x = RefCompat.Make(", converted, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub MethodThatChangesAStructureOfARefIndexerInAStructureWorksOnACopyThatIsStored()
            Dim code As String = "using System;
struct Item { int n; public int Next() { return n++; } }
struct Walker {
    Item[] items;
    int length;
    ref Item At(int i) { return ref items[i]; }
    int Use() {
        ref Item top = ref items[length - 1];
        Item first = top.Next();
        return first.Next();
    }
}"
            Dim code2 As String = "using System;
struct Item { int n; public int Next() { return n++; } }
struct Store {
    Item[] items;
    int length;
    public ref Item this[int i] { get { return ref items[i]; } }
    int Use() {
        ref Item top = ref this[length - 1];
        int x = top.Next();
        top.Next();
        return x;
    }
}"
            Dim converted As String = Convert(code2)
            Assert.DoesNotContain("RefCompat.Make(", converted, StringComparison.Ordinal)
            Assert.Contains("Dim refTemp = Me(length - 1)", converted, StringComparison.Ordinal)
            Assert.Contains("Dim x As Integer = refTemp.[Next]()", converted, StringComparison.Ordinal)
            Assert.Contains("Me(length - 1) = refTemp", converted, StringComparison.Ordinal)
            Assert.DoesNotContain("Dim refTemp = Me(length - 1)", Convert(code2, RewriterOptions.RefElementCallInStructure), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub RefElementCallOnAStructureNestedInAGenericClassNamesTheNestedType()
            Dim converted As String = Convert("using System;
struct Arr<E> { E[] a; public ref E this[int i] { get { return ref a[i]; } } }
class Pool<T> {
    struct Bucket { int n; public void Reset() { n = 0; } }
    Arr<Bucket> buckets;
    void Use(int k) { buckets[k].Reset(); }
}")
            Assert.Contains("RefCompat.Make(Function() buckets(k), Sub(refValue) buckets(k) = refValue).Run(Sub(ByRef refTarget) refTarget.Reset())", converted, StringComparison.Ordinal)
        End Sub

    End Class
End Namespace
