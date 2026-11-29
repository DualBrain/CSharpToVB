' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Helpers
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>
    ''' Newer C# syntax (C# 7 - 12) that converts correctly.
    ''' </summary>
    <TestClass()> Public Class NewerSyntaxTests
        Inherits ConverterTestBase

        <Fact>
        Public Shared Sub CSharpToVbAsyncStream()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using System.Threading.Tasks;
public class C { public async IAsyncEnumerable<int> F() { await Task.Delay(1); yield return 1; } }",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class C

    Public Function F() As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   Await Task.Delay(1)
                                                                   Await channel.YieldAsync(1)
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAttributeTarget()
            TestConversionCSharpToVisualBasic("using System;
[assembly: CLSCompliant(true)]
public class C { }",
"<Assembly: CLSCompliant(True)>
Public Class C
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAwaitForeach()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using System.Threading.Tasks;
public class C { public async Task F(IAsyncEnumerable<int> s) { await foreach (var x in s) { } } }",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class C

    Public Async Function F(s As IAsyncEnumerable(Of Integer)) As Task
        Dim messageEnumerator = s.GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim x = messageEnumerator.Current
            End While
        Catch failure As Exception
            pending = failure
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbEvent()
            TestConversionCSharpToVisualBasic("using System;
public class C { public event EventHandler Changed; public void F() { Changed?.Invoke(this, EventArgs.Empty); } }",
"Public Class C

    Public Event Changed As EventHandler

    Public Sub F()
        RaiseEvent Changed(Me, EventArgs.Empty)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExpressionBodied()
            TestConversionCSharpToVisualBasic("public class C { public int X => 5; public int F() => 6; }",
"Public Class C

    Public ReadOnly Property X As Integer
        Get
            Return 5
        End Get
    End Property

    Public Function F() As Integer
        Return 6
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExtensionMethod()
            TestConversionCSharpToVisualBasic("public static class E { public static int Twice(this int x) => x * 2; }",
"Imports System.Runtime.CompilerServices

Public Module E

    <Extension()>
    Public Function Twice(x As Integer) As Integer
        Return x * 2
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbGenericConstraint()
            TestConversionCSharpToVisualBasic("public class C<T> where T : class, new() { }",
"Public Class C(Of T As {Class, New})
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbGotoLabel()
            TestConversionCSharpToVisualBasic("public class C { public void F() { goto end; end: return; } }",
"Public Class C

    Public Sub F()
        GoTo [end]
[end]:
        Return
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbInitOnly()
            TestConversionCSharpToVisualBasic("public class C { public int X { get; init; } }",
"Public Class C

    Public Property X As Integer
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLinqQuery()
            TestConversionCSharpToVisualBasic("using System.Linq;
public class C { public object F(int[] a) => from x in a where x > 1 orderby x select x * 2; }",
"Imports System.Linq

Public Class C

    Public Function F(a As Integer()) As Object
        Return From x In a Where x > 1 Order By x Select x * 2
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLocalFunction()
            TestConversionCSharpToVisualBasic("public class C { public int F() { int Add(int a, int b) => a + b; return Add(1, 2); } }",
"Public Class C

    Public Function F() As Integer
        ' TODO Check: Local function was replaced with Lambda
        Dim Add As Func(Of Integer, Integer, Integer) = Function(a As Integer, b As Integer) As Integer
                                                            Return a + b
                                                        End Function
        Return Add(1, 2)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNameof()
            TestConversionCSharpToVisualBasic("public class C { public string F() => nameof(C); }",
"Public Class C

    Public Function F() As String
        Return NameOf(C)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNotPattern()
            TestConversionCSharpToVisualBasic("public class C { public bool F(object o) => o is not null; }",
"Public Class C

    Public Function F(o As Object) As Boolean
        Return o IsNot Nothing
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullCoalescingAssign()
            TestConversionCSharpToVisualBasic("public class C { string s; public void F() { s ??= ""a""; } }",
"Public Class C

    Private s As String

    Public Sub F()
        s = If(s, ""a"")
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullConditional()
            TestConversionCSharpToVisualBasic("public class C { public int? F(string s) => s?.Length; }",
"Public Class C

    Public Function F(s As String) As Integer?
        Return s?.Length
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullableRef()
            TestConversionCSharpToVisualBasic("#nullable enable
public class C { public string? F(string? s) => s; }",
"' TODO: Skipped Null-able Directive enable 
Public Class C

    Public Function F(s As String) As String
        Return s
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbReadonlyStruct()
            TestConversionCSharpToVisualBasic("public readonly struct S { public int X { get; } }",
"Public Structure S

    Public ReadOnly Property X As Integer

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStaticLocalFn()
            TestConversionCSharpToVisualBasic("public class C { public int F() { static int Sq(int x) => x * x; return Sq(3); } }",
"Public Class C

    Public Function F() As Integer
        ' TODO Check: Local function was replaced with Lambda
        Dim Sq As Func(Of Integer, Integer) = Function(x As Integer) As Integer
                                                  Return x * x
                                              End Function
        Return Sq(3)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStringInterp()
            TestConversionCSharpToVisualBasic("public class C { public string F(int x) => $""v={x,5:D2}""; }",
"Public Class C

    Public Function F(x As Integer) As String
        Return $""v={x,5:D2}""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpr()
            TestConversionCSharpToVisualBasic("public class C { public string F(int x) => x switch { 1 => ""a"", 2 => ""b"", _ => ""c"" }; }",
"Public Class C

    Public Function F(x As Integer) As String
        Dim tempVar As String
        Select x
            Case = 1
                tempVar = ""a""
            Case = 2
                tempVar = ""b""
            Case Else
                tempVar = ""c""
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTargetNew()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class C { public List<int> F() { List<int> l = new(); return l; } }",
"Imports System.Collections.Generic

Public Class C

    Public Function F() As List(Of Integer)
        Dim l As New List(Of Integer)()
        Return l
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbThrowExpr()
            TestConversionCSharpToVisualBasic("using System;
public class C { public string F(string s) => s ?? throw new ArgumentNullException(nameof(s)); }",
"Public Class C

    Public Function F(s As String) As String
        If s Is Nothing Then Throw New ArgumentNullException(NameOf(s))
        Return s
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTupleReturn()
            TestConversionCSharpToVisualBasic("public class C { public (int, string) F() => (1, ""a""); }",
"Public Class C

    Public Function F() As (Integer, String)
        Return (1, ""a"")
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTupleDeconstruct()
            TestConversionCSharpToVisualBasic("public class C { public void F() { var (a, b) = (1, 2); } }",
"Public Class C

    Public Sub F()

        Dim TupleTempVar = (1, 2)
        Dim a = TupleTempVar.item1
        Dim b = TupleTempVar.item2
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUsingDecl()
            TestConversionCSharpToVisualBasic("using System.IO;
public class C { public void F() { using var s = new MemoryStream(); } }",
"Imports System.IO

Public Class C

    Public Sub F()
        Using s As New MemoryStream
        End Using
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUsingStatic()
            TestConversionCSharpToVisualBasic("using static System.Math;
public class C { public double F() => Abs(-1); }",
"Imports System.Math

Public Class C

    Public Function F() As Double
        Return Abs(-1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbYield()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class C { public IEnumerable<int> F() { yield return 1; yield break; } }",
"Imports System.Collections.Generic

Public Class C

    Public Iterator Function F() As IEnumerable(Of Integer)
        Yield 1
        Return
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDefaultLiteral()
            TestConversionCSharpToVisualBasic("public class C { public int F() { int x = default; return x; } }",
"Public Class C

    Public Function F() As Integer
        Dim x As Integer = CType(Nothing, Integer)
        Return x
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbChecked()
            TestConversionCSharpToVisualBasic("public class C { public int F(int a) { checked { return a + 1; } } }",
"Public Class C

    Public Function F(a As Integer) As Integer
        ' BEGIN TODO: Visual Basic Default Is checked math, check that this works for you!
        Return a + 1

        ' END TODO: Visual Basic Default Is checked math, check that this works for you!
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevel()
            TestConversionCSharpToVisualBasic("using System;
Console.WriteLine(""hi"");",
"Module Program

    Sub Main(args As String())
        Console.WriteLine(""hi"")
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordClass()
            TestConversionCSharpToVisualBasic("public record Person(string First, string Last);",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Person

    Public Property First As String

    Public Property Last As String

    Sub New(First As String, Last As String)
        Me.First = First
        Me.Last = Last
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Person
        Return DirectCast(Me.MemberwiseClone, Person)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Person = TryCast(anotherObject, Person)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Person) As Boolean
        If Not Object.Equals(Me.First, anotherRecord.First) Then Return False
        If Not Object.Equals(Me.Last, anotherRecord.Last) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.First, Me.Last)
    End Function

    Public Overrides Function ToString() As String
        Return $""Person {{ First = {Me.First}, Last = {Me.Last} }}""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOperatorsOnOneLine()
            TestConversionCSharpToVisualBasic("public struct V { public static V operator +(V a, V b) => a; public static implicit operator int(V v) => 0; }",
"Public Structure V

    Public Shared Operator +(a As V, b As V) As V
        Return a
    End Operator
    Public Shared Widening Operator CType(v1 As V) As Integer
        Return 0
    End Operator

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFileScopedNamespace()
            TestConversionCSharpToVisualBasic("namespace Foo.Bar;

public class C
{
    public int X { get; set; }
}

public class D
{
}",
"Namespace Foo.Bar

    Public Class C

        Public Property X As Integer
    End Class

    Public Class D
    End Class
End Namespace")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCollectionExpressions()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;

public class C
{
    public List<int> AsList() => [1, 2, 3];
    public int[] AsArray() => [1, 2];
    public IEnumerable<string> AsInterface() => [""a""];
    public List<int> Empty() => [];
}",
"Imports System.Collections.Generic

Public Class C

    Public Function AsList() As List(Of Integer)
        Return New List(Of Integer) From {1, 2, 3}
    End Function

    Public Function AsArray() As Integer()
        Return New Integer() {1, 2}
    End Function

    Public Function AsInterface() As IEnumerable(Of String)
        Return New System.Collections.Generic.List(Of String) From {""a""}
    End Function

    Public Function Empty() As List(Of Integer)
        Return New List(Of Integer) From {}
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRequiredMember()
            TestConversionCSharpToVisualBasic("public class C
{
    public required string Name { get; set; }
    public required int Count;
}",
"Public Class C

    Public Property Name As String

    Public Count As Integer
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRawStringLiterals()
            TestConversionCSharpToVisualBasic("public class C
{
    public string OneLine() => """"""hello ""world"" """""";
    public string Multi() => """"""
        first
        ""second""
        """""";
}",
"Public Class C

    Public Function OneLine() As String
        Return ""hello """"world"""" ""
    End Function

    Public Function Multi() As String
        Return ""first
""""second""""""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOutVarKeepsInferredType()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;

public class C
{
    public bool Parse(string s) => int.TryParse(s, out var n) && n > 0;
    public bool Lookup(Dictionary<string, double> d) => d.TryGetValue(""a"", out var v) && v > 0;
}",
"Imports System.Collections.Generic

Public Class C

    Public Function Parse(s As String) As Boolean
        Dim n As Integer = Nothing
        Return Integer.TryParse(s, n) AndAlso n > 0
    End Function

    Public Function Lookup(d As Dictionary(Of String, Double)) As Boolean
        Dim v As Double = Nothing
        Return d.TryGetValue(""a"", v) AndAlso v > 0
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIsPatternAssignsTheVariable()
            TestConversionCSharpToVisualBasic("public class C
{
    public bool Reference(object o) => o is string s && s.Length > 0;
    public bool Value(object o) => o is int i && i > 0;
    public bool Discard(object o) => o is string _;
}",
"Public Class C

    Public Function Reference(o As Object) As Boolean
        Dim s As String = TryCast(o, String)
        Return s IsNot Nothing AndAlso s.Length > 0
    End Function

    Public Function Value(o As Object) As Boolean
        Dim i As Integer = If(TypeOf o Is Integer, DirectCast(o, Integer), Nothing)
        Return TypeOf o Is Integer AndAlso i > 0
    End Function

    Public Function Discard(o As Object) As Boolean
        Return TypeOf o Is String
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIndexFromEnd()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;

public class C
{
    public int FromArray(int[] a) => a[^1];
    public char FromString(string s) => s[^2];
    public int FromList(List<int> l) => l[^1];
}",
"Imports System.Collections.Generic

Public Class C

    Public Function FromArray(a As Integer()) As Integer
        Return a(a.Length - 1)
    End Function

    Public Function FromString(s As String) As Char
        Return s(s.Length - 2)
    End Function

    Public Function FromList(l As List(Of Integer)) As Integer
        Return l(l.Count - 1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRanges()
            TestConversionCSharpToVisualBasic("public class C
{
    public string Middle(string s) => s[1..3];
    public string Head(string s) => s[..2];
    public string Tail(string s) => s[2..];
    public string Last(string s) => s[^3..];
    public string Computed(string s, int i) => s[i..(i + 2)];
    public int[] Slice(int[] a) => a[1..3];
    public int[] SliceFromEnd(int[] a) => a[1..^1];
}",
"Public Class C

    Public Function Middle(s As String) As String
        Return s.Substring(1, 2)
    End Function

    Public Function Head(s As String) As String
        Return s.Substring(0, 2)
    End Function

    Public Function Tail(s As String) As String
        Return s.Substring(2)
    End Function

    Public Function Last(s As String) As String
        Return s.Substring(s.Length - 3)
    End Function

    Public Function Computed(s As String, i As Integer) As String
        Return s.Substring(i, (i + 2) - i)
    End Function

    Public Function Slice(a As Integer()) As Integer()
        Return System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New Range(1, 3))
    End Function

    Public Function SliceFromEnd(a As Integer()) As Integer()
        Return System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New Range(1, New Index(1, True)))
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPrimaryConstructorOnClass()
            TestConversionCSharpToVisualBasic("public class Base
{
    public Base(int a) { }
}

public class C(int x, string name) : Base(x)
{
    public int X => x;
    public string Describe() => name + x;
    public void Bump() { x++; }
}",
"Public Class Base

    Public Sub New(a As Integer)
    End Sub
End Class

Public Class C
    Inherits Base

    Private m_x As Integer

    Private _name As String

    Public Sub New(x As Integer, name As String)
        MyBase.New(x)
        m_x = x
        _name = name
    End Sub

    Public ReadOnly Property X As Integer
        Get
            Return m_x
        End Get
    End Property

    Public Function Describe() As String
        Return _name & m_x
    End Function

    Public Sub Bump()
        m_x += 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPrimaryConstructorOnStruct()
            TestConversionCSharpToVisualBasic("public struct Point(int x, int y)
{
    public int Sum() => x + y;
}",
"Public Structure Point

    Private _x As Integer
    Private _y As Integer
    Public Sub New(x As Integer, y As Integer)
        _x = x
        _y = y
    End Sub
    Public Function Sum() As Integer
        Return _x + _y
    End Function

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPrimaryConstructorInitializerWarning()
            TestConversionCSharpToVisualBasic("public class C(int x)
{
    public int Y { get; } = x;
}",
"Public Class C

    Public Sub New(x As Integer)
        Me.Y = x
    End Sub

    Public ReadOnly Property Y As Integer
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecursiveAndRelationalPatterns()
            TestConversionCSharpToVisualBasic("public record P(int X, int Y);

public class C
{
    public bool Origin(P p) => p is (0, 0);
    public bool Positive(P p) => p is { X: > 0, Y: > 0 };
    public bool InRange(int i) => i is > 0 and < 10;
    public bool NotSmall(int i) => i is not (< 0 or > 100);
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class P

    Public Property X As Integer

    Public Property Y As Integer

    Sub New(X As Integer, Y As Integer)
        Me.X = X
        Me.Y = Y
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As P
        Return DirectCast(Me.MemberwiseClone, P)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As P = TryCast(anotherObject, P)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As P) As Boolean
        If Not Object.Equals(Me.X, anotherRecord.X) Then Return False
        If Not Object.Equals(Me.Y, anotherRecord.Y) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.X, Me.Y)
    End Function

    Public Overrides Function ToString() As String
        Return $""P {{ X = {Me.X}, Y = {Me.Y} }}""
    End Function
End Class

Public Class C

    Public Function Origin(p1 As P) As Boolean
        Return p1 IsNot Nothing AndAlso p1.X = 0 AndAlso p1.Y = 0
    End Function

    Public Function Positive(p1 As P) As Boolean
        Return p1 IsNot Nothing AndAlso p1.X > 0 AndAlso p1.Y > 0
    End Function

    Public Function InRange(i As Integer) As Boolean
        Return i > 0 AndAlso i < 10
    End Function

    Public Function NotSmall(i As Integer) As Boolean
        Return Not (i < 0 OrElse i > 100)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbWithExpressions()
            TestConversionCSharpToVisualBasic("public record P(int X, int Y);
public class C
{
    public P Move(P p) => p with { X = 5 };
    public P Both(P p, int y) => p with { X = 1, Y = y };
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class P

    Public Property X As Integer

    Public Property Y As Integer

    Sub New(X As Integer, Y As Integer)
        Me.X = X
        Me.Y = Y
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As P
        Return DirectCast(Me.MemberwiseClone, P)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As P = TryCast(anotherObject, P)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As P) As Boolean
        If Not Object.Equals(Me.X, anotherRecord.X) Then Return False
        If Not Object.Equals(Me.Y, anotherRecord.Y) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.X, Me.Y)
    End Function

    Public Overrides Function ToString() As String
        Return $""P {{ X = {Me.X}, Y = {Me.Y} }}""
    End Function
End Class

Public Class C

    Public Function Move(p1 As P) As P
        Return Function(_p1 As P) As P
                   Dim temp As P = _p1.Clone
                   With temp
                       .X = 5
                   End With
                   Return temp
               End Function(p1)
    End Function

    Public Function Both(p1 As P, y As Integer) As P
        Return Function(_p1 As P) As P
                   Dim temp As P = _p1.Clone
                   With temp
                       .X = 1
                       .Y = y
                   End With
                   Return temp
               End Function(p1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbListPatterns()
            TestConversionCSharpToVisualBasic("public class C
{
    public bool Empty(int[] a) => a is [];
    public bool Two(int[] a) => a is [1, 2];
    public bool First(int[] a) => a is [1, ..];
    public bool Ends(int[] a) => a is [1, .., 9];
    public bool Rel(int[] a) => a is [> 0, < 5];
}",
"Public Class C

    Public Function Empty(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length = 0
    End Function

    Public Function Two(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length = 2 AndAlso a(0) = 1 AndAlso a(1) = 2
    End Function

    Public Function First(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(0) = 1
    End Function

    Public Function Ends(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length >= 2 AndAlso a(0) = 1 AndAlso a(a.Length - 1) = 9
    End Function

    Public Function Rel(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length = 2 AndAlso a(0) > 0 AndAlso a(1) < 5
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbInterpolatedRawStrings()
            TestConversionCSharpToVisualBasic("public class C
{
    public string One(string name) => $""""""Hello ""{name}"" """""";
    public string Two(int x, int y) => $$""""""{""x"": {{x}}, ""y"": {{y}}}"""""";
    public string Multi(string name) => $""""""
        Dear {name},
          bye
        """""";
}",
"Public Class C

    Public Function One(name As String) As String
        Return $""Hello """"{name}"""" ""
    End Function

    Public Function Two(x As Integer, y As Integer) As String
        Return $""{{""""x"""": {x}, """"y"""": {y}}}""
    End Function

    Public Function Multi(name As String) As String
        Return $""Dear {name},
  bye""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCallingADelegateVariable()
            TestConversionCSharpToVisualBasic("public class C { int M(System.Func<int,int> f) { return f(1); } }",
"Public Class C

    Private Function M(f As Func(Of Integer, Integer)) As Integer
        Return f(1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbThisConstructorChaining()
            TestConversionCSharpToVisualBasic("public class C { int x; public C(int x) { this.x = x; } public C() : this(5) { } }",
"Public Class C

    Private x As Integer

    Public Sub New(x As Integer)
        Me.x = x
    End Sub

    Public Sub New()
        Me.New(5)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullableConditionalWithNull()
            TestConversionCSharpToVisualBasic("public class C { static int? Pick(bool b) => b ? null : 0; static int? Other(bool b) => b ? 1 : null; }",
"Public Class C

    Private Shared Function Pick(b As Boolean) As Integer?
        Return If(b, CType(Nothing, Integer?), 0)
    End Function

    Private Shared Function Other(b As Boolean) As Integer?
        Return If(b, 1, CType(Nothing, Integer?))
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpressionWithRelationalAndTypePatterns()
            TestConversionCSharpToVisualBasic("public class C
{
    static string Size(int n) => n switch { < 10 => ""small"", < 100 => ""medium"", _ => ""large"" };
    static string Kind(object o) => o switch { string => ""text"", int or long => ""integer"", _ => ""other"" };
    static string Edge(int n) => n switch { not (> 0 and < 10) => ""out"", > 5 when n % 2 == 0 => ""even"", _ => ""in"" };
}",
"Public Class C

    Private Shared Function Size(n As Integer) As String
        Dim tempVar As String
        Select Case True
            Case n < 10
                tempVar = ""small""
            Case n < 100
                tempVar = ""medium""
            Case Else
                tempVar = ""large""
        End Select

        Return tempVar
    End Function

    Private Shared Function Kind(o As Object) As String
        Dim tempVar1 As String
        Select Case True
            Case TypeOf o Is String
                tempVar1 = ""text""
            Case TypeOf o Is Integer OrElse TypeOf o Is Long
                tempVar1 = ""integer""
            Case Else
                tempVar1 = ""other""
        End Select

        Return tempVar1
    End Function

    Private Shared Function Edge(n As Integer) As String
        Dim tempVar2 As String
        Select Case True
            Case Not (n > 0 AndAlso n < 10)
                tempVar2 = ""out""
            Case n > 5 AndAlso n Mod 2 = 0
                tempVar2 = ""even""
            Case Else
                tempVar2 = ""in""
        End Select

        Return tempVar2
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchStatementNullAndConstantLabelsAfterTypePattern()
            TestConversionCSharpToVisualBasic("public class C
{
    string M(object o)
    {
        switch (o)
        {
            case string s:
                return s;
            case null:
                return ""n"";
            case 5:
                return ""five"";
            default:
                return ""d"";
        }
    }
}",
"Public Class C

    Private Function M(o As Object) As String
        Select Case True
            Case TypeOf o Is String
                Dim s As String = CType(o, String)
                Return s
            Case o Is Nothing
                Return ""n""
            Case Object.Equals(o, 5)
                Return ""five""
            Case Else
                Return ""d""
        End Select
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRefLocalIsFlagged()
            TestConversionCSharpToVisualBasic("public class C
{
    public void Set(int[] data)
    {
        ref int first = ref data[0];
        first = 1;
    }
}",
"Public Class C

    Public Sub [Set](data As Integer())
        ' first stands for data[0] below, Visual Basic has no ref locals

        data(0) = 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbScopedRefFields()
            TestConversionCSharpToVisualBasic("public ref struct RefHolder { public ref int R; public RefHolder(ref int r) { R = ref r; } }
public class C { static void Show(scoped ref int x) { } }",
"' TODO TASK: VB has no direct equivalent to C# unsafe Structure
Public Structure RefHolder

    Public R As Integer
    Public Sub New(ByRef r1 As Integer)
        R = r1
    End Sub

End Structure

Public Class C

    Private Shared Sub Show(ByRef x As Integer)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUsingAliasOfAnyType()
            TestConversionCSharpToVisualBasic("using Point = (int X, int Y);
using Ints = int[];
public class C { Point p; Ints i; }",
"' TODO: Visual Basic does not support using alias of a tuple, array, pointer or nullable type.
' Original statement:
' using Point = (int X, int Y);
' TODO: Visual Basic does not support using alias of a tuple, array, pointer or nullable type.
' Original statement:
' using Ints = int[];
Public Class C

    Private p As (X As Integer, Y As Integer)

    Private i As Integer()
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFromEndIndexInObjectInitializer()
            TestConversionCSharpToVisualBasic("public class Timer { public int[] Buffer { get; set; } = new int[10]; }
public class C { public Timer Make() => new Timer { Buffer = { [^1] = 0, [^2] = 1 } }; }",
"Public Class Timer

    Public Property Buffer As Integer() = New Integer(9) {}
End Class

Public Class C

    Public Function Make() As Timer
        ' TODO: Visual Basic does not support Index from end in an object initializer.
        ' Original statement:
        ' => new Timer { Buffer = { [^1] = 0, [^2] = 1 } }
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCompoundAssignmentOperator()
            TestConversionCSharpToVisualBasic("public struct Money { public decimal Amount; public static void operator +=(ref Money left, Money right) => left.Amount += right.Amount; }",
"Public Structure Money

    Public Amount As Decimal
    ' TODO: Visual Basic does not support compound assignment operators.
    ' Original statement:
    ' public static void operator +=(ref Money left, Money right) => left.Amount += right.Amount;
End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExtensionBlock()
            TestConversionCSharpToVisualBasic("public static class Ext { extension<T>(System.Collections.Generic.IEnumerable<T> source) { public bool IsEmpty => !System.Linq.Enumerable.Any(source); } }",
"Public Module Ext

    ' TODO: Visual Basic does not support extension blocks.
    ' Original statement:
    ' extension<T>(System.Collections.Generic.IEnumerable<T> source) { public bool IsEmpty => !System.Linq.Enumerable.Any(source); }

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFieldKeyword()
            TestConversionCSharpToVisualBasic("public class C { public string Message { get; set => field = value ?? throw new System.ArgumentNullException(nameof(value)); } }",
"Public Class C

    ' TODO: Visual Basic does not support the field keyword in a property accessor.
    ' Original statement:
    ' public string Message { get; set => field = value ?? throw new System.ArgumentNullException(nameof(value)); }

End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbListPatternWithVariable()
            TestConversionCSharpToVisualBasic("public class C { bool M(int[] a) => a is [1, .. var rest]; }",
"Public Class C

    Private Function M(a As Integer()) As Boolean
        Dim rest As Integer() = If(a IsNot Nothing AndAlso a.Length >= 1, System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(0, True))), Nothing)
        Return a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(0) = 1
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUtf8StringLiteral()
            TestConversionCSharpToVisualBasic("public class C
{
    System.ReadOnlySpan<byte> u = ""hello""u8;
}",
"Public Class C

    Private u As ReadOnlySpan(Of Byte) = System.Text.Encoding.UTF8.GetBytes(""hello"")
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSpanConstantPattern()
            TestConversionCSharpToVisualBasic("public class C
{
    bool IsHello(System.ReadOnlySpan<char> s) => s is ""hello"";
}",
"Public Class C

    Private Function IsHello(s As ReadOnlySpan(Of Char)) As Boolean
        Return System.MemoryExtensions.SequenceEqual(s, ""hello"".AsSpan())
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNativeSizedIntegers()
            TestConversionCSharpToVisualBasic("public class C
{
    static nuint Max(nuint a, nuint b) => a > b ? a : b;
    static nint Add(nint a, nint b) => a + b;
}",
"Public Class C

    Private Shared Function Max(a As UIntPtr, b As UIntPtr) As UIntPtr
        Return If(a > b, a, b)
    End Function

    Private Shared Function Add(a As IntPtr, b As IntPtr) As IntPtr
        Return a + b
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRefReadonlyParameter()
            TestConversionCSharpToVisualBasic("public class C
{
    static int Sum(ref readonly int a, ref readonly int b) => a + b;
}",
"Public Class C

    Private Shared Function Sum(ByRef a As Integer, ByRef b As Integer) As Integer
        Return a + b
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbConstInterpolatedString()
            TestConversionCSharpToVisualBasic("public class C
{
    const string Name = ""World"";
    const string Greeting = $""Hello {Name}!"";
    string Normal(string who) => $""Hi {who}"";
}",
"Public Class C

    Const Name As String = ""World""

    Const Greeting As String = ""Hello "" & Name & ""!""

    Private Function Normal(who As String) As String
        Return $""Hi {who}""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStructInitializersAndParameterlessConstructor()
            TestConversionCSharpToVisualBasic("public struct Counter
{
    public int Count = 1;
    public static int Total = 5;
    public Counter() { }
    public Counter(int start) { Count = start; }
}",
"Public Structure Counter

    ' TODO: Visual Basic does not allow initializers on structure fields, set the value in a constructor
    Public Count As Integer
    Public Shared Total As Integer = 5
    ' TODO: Visual Basic does not support parameterless structure constructors.
    ' Original statement:
    ' public Counter() { }

    Public Sub New(start As Integer)
        Count = start
    End Sub

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPartialMembersVbCannotExpress()
            TestConversionCSharpToVisualBasic("public partial class C
{
    private partial int Value();
    partial void Log(string s);
    public partial string Name { get; set; }
    public partial C(int hours);
    public partial event System.EventHandler Tick;
}
public partial class C
{
    private partial int Value() => 42;
    partial void Log(string s) { }
    private string _name = """";
    public partial string Name { get => _name; set => _name = value; }
    public partial C(int hours) { }
    public partial event System.EventHandler Tick { add { } remove { } }
}",
"Public Partial Class C

    ' TODO: Visual Basic does not support partial methods that return a value or aren't private.
    ' Original statement:
    ' private partial int Value();

    Private Partial Sub Log(s As String)
    End Sub

    ' TODO: Visual Basic does not support partial properties.
    ' Original statement:
    ' public partial string Name { get; set; }

    ' TODO: Visual Basic does not support partial constructors.
    ' Original statement:
    ' public partial C(int hours);

    ' TODO: Visual Basic does not support partial events.
    ' Original statement:
    ' public partial event System.EventHandler Tick;

End Class

Public Partial Class C

    ' TODO: Visual Basic does not support partial methods that return a value or aren't private.
    ' Original statement:
    ' private partial int Value() => 42;

    Private Sub Log(s As String)
    End Sub

    Private _name As String = """"

    ' TODO: Visual Basic does not support partial properties.
    ' Original statement:
    ' public partial string Name { get => _name; set => _name = value; }

    ' TODO: Visual Basic does not support partial constructors.
    ' Original statement:
    ' public partial C(int hours) { }

    ' TODO: Visual Basic does not support partial events.
    ' Original statement:
    ' public partial event System.EventHandler Tick { add { } remove { } }

End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCovariantReturnType()
            TestConversionCSharpToVisualBasic("public class Animal { public virtual Animal Clone() => new Animal(); }
public class Dog : Animal { public override Dog Clone() => new Dog(); }",
"Public Class Animal

    Public Overridable Function Clone() As Animal
        Return New Animal
    End Function
End Class

Public Class Dog
    Inherits Animal

    ' TODO: Visual Basic does not support covariant return types, the return type of the overridden method is used
    Public Overrides Function Clone() As Animal
        Return New Dog
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbParamsSpan()
            TestConversionCSharpToVisualBasic("public class C
{
    public void Print(params System.ReadOnlySpan<int> values)
    {
        foreach (var v in values) System.Console.Write(v + "" "");
    }
}",
"Public Class C

    Public Sub Print(ParamArray values As Integer())
        For Each v In values
            Console.Write(v & "" "")
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNameofUnboundGeneric()
            TestConversionCSharpToVisualBasic("public class C
{
    public string Name() => nameof(System.Collections.Generic.List<>);
}",
"Public Class C

    Public Function Name() As String
        Return ""List""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevelStatements()
            TestConversionCSharpToVisualBasic("using System;
var name = ""World"";
Console.WriteLine($""Hello {name}"");
if (args.Length > 0) Console.WriteLine(args[0]);

public class Greeter { public string Hi() => ""hi""; }",
"Module Program

    Sub Main(args As String())
        Dim name = ""World""
        Console.WriteLine($""Hello {name}"")
        If args.Length > 0 Then
            Console.WriteLine(args(0))
        End If
    End Sub

End Module

Public Class Greeter

    Public Function Hi() As String
        Return ""hi""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullConditionalAssignment()
            TestConversionCSharpToVisualBasic("public class Customer { public string Order { get; set; } public int[] Items { get; set; } public int Count { get; set; } }
public class C
{
    public void Set(Customer customer)
    {
        customer?.Order = ""new"";
        customer?.Count += 2;
        customer?.Items[0] = 5;
    }
}",
"Public Class Customer

    Public Property Order As String

    Public Property Items As Integer()

    Public Property Count As Integer
End Class

Public Class C

    Public Sub [Set](customer1 As Customer)
        If customer1 IsNot Nothing Then customer1.Order = ""new""
        If customer1 IsNot Nothing Then customer1.Count += 2
        If customer1 IsNot Nothing Then customer1.Items(0) = 5
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStaticAbstractInterfaceMembers()
            TestConversionCSharpToVisualBasic("public interface IHasZero<T> where T : IHasZero<T>
{
    static abstract T Zero { get; }
    static abstract T Make(int n);
    int Size { get; }
}
public struct Meters : IHasZero<Meters>
{
    public static Meters Zero => default;
    public static Meters Make(int n) => default;
    public int Size => 1;
}
public class C { public static T GetZero<T>() where T : IHasZero<T> => T.Zero; }",
"Public Interface IHasZero(Of T As IHasZero(Of T)
)

    ' TODO: Visual Basic does not support static abstract and static virtual interface members.
    ' Original statement:
    ' static abstract T Zero { get; }

    ' TODO: Visual Basic does not support static abstract and static virtual interface members.
    ' Original statement:
    ' static abstract T Make(int n);

    ReadOnly Property Size As Integer

End Interface

Public Structure Meters
    Implements IHasZero(Of Meters)

    Public Shared ReadOnly Property Zero As Meters
        Get
            Return Nothing
        End Get
    End Property
    Public Shared Function Make(n As Integer) As Meters
        Return Nothing
    End Function
    Public ReadOnly Property Size As Integer Implements IHasZero(Of Meters).Size
        Get
            Return 1
        End Get
    End Property

End Structure

Public Class C

    Public Shared Function GetZero(Of T As IHasZero(Of T))() As T
        ' TODO: Visual Basic does not support Access to a static abstract interface member.
        ' Original statement:
        ' => T.Zero
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbGlobalUsing()
            TestConversionCSharpToVisualBasic("global using System.Linq;
public class C { public int M(int[] a) => a.Count(); }",
"Imports System.Linq

Public Class C

    Public Function M(a As Integer()) As Integer
        Return a.Count()
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExpressionBodiedCompoundAssignment()
            TestConversionCSharpToVisualBasic("public class Account
{
    private int _total;
    private string _log;
    private static Account _instance;
    public int Balance { get; private set; }
    public void Deposit(int amount) => Balance += amount;
    public void Add(ref int total, int amount) => total += amount;
    public void Remove(int amount) => _total -= amount;
    public void Note(string s) => _log += s;
    public void Mask(int m) => _total &= m;
    public static Account Instance => _instance ??= new Account();
}",
"Public Class Account

    Private _total As Integer

    Private _log As String

    Private Shared _instance As Account

    Private _balance As Integer

    Public Property Balance As Integer
        Get
            Return _balance
        End Get

        Private Set(value As Integer)
            _balance = value
        End Set
    End Property

    Public Sub Deposit(amount As Integer)
        Balance += amount
    End Sub

    Public Sub Add(ByRef total As Integer, amount As Integer)
        total += amount
    End Sub

    Public Sub Remove(amount As Integer)
        _total -= amount
    End Sub

    Public Sub Note(s As String)
        _log &= s
    End Sub

    Public Sub Mask(m As Integer)
        _total = _total And m
    End Sub

    Public Shared ReadOnly Property Instance As Account
        Get
            _instance = If(_instance, New Account)
            Return _instance
        End Get
    End Property
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCoalesceAssignmentExpressionBody()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public static class Nulls
{
    public static List<int> Ensure(List<int> l) => l ??= new List<int>();
}",
"Imports System.Collections.Generic

Public Module Nulls

    Public Function Ensure(l As List(Of Integer)) As List(Of Integer)
        l = If(l, New List(Of Integer))
        Return l
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbForLoopMultipleDeclarators()
            TestConversionCSharpToVisualBasic("public class C
{
    public int M()
    {
        int t = 0;
        for (int i = 0, j = 10; i < j; i++, j--)
            t += i * j;
        return t;
    }
}",
"Public Class C

    Public Function M() As Integer
        Dim t = 0
        Dim i As Integer = 0, j As Integer = 10
        While i < j
            t += i * j
            i += 1
            j -= 1
        End While

        Return t
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIntegerDivision()
            TestConversionCSharpToVisualBasic("public class C
{
    public int M(int a, int b, double d)
    {
        int q = a / b;
        q /= 2;
        double r = d / b;
        return q + (int)r + a / 2;
    }
}",
"Public Class C

    Public Function M(a As Integer, b As Integer, d As Double) As Integer
        Dim q = a \ b
        q \= 2
        Dim r = d / b
        Return q + CInt(Fix(r)) + a \ 2
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbMemberAccessOnObjectCreation()
            TestConversionCSharpToVisualBasic("public class Outer
{
    public class Inner { public int V = 1; public int Get() => V; }
    public int A() => new Outer.Inner().V;
    public int B() => new Inner().Get();
    public int C() => new Inner().V + 1;
}",
"Public Class Outer

    Public Class Inner

        Public V As Integer = 1

        Public Function [Get]() As Integer
            Return V
        End Function
    End Class

    Public Function A() As Integer
        Return New Outer.Inner().V
    End Function

    Public Function B() As Integer
        Return New Inner().Get()
    End Function

    Public Function C() As Integer
        Return New Inner().V + 1
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpressionOrVarAndTuplePatterns()
            TestConversionCSharpToVisualBasic("public class P { public int X; }
public static class Sw
{
    public static string Day(System.DayOfWeek d) => d switch { System.DayOfWeek.Saturday or System.DayOfWeek.Sunday => ""weekend"", _ => ""week"" };
    public static string Sign(int n) => n switch { < 0 => ""neg"", 0 => ""zero"", var m when m > 100 => ""big "" + m, _ => ""pos"" };
    public static string Name(int a, int b) => (a, b) switch { (0, 0) => ""origin"", (_, 0) => ""x-axis"", (0, _) => ""y-axis"", _ => ""other"" };
    public static string Kind(P p) => p switch { { X: 0 } => ""zero"", { X: > 0 } => ""pos"", null => ""null"", _ => ""neg"" };
}",
"Public Class P

    Public X As Integer
End Class

Public Module Sw

    Public Function Day(d As DayOfWeek) As String
        Dim tempVar As String
        Select Case True
            Case d = System.DayOfWeek.Saturday OrElse d = System.DayOfWeek.Sunday
                tempVar = ""weekend""
            Case Else
                tempVar = ""week""
        End Select

        Return tempVar
    End Function
    Public Function Sign(n As Integer) As String
        Dim tempVar1 As String
        Select Case True
            Case n < 0
                tempVar1 = ""neg""
            Case n = 0
                tempVar1 = ""zero""
            Case n > 100
                Dim m = n
                tempVar1 = ""big "" & m
            Case Else
                tempVar1 = ""pos""
        End Select

        Return tempVar1
    End Function
    Public Function Name(a As Integer, b As Integer) As String
        Dim patternSubject = (a, b)
        Dim tempVar2 As String
        Select Case True
            Case patternSubject.a = 0 AndAlso patternSubject.b = 0
                tempVar2 = ""origin""
            Case patternSubject.b = 0
                tempVar2 = ""x-axis""
            Case patternSubject.a = 0
                tempVar2 = ""y-axis""
            Case Else
                tempVar2 = ""other""
        End Select

        Return tempVar2
    End Function
    Public Function Kind(p1 As P) As String
        Dim tempVar3 As String
        Select Case True
            Case p1 IsNot Nothing AndAlso p1.X = 0
                tempVar3 = ""zero""
            Case p1 IsNot Nothing AndAlso p1.X > 0
                tempVar3 = ""pos""
            Case p1 Is Nothing
                tempVar3 = ""null""
            Case Else
                tempVar3 = ""neg""
        End Select

        Return tempVar3
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUnsignedRightShift()
            TestConversionCSharpToVisualBasic("public static class Bits
{
    public static int Half(int a) => a >>> 1;
    public static long HalfL(long a, int n) => a >>> n;
    public static uint HalfU(uint a) => a >>> 3;
    public static int Run(int a)
    {
        a >>>= 2;
        a <<= 1;
        return a;
    }
}",
"Public Module Bits

    Public Function Half(a As Integer) As Integer
        Return CInt((CLng(a) And &HFFFFFFFFL) >> 1)
    End Function
    Public Function HalfL(a As Long, n As Integer) As Long
        Return ((a >> n) And (Long.MaxValue >> (n - 1)))
    End Function
    Public Function HalfU(a As UInteger) As UInteger
        Return (a >> 3)
    End Function
    Public Function Run(a As Integer) As Integer
        a = CInt((CLng(a) And &HFFFFFFFFL) >> 2)
        a <<= 1
        Return a
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIsNotPattern()
            TestConversionCSharpToVisualBasic("public static class Types
{
    public static bool NotStr(object o) => o is not string;
    public static bool NotNullStr(object o) { if (o is not string) return false; return true; }
    public static int Len(object o) { if (o is not string s) return 0; return s.Length; }
}",
"Public Module Types

    Public Function NotStr(o As Object) As Boolean
        Return Not TypeOf o Is String
    End Function
    Public Function NotNullStr(o As Object) As Boolean
        If Not TypeOf o Is String Then
            Return False
        End If

        Return True
    End Function
    Public Function Len(o As Object) As Integer
        Dim s As String = TryCast(o, String)
        If s Is Nothing Then
            Return 0
        End If

        Return s.Length
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIndexAndRangeValues()
            TestConversionCSharpToVisualBasic("public static class Access
{
    public static int Pick(int[] a) { System.Index i = ^2; return a[i]; }
    public static int Last(int[] a) => a[^1];
    public static int[] Slice(int[] a) { System.Range r = 1..3; return a[r]; }
    public static System.Range FromEnd() => 2..^1;
    public static System.Range Open() => ..;
}",
"Public Module Access

    Public Function Pick(a As Integer()) As Integer
        Dim i As New Index(2, True)
        Return a(i.GetOffset(a.Length))
    End Function
    Public Function Last(a As Integer()) As Integer
        Return a(a.Length - 1)
    End Function
    Public Function Slice(a As Integer()) As Integer()
        Dim r As New Range(1, 3)
        Return System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, r)
    End Function
    Public Function FromEnd() As Range
        Return New Range(2, New Index(1, True))
    End Function
    Public Function Open() As Range
        Return New Range(Index.Start, Index.End)
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbEnumMemberReferencingMembers()
            TestConversionCSharpToVisualBasic("[System.Flags]
public enum Days { None = 0, Monday = 1, Tuesday = 2, Saturday = 4, Sunday = 8, Weekend = Saturday | Sunday }",
"<Flags>
Public Enum Days
    None = 0
    Monday = 1
    Tuesday = 2
    Saturday = 4
    Sunday = 8
    Weekend = Saturday Or Sunday
End Enum")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchTypePatternsAndNull()
            TestConversionCSharpToVisualBasic("public class C
{
    public string M(object o)
    {
        switch (o)
        {
            case int i: return ""int"";
            case string s when s.Length > 2: return ""long"";
            case string: return ""string"";
            case null: return ""null"";
            default: return ""?"";
        }
    }
}",
"Public Class C

    Public Function M(o As Object) As String
        Select Case True
            Case TypeOf o Is Integer
                Dim i As Integer = CType(o, Integer)
                Return ""int""
            Case TypeOf o Is String AndAlso (DirectCast(o, String)).Length > 2
                Dim s As String = CType(o, String)
                Return ""long""
            Case TypeOf o Is String
                Return ""string""
            Case o Is Nothing
                Return ""null""
            Case Else
                Return ""?""
        End Select
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbForEachDeconstruction()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class C
{
    public int Pairs(Dictionary<string, int> d)
    {
        int t = 0;
        foreach (var (k, v) in d)
            t += v + k.Length;
        return t;
    }
    public int Tuples(List<(int, int)> l)
    {
        int t = 0;
        foreach (var (a, b) in l)
        {
            t += a * b;
        }
        foreach (var (first, _) in l)
            t += first;
        return t;
    }
}",
"Imports System.Collections.Generic

Public Class C

    Public Function Pairs(d As Dictionary(Of String, Integer)) As Integer
        Dim t = 0
        For Each tempTuple In d
            Dim k As String
            Dim v As Integer
            Call tempTuple.Deconstruct(k, v)
            t += v + k.Length
        Next

        Return t
    End Function

    Public Function Tuples(l As List(Of (Integer, Integer))) As Integer
        Dim t = 0
        For Each tempTuple1 In l
            Dim a As Integer = tempTuple1.Item1
            Dim b As Integer = tempTuple1.Item2
            t += a * b
        Next

        For Each tempTuple2 In l
            Dim first As Integer = tempTuple2.Item1
            t += first
        Next

        Return t
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDiscards()
            TestConversionCSharpToVisualBasic("public class C
{
    public bool IsNumber(string s) { return int.TryParse(s, out _); }
    public void Read() { _ = System.Console.ReadLine(); }
    public int Parse(string s) { if (int.TryParse(s, out var n) && !double.TryParse(s, out _)) return n; return 0; }
}",
"Public Class C

    Public Function IsNumber(s As String) As Boolean
        Dim discard As Integer
        Return Integer.TryParse(s, discard)
    End Function

    Public Sub Read()
        Dim discard1 As String
        discard1 = Console.ReadLine()
    End Sub

    Public Function Parse(s As String) As Integer
        Dim n As Integer = Nothing
        Dim discard2 As Double
        If Integer.TryParse(s, n) AndAlso Not Double.TryParse(s, discard2) Then
            Return n
        End If

        Return 0
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbInterfaceDefaultMembers()
            TestConversionCSharpToVisualBasic("public interface ILogger
{
    void Log(string message);
    void LogError(string message) => Log(""ERROR: "" + message);
    string Name { get; }
    int this[int i] { get; }
    event System.EventHandler Changed;
}",
"Public Interface ILogger

    Sub Log(message As String)
    Sub LogError(message As String)
    ReadOnly Property Name As String
    Default ReadOnly Property item(i As Integer) As Integer
    Event Changed As EventHandler

End Interface")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNotNullAndUnmanagedConstraints()
            TestConversionCSharpToVisualBasic("public class NonNullBag<T> where T : notnull { public T Item; }
public class RawBuffer<T> where T : unmanaged { public T Item; }
public class Both<T, U> where T : notnull where U : class, new() { }
public static class G { public static T Max<T>(T a, T b) where T : notnull, System.IComparable<T> => a.CompareTo(b) > 0 ? a : b; }",
"Public Class NonNullBag(Of T)

    Public Item As T
End Class

Public Class RawBuffer(Of T As Structure)

    Public Item As T
End Class

Public Class Both(Of T, U As {Class, New})
End Class

Public Module G

    Public Function Max(Of T As IComparable(Of T))(a As T, b As T) As T
        Return If(a.CompareTo(b) > 0, a, b)
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCheckedAndNotOperators()
            TestConversionCSharpToVisualBasic("public readonly struct Small
{
    public int V { get; }
    public Small(int v) => V = v;
    public static explicit operator Small(int x) => new Small(x);
    public static explicit operator checked Small(int x) => new Small(checked(x));
    public static Small operator +(Small a, Small b) => new Small(a.V + b.V);
    public static Small operator checked +(Small a, Small b) => new Small(checked(a.V + b.V));
    public static bool operator !(Small a) => a.V == 0;
    public static Small operator ~(Small a) => new Small(~a.V);
}",
"Public Structure Small

    Public ReadOnly Property V As Integer
    Public Sub New(v1 As Integer)
        Me.V = v1
    End Sub
    Public Shared Narrowing Operator CType(x As Integer) As Small
        Return New Small(x)
    End Operator
    ' TODO: Visual Basic does not support checked conversion operators.
    ' Original statement:
    ' public static explicit operator checked Small(int x) => new Small(checked(x));

    Public Shared Operator +(a As Small, b As Small) As Small
        Return New Small(a.V + b.V)
    End Operator
    ' TODO: Visual Basic does not support checked operators.
    ' Original statement:
    ' public static Small operator checked +(Small a, Small b) => new Small(checked(a.V + b.V));

    ' TODO: Visual Basic does not support the ! operator next to the ~ operator.
    ' Original statement:
    ' public static bool operator !(Small a) => a.V == 0;

    Public Shared Operator Not(a As Small) As Small
        Return New Small(Not a.V)
    End Operator

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbReadonlyStructMembers()
            TestConversionCSharpToVisualBasic("public struct Vector2D
{
    public double X { get; set; }
    public double Y { get; set; }
    public readonly double Length() => System.Math.Sqrt(X * X + Y * Y);
    public readonly override string ToString() => ""v"";
    public readonly double Sum { get { return X + Y; } }
    public double Z { readonly get => X; set { X = value; } }
}",
"Public Structure Vector2D

    Public Property X As Double
    Public Property Y As Double
    Public Function Length() As Double
        Return Math.Sqrt(X * X + Y * Y)
    End Function
    Public Overrides Function ToString() As String
        Return ""v""
    End Function
    Public ReadOnly Property Sum As Double
        Get
            Return X + Y
        End Get
    End Property
    Public Property Z As Double
        Get
            Return X
        End Get

        Set(value As Double)
            X = value
        End Set
    End Property

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUncheckedExpression()
            TestConversionCSharpToVisualBasic("public static class Math2
{
    public static int Mul(int a, int b) => unchecked(a * b);
    public static int Add(int a, int b) { return unchecked(a + b); }
}",
"Public Module Math2

    Public Function Mul(a As Integer, b As Integer) As Integer
        Return CInt((((CLng(a) * b) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Function
    Public Function Add(a As Integer, b As Integer) As Integer
        Return CInt((((CLng(a) + b) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbConditionalCompilationAroundMembers()
            TestConversionCSharpToVisualBasic("public static class Mode
{
#if DEBUG
    public const string Name = ""debug"";
#else
    public const string Name = ""release"";
#endif
}
public class P
{
#if NET8_0
    public int V = 8;
#elif NET10_0
    public int V = 10;
#else
    public int V = 0;
#endif
    public void M() { }
}",
"Public Module Mode

#If DEBUG

    Public Const Name As String = ""debug""

#Else

    ' TODO: inactive branch not converted:
    '     public const string Name = ""release"";
#End If

End Module

Public Class P

#If NET8_0

' TODO: inactive branch not converted:
'     public int V = 8;
#ElseIf NET10_0

' TODO: inactive branch not converted:
'     public int V = 10;
#Else

    Public V As Integer = 0

#End If

    Public Sub M()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStackallocDeclaration()
            TestConversionCSharpToVisualBasic("public static class Memory { public static int First() { System.Span<int> s = stackalloc int[] { 1, 2, 3 }; return s[1]; } }",
"Public Module Memory

    Public Function First() As Integer
        Dim s As Span(Of Integer) = New Integer() {1, 2, 3}
        Return s(1)
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUnsignedLiteralSuffixes()
            TestConversionCSharpToVisualBasic("public static class Nums { public static object[] Suffixes() => new object[] { 1.5f, 3.14m, 10UL, 5u, 7L, 2d, 1e3, 1.5e-3f }; }",
"Public Module Nums

    Public Function Suffixes() As Object()
        Return New Object() {1.5F, 3.14D, 10UL, 5UI, 7L, 2R, 1e3, 1.5e-3F}
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIsVarPattern()
            TestConversionCSharpToVisualBasic("public static class Pats { public static bool M(object o) => o is var x && x != null; }",
"Public Module Pats

    Public Function M(o As Object) As Boolean
        Dim x = o
        Return True AndAlso x IsNot Nothing
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordStruct()
            TestConversionCSharpToVisualBasic("public record struct Point(int X, int Y);",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Structure Point

    Public Property X As Integer
    Public Property Y As Integer
    Sub New(X As Integer, Y As Integer)
        Me.X = X
        Me.Y = Y
    End Sub
    Public Overrides Function Equals(anotherObject As Object) As Boolean
        If Not TypeOf anotherObject Is Point Then Return False
        Return Me.Equals(DirectCast(anotherObject, Point))
    End Function
    Public Overloads Function Equals(anotherRecord As Point) As Boolean
        If Not Object.Equals(Me.X, anotherRecord.X) Then Return False
        If Not Object.Equals(Me.Y, anotherRecord.Y) Then Return False
        Return True
    End Function
    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.X, Me.Y)
    End Function
    Public Overrides Function ToString() As String
        Return $""Point {{ X = {Me.X}, Y = {Me.Y} }}""
    End Function

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFieldAttributeTarget()
            TestConversionCSharpToVisualBasic("public class Att : System.Attribute { } public class K { [Att] public int F; [Att] public int P { get; set; } public void M([Att] int p) { } [field: Att] public int Q { get; set; } }",
"Public Class Att
    Inherits Attribute

End Class

Public Class K

    <Att>
    Public F As Integer

    <Att>
    Public Property P As Integer

    Public Sub M(<Att> p1 As Integer)
    End Sub

    ' TODO: Visual Basic cannot apply this attribute to the backing field (field:), it applies to the property.
    <Att>
    Public Property Q As Integer
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbValueTypeCaseWhenAndContinuationComments()
            TestConversionCSharpToVisualBasic("public class C
{
    public string Describe(object o)
    {
        switch (o)
        {
            case int i when i > 10:
                return ""big"";
            case int i:
                return ""int"";
            case string s when s.Length > 3:
                return ""long"";
            default:
                return ""other"";
        }
    }
    public int Sum(int a, int b,
        int c) // trailing
    {
        return a + b + // first
            c; // second
    }
}",
"Public Class C

    Public Function Describe(o As Object) As String
        Select Case True
            Case TypeOf o Is Integer AndAlso (DirectCast(o, Integer)) > 10
                Dim i As Integer = CType(o, Integer)
                Return ""big""
            Case TypeOf o Is Integer
                Dim i As Integer = CType(o, Integer)
                Return ""int""
            Case TypeOf o Is String AndAlso (DirectCast(o, String)).Length > 3
                Dim s As String = CType(o, String)
                Return ""long""
            Case Else
                Return ""other""
        End Select
    End Function

    Public Function Sum(a As Integer, b As Integer,
        c1 As Integer) As Integer ' trailing
        Return a + b + ' first
        c1 ' second
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCommentAfterLineContinuation()
            TestConversionCSharpToVisualBasic("public class C // trailing
{
    /* block */ public int X; // after field
    // before method
    public void M(/* inline */ int a) { /* inside */ }
}",
"Public Class C ' trailing

    ' block 
    Public X As Integer ' after field

    ' before method
    Public Sub M( _ ' inline 
        a As Integer) ' inside 
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRelationalCaseLabels()
            TestConversionCSharpToVisualBasic("public class Sample
{
    public void M()
    {
        DisplayMeasurement(-4);  // Output: Measured value is -4; out of an acceptable range.
        DisplayMeasurement(50);  // Output: Measured value is 50.

        void DisplayMeasurement(int measurement)
        {
            switch (measurement)
            {
                case < 0:
                case > 100:
                    Console.WriteLine($""Measured value is {measurement}; out of an acceptable range."");
                    break;

                default:
                    Console.WriteLine($""Measured value is {measurement}."");
                    break;
            }
        }
    }
}",
"Public Class Sample

    Public Sub M()
        ' TODO Check: Local function was replaced with Lambda
        Dim DisplayMeasurement As Action(Of Integer) = Sub(measurement As Integer)

                                                           Select Case measurement
                                                               Case Is < 0, Is > 100
                                                                   Console.WriteLine($""Measured value is {measurement}; out of an acceptable range."")
                                                               Case Else
                                                                   Console.WriteLine($""Measured value is {measurement}."")
                                                           End Select
                                                       End Sub
        DisplayMeasurement(-4)  ' Output: Measured value is -4; out of an acceptable range.
        DisplayMeasurement(50)  ' Output: Measured value is 50.
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRelationalCaseRanges()
            TestConversionCSharpToVisualBasic("public class Sample
{
    public void M()
    {
        DisplayMeasurement(-4);  // Output: Measured value is -4; too low.
        DisplayMeasurement(5);  // Output: Measured value is 5.
        DisplayMeasurement(30);  // Output: Measured value is 30; too high.
        DisplayMeasurement(double.NaN);  // Output: Failed measurement.

        void DisplayMeasurement(double measurement)
        {
            switch (measurement)
            {
                case < 0.0:
                    Console.WriteLine($""Measured value is {measurement}; too low."");
                    break;

                case > 15.0:
                    Console.WriteLine($""Measured value is {measurement}; too high."");
                    break;

                case double.NaN:
                    Console.WriteLine(""Failed measurement."");
                    break;

                default:
                    Console.WriteLine($""Measured value is {measurement}."");
                    break;
            }
        }
    }
}",
"Public Class Sample

    Public Sub M()
        ' TODO Check: Local function was replaced with Lambda
        Dim DisplayMeasurement As Action(Of Double) = Sub(measurement As Double)

                                                          Select Case measurement
                                                              Case Is < 0.0
                                                                  Console.WriteLine($""Measured value is {measurement}; too low."")

                                                              Case Is > 15.0
                                                                  Console.WriteLine($""Measured value is {measurement}; too high."")

                                                              Case Double.NaN
                                                                  Console.WriteLine(""Failed measurement."")
                                                              Case Else
                                                                  Console.WriteLine($""Measured value is {measurement}."")
                                                          End Select
                                                      End Sub
        DisplayMeasurement(-4)  ' Output: Measured value is -4; too low.
        DisplayMeasurement(5)  ' Output: Measured value is 5.
        DisplayMeasurement(30)  ' Output: Measured value is 30; too high.
        DisplayMeasurement(Double.NaN)  ' Output: Failed measurement.
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDelegateFromMethodGroup()
            TestConversionCSharpToVisualBasic("delegate void MultiplyCallback(int i, double j);

class MathClass
{
    static void Main()
    {
        MathClass m = new MathClass();

        // Delegate instantiation using ""MultiplyNumbers""
        MultiplyCallback d = m.MultiplyNumbers;

        // Invoke the delegate object.
        Console.WriteLine(""Invoking the delegate using 'MultiplyNumbers':"");
        for (int i = 1; i <= 5; i++)
        {
            d(i, 2);
        }
    }

    // Declare the associated method.
    void MultiplyNumbers(int m, double n)
    {
        Console.Write(m * n + "" "");
    }
}",
"Delegate Sub MultiplyCallback(i As Integer, j As Double)

Class MathClass

    Public Shared Sub Main()
        Dim m As New MathClass

        ' Delegate instantiation using ""MultiplyNumbers""
        Dim d As MultiplyCallback = AddressOf m.MultiplyNumbers

        ' Invoke the delegate object.
        Console.WriteLine(""Invoking the delegate using 'MultiplyNumbers':"")
        For i As Integer = 1 To 5
            d(i, 2)
        Next
    End Sub

    ' Declare the associated method.
    Private Sub MultiplyNumbers(m As Integer, n As Double)
        Console.Write(m * n & "" "")
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLineSpanDirective()
            TestConversionCSharpToVisualBasic("class Sample
{
#line (1, 1) - (5, 60) 10 ""partial-class.cs""
/*34567*/int b = 0;
}",
"Class Sample

    ' TODO: Check VB does not support Line Directive trivia, Original Directive #line (1, 1) - (5, 60) 10 ""partial-class.cs""
    ' 34567
    Private b As Integer = 0
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbImplementsSeveralInterfaces()
            TestConversionCSharpToVisualBasic("public interface IControl
{
    void Paint();
}
public interface ISurface
{
    void Paint();
}
public class SampleClass : IControl, ISurface
{
    // Both ISurface.Paint and IControl.Paint call this method.
    public void Paint()
    {
        Console.WriteLine(""Paint method in SampleClass"");
    }
}

public class Caller
{
    public void M()
    {
        SampleClass sample = new SampleClass();
        IControl control = sample;
        ISurface surface = sample;

        // The following lines all call the same method.
        sample.Paint();
        control.Paint();
        surface.Paint();
    }
}",
"Public Interface IControl

    Sub Paint()

End Interface

Public Interface ISurface

    Sub Paint()

End Interface

Public Class SampleClass
    Implements IControl, ISurface

    ' Both ISurface.Paint and IControl.Paint call this method.
    Public Sub Paint() Implements IControl.Paint, ISurface.Paint
        Console.WriteLine(""Paint method in SampleClass"")
    End Sub
End Class

Public Class Caller

    Public Sub M()
        Dim sample As New SampleClass
        Dim control As IControl = sample
        Dim surface As ISurface = sample

        ' The following lines all call the same method.
        sample.Paint()
        control.Paint()
        surface.Paint()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbImplementsAllmanMembers()
            TestConversionCSharpToVisualBasic("public interface IShape
{
    int Area();
    int Size { get; set; }
    int this[int i] { get; set; }
    event System.EventHandler Changed;
}
public class Box : IShape
{
    public int Area()
    {
        return 1;
    }

    public int Size
    {
        get { return 1; }
        set { }
    }

    public int this[int i]   // indexer declaration
    {
        // body comment
        get => i;
        set { }
    }

    public event System.EventHandler Changed;
}",
"Public Interface IShape

    Function Area() As Integer
    Property Size As Integer
    Default Property item(i As Integer) As Integer
    Event Changed As EventHandler

End Interface

Public Class Box
    Implements IShape

    Public Function Area() As Integer Implements IShape.Area
        Return 1
    End Function

    Public Property Size As Integer Implements IShape.Size
        Get
            Return 1
        End Get

        Set(value As Integer)
        End Set
    End Property

    Default Public Property item(i As Integer) As Integer Implements IShape.item ' indexer declaration
        ' body comment
        Get
            Return i
        End Get

        Set(value As Integer)
        End Set
    End Property

    Public Event Changed As EventHandler Implements IShape.Changed
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTargetTypedNewInCollection()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class Item { public string Name { get; set; } = """"; }
public class S
{
    public List<Item> A()
    {
        List<Item> items = [new() { Name = ""Alice"" }, new() { Name = ""Bob"" }];
        return items;
    }
    public List<Item> B() => [new Item { Name = ""x"" }];
    public Item C()
    {
        Item i = new() { Name = ""n"" };
        return i;
    }
}",
"Imports System.Collections.Generic

Public Class Item

    Public Property Name As String = """"
End Class

Public Class S

    Public Function A() As List(Of Item)
        Dim items As New List(Of Item) From {New Item() With {.Name = ""Alice""}, New Item() With {.Name = ""Bob""}}
        Return items
    End Function

    Public Function B() As List(Of Item)
        Return New List(Of Item) From {New Item With {.Name = ""x""}}
    End Function

    Public Function C() As Item
        Dim i As New Item() With
            {.Name = ""n""}
        Return i
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevelAwait()
            TestConversionCSharpToVisualBasic("Console.Write(""Hello "");
await Task.Delay(5000);
Console.WriteLine(""World!"");",
"Module Program

    Sub Main(args As String())
        MainAsync(args).GetAwaiter().GetResult()
    End Sub

    Async Function MainAsync(args As String()) As System.Threading.Tasks.Task
        Console.Write(""Hello "")
        Await Task.Delay(5000)
        Console.WriteLine(""World!"")
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRefConditional()
            TestConversionCSharpToVisualBasic("public class Sample
{
    public void M()
    {
        int[] smallArray = {1, 2, 3, 4, 5};
        int[] largeArray = {10, 20, 30, 40, 50};

        int index = 7;
        ref int refValue = ref ((index < 5) ? ref smallArray[index] : ref largeArray[index - 5]);
        refValue = 0;

        index = 2;
        ((index < 5) ? ref smallArray[index] : ref largeArray[index - 5]) = 100;

        Console.WriteLine(string.Join("" "", smallArray));
        Console.WriteLine(string.Join("" "", largeArray));
    }
}",
"Public Class Sample

    Public Sub M()
        Dim smallArray As Integer() = {1, 2, 3, 4, 5}
        Dim largeArray As Integer() = {10, 20, 30, 40, 50}

        Dim index = 7
        ' TODO: Visual Basic does not support Ref local.
        ' Original statement:
        ' ref int refValue = ref ((index < 5) ? ref smallArray[index] : ref largeArray[index - 5]);

        refValue = 0

        index = 2
        ' TODO: Visual Basic does not support Ref conditional.
        ' Original statement:
        ' ((index < 5) ? ref smallArray[index] : ref largeArray[index - 5]) = 100;


        Console.WriteLine(String.Join("" "", smallArray))
        Console.WriteLine(String.Join("" "", largeArray))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullableReferenceTypes()
            TestConversionCSharpToVisualBasic("#nullable enable
using System;
public class Sample
{
    public struct Pt { public int X; }
    public class Node { public Node? Next; }
    private object? _o;
    private Action<int>? _cb;
    private Pt? _p;
    private string? _s;
    public event EventHandler? Changed;
    public object? Find(Func<int, bool>? predicate, Pt? start, Node? n)
    {
        object? local = null;
        Pt? maybe = null;
        Node? next = n?.Next;
        string?[] names = new string?[2];
        return local;
    }
}",
"Public Class Sample

    Public Structure Pt

        Public X As Integer

    End Structure

    Public Class Node

        Public [Next] As Node
    End Class

    Private _o As Object

    Private _cb As Action(Of Integer)

    Private _p As Pt?

    Private _s As String

    Public Event Changed As EventHandler

    Public Function Find(predicate As Func(Of Integer, Boolean), start As Pt?, n As Node) As Object
        Dim local As Object = Nothing
        Dim maybe As Pt? = Nothing
        Dim [next] As Node = n?.[Next]
        Dim names As String() = New String(1) {}
        Return local
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRaiseEventNullConditional()
            TestConversionCSharpToVisualBasic("using System;
public class Sample
{
    public event EventHandler Changed;
    public event Action<int> Progress;
    protected void OnChanged() { Changed?.Invoke(this, EventArgs.Empty); }
    protected void OnProgress(int p) { Progress?.Invoke(p); }
    protected void OnBoth() { Changed?.Invoke(this, EventArgs.Empty); Progress?.Invoke(1); }
}",
"Public Class Sample

    Public Event Changed As EventHandler

    Public Event Progress As Action(Of Integer)

    Protected Sub OnChanged()
        RaiseEvent Changed(Me, EventArgs.Empty)
    End Sub

    Protected Sub OnProgress(p As Integer)
        RaiseEvent Progress(p)
    End Sub

    Protected Sub OnBoth()
        RaiseEvent Changed(Me, EventArgs.Empty)
        RaiseEvent Progress(1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTupleElementNames()
            TestConversionCSharpToVisualBasic("using System;
public class Sample
{
    public (int min, int max) Range(int[] a) { return (a[0], a[1]); }
    public (string Name, int Quantity, double Price) Item() { return (""a"", 1, 2.0); }
    public void M()
    {
        var (lo, hi) = Range(new[] { 1, 2 });
        var item = (Name: ""x"", Quantity: 2);
        Console.WriteLine(item.Quantity);
    }
}",
"Public Class Sample

    Public Function Range(a As Integer()) As (min As Integer, max As Integer)
        Return (a(0), a(1))
    End Function

    Public Function Item() As (Name As String, Quantity As Integer, Price As Double)
        Return (""a"", 1, 2.0)
    End Function

    Public Sub M()

        Dim TupleTempVar = Range({1, 2})
        Dim lo = TupleTempVar.item1
        Dim hi = TupleTempVar.item2
        Dim item1 As (Name As String, Quantity As Integer) = (Name:=""x"", Quantity:=2)
        Console.WriteLine(item1.Quantity)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbGroupByInto()
            TestConversionCSharpToVisualBasic("using System;
using System.Linq;
public class Sample
{
    public void M(string[] words)
    {
        var q = from w in words
                group w by w.Length into g
                orderby g.Key
                select new { Len = g.Key, Count = g.Count() };
        var q2 = from w in words group w by w[0] into g select g.Key;
        foreach (var item in q) Console.WriteLine(item.Len);
    }
}",
"Imports System.Linq

Public Class Sample

    Public Sub M(words As String())
        Dim q = From w In words
                Group w By Key = w.Length Into g = Group Order By Key
                Select New With {Key .Len = Key, Key .Count = g.Count()}
        Dim q2 As Collections.Generic.IEnumerable(Of Char) = From w In words Group w By Key = w(0) Into g = Group Select Key
        For Each item In q
            Console.WriteLine(item.Len)
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbMiscGaps()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class Sample
{
    private string name;
    public string Name { get { return name; } set { name = value; } }
    public void M(Action callback)
    {
        Action d = null;
        d += callback;
        d -= callback;
        dynamic x = 5;
        float[] temps = { 1.5f, 2.5f };
        string[][] jagged = { new[] { ""a"" }, new[] { ""b"" } };
        foreach (var s in jagged) Console.WriteLine(s.Length);
        var lists = new List<int[]> { new[] { 1, 2 }, new[] { 3 } };
    }
}",
"Imports System.Collections.Generic

Public Class Sample

    Private _name As String

    Public Property Name As String
        Get
            Return _name
        End Get

        Set(value As String)
            _name = value
        End Set
    End Property

    Public Sub M(callback As Action)
        Dim d As Action = Nothing
        d = CType([Delegate].Combine(d, callback), Action)
        d = CType([Delegate].Remove(d, callback), Action)
        Dim x As Object = 5
        Dim temps As Single() = {1.5F, 2.5F}
        Dim jagged As String()() = {New String() {""a""}, New String() {""b""}}
        For Each s In jagged
            Console.WriteLine(s.Length)
        Next

        Dim lists As New List(Of Integer()) From {New Integer() {1, 2}, New Integer() {3}}
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbParameterNamedLikeType()
            TestConversionCSharpToVisualBasic("public class Sample
{
    public delegate void Callback(string message);

    public static void DelegateMethod(string message)
    {
        Console.WriteLine(message);
    }

    public static void MethodWithCallback(int param1, int param2, Callback callback)
    {
        callback(""The number is: "" + (param1 + param2).ToString());
    }

    public void M()
    {
        Callback handler = DelegateMethod;
        handler(""Hello World"");
        MethodWithCallback(1, 2, handler);
    }
}",
"Public Class Sample

    Public Delegate Sub Callback(message As String)

    Public Shared Sub DelegateMethod(message As String)
        Console.WriteLine(message)
    End Sub

    Public Shared Sub MethodWithCallback(param1 As Integer, param2 As Integer, callback1 As Callback)
        callback1(""The number is: "" & (param1 + param2).ToString())
    End Sub

    Public Sub M()
        Dim handler As Callback = AddressOf DelegateMethod
        handler(""Hello World"")
        MethodWithCallback(1, 2, handler)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbMiscGaps2()
            TestConversionCSharpToVisualBasic("using System;
public partial class Sample
{
    partial void OnChanged(int v);
    partial void OnChanged(int v) { Console.WriteLine(v); }
    public struct Pt { public int X; public int Y; }
    public void M()
    {
        var p = new Pt { X = 1, Y = 2 };
        var q = p with { X = 5 };
        (int, int) a = (1, 2);
        (int, int) b = (1, 2);
        bool same = a == b;
        T Id<T>(T value) => value;
        Console.WriteLine(Id(3));
    }
}",
"Public Partial Class Sample

    Private Function Id(Of T)(_value As T) As T
        Return _value
    End Function

    Private Partial Sub OnChanged(v As Integer)
    End Sub

    Private Sub OnChanged(v As Integer)
        Console.WriteLine(v)
    End Sub

    Public Structure Pt

        Public X As Integer
        Public Y As Integer

    End Structure

    Public Sub M()
        ' The generic local function Id was moved to a method
        Dim p As New Pt With
           {.X = 1, .Y = 2}
        Dim q As Sample.Pt = Function(_p1 As Pt) As Pt
                                 Dim temp As Pt = _p1
                                 With temp
                                     .X = 5
                                 End With
                                 Return temp
                             End Function(p)
        Dim a As (Integer, Integer) = (1, 2)
        Dim b As (Integer, Integer) = (1, 2)
        Dim same = (a).Equals(b)
        Console.WriteLine(Id(3))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFieldAutoPropertyCaseClash()
            TestConversionCSharpToVisualBasic("public class Sample
{
    private string label;
    public string Label { get; set; }
    private int count;
    public int Count { get; private set; }
    public Sample(string label) { this.label = label; Label = label; count = 1; }
}",
"Public Class Sample

    Private m_label As String

    Public Property Label As String

    Private m_count As Integer

    Private _count As Integer

    Public Property Count As Integer
        Get
            Return _count
        End Get

        Private Set(value As Integer)
            _count = value
        End Set
    End Property

    Public Sub New(label1 As String)
        Me.m_label = label1
        Me.Label = label1
        m_count = 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLambdaDefaultAndParamsParameters()
            TestConversionCSharpToVisualBasic("using System;
public class Sample
{
    public void M()
    {
        var f = (int x = 5) => x * 2;
        var g = (params int[] values) => values.Length;
        Console.WriteLine(f());
    }
}",
"Public Class Sample

    Public Sub M()
        ' TODO: Visual Basic does not support lambda parameters with default values or params.
        ' Original statement:
        ' var f = (int x = 5) => x * 2;

        ' TODO: Visual Basic does not support lambda parameters with default values or params.
        ' Original statement:
        ' var g = (params int[] values) => values.Length;

        Console.WriteLine(f())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDelegateEnumConstraintDropped()
            TestConversionCSharpToVisualBasic("using System;
public class Sample
{
    public static void Run<T>(T value) where T : Delegate { }
    public static void Names<T>() where T : Enum { }
}",
"Public Class Sample

    ' TODO: Visual Basic does not support the constraint T: Delegate, it was removed.
    Public Shared Sub Run(Of T)(_value As T)
    End Sub

    ' TODO: Visual Basic does not support the constraint T: Enum, it was removed.
    Public Shared Sub Names(Of T)()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFixedSizeBufferFlagged()
            TestConversionCSharpToVisualBasic("public unsafe struct Buf
{
    public fixed byte Data[16];
    public int Length;
}",
"' TODO TASK: VB has no direct equivalent to C# unsafe Structure
Public Structure Buf

    ' TODO: Visual Basic does not support fixed-size buffers.
    ' Original statement:
    ' public fixed byte Data[16];

    Public Length As Integer

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTargetTypedNewTupleAndDictionary()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class TargetNew6
{
    private readonly Dictionary<string, List<int>> _map = new();
    private static readonly Uri Home = new(""http://example.com"");
    public void M()
    {
        List<string> list = new() { ""a"", ""b"" };
        Dictionary<int, string> d = new() { [1] = ""x"", [2] = ""y"" };
        (int, string) t = new();
        M2(new());
    }
    private void M2(object o) { }
}",
"Imports System.Collections.Generic

Public Class TargetNew6

    Private ReadOnly _map As New Dictionary(Of String, List(Of Integer))()

    Private Shared ReadOnly Home As New Uri(""http://example.com"")

    Public Sub M()
        Dim list1 As New List(Of String)() From {""a"", ""b""}
        Dim d As New Dictionary(Of Integer, String)() From {{1, ""x""}, {2, ""y""}
        }
        Dim t As (Integer, String) = Nothing
        M2(New Object())
    End Sub

    Private Sub M2(o As Object)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNestedCollectionInitializerFlagged()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class IdxInit84
{
    public int[] Arr = new int[3];
    public Dictionary<string, int> D = new();
    public void M()
    {
        var x = new IdxInit84 { Arr = { [0] = 1, [1] = 2 }, D = { [""a""] = 1, [""b""] = 2 } };
        var l = new List<int> { 1, 2, 3 };
        var d = new Dictionary<int, string> { { 1, ""a"" }, { 2, ""b"" } };
    }
}",
"Imports System.Collections.Generic

Public Class IdxInit84

    Public Arr As Integer() = New Integer(2) {}

    Public D As New Dictionary(Of String, Integer)()

    Public Sub M()
        ' TODO: Visual Basic does not support nested collection initializers in an object initializer.
        ' Original statement:
        ' var x = new IdxInit84 { Arr = { [0] = 1, [1] = 2 }, D = { [""a""] = 1, [""b""] = 2 } };

        Dim l As New List(Of Integer) From {1, 2, 3}
        Dim d1 As New Dictionary(Of Integer, String) From {{1, ""a""}, {2, ""b""}}
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbScopedParametersAndRefFields()
            TestConversionCSharpToVisualBasic("using System;
public ref struct Window61
{
    private ref int _first;
    public ref int First => ref _first;
    public Window61(ref int f) { _first = ref f; }
}
public class Scoped61
{
    public int M(scoped ref int r, scoped Span<int> s) { return r + s.Length; }
    public void N()
    {
        int x = 1;
        var w = new Window61(ref x);
        w.First = 2;
        scoped Span<int> s = stackalloc int[2];
    }
}",
"Public Structure Window61

    Private _first As Integer
    Public Property First As Integer
        Get
            Return _first
        End Get

        Set(value As Integer)
            _first = value
        End Set
    End Property
    Public Sub New(ByRef f As Integer)
        _first = f
    End Sub

End Structure

Public Class Scoped61

    Public Function M(ByRef r As Integer, s As Span(Of Integer)) As Integer
        Return r + s.Length
    End Function

    Public Sub N()
        Dim x = 1
        Dim w As New Window61(x)
        w.First = 2
        Dim s As Span(Of Integer) = New Integer(1) {}
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbListPatternSwitchExpressionFlagged()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class ListPat21
{
    public string M(int[] a) => a switch
    {
        [] => ""empty"",
        [1] => ""one"",
        [1, 2, ..] => ""starts 1,2"",
        [.., 9] => ""ends 9"",
        [var first, .., var last] => $""{first}..{last}"",
    };
    public bool N(int[] a) => a is [_, _, _];
    public int[] O(int[] a) => a is [_, .. var rest] ? rest : a;
    public bool P(List<string> l) => l is [""a"", .., { Length: > 2 }];
    public bool Q(string s) => s is ['a', .., 'z'];
}",
"Imports System.Collections.Generic

Public Class ListPat21

    Public Function M(a As Integer()) As String
        Dim tempVar As String
        Select Case True
            Case a IsNot Nothing AndAlso a.Length = 0
                tempVar = ""empty""
            Case a IsNot Nothing AndAlso a.Length = 1 AndAlso a(0) = 1
                tempVar = ""one""
            Case a IsNot Nothing AndAlso a.Length >= 2 AndAlso a(0) = 1 AndAlso a(1) = 2
                tempVar = ""starts 1,2""
            Case a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(a.Length - 1) = 9
                tempVar = ""ends 9""
            Case a IsNot Nothing AndAlso a.Length >= 2
                Dim first As Integer = a(0)
                Dim last As Integer = a(a.Length - 1)
                tempVar = $""{first}..{last}""
        End Select

        Return tempVar
    End Function

    Public Function N(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length = 3
    End Function

    Public Function O(a As Integer()) As Integer()
        Dim rest As Integer() = If(a IsNot Nothing AndAlso a.Length >= 1, System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(0, True))), Nothing)
        Return If(a IsNot Nothing AndAlso a.Length >= 1, rest, a)
    End Function

    Public Function P(l As List(Of String)) As Boolean
        Return l IsNot Nothing AndAlso l.Count >= 2 AndAlso l(0) = ""a"" AndAlso l(l.Count - 1) IsNot Nothing AndAlso l(l.Count - 1).Length > 2
    End Function

    Public Function Q(s As String) As Boolean
        Return s IsNot Nothing AndAlso s.Length >= 2 AndAlso s(0) = ""a""c AndAlso s(s.Length - 1) = ""z""c
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchStatementUnsupportedPatterns()
            TestConversionCSharpToVisualBasic("using System;
public class SwitchStmt93
{
    public void M(object o)
    {
        switch (o)
        {
            case int n when n < 0:
            case long:
                Console.WriteLine(""neg or long"");
                break;
            case int[] and [1, 2]:
                break;
            case string { Length: > 3 } s:
                Console.WriteLine(s);
                break;
            default:
                break;
        }
    }
}",
"Public Class SwitchStmt93

    Public Sub M(o As Object)
        Select Case True
            Case TypeOf o Is Integer AndAlso (DirectCast(o, Integer)) < 0, TypeOf o Is Long
                Dim n As Integer = CType(o, Integer)
                Console.WriteLine(""neg or long"")
            ' TODO TASK: VB has no equivalent to the C# pattern 'int[] and [1, 2]' in 'case' statements:
            ' Original statement:
            ' case int[] and [1, 2]:
            ' break;
            Case Nothing
            ' TODO TASK: VB has no equivalent to the C# 'Recursive Pattern(string { Length: > 3 } s) in 'case' statements:
            ' Original statement:
            ' case string { Length: > 3 } s:
            ' Console.WriteLine(s);
            ' break;
            Case Nothing
                Console.WriteLine(s)
            Case Else
        End Select
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordInheritanceAbstractSealed()
            TestConversionCSharpToVisualBasic("using System;
public abstract record ShapeRec(string Name);
public sealed record CircleRec(double Radius) : ShapeRec(""circle"");
public record RectRec(double W, double H) : ShapeRec(""rect"")
{
    public double Area => W * H;
    public override string ToString() => $""Rect {W}x{H}"";
}
public class RecInh2
{
    public double Describe(ShapeRec s) => s switch { CircleRec c => c.Radius, RectRec r => r.Area, _ => 0 };
}",
"Public MustInherit Class ShapeRec

    Public Property Name As String

    Sub New(Name As String)
        Me.Name = Name
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As ShapeRec
        Return DirectCast(Me.MemberwiseClone, ShapeRec)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As ShapeRec = TryCast(anotherObject, ShapeRec)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As ShapeRec) As Boolean
        If Not Object.Equals(Me.Name, anotherRecord.Name) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Name)
    End Function

    Public Overrides Function ToString() As String
        Return $""ShapeRec {{ Name = {Me.Name} }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public NotInheritable Class CircleRec
    Inherits ShapeRec

    Public Property Radius As Double

    Sub New(Radius As Double)
        MyBase.New(""circle"")
        Me.Radius = Radius
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As CircleRec = TryCast(anotherObject, CircleRec)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As CircleRec) As Boolean
        If Not Object.Equals(Me.Radius, anotherRecord.Radius) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.Radius)
    End Function

    Public Overrides Function ToString() As String
        Return $""CircleRec {{ Radius = {Me.Radius} }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class RectRec
    Inherits ShapeRec

    Public ReadOnly Property Area As Double
        Get
            Return W * H
        End Get
    End Property

    Public Overrides Function ToString() As String
        Return $""Rect {W}x{H}""
    End Function

    Public Property W As Double

    Public Property H As Double

    Sub New(W As Double, H As Double)
        MyBase.New(""rect"")
        Me.W = W
        Me.H = H
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As RectRec = TryCast(anotherObject, RectRec)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As RectRec) As Boolean
        If Not Object.Equals(Me.W, anotherRecord.W) Then Return False
        If Not Object.Equals(Me.H, anotherRecord.H) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.W, Me.H)
    End Function
End Class

Public Class RecInh2

    Public Function Describe(s As ShapeRec) As Double
        Dim tempVar As Double
        Select True
            Case TypeOf s Is CircleRec
                Dim c As CircleRec = DirectCast(s, CircleRec)
                tempVar = c.Radius
            Case TypeOf s Is RectRec
                Dim r As RectRec = DirectCast(s, RectRec)
                tempVar = r.Area
            Case Else
                tempVar = 0
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordUserDefinedToString()
            TestConversionCSharpToVisualBasic("using System;
public record Base77(int Id)
{
    public sealed override string ToString() => $""#{Id}"";
}
public sealed record Child77(int Id, string Tag) : Base77(Id);",
"Public Class Base77

    Public NotOverridable Overrides Function ToString() As String
        Return $""#{Id}""
    End Function

    Public Property Id As Integer

    Sub New(Id As Integer)
        Me.Id = Id
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Base77
        Return DirectCast(Me.MemberwiseClone, Base77)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Base77 = TryCast(anotherObject, Base77)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Base77) As Boolean
        If Not Object.Equals(Me.Id, anotherRecord.Id) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Id)
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public NotInheritable Class Child77
    Inherits Base77

    Public Property Tag As String

    Sub New(Id As Integer, Tag As String)
        MyBase.New(Id:=Id)
        Me.Tag = Tag
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Child77 = TryCast(anotherObject, Child77)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Child77) As Boolean
        If Not Object.Equals(Me.Id, anotherRecord.Id) Then Return False
        If Not Object.Equals(Me.Tag, anotherRecord.Tag) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.Id, Me.Tag)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbInterpolationHoleNewlines()
            TestConversionCSharpToVisualBasic("using System;
public class Interp41
{
    public string M(int x, string s) => $""value: {
        x switch
        {
            1 => ""one"",
            2 => ""two"",
            _ => ""many""
        }
    } and {
        s.Length
    }"";
}",
"Public Class Interp41

    Public Function M(x As Integer, s As String) As String
        Dim tempVar As String
        Select x
            Case = 1
                tempVar = ""one""
            Case = 2
                tempVar = ""two""
            Case Else
                tempVar = ""many""
        End Select

        Return $""value: {tempVar} and {s.Length}""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStaticInterfaceMembersFlagged()
            TestConversionCSharpToVisualBasic("using System;
public interface ILog33
{
    void Log(string m);
    void Warn(string m) => Log(""WARN "" + m);
    static string Prefix { get; set; } = "">"";
    static void Hello() => Console.WriteLine(""hi"");
}
public class Log33 : ILog33
{
    public void Log(string m) => Console.WriteLine(m);
}",
"Public Interface ILog33

    Sub Log(m As String)
    Sub Warn(m As String)

End Interface

Public NotInheritable Class ILog33Statics

    Shared Property Prefix As String = "">""

    Shared Sub Hello()
        Call Console.WriteLine(""hi"")
    End Sub
End Class

Public Class Log33
    Implements ILog33

    Public Sub Log(m As String) Implements ILog33.Log
        Call Console.WriteLine(m)
    End Sub

    Public Sub Warn(m As String) Implements ILog33.Warn
        Call Log(""WARN "" & m)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullConditionalChainAssignment()
            TestConversionCSharpToVisualBasic("using System;
public class Node59 { public int V; public Node59? Next; public string? Name { get; set; } public int[]? Arr; }
public class NullCondAssign59
{
    public void M(Node59? n, int[]? a)
    {
        n?.V = 5;
        n?.Next = new Node59();
        n?.Name = ""x"";
        n?.V += 2;
        n?.Arr?[0] = 1;
        a?[0] = 9;
    }
}",
"Public Class Node59

    Public V As Integer

    Public [Next] As Node59

    Public Property Name As String

    Public Arr As Integer()
End Class

Public Class NullCondAssign59

    Public Sub M(n As Node59, a As Integer())
        If n IsNot Nothing Then n.V = 5
        If n IsNot Nothing Then n.[Next] = New Node59
        If n IsNot Nothing Then n.Name = ""x""
        If n IsNot Nothing Then n.V += 2
        ' TODO: Visual Basic does not support null-conditional assignment.
        ' Original statement:
        ' n?.Arr?[0] = 1;

        If a IsNot Nothing Then a(0) = 9
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbGenericAttributeArguments()
            TestConversionCSharpToVisualBasic("using System;
public class MyAttr90<T> : Attribute
{
    public MyAttr90(string s) { }
}
[MyAttr90<int>(""a"")]
public class Tagged90 { }
[MyAttr90<string>(""b"")]
public class Tagged90b { }",
"Public Class MyAttr90(Of T)
    Inherits Attribute

    Public Sub New(s As String)
    End Sub
End Class

' TODO: Visual Basic does not support generic attributes, the type arguments were removed.
<MyAttr90(""a"")>
Public Class Tagged90
End Class

' TODO: Visual Basic does not support generic attributes, the type arguments were removed.
<MyAttr90(""b"")>
Public Class Tagged90b
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbQueryGroupKeyInferredName()
            TestConversionCSharpToVisualBasic("using System;
using System.Linq;
public class Anon91
{
    public void M(string[] names)
    {
        var q = from n in names
                let u = n.ToUpper()
                where u.Length > 1
                orderby u descending
                group n by n.Length into g
                select new { g.Key, Items = g.ToList(), Count = g.Count() };
        foreach (var x in q) Console.WriteLine($""{x.Key} {x.Count}"");
    }
}",
"Imports System.Linq

Public Class Anon91

    Public Sub M(names As String())
        Dim q = From n In names
                Let u = n.ToUpper()
                Where u.Length > 1
                Order By u Descending
                Group n By Key = n.Length Into g = Group Select New With {Key .Key = Key, Key .Items = g.ToList(), Key .Count = g.Count()}
        For Each x In q
            Console.WriteLine($""{x.Key} {x.Count}"")
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDiscardTupleAssignment()
            TestConversionCSharpToVisualBasic("using System;
public class Discard27
{
    public void M()
    {
        _ = int.TryParse(""1"", out _);
        var (a, _) = (1, 2);
        if (int.TryParse(""2"", out var n)) Console.WriteLine(n);
        (_, var b) = (3, 4);
        Func<int, int, int> f = (_, _) => 0;
        Console.WriteLine(a + b + f(1, 2));
    }
}",
"Public Class Discard27

    Public Sub M()
        Dim discard As Integer
        Dim discard1 As Boolean
        discard1 = Integer.TryParse(""1"", discard)

        Dim TupleTempVar = (1, 2)
        Dim a = TupleTempVar.item1
        Dim n As Integer = Nothing
        If Integer.TryParse(""2"", n) Then
            Console.WriteLine(n)
        End If

        Dim discard2 As Integer
        Dim TupleTempVar1 As (Item1 As Integer, Item2 As Integer) = (3, 4) :
        Dim b As Integer = TupleTempVar1.item2
        Dim f As Func(Of Integer, Integer, Integer) = Function(__1, __2) 0
        Console.WriteLine(a + b + f(1, 2))
    End Sub

    Private Shared WriteOnly Property __ As Object
        Set
        End Set
    End Property
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbLambdaDiscardParameters()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class Discard100
{
    public void M()
    {
        Func<int, string, bool> f = (_, _) => true;
        Action<object, EventArgs> h = (_, _) => { };
        var d = new Dictionary<int, int>();
        foreach (var (_, v) in d) Console.WriteLine(v);
        if (d is { Count: > 0 } && d.TryGetValue(1, out _)) { }
    }
}",
"Imports System.Collections.Generic

Public Class Discard100

    Public Sub M()
        Dim f As Func(Of Integer, String, Boolean) = Function(__1, __2) True
        Dim h As Action(Of Object, EventArgs) = Sub(__1, __2)
                                                End Sub
        Dim d As New Dictionary(Of Integer, Integer)
        For Each tempTuple In d
            Dim discard As Integer
            Dim v As Integer
            Call tempTuple.Deconstruct(discard, v)
            Console.WriteLine(v)
        Next

        Dim discard1 As Integer
        If (d IsNot Nothing AndAlso d.Count > 0) AndAlso d.TryGetValue(1, discard1) Then
        End If
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExpressionBodiedFinalizerAndEventAccessors()
            TestConversionCSharpToVisualBasic("using System;
public class ExprBody89
{
    private int _x;
    public ExprBody89() => _x = 1;
    ~ExprBody89() => Console.WriteLine(""bye"");
    public int X { get => _x; set => _x = value; }
    public int this[int i] { get => _x + i; set => _x = value - i; }
    public event EventHandler? E { add => Console.WriteLine(""a""); remove => Console.WriteLine(""r""); }
    public static ExprBody89 operator +(ExprBody89 a, ExprBody89 b) => new() { X = a.X + b.X };
    public static implicit operator int(ExprBody89 a) => a._x;
}",
"Public Class ExprBody89

    Private _x As Integer

    Public Sub New()
        _x = 1
    End Sub

    Protected Overrides Sub Finalize()
        Call Console.WriteLine(""bye"")
    End Sub

    Public Property X As Integer
        Get
            Return _x
        End Get

        Set(value As Integer)
            _x = value
        End Set
    End Property

    Default Public Property item(i As Integer) As Integer
        Get
            Return _x + i
        End Get

        Set(value As Integer)
            _x = value - i
        End Set
    End Property

    Public Custom Event E As EventHandler
        AddHandler(value As EventHandler)
            Call Console.WriteLine(""a"")
        End AddHandler

        RemoveHandler(value As EventHandler)
            Call Console.WriteLine(""r"")
        End RemoveHandler

        RaiseEvent(sender As Object, e As EventArgs)
        End RaiseEvent
    End Event

    Public Shared Operator +(a As ExprBody89, b As ExprBody89) As ExprBody89
        Return New ExprBody89() With
            {.X = a.X + b.X}
    End Operator

    Public Shared Widening Operator CType(a As ExprBody89) As Integer
        Return a._x
    End Operator
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordExplicitPositionalProperty()
            TestConversionCSharpToVisualBasic("using System;
public record User78(string Name, int Age)
{
    public string Name { get; init; } = Name.Trim();
}",
"Public Class User78

    Public Property Name As String = Name.Trim()

    Public Property Age As Integer

    Sub New(Name As String, Age As Integer)
        Me.Name = Name
        Me.Age = Age
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As User78
        Return DirectCast(Me.MemberwiseClone, User78)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As User78 = TryCast(anotherObject, User78)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As User78) As Boolean
        If Not Object.Equals(Me.Name, anotherRecord.Name) Then Return False
        If Not Object.Equals(Me.Age, anotherRecord.Age) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Name, Me.Age)
    End Function

    Public Overrides Function ToString() As String
        Return $""User78 {{ Name = {Me.Name}, Age = {Me.Age} }}""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPrimaryConstructorFieldClashesWithProperty()
            TestConversionCSharpToVisualBasic("public struct Vec49(double x, double y)
{
    public double X { get; set; } = x;
    public double Y { get; set; } = y;
    public double Len() => System.Math.Sqrt(X * X + Y * Y);
}",
"Public Structure Vec49

    Public Sub New(x As Double, y As Double)
        Me.X = x
        Me.Y = y
    End Sub
    Public Property X As Double
    Public Property Y As Double
    Public Function Len() As Double
        Return Math.Sqrt(X * X + Y * Y)
    End Function

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbParamsInterfaceCollections()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class ParamsColl54
{
    public static void Show(params IEnumerable<string> xs) { foreach (var x in xs) Console.WriteLine(x); }
    public static int Count(params IReadOnlyList<int> xs) { return xs.Count; }
}",
"Imports System.Collections.Generic

Public Class ParamsColl54

    Public Shared Sub Show(ParamArray xs As String())
        For Each x In xs
            Console.WriteLine(x)
        Next
    End Sub

    Public Shared Function Count(ParamArray xs As Integer()) As Integer
        Return xs.Count
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAsyncIteratorFlagged()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using System.Threading.Tasks;
public class AsyncStream31
{
    public async IAsyncEnumerable<int> Gen(int n)
    {
        for (int i = 0; i < n; i++) { await Task.Delay(1); yield return i; }
    }
    public async Task<int> Plain() { await Task.Delay(1); return 1; }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class AsyncStream31

    Public Function Gen(n As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To n - 1
                                                                       Await Task.Delay(1)
                                                                       Await channel.YieldAsync(i)
                                                                   Next
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Public Async Function Plain() As Task(Of Integer)
        Await Task.Delay(1)
        Return 1
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordStructWithoutParameters()
            TestConversionCSharpToVisualBasic("public record struct MutableRS { public int A { get; set; } public string B { get; set; } }",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Structure MutableRS

    Public Property A As Integer
    Public Property B As String
    Public Overrides Function Equals(anotherObject As Object) As Boolean
        If Not TypeOf anotherObject Is MutableRS Then Return False
        Return Me.Equals(DirectCast(anotherObject, MutableRS))
    End Function
    Public Overloads Function Equals(anotherRecord As MutableRS) As Boolean
        If Not Object.Equals(Me.A, anotherRecord.A) Then Return False
        If Not Object.Equals(Me.B, anotherRecord.B) Then Return False
        Return True
    End Function
    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.A, Me.B)
    End Function
    Public Overrides Function ToString() As String
        Return $""MutableRS {{ A = {Me.A}, B = {Me.B} }}""
    End Function

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordBodyMembersAreCompared()
            TestConversionCSharpToVisualBasic("public record Email78
{
    public string Value { get; }
    public int Length => Value.Length;
    public Email78(string value) { Value = value; }
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Email78

    Public ReadOnly Property Value As String

    Public ReadOnly Property Length As Integer
        Get
            Return Value.Length
        End Get
    End Property

    Public Sub New(value1 As String)
        Me.Value = value1
    End Sub

    Sub New
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Email78
        Return DirectCast(Me.MemberwiseClone, Email78)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Email78 = TryCast(anotherObject, Email78)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Email78) As Boolean
        If Not Object.Equals(Me.Value, anotherRecord.Value) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Value)
    End Function

    Public Overrides Function ToString() As String
        Return $""Email78 {{ Value = {Me.Value} }}""
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPositionalPatternOrSwitchExpressionFlagged()
            TestConversionCSharpToVisualBasic("public class SwitchTuple23
{
    public int Rps(string x, string y) => (x, y) switch
    {
        (""r"", ""s"") or (""s"", ""p"") or (""p"", ""r"") => 1,
        var (p, q) when p == q => 0,
        _ => -1
    };
}",
"Public Class SwitchTuple23

    Public Function Rps(x As String, y As String) As Integer
        ' TODO: Visual Basic does not support positional patterns combined with or/and, or var (a, b), in a switch expression.
        ' Original statement:
        ' => (x, y) switch
        '     {
        '         (""r"", ""s"") or (""s"", ""p"") or (""p"", ""r"") => 1,
        '         var (p, q) when p == q => 0,
        '         _ => -1
        '     }
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIndexAndRangeVariables()
            TestConversionCSharpToVisualBasic("using System;
public class IndexRange22
{
    public void M(string text)
    {
        int[] a = { 1, 2, 3 };
        Index i = ^2;
        Range r = 1..3;
        var s = text[r];
        var t = a[i];
        var u = text[i];
    }
}",
"Public Class IndexRange22

    Public Sub M(text As String)
        Dim a As Integer() = {1, 2, 3}
        Dim i As New Index(2, True)
        Dim r As New Range(1, 3)
        Dim s = text.Substring(r.Start.GetOffset(text.Length), r.End.GetOffset(text.Length) - r.Start.GetOffset(text.Length))
        Dim t = a(i.GetOffset(a.Length))
        Dim u = text(i.GetOffset(text.Length))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordPositionalDeconstruction()
            TestConversionCSharpToVisualBasic("public record PersonRec(string First, string Last);
public class RecUse1
{
    public string M(PersonRec q)
    {
        var (f, l) = q;
        return f + l;
    }
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class PersonRec

    Public Property First As String

    Public Property Last As String

    Sub New(First As String, Last As String)
        Me.First = First
        Me.Last = Last
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As PersonRec
        Return DirectCast(Me.MemberwiseClone, PersonRec)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As PersonRec = TryCast(anotherObject, PersonRec)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As PersonRec) As Boolean
        If Not Object.Equals(Me.First, anotherRecord.First) Then Return False
        If Not Object.Equals(Me.Last, anotherRecord.Last) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.First, Me.Last)
    End Function

    Public Overrides Function ToString() As String
        Return $""PersonRec {{ First = {Me.First}, Last = {Me.Last} }}""
    End Function
End Class

Public Class RecUse1

    Public Function M(q As PersonRec) As String

        Dim TempVar As PersonRec = q
        Dim f = TempVar.First
        Dim l = TempVar.Last
        Return f & l
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNestedTupleDeconstruction()
            TestConversionCSharpToVisualBasic("using System;
public class TupleEq96
{
    public void N() { var (a, (b, c)) = (1, (2, 3)); Console.WriteLine(a + b + c); }
}",
"Public Class TupleEq96

    Public Sub N()

        Dim TupleTempVar = (1, (2, 3))
        Dim a = TupleTempVar.item1
        Dim TupleTempVar_b_c = TupleTempVar.item2
        Dim b = TupleTempVar_b_c.item1
        Dim c = TupleTempVar_b_c.item2
        Console.WriteLine(a + b + c)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevelLocalFunctions()
            TestConversionCSharpToVisualBasic("using System;

var names = new[] { ""b"", ""a"" };
Array.Sort(names);
Console.WriteLine(Twice(names.Length));
void Say(string s) { Console.WriteLine(s); }
int Twice(int x) => x * 2;",
"Module Program

    Sub Main(args As String())

        Dim names = {""b"", ""a""}
        Array.Sort(names)
        Console.WriteLine(Twice(names.Length))
    End Sub
    Sub Say(s As String)
        Console.WriteLine(s)
    End Sub
    Function Twice(x As Integer) As Integer
        Return x * 2
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTargetTypedNewCollectionInitializer()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class LambdaRet12
{
    public void M()
    {
        var g = List<int> () => new() { 1 };
        List<string> l = new() { ""a"", ""b"" };
        Console.WriteLine(g().Count + l.Count);
    }
}",
"Imports System.Collections.Generic

Public Class LambdaRet12

    Public Sub M()
        Dim g As Func(Of Collections.Generic.List(Of Integer)) = Function() New Collections.Generic.List(Of Integer)() From {1}
        Dim l As New List(Of String)() From {""a"", ""b""}
        Console.WriteLine(g().Count + l.Count)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbMemberAccessMethodGroup()
            TestConversionCSharpToVisualBasic("using System;
public class MethodGroup13
{
    public void M()
    {
        var g = Console.ReadLine;
        var text = g();
        int n = Math.Abs(-1);
    }
}",
"Public Class MethodGroup13

    Public Sub M()
        Dim g As Func(Of String) = AddressOf Console.ReadLine
        Dim text = g()
        Dim n = Math.Abs(-1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAsyncValueTask()
            TestConversionCSharpToVisualBasic("using System.Threading.Tasks;
public class VT80
{
    public async ValueTask<int> A() { await Task.Delay(1); return 1; }
    public async ValueTask B() { await Task.Delay(1); }
    public ValueTask<int> C() => new(2);
}",
"Imports System.Threading.Tasks

Public Class VT80

    ' TODO: Visual Basic can't make a ValueTask method Async, the return type was changed to Task.
    Public Async Function A() As Task(Of Integer)
        Await Task.Delay(1)
        Return 1
    End Function

    ' TODO: Visual Basic can't make a ValueTask method Async, the return type was changed to Task.
    Public Async Function B() As Task
        Await Task.Delay(1)
    End Function

    Public Function C() As ValueTask(Of Integer)
        Return New Threading.Tasks.ValueTask(Of Integer)(2)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIteratorLocalFunctionInPlainMethod()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class LocalFn29
{
    public IEnumerable<int> Gen(int n)
    {
        if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
        return Impl();
        IEnumerable<int> Impl() { for (int i = 0; i < n; i++) yield return i; }
    }
}",
"Imports System.Collections.Generic

Public Class LocalFn29

    Public Function Gen(n As Integer) As IEnumerable(Of Integer)
        ' TODO Check: Local function was replaced with Lambda
        Dim Impl As Func(Of IEnumerable(Of Integer)) = Iterator Function() As IEnumerable(Of Integer)
                                                           For i As Integer = 0 To n - 1
                                                               Yield i
                                                           Next
                                                       End Function
        If n < 0 Then
            Throw New ArgumentOutOfRangeException(NameOf(n))
        End If

        Return Impl()
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRecordSealedToStringNotOverridden()
            TestConversionCSharpToVisualBasic("public record Base77(int Id)
{
    public sealed override string ToString() => $""#{Id}"";
}
public sealed record Child77(int Id, string Tag) : Base77(Id);",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Base77

    Public NotOverridable Overrides Function ToString() As String
        Return $""#{Id}""
    End Function

    Public Property Id As Integer

    Sub New(Id As Integer)
        Me.Id = Id
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Base77
        Return DirectCast(Me.MemberwiseClone, Base77)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Base77 = TryCast(anotherObject, Base77)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Base77) As Boolean
        If Not Object.Equals(Me.Id, anotherRecord.Id) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Id)
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public NotInheritable Class Child77
    Inherits Base77

    Public Property Tag As String

    Sub New(Id As Integer, Tag As String)
        MyBase.New(Id:=Id)
        Me.Tag = Tag
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Child77 = TryCast(anotherObject, Child77)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Child77) As Boolean
        If Not Object.Equals(Me.Id, anotherRecord.Id) Then Return False
        If Not Object.Equals(Me.Tag, anotherRecord.Tag) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.Id, Me.Tag)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbInitAccessorAssignsReadonlyField()
            TestConversionCSharpToVisualBasic("public class InitOnly4
{
    private readonly int _v;
    public int V { get => _v; init => _v = value; }
}",
"Public Class InitOnly4

    Private _v As Integer

    Public Property V As Integer
        Get
            Return _v
        End Get

        Set(value As Integer)
            _v = value
        End Set
    End Property
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStructPropertyInitializer()
            TestConversionCSharpToVisualBasic("public struct S75
{
    public int X { get; set; } = 5;
    public static int Count { get; set; } = 1;
}",
"Public Structure S75

    ' TODO: Visual Basic does not allow initializers on structure properties, set the value in a constructor
    Public Property X As Integer
    Public Shared Property Count As Integer = 1

End Structure")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpressionBareTypePatterns()
            TestConversionCSharpToVisualBasic("using System;
public class TypePat19
{
    public string M(object o) => o switch
    {
        int => ""int"",
        Action => ""action"",
        null => ""null"",
        _ => ""other""
    };
}",
"Public Class TypePat19

    Public Function M(o As Object) As String
        Dim tempVar As String
        Select Case True
            Case TypeOf o Is Integer
                tempVar = ""int""
            Case TypeOf o Is Action
                tempVar = ""action""
            Case o Is Nothing
                tempVar = ""null""
            Case Else
                tempVar = ""other""
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUsingAliasOfTupleAndArray()
            TestConversionCSharpToVisualBasic("using Point = (int X, int Y);
using Numbers = int[];
public class AliasAny16
{
    public Point Origin() => (0, 0);
    public Numbers Items() => new[] { 1 };
}",
"' TODO: Visual Basic does not support using alias of a tuple, array, pointer or nullable type.
' Original statement:
' using Point = (int X, int Y);
' TODO: Visual Basic does not support using alias of a tuple, array, pointer or nullable type.
' Original statement:
' using Numbers = int[];
Public Class AliasAny16

    Public Function Origin() As (X As Integer, Y As Integer)
        Return (0, 0)
    End Function

    Public Function Items() As Integer()
        Return {1}
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevelAsyncExitCode()
            TestConversionCSharpToVisualBasic("using System;

Console.WriteLine(args.Length);
await System.Threading.Tasks.Task.Delay(1);
return 0;",
"Module Program

    Function Main(args As String()) As Integer
        Return MainAsync(args).GetAwaiter().GetResult()
    End Function

    Async Function MainAsync(args As String()) As System.Threading.Tasks.Task(Of Integer)

        Console.WriteLine(args.Length)
        Await Threading.Tasks.Task.Delay(1)
        Return 0
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevelExitCode()
            TestConversionCSharpToVisualBasic("using System;

if (args.Length > 0) return 1;
Console.WriteLine(""none"");
return 0;",
"Module Program

    Function Main(args As String()) As Integer

        If args.Length > 0 Then
            Return 1
        End If

        Console.WriteLine(""none"")
        Return 0
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAsyncLambdaReturningTask()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;
public class AsyncLambda97
{
    public void M()
    {
        Func<Task> f = async () => await Task.Delay(1);
        Func<int, Task<int>> g = async x => await Task.FromResult(x);
        Action a = async () => await Task.Yield();
    }
}",
"Imports System.Threading.Tasks

Public Class AsyncLambda97

    Public Sub M()
        Dim f As Func(Of Task) = Async Function()
                                     Await Task.Delay(1)
                                 End Function
        Dim g As Func(Of Integer, Task(Of Integer)) = Async Function(x) Await Task.FromResult(x)
        Dim a As Action = Async Sub() Await Task.Yield()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbParamsListCollection()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class ParamsList
{
    public static int Count(params List<int> xs) { return xs.Count; }
    public int M() { return Count(1, 2); }
}",
"Imports System.Collections.Generic

Public Class ParamsList

    Public Shared Function Count(ParamArray xsItems As Integer()) As Integer
        Dim xs As New Collections.Generic.List(Of Integer)(xsItems)
        Return xs.Count
    End Function

    Public Function M() As Integer
        Return Count(1, 2)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbRefPropertyIsAssignable()
            TestConversionCSharpToVisualBasic("public class Holder
{
    private int _first;
    public ref int First => ref _first;
}
public class Use
{
    public void N(Holder w) { w.First = 2; }
}",
"Public Class Holder

    Private _first As Integer

    Public Property First As Integer
        Get
            Return _first
        End Get

        Set(value As Integer)
            _first = value
        End Set
    End Property
End Class

Public Class Use

    Public Sub N(w As Holder)
        w.First = 2
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbEscapedBackslashStringArray()
            TestConversionCSharpToVisualBasic("string[] x = new[] {
""{\\rtf1\\ansi\\ansicpg\\lang1024\\noproof65001\\uc1 \\deff0{\\fonttbl{\\f0\\fnil\\fcharset0\\fprq1 Consolas;}}"",
""\\fs24 "",
""\\cf0 {0}"",
""\\"",
""\\\\"",
""\\{"",
""\\}"",
""{\\b "",
""\\cf{0} {1}{2}{3}{4}{5}"",
""\\cf0 {0}"",""\\}"",
""\\par "",
""{\\colortbl;\r\n"",
""\\red{0}\\green{1}\\blue{2};""
};",
"Module Program

    Sub Main(args As String())
        Dim x As String() = { _
            ""{\rtf1\ansi\ansicpg\lang1024\noproof65001\uc1 \deff0{\fonttbl{\f0\fnil\fcharset0\fprq1 Consolas;}}"",
            ""\fs24 "",
            ""\cf0 {0}"",
            ""\"",
            ""\\"",
            ""\{"",
            ""\}"",
            ""{\b "",
            ""\cf{0} {1}{2}{3}{4}{5}"",
            ""\cf0 {0}"", ""\}"",
            ""\par "",
            ""{\colortbl;"" & vbCrLf,
            ""\red{0}\green{1}\blue{2};""}
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTopLevelVariablesStayInMain()
            TestConversionCSharpToVisualBasic("// 6 element indexed from 0 to 5
var arr = new[] { 0, 1, 2, 3, 4, 5 };
Assert.IsTrue(arr.ElementAt(^2) == 4); // Take the second element from the end",
"Module Program

    Sub Main(args As String())
        ' 6 element indexed from 0 to 5
        Dim arr = {0, 1, 2, 3, 4, 5}
        Assert.IsTrue(arr.ElementAt(arr.Length - 2) = 4) ' Take the second element from the end
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSnippetOfTopLevelStatementsHasNoModule()
            TestConversionCSharpToVisualBasic("// 6 element indexed from 0 to 5
var arr = new[] { 0, 1, 2, 3, 4, 5 };
Assert.IsTrue(arr.ElementAt(^2) == 4); // Take the second element from the end
Console.WriteLine(1);
Console.WriteLine(2);",
"' 6 element indexed from 0 to 5
Dim arr = {0, 1, 2, 3, 4, 5}
Assert.IsTrue(arr.ElementAt(arr.Length - 2) = 4) ' Take the second element from the end
Console.WriteLine(1)
Console.WriteLine(2)", wrapTopLevelStatements:=False)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCustomEventAccessors()
            TestConversionCSharpToVisualBasic("using System;

public delegate void SmallBasicCallback();

public static class Controls
{
    private static SmallBasicCallback _buttonClicked;

    public static event SmallBasicCallback ButtonClicked
    {
        add
        {
            _buttonClicked = null;
            _buttonClicked += value;
        }
        remove
        {
            _buttonClicked -= value;
        }
    }

    public static void Click()
    {
        _buttonClicked?.Invoke();
        if (_buttonClicked != null) _buttonClicked();
    }
}

public class Widget
{
    private EventHandler _changed;
    public event EventHandler Changed
    {
        add { _changed += value; }
        remove { _changed -= value; }
    }
    protected void OnChanged() { _changed?.Invoke(this, EventArgs.Empty); }
}",
"Public Delegate Sub SmallBasicCallback()

Public Module Controls

    Private _buttonClicked As SmallBasicCallback

    Public Custom Event ButtonClicked As SmallBasicCallback
        AddHandler(value As SmallBasicCallback)
            _buttonClicked = Nothing
            _buttonClicked = CType([Delegate].Combine(_buttonClicked, value), SmallBasicCallback)
        End AddHandler

        RemoveHandler(value As SmallBasicCallback)
            _buttonClicked = CType([Delegate].Remove(_buttonClicked, value), SmallBasicCallback)
        End RemoveHandler

        RaiseEvent()
            _buttonClicked?.Invoke()
        End RaiseEvent
    End Event

    Public Sub Click()
        _buttonClicked?.Invoke()
        If _buttonClicked IsNot Nothing Then
            _buttonClicked()
        End If
    End Sub

End Module

Public Class Widget

    Private _changed As EventHandler

    Public Custom Event Changed As EventHandler
        AddHandler(value As EventHandler)
            _changed = CType([Delegate].Combine(_changed, value), EventHandler)
        End AddHandler

        RemoveHandler(value As EventHandler)
            _changed = CType([Delegate].Remove(_changed, value), EventHandler)
        End RemoveHandler

        RaiseEvent(sender As Object, e As EventArgs)
            _changed?.Invoke(sender, e)
        End RaiseEvent
    End Event

    Protected Sub OnChanged()
        _changed?.Invoke(Me, EventArgs.Empty)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOptionCompareTextStringEquality()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    bool M(string a, string b, int i)
    {
        if (a == b) return true;
        if (a != ""x"") return false;
        return a == null || i == 1;
    }
}",
"Class C

    Private Function M(a As String, b As String, i As Integer) As Boolean
        If String.Equals(a, b, StringComparison.Ordinal) Then
            Return True
        End If

        If Not String.Equals(a, ""x"", StringComparison.Ordinal) Then
            Return False
        End If

        Return a Is Nothing OrElse i = 1
    End Function
End Class", compareText:=True)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOptionCompareTextStringSwitch()
            TestConversionCSharpToVisualBasic("class C
{
    int M(string s)
    {
        switch (s)
        {
            case ""a"":
            case ""b"":
                return 1;
            case ""c"":
                return 2;
            case null:
                return 3;
            default:
                return 0;
        }
    }
}",
"Class C

    Private Function M(s As String) As Integer
        Select Case True
            Case String.Equals(s, ""a"", StringComparison.Ordinal), String.Equals(s, ""b"", StringComparison.Ordinal)
                Return 1
            Case String.Equals(s, ""c"", StringComparison.Ordinal)
                Return 2
            Case s Is Nothing
                Return 3
            Case Else
                Return 0
        End Select
    End Function
End Class", compareText:=True)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOptionCompareTextStringPatterns()
            TestConversionCSharpToVisualBasic("class C
{
    int M(string s)
    {
        if (s is ""a"") return 1;
        if (s is ""b"" or ""c"") return 2;
        return s switch { ""d"" => 3, ""e"" => 4, _ => 0 };
    }
}",
"Class C

    Private Function M(s As String) As Integer
        If String.Equals(s, ""a"", StringComparison.Ordinal) Then
            Return 1
        End If

        If String.Equals(s, ""b"", StringComparison.Ordinal) OrElse String.Equals(s, ""c"", StringComparison.Ordinal) Then
            Return 2
        End If

        Dim tempVar As Integer
        Select True
            Case String.Equals(s, ""d"", StringComparison.Ordinal)
                tempVar = 3
            Case String.Equals(s, ""e"", StringComparison.Ordinal)
                tempVar = 4
            Case Else
                tempVar = 0
        End Select

        Return tempVar
    End Function
End Class", compareText:=True)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStringConstantPatternComparesValue()
            TestConversionCSharpToVisualBasic("class C
{
    int M(string s)
    {
        if (s is ""a"") return 1;
        if (s is ""b"" or ""c"") return 2;
        return s switch { ""d"" => 3, ""e"" => 4, _ => 0 };
    }
}",
"Class C

    Private Function M(s As String) As Integer
        If s = ""a"" Then
            Return 1
        End If

        If s = ""b"" OrElse s = ""c"" Then
            Return 2
        End If

        Dim tempVar As Integer
        Select s
            Case = ""d""
                tempVar = 3
            Case = ""e""
                tempVar = 4
            Case Else
                tempVar = 0
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbObjectSubjectConstantPatterns()
            TestConversionCSharpToVisualBasic("class C
{
    int M(object o, string s)
    {
        if (o is 5) return 1;
        if (o is not ""x"") return 2;
        switch (o)
        {
            case 1: return 3;
            case ""a"": return 4;
            default: return 0;
        }
    }
    int N(object o) => o switch { 1 => 1, ""z"" => 2, _ => 0 };
}",
"Class C

    Private Function M(o As Object, s As String) As Integer
        If Object.Equals(o, 5) Then
            Return 1
        End If

        If Not (Object.Equals(o, ""x"")) Then
            Return 2
        End If

        Select Case True
            Case Object.Equals(o, 1)
                Return 3
            Case Object.Equals(o, ""a"")
                Return 4
            Case Else
                Return 0
        End Select
    End Function

    Private Function N(o As Object) As Integer
        Dim tempVar As Integer
        Select True
            Case Object.Equals(o, 1)
                tempVar = 1
            Case Object.Equals(o, ""z"")
                tempVar = 2
            Case Else
                tempVar = 0
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStrictGaps()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
class C
{
    int M(int? v) { return v ?? throw new InvalidOperationException(); }
    void N(Func<object> o, Func<string> g, object x)
    {
        Console.WriteLine(""a"" + o() + g() + x);
        string s = ""v="" + x;
    }
    void P()
    {
        nint a = 5;
        nuint b = 7;
        long l = a;
    }
    bool Q(int bar) { return bar == default; }
    void R(Dictionary<int, int> d)
    {
        foreach (var (_, v) in d) Console.WriteLine(v);
    }
}",
"Imports System.Collections.Generic

Class C

    Private Function M(v As Integer?) As Integer
        If v Is Nothing Then Throw New InvalidOperationException
        Return v.Value
    End Function

    Private Sub N(o As Func(Of Object), g As Func(Of String), x As Object)
        Console.WriteLine(""a"" & Convert.ToString(o()) & g() & Convert.ToString(x))
        Dim s = ""v="" & Convert.ToString(x)
    End Sub

    Private Sub P()
        Dim a As IntPtr = CType(5, IntPtr)
        Dim b As UIntPtr = CType(7, UIntPtr)
        Dim l As Long = CType(a, Int64)
    End Sub

    Private Function Q(bar As Integer) As Boolean
        Return bar = CType(Nothing, Integer)
    End Function

    Private Sub R(d As Dictionary(Of Integer, Integer))
        For Each tempTuple In d
            Dim discard As Integer
            Dim v As Integer
            Call tempTuple.Deconstruct(discard, v)
            Console.WriteLine(v)
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIncrementDecrementAsArgument()
            TestConversionCSharpToVisualBasic("class C
{
    int i = 0;
    void DoSomethingWithI(int x) { }
    void M()
    {
        i++;
        ++i;
        i--;
        --i;
        DoSomethingWithI(i++);
        DoSomethingWithI(++i);
        DoSomethingWithI(i--);
        DoSomethingWithI(--i);
        int j = i++;
        int k = --i;
    }
    int N(int n) { int local = 0; DoSomethingWithI(local++); return local++ + n; }
}",
"Class C

    Private i As Integer = 0

    Private Sub DoSomethingWithI(x As Integer)
    End Sub

    Private Sub M()
        i += 1
        i += 1
        i -= 1
        i -= 1
        Dim tempVar = i
        i += 1
        DoSomethingWithI(tempVar)
        i += 1
        DoSomethingWithI(i)
        Dim tempVar1 = i
        i -= 1
        DoSomethingWithI(tempVar1)
        i -= 1
        DoSomethingWithI(i)
        Dim tempVar2 = i
        i += 1
        Dim j As Integer = tempVar2
        i -= 1
        Dim k = i
    End Sub

    Private Function N(n1 As Integer) As Integer
        Dim local = 0
        Dim tempVar3 = local
        local += 1
        DoSomethingWithI(tempVar3)
        Dim tempVar4 = local
        local += 1
        Return tempVar4 + n1
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbIncrementKeepsInterlockedWhenOrderMatters()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    int i;
    void F(int a, int b) { }
    int G() => i;
    void M(bool c)
    {
        while (i++ < 3) { }
        F(i, i++);
        F(G(), i++);
        int x = c ? i++ : 0;
        Func<int> f = () => i++;
        if (c && i++ > 1) { }
    }
}",
"Class C

    Private i As Integer

    Private Sub F(a As Integer, b As Integer)
    End Sub

    Private Function G() As Integer
        Return i
    End Function

    Private Sub M(c1 As Boolean)
        While Math.Min(Threading.Interlocked.Increment(i), i - 1) < 3
        End While

        F(i, Math.Min(Threading.Interlocked.Increment(i), i - 1))
        F(G(), Math.Min(Threading.Interlocked.Increment(i), i - 1))
        Dim x As Integer = If(c1, Math.Min(Threading.Interlocked.Increment(i), i - 1), 0)
        Dim f1 As Func(Of Integer) = Function() Math.Min(Threading.Interlocked.Increment(i), i - 1)
        If c1 AndAlso Math.Min(Threading.Interlocked.Increment(i), i - 1) > 1 Then
        End If
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOptionInferOmitsObviousTypes()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
class C
{
    int F() => 1;
    void M(byte b)
    {
        int i = 0;
        string s = ""a"";
        var v = F();
        long l = 5;
        int? n = 5;
        object o = 5;
        IEnumerable<int> e = new List<int>();
        List<int> list = new List<int>();
        int sum = i + F();
        int small = b + b;
        double d = 1.5;
        int k = i > 0 ? 1 : 2;
    }
}",
"Imports System.Collections.Generic

Class C

    Private Function F() As Integer
        Return 1
    End Function

    Private Sub M(b As Byte)
        Dim i = 0
        Dim s = ""a""
        Dim v = F()
        Dim l As Long = 5
        Dim n As Integer? = 5
        Dim o As Object = 5
        Dim e As IEnumerable(Of Integer) = New List(Of Integer)
        Dim list1 As New List(Of Integer)
        Dim sum = i + F()
        Dim small As Integer = b + b
        Dim d = 1.5
        Dim k As Integer = If(i > 0, 1, 2)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSnippetInfersTypesAndHoistsIncrement()
            TestConversionCSharpToVisualBasic("int i = 0;
void DoSomethingWithI(int x) { }
DoSomethingWithI(i++);
long l = 5;",
"Dim i = 0
Dim tempVar = i
i += 1
DoSomethingWithI(tempVar)
Dim l As Long = 5

Sub DoSomethingWithI(x As Integer)
End Sub", wrapTopLevelStatements:=False)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbForEachTupleOfTypesInfers()
            TestConversionCSharpToVisualBasic("var integers = Enumerable.Range(0, 4);
var squares = integers.Select(i => i * i);
var zip = integers.Zip(squares, squares).ToArray();
foreach ((int i, int square, int cube) in zip)
{
    Assert.IsTrue($""{i} {square} {cube}"" == $""{i} {i * i} {i * i * i}"");
}",
"Dim integers = Enumerable.Range(0, 4)
Dim squares = integers.[Select](Function(i) i * i)
Dim zip1 = integers.Zip(squares, squares).ToArray()
For Each tempTuple As (i As Integer, square As Integer, cube As Integer) In zip1
    Dim i = tempTuple.i, square = tempTuple.square, cube = tempTuple.cube
    Assert.IsTrue($""{i} {square} {cube}"" = $""{i} {i * i} {i * i * i}"")
Next", wrapTopLevelStatements:=False)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSnippetBlocksAreIndented()
            TestConversionCSharpToVisualBasic("int i = 0;
void F(int x) { Console.WriteLine(x); }
void G(int x) { }
if (i > 0)
{
    i = 2;
}
F(i);",
"Dim i = 0
If i > 0 Then
    i = 2
End If

F(i)

Sub F(x As Integer)
    Console.WriteLine(x)
End Sub

Sub G(x As Integer)
End Sub", wrapTopLevelStatements:=False)
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbEmptySwitch()
            TestConversionCSharpToVisualBasic("class C
{
    void M(int n)
    {
        switch (n) { }
        switch (n) { default: break; }
    }
}",
"Class C

    Private Sub M(n As Integer)
        Select Case n
        End Select

        Select Case n
            Case Else
        End Select
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbExpressionBodiedRaiseEvent()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    public event EventHandler Click;
    public event Action<int> Changed;
    void OnClick() => Click?.Invoke(this, EventArgs.Empty);
    protected virtual void OnChanged(int v) => Changed?.Invoke(v);
}",
"Class C

    Public Event Click As EventHandler

    Public Event Changed As Action(Of Integer)

    Private Sub OnClick()
        RaiseEvent Click(Me, EventArgs.Empty)
    End Sub

    Protected Overridable Sub OnChanged(v As Integer)
        RaiseEvent Changed(v)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCharIncrement()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    void M()
    {
        for (char c = 'a'; c <= 'e'; c++) { Console.Write(c); }
        char d = 'z';
        d--;
        d++;
        ++d;
        var s = ""text"";
        char e = s[0];
        e++;
    }
}",
"Class C

    Private Sub M()
        Dim c1 As Char = ""a""c
        While c1 <= ""e""c
            Console.Write(c1)
            c1 = ChrW(AscW(c1) + 1)
        End While

        Dim d = ""z""c
        d = ChrW(AscW(d) - 1)
        d = ChrW(AscW(d) + 1)
        d = ChrW(AscW(d) + 1)
        Dim s = ""text""
        Dim e = s(0)
        e = ChrW(AscW(e) + 1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUsingAliasNamedLikeKeyword()
            TestConversionCSharpToVisualBasic("using System;
using Alias = System.Collections.Generic.List<int>;
using Module = System.Text.StringBuilder;
class S
{
    static Alias list = new Alias { 1, 2, 3 };
    Module sb = new Module();
}",
"Imports [Alias] = System.Collections.Generic.List(Of Integer)
Imports [Module] = System.Text.StringBuilder

Class S

    Shared list As New [Alias] From {1, 2, 3}

    Private sb As New [Module]
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCharToNumberConversions()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    int field = 'a';
    static int Code(char c) => c;
    static int Code2(char c) { return c; }
    static long Wide(char c) => c;
    static void Take(int i) { }
    static void M(char c, string s)
    {
        int a = c;
        long b = c;
        double d = c;
        int e;
        e = c;
        Take(c);
        Take(s[0]);
        int f = s[1];
        int[] arr = { 'a', c };
        var g = (int)c;
        int h = 'z';
        int k = c + 1;
        char back = (char)e;
        bool cmp = c < 100;
        bool cmp2 = c == 65;
        int sum = 0; sum += c;
        switch (c) { case 'a': break; }
    }
}",
"Class C

    Private field As Integer = AscW(""a""c)

    Private Shared Function Code(c1 As Char) As Integer
        Return AscW(c1)
    End Function

    Private Shared Function Code2(c1 As Char) As Integer
        Return AscW(c1)
    End Function

    Private Shared Function Wide(c1 As Char) As Long
        Return AscW(c1)
    End Function

    Private Shared Sub Take(i As Integer)
    End Sub

    Private Shared Sub M(c1 As Char, s As String)
        Dim a As Integer = AscW(c1)
        Dim b As Long = AscW(c1)
        Dim d As Double = AscW(c1)
        Dim e As Integer
        e = AscW(c1)
        Take(AscW(c1))
        Take(AscW(s(0)))
        Dim f As Integer = AscW(s(1))
        Dim arr As Integer() = {AscW(""a""c), AscW(c1)}
        Dim g = AscW(c1)
        Dim h As Integer = AscW(""z""c)
        Dim k As Integer = AscW(c1) + 1
        Dim back = ChrW(e)
        Dim cmp As Boolean = AscW(c1) < 100
        Dim cmp2 As Boolean = AscW(c1) = 65
        Dim sum = 0
        sum += AscW(c1)
        Select Case c1
            Case ""a""c
        End Select
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOneLineSwitchHasNoEmptyComment()
            TestConversionCSharpToVisualBasic("class C
{
    void M(char c, int n)
    {
        switch (c) { case 'a': break; }
        switch (n) { case 1: break; }
        switch (c)
        {
            case 'b':
                break;
        }
    }
}",
"Class C

    Private Sub M(c1 As Char, n As Integer)
        Select Case c1
            Case ""a""c
        End Select

        Select Case n
            Case 1
        End Select

        Select Case c1
            Case ""b""c
        End Select
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNullableTypeTests()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    static void M(object o, int? a)
    {
        var p2 = o as int?;
        var p3 = o as DateTime?;
        if (a is int v) { Console.WriteLine(v); }
        if (a is int) { }
        if (a is null) { }
        if (a is not null) { }
        if (!(a is int w)) { return; }
        if (o is int? ni) { }
        bool b = a is int;
    }
}",
"Class C

    Private Shared Sub M(o As Object, a As Integer?)
        Dim p2 As Integer? = If(TypeOf o Is Integer, DirectCast(o, Integer?), Nothing)
        Dim p3 As System.DateTime? = If(TypeOf o Is DateTime, DirectCast(o, DateTime?), Nothing)
        Dim v As Integer = If(a.HasValue, a.Value, Nothing)
        If a.HasValue Then
            Console.WriteLine(v)
        End If

        If a.HasValue Then
        End If

        If a Is Nothing Then
        End If

        If a IsNot Nothing Then
        End If

        Dim w As Integer = If(a.HasValue, a.Value, Nothing)
        If Not (a.HasValue) Then
            Return
        End If

        Dim ni As Integer? = If(TypeOf o Is Integer, DirectCast(o, Integer?), Nothing)
        If TypeOf o Is Integer Then
        End If

        Dim b = a.HasValue
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbHoistedForVariablesDoNotClash()
            TestConversionCSharpToVisualBasic("class C
{
    void M(int[] a)
    {
        for (int i = 0; i < 3; i++) { }
        for (int i = 0, n = a.Length; i < n; ++i) { }
        foreach (var n in a) { }
        for (int i = 0, j = 5; i < j; i++, j--) { }
        int k;
        for (k = 0; k < 2; k++) { }
        for (int x = 0; x < 2; x++) { }
        int x2 = 1;
    }
}",
"Class C

    Private Sub M(a As Integer())
        For i As Integer = 0 To 3 - 1
        Next

        Dim i1 As Integer = 0, n1 As Integer = a.Length
        While i1 < n1
            i1 += 1
        End While

        For Each n In a
        Next

        Dim i2 As Integer = 0, j As Integer = 5
        While i2 < j
            i2 += 1
            j -= 1
        End While

        Dim k As Integer
        For k = 0 To 2 - 1
        Next

        For x As Integer = 0 To 2 - 1
        Next

        Dim x2 = 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTypeTestOfValueSubject()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    static string A(int n) { switch (n) { case 1: return ""one""; case int m when m > 100: return ""big""; default: return ""many""; } }
    static bool D(int n) => n is int;
    static bool E(int n, out int r) { if (n is int k) { r = k; return true; } r = 0; return false; }
    static bool F(DateTime d) => d is IComparable;
    static bool G(int n) => n is long;
}",
"Imports System.Runtime.InteropServices

Class C

    Private Shared Function A(n As Integer) As String
        Select Case True
            Case n = 1
                Return ""one""
            Case True AndAlso (DirectCast(n, Integer)) > 100
                Dim m As Integer = CType(n, Integer)
                Return ""big""
            Case Else
                Return ""many""
        End Select
    End Function

    Private Shared Function D(n As Integer) As Boolean
        Return True
    End Function

    Private Shared Function E(n As Integer, <Out> ByRef r As Integer) As Boolean
        Dim k As Integer = If(TypeOf n Is Integer, DirectCast(n, Integer), Nothing)
        If True Then
            r = k
            Return True
        End If

        r = 0
        Return False
    End Function

    Private Shared Function F(d1 As DateTime) As Boolean
        Return True
    End Function

    Private Shared Function G(n As Integer) As Boolean
        Return True
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbVolatileFieldHasNoAttribute()
            TestConversionCSharpToVisualBasic("class C
{
    private volatile int flag;
    // keep
    public static volatile bool Done;
    void M() { flag = 1; }
}",
"Class C

    ' TODO TASK: VB has no equivalent to the C# volatile modifier, use System.Threading.Volatile.Read and Write to access this field.
    Private flag As Integer

    ' TODO TASK: VB has no equivalent to the C# volatile modifier, use System.Threading.Volatile.Read and Write to access this field.
    ' keep
    Public Shared Done As Boolean

    Private Sub M()
        flag = 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDiscardNextToDoubleUnderscore()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    void M()
    {
        Action<int, int> two = (_, __) => { };
        Func<int, int, int> f = (_, __) => 1;
    }
}",
"Class C

    Private Sub M()
        Dim two As Action(Of Integer, Integer) = Sub(___1, __)
                                                 End Sub
        Dim f As Func(Of Integer, Integer, Integer) = Function(___1, __) 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbConditionalAccessAfterValueType()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    int? M(DateTime? dt, string s)
    {
        var t = dt?.AddDays(1)?.Month;
        var u = s?.Trim()?.Length;
        var v = s?.Length.ToString()?.Length;
        return t;
    }
}",
"Class C

    Private Function M(dt As DateTime?, s As String) As Integer?
        Dim t = dt?.AddDays(1).Month
        Dim u As Integer? = s?.Trim()?.Length
        Dim v As Integer? = s?.Length.ToString()?.Length
        Return t
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbKeywordNamedVariableMemberAccess()
            TestConversionCSharpToVisualBasic("class C
{
    int M(int String)
    {
        var @string = ""s"";
        return @string.Length + String;
    }
}",
"Class C

    Private Function M([String] As Integer) As Integer
        Dim string1 = ""s""
        Return string1.Length + [String]
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDynamicVariableIsObject()
            TestConversionCSharpToVisualBasic("class Dy
{
    void M()
    {
        dynamic d = 1;
        var e = d + 1;
        var f = d.Foo();
    }
}",
"Class Dy

    Private Sub M()
        Dim d As Object = 1
        Dim e As Object = d + 1
        Dim f As Object = d.Foo()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbQueryKeepsParenthesesForMemberAccess()
            TestConversionCSharpToVisualBasic("using System.Linq;
class Q
{
    int M(int[] nums)
    {
        var f = (from n in nums select n).Sum();
        return (from n in nums where n > 1 select n).Count() + (from n in nums select n).ToArray()[0];
    }
}",
"Imports System.Linq

Class Q

    Private Function M(nums As Integer()) As Integer
        Dim f = (From n In nums Select n).Sum()
        Return (From n In nums Where n > 1 Select n).Count() + (From n In nums Select n).ToArray()(0)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbQueryOrderingDescending()
            TestConversionCSharpToVisualBasic("using System.Linq;
class Q
{
    void M(int[] nums)
    {
        var g = from n in nums orderby n, n descending select n;
        var h = from n in nums orderby n descending, n ascending select n;
    }
}",
"Imports System.Linq

Class Q

    Private Sub M(nums As Integer())
        Dim g = From n In nums Order By n, n Descending Select n
        Dim h = From n In nums Order By n Descending, n Select n
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbAnonymousKeyMember()
            TestConversionCSharpToVisualBasic("using System.Linq;
class Q
{
    void M(int[] nums)
    {
        var b = from n in nums group n by n % 2 into g select new { g.Key, Count = g.Count() };
        var i = nums.GroupBy(p => p).Select(g => new { g.Key, Names = g.Select(p => p) });
    }
}",
"Imports System.Linq

Class Q

    Private Sub M(nums As Integer())
        Dim b = From n In nums Group n By Key = n Mod 2 Into g = Group Select New With {Key .Key = Key, Key .Count = g.Count()}
        Dim i = nums.GroupBy(Function(p) p).[Select](Function(g) New With {g.Key, Key .Names = g.[Select](Function(p) p)})
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNumbersAddedBeforeAString()
            TestConversionCSharpToVisualBasic("class C
{
    string M(int a, int b, string s)
    {
        var h = 1 + 2 + ""a"" + 1 + 2;
        var i = a + b + s + a + b;
        var j = s + (a + b) + s;
        return ""x"" + a * 2 + b;
    }
}",
"Class C

    Private Function M(a As Integer, b As Integer, s As String) As String
        Dim h = 1 + 2 & ""a"" & 1 & 2
        Dim i = a + b & s & a & b
        Dim j = s & (a + b) & s
        Return ""x"" & a * 2 & b
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCastToIntegerWithoutTruncation()
            TestConversionCSharpToVisualBasic("enum Neg { A = -1, C = 10 }
struct Pt { public int X; public static explicit operator int(Pt p) => p.X; }
class C
{
    void M(Pt q, short s, byte b, long l, double d, object o)
    {
        int a = (int)Neg.C;
        int c = (int)q;
        int e = (int)s + (int)b;
        int f = (int)l;
        int g = (int)d;
    }
}",
"Enum Neg
    A = -1
    C = 10
End Enum

Structure Pt

    Public X As Integer
    Public Shared Narrowing Operator CType(p As Pt) As Integer
        Return p.X
    End Operator

End Structure

Class C

    Private Sub M(q As Pt, s As Short, b As Byte, l As Long, d As Double, o As Object)
        Dim a = CInt(Neg.C)
        Dim c1 = CInt(q)
        Dim e As Integer = CInt(s) + CInt(b)
        Dim f = CInt(((l And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Dim g = CInt(Fix(d))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNestedStaticClassMembers()
            TestConversionCSharpToVisualBasic("class Outer
{
    static class St
    {
        public static int F;
        public const int K = 1;
        public static void M() { }
        public static int P { get; set; }
        static St() { }
    }
    public static class Deep { public static string Name = ""x""; public static class Inner { public static int Z; } }
}
static class Top { public static int F; public static void M() { } }",
"Class Outer

    Private NotInheritable Class St

        Public Shared F As Integer

        Public Const K As Integer = 1

        Public Shared Sub M()
        End Sub

        Public Shared Property P As Integer

        Shared Sub New()
        End Sub
    End Class

    Public NotInheritable Class Deep

        Public Shared Name As String = ""x""

        Public NotInheritable Class Inner

            Public Shared Z As Integer
        End Class
    End Class
End Class

Module Top

    Public F As Integer
    Public Sub M()
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpressionWhenOnDeclaredType()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
class C
{
    string B(object o) => o switch { int i when i > 10 => ""big"", string s => s, _ => ""other"" };
}",
"Imports System.Collections.Generic

Class C

    Private Function B(o As Object) As String
        Dim tempVar As String
        Select Case True
            Case TypeOf o Is Integer AndAlso DirectCast(o, Integer) > 10
                Dim i As Integer = DirectCast(o, Integer)
                tempVar = ""big""
            Case TypeOf o Is String
                Dim s As String = DirectCast(o, String)
                tempVar = s
            Case Else
                tempVar = ""other""
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpressionPropertyPatternOnObject()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
class C
{
    string D(object o) => o switch { string { Length: 0 } => ""empty"", _ => ""other"" };
}",
"Imports System.Collections.Generic

Class C

    Private Function D(o As Object) As String
        Dim tempVar As String
        Select Case True
            Case TypeOf o Is String AndAlso DirectCast(o, String).Length = 0
                tempVar = ""empty""
            Case Else
                tempVar = ""other""
        End Select

        Return tempVar
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSwitchExpressionPositionalPatternOnObject()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
class C
{
    string E(object o) => o switch { (int a, int b) => $""{a},{b}"", _ => ""other"" };
}",
"Imports System.Collections.Generic

Class C

    Private Function E(o As Object) As String
        ' TODO: Visual Basic does not support Switch Expression with Recursive Pattern Syntax.
        ' Original statement:
        ' o switch { (int a, int b) => $""{a},{b}"", _ => ""other"" }
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTryCastOmitsAs()
            TestConversionCSharpToVisualBasic("using System.Windows.Forms;
class C
{
    void M(object sender, object o)
    {
        var btn = sender as Button;
        var s = o as string;
    }
}",
"Imports System.Windows.Forms

Class C

    Private Sub M(sender As Object, o As Object)
        Dim btn = TryCast(sender, Button)
        Dim s = TryCast(o, String)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbUnboxingCastIsDirectCast()
            TestConversionCSharpToVisualBasic("class C
{
    void M(object o)
    {
        int i = (int)o;
        var v = (int)o + 1;
        long l = (long)o;
        bool b = (bool)o;
    }
}",
"Class C

    Private Sub M(o As Object)
        Dim i = DirectCast(o, Integer)
        Dim v = DirectCast(o, Integer) + 1
        Dim l = DirectCast(o, Long)
        Dim b = DirectCast(o, Boolean)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbEventCopiedToLocal()
            TestConversionCSharpToVisualBasic("using System;
class Ev
{
    public event EventHandler Changed;
    void Raise()
    {
        var handler = Changed;
        if (handler != null) handler(this, EventArgs.Empty);
        EventHandler copy;
        copy = Changed;
        Use(Changed);
    }
    void Use(EventHandler h) { }
}",
"Class Ev

    Public Event Changed As EventHandler

    Private Sub Raise()
        Dim handler = ChangedEvent
        If handler IsNot Nothing Then
            handler(Me, EventArgs.Empty)
        End If

        Dim copy As EventHandler
        copy = ChangedEvent
        Use(ChangedEvent)
    End Sub

    Private Sub Use(h As EventHandler)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbEventAccessorValueAfterParameterNamedValue()
            TestConversionCSharpToVisualBasic("using System;
class Ev
{
    public delegate void Handler(object sender, int value);
    private event EventHandler _custom;
    public event EventHandler Custom { add { _custom += value; } remove { _custom -= value; } }
}",
"Class Ev

    Public Delegate Sub Handler(sender As Object, _value As Integer)

    Private Event _custom As EventHandler

    Public Custom Event Custom As EventHandler
        AddHandler(value As EventHandler)
            AddHandler _custom, value
        End AddHandler

        RemoveHandler(value As EventHandler)
            RemoveHandler _custom, value
        End RemoveHandler

        RaiseEvent(sender As Object, e As EventArgs)
            RaiseEvent _custom(sender, e)
        End RaiseEvent
    End Event
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbNewEventHandlerOfMethod()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    void M()
    {
        EventHandler eh = new EventHandler(Handle);
        Action a = new Action(Run);
    }
    void Handle(object s, EventArgs e) { }
    void Run() { }
}",
"Class C

    Private Sub M()
        Dim eh As New EventHandler(AddressOf Handle)
        Dim a As New Action(AddressOf Run)
    End Sub

    Private Sub Handle(s As Object, e As EventArgs)
    End Sub

    Private Sub Run()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbOperatorPrecedenceDiffers()
            TestConversionCSharpToVisualBasic("class P
{
    void M(int a, int b, int c, bool x, bool y)
    {
        var r1 = a & b | a ^ b;
        var r2 = a / b * c;
        var r3 = a % b * c;
        var r4 = a % b / c;
        var r5 = a < b == b < a;
        var r6 = a * b / c;
        var r7 = a + b * c - a;
        var r8 = x == y != x;
        var r9 = a | b | c;
        var r10 = a - b - c;
        var r11 = x && y || x && !y;
        var r12 = a << 1 + b;
        var r13 = (a + b) * c;
    }
}",
"Class P

    Private Sub M(a As Integer, b As Integer, c As Integer, x As Boolean, y As Boolean)
        Dim r1 = a And b Or (a Xor b)
        Dim r2 = (a \ b) * c
        Dim r3 = (a Mod b) * c
        Dim r4 = (a Mod b) \ c
        Dim r5 = a < b = (b < a)
        Dim r6 = a * b \ c
        Dim r7 = a + b * c - a
        Dim r8 = x = y <> x
        Dim r9 = a Or b Or c
        Dim r10 = a - b - c
        Dim r11 = x AndAlso y OrElse x AndAlso Not y
        Dim r12 = a << 1 + b
        Dim r13 = (a + b) * c
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbFloatingPointCastToInteger()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    void M(double d, float f, decimal m, long l)
    {
        int a = (int)d;
        int b = (int)Math.Round(d);
        int c = (int)(f * 2);
        int e = (int)m;
        int g = (int)l;
    }
}",
"Class C

    Private Sub M(d As Double, f As Single, m1 As Decimal, l As Long)
        Dim a = CInt(Fix(d))
        Dim b = CInt(Fix(Math.Round(d)))
        Dim c1 = CInt(Fix((f * 2)))
        Dim e = CInt(Fix(m1))
        Dim g = CInt(((l And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbSizeOf()
            TestConversionCSharpToVisualBasic("using System.Runtime.InteropServices;
struct Pt { public int X, Y; }
class C
{
    int M()
    {
        return sizeof(int) + sizeof(long) + sizeof(byte) + sizeof(char) + Marshal.SizeOf(typeof(Pt));
    }
    unsafe int N() { return sizeof(Pt); }
}",
"Imports System.Runtime.InteropServices

Structure Pt

    Public X, Y As Integer

End Structure

Class C

    Private Function M() As Integer
        Return 4 + 8 + 1 + 2 + Marshal.SizeOf(GetType(Pt))
    End Function

    ' TODO: Visual Basic does not support unsafe Functions.
    ' Original statement:
    ' unsafe int N() { return sizeof(Pt); }

End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbStringPlusAssignAppends()
            TestConversionCSharpToVisualBasic("class C
{
    void M(string s, char ch, int n, object o)
    {
        s += ch;
        s += n;
        s += o;
        s += ""x"";
        s += n + 1;
        int total = 0; total += n;
    }
}",
"Class C

    Private Sub M(s As String, ch As Char, n As Integer, o As Object)
        s &= ch
        s &= n
        s &= Convert.ToString(o)
        s &= ""x""
        s &= n + 1
        Dim total = 0
        total += n
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbTupleElementNamedLikeMethod()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    static int Max(int a, int b) => a > b ? a : b;
    static (int min, int max) Range(int a, int b)
    {
        int min = a, max = b;
        return (min, max);
    }
    void Use()
    {
        var r = Range(1, 2);
        Console.WriteLine(r.min + r.max);
    }
}",
"Class C

    Private Shared Function Max(a As Integer, b As Integer) As Integer
        Return If(a > b, a, b)
    End Function

    Private Shared Function Range(a As Integer, b As Integer) As (min As Integer, max As Integer)
        Dim min = a, max1 = b
        Return (min, max1)
    End Function

    Private Sub Use()
        Dim r = Range(1, 2)
        Console.WriteLine(r.min + r.max)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbPostfixIncrementInIndexer()
            TestConversionCSharpToVisualBasic("class C
{
    bool M(string s)
    {
        int i = 0, j = s.Length - 1;
        while (i < j) { if (char.ToLower(s[i++]) != char.ToLower(s[j--])) return false; }
        return true;
    }
    int N(int[] a)
    {
        int i = 0;
        int x = a[i++];
        int y = a[i++] + a[i++];
        return x + y + a[i--];
    }
}",
"Class C

    Private Function M(s As String) As Boolean
        Dim i = 0, j = s.Length - 1
        While i < j
            Dim tempVar = i
            i += 1
            Dim tempVar1 = j
            j -= 1
            If Char.ToLower(s(tempVar)) <> Char.ToLower(s(tempVar1)) Then
                Return False
            End If
        End While

        Return True
    End Function

    Private Function N(a As Integer()) As Integer
        Dim i = 0
        Dim tempVar2 = i
        i += 1
        Dim x = a(tempVar2)
        Dim y = a(Math.Min(Threading.Interlocked.Increment(i), i - 1)) + a(Math.Min(Threading.Interlocked.Increment(i), i - 1))
        Dim tempVar3 = i
        i -= 1
        Return x + y + a(tempVar3)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCatchWithOnlyAFilter()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    int M(int n)
    {
        for (int i = 0; ; i++)
        {
            try { return n / i; }
            catch when (i < 3) { Console.WriteLine(""retry""); }
        }
    }
}",
"Class C

    Private Function M(n As Integer) As Integer
        Dim i As Integer = 0
        While True
            Try
                Return n \ i
            Catch When i < 3
                Console.WriteLine(""retry"")
            End Try

            i += 1
        End While
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbCastEnumAndNumberToChar()
            TestConversionCSharpToVisualBasic("enum Keys { Back = 8 }
class C
{
    void M(byte b, long l, int i, object o)
    {
        char a = (char)Keys.Back;
        char c = (char)b;
        char d = (char)l;
        char e = (char)i;
        bool same = a != (char)Keys.Back;
    }
}",
"Enum Keys
    Back = 8
End Enum

Class C

    Private Sub M(b As Byte, l As Long, i As Integer, o As Object)
        Dim a = ChrW(CInt(Keys.Back))
        Dim c1 = ChrW(CInt(b))
        Dim d = ChrW(CInt(l))
        Dim e = ChrW(i)
        Dim same As Boolean = a <> ChrW(CInt(Keys.Back))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub StaticPropertyWithPrivateSetIsShared()
            TestConversionCSharpToVisualBasic("class A
{
    public static int Count { get; private set; }
    public int Id { get; protected set; }
}",
"Class A

    Private Shared _count As Integer

    Public Shared Property Count As Integer
        Get
            Return _count
        End Get

        Private Set(value As Integer)
            _count = value
        End Set
    End Property

    Private _id As Integer

    Public Property Id As Integer
        Get
            Return _id
        End Get

        Protected Set(value As Integer)
            _id = value
        End Set
    End Property
End Class")
        End Sub

        <Fact>
        Public Shared Sub NotOperandOfComparison()
            TestConversionCSharpToVisualBasic("class A
{
    void M(int a, int b, bool p, bool q)
    {
        var x = !(a > b) != (b > a);
        var y = !p == q;
        var z = !p && q;
        var w = !(p) | q;
    }
}",
"Class A

    Private Sub M(a1 As Integer, b As Integer, p As Boolean, q As Boolean)
        Dim x = (Not (a1 > b)) <> (b > a1)
        Dim y = (Not p) = q
        Dim z = Not p AndAlso q
        Dim w = Not p Or q
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CharCompoundAssignment()
            TestConversionCSharpToVisualBasic("class A
{
    void M(char c, int n)
    {
        c += (char)1;
        c += 'a';
        c -= (char)n;
        c += (char)(n * 2);
        n += c;
    }
}",
"Class A

    Private Sub M(c As Char, n As Integer)
        c = ChrW(AscW(c) + 1)
        c = ChrW(AscW(c) + AscW(""a""c))
        c = ChrW(AscW(c) - n)
        c = ChrW(AscW(c) + (n * 2))
        n += AscW(c)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub OpenGenericTypeOfAndRenamedAnonymousMember()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;
class A
{
    class P { }
    void M(List<string> ps)
    {
        var t1 = typeof(List<>);
        var t2 = typeof(Dictionary<,>);
        var q = from p in ps select p;
        var l = ps.Select((p, i) => new { p, i }).Where(t => t.i % 2 == 0).Select(t => t.p).ToList();
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Class A

    Private Class P
    End Class

    Private Sub M(ps As List(Of String))
        Dim t1 As System.Type = GetType(List(Of ))
        Dim t2 As System.Type = GetType(Dictionary(Of , ))
        Dim q As Collections.Generic.IEnumerable(Of String) = From p1 In ps Select p1
        Dim l = ps.[Select](Function(p1, i) New With {Key .p = p1, i}).Where(Function(t) t.i Mod 2 = 0).[Select](Function(t) t.p).ToList()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub TwoAwaitsWithMemberAccessInOneStatement()
            TestConversionCSharpToVisualBasic("using System.Threading.Tasks;
class A
{
    async Task<string> Get(string s) { await Task.Delay(1); return s; }
    async Task M()
    {
        var len = (await Get(""x"")).Length + (await Get(""y"")).Length;
    }
}",
"Imports System.Threading.Tasks

Class A

    Private Async Function [Get](s As String) As Task(Of String)
        Await Task.Delay(1)
        Return s
    End Function

    Private Async Function M() As Task
        ' TODO: Check, VB does not directly support MemberAccess off a Conditional If Expression
        Dim tempVar = Await [Get](""x"")
        Dim tempVar1 = Await [Get](""y"")
        Dim len = tempVar.Length + tempVar1.Length
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub XNamespacePlusStringIsNotConcatenation()
            TestConversionCSharpToVisualBasic("using System.Linq;
using System.Xml.Linq;
class A
{
    void M(XDocument x)
    {
        var ns = XNamespace.Get(""urn:x"");
        var q = x.Descendants(ns + ""i"");
    }
}",
"Imports System.Linq
Imports System.Xml.Linq

Class A

    Private Sub M(x As XDocument)
        Dim ns = XNamespace.[Get](""urn:x"")
        Dim q = x.Descendants(ns + ""i"")
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub UnboxingToDateIsDirectCast()
            TestConversionCSharpToVisualBasic("using System;
class A
{
    void M(object o)
    {
        var dt = (DateTime)o;
    }
}",
"Class A

    Private Sub M(o As Object)
        Dim dt = DirectCast(o, DateTime)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub GenericMethodNameNotRenamedByLocal()
            TestConversionCSharpToVisualBasic("using System;
class A
{
    void M()
    {
        var empty = Array.Empty<string>();
        var e2 = Array.Empty<int>().Length;
    }
}",
"Class A

    Private Sub M()
        Dim empty1 = Array.Empty(Of String)()
        Dim e2 = Array.Empty(Of Integer)().Length
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub LongToIntKeepsLowBits()
            TestConversionCSharpToVisualBasic("class A
{
    void M(long l, ulong ul, uint ui)
    {
        int a = (int)l;
        int b = (int)(l ^ (l >> 32));
        int c = (int)ul;
        int d = (int)ui;
    }
}",
"Class A

    Private Sub M(l As Long, ul As ULong, ui As UInteger)
        Dim a1 = CInt(((l And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Dim b = CInt((((l Xor (l >> 32)) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Dim c = CInt((CLng(ul And &HFFFFFFFFUL) Xor &H80000000L) - &H80000000L)
        Dim d = CInt(((ui And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ShiftOfSmallIntegerTypes()
            TestConversionCSharpToVisualBasic("class A
{
    void M(byte[] ba, short s)
    {
        uint u = (uint)(ba[0] << 24 | ba[1] << 16);
        int v = s >> 2;
        int w = 1 << 3;
        ba[0] <<= 1;
    }
}",
"Class A

    Private Sub M(ba As Byte(), s As Short)
        Dim u = CUInt((CInt(ba(0)) << 24 Or CInt(ba(1)) << 16))
        Dim v As Integer = CInt(s) >> 2
        Dim w = 1 << 3
        ba(0) <<= 1
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub NestedTypesDefaultToPrivate()
            TestConversionCSharpToVisualBasic("class A
{
    class N { public int V; }
    struct S { }
    enum E { X }
    interface I { }
    delegate void D();
    internal class P { }
    protected class Q { }
    N n;
}
class B
{
    // a comment
    [System.Obsolete] class N2 { }
    /// <summary>doc</summary>
    static class SC { }
    public interface IX { class InIface { } }
}",
"Class A

    Private Class N

        Public V As Integer
    End Class

    Private Structure S
    End Structure

    Private Enum E
        X
    End Enum

    Private Interface I
    End Interface

    Private Delegate Sub D()

    Friend Class P
    End Class

    Protected Class Q
    End Class

    Private _n As N
End Class

Class B

    ' a comment
    <Obsolete>
    Private Class N2
    End Class

    ''' <summary>doc</summary>
    Private NotInheritable Class SC
    End Class

    Public Interface IX

        Class InIface
        End Class

    End Interface
End Class")
        End Sub

        <Fact>
        Public Shared Sub ForLoopNotEqualsConditionIsAWhile()
            TestConversionCSharpToVisualBasic("class A
{
    void M()
    {
        for (int p = 0; p != 5; p++) { }
        for (int p = 10; p != 0; p--) { }
        for (int p = 0; p < 5; p++) { }
    }
}",
"Class A

    Private Sub M()
        Dim p1 As Integer = 0
        While p1 <> 5
            p1 += 1
        End While

        Dim p2 As Integer = 10
        While p2 <> 0
            p2 -= 1
        End While

        For p As Integer = 0 To 5 - 1
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub PropertiesAndConstructorsDefaultToPrivate()
            TestConversionCSharpToVisualBasic("interface I { int P { get; } }
class A : I
{
    A() { }
    static A() { }
    public A(int x) { }
    int Prop { get; set; }
    public int Pub { get; set; }
    internal int Int { get; set; }
    int I.P => 1;
    static int SP { get; }
}
class B
{
    // comment
    [System.Obsolete] int Q { get; }
}",
"Interface I

    ReadOnly Property P As Integer

End Interface

Class A
    Implements I

    Private Sub New()
    End Sub

    Shared Sub New()
    End Sub

    Public Sub New(x As Integer)
    End Sub

    Private Property Prop As Integer

    Public Property Pub As Integer

    Friend Property Int As Integer

    Private ReadOnly Property I_P As Integer Implements I.P
        Get
            Return 1
        End Get
    End Property

    Private Shared ReadOnly Property SP As Integer
End Class

Class B

    ' comment
    <Obsolete>
    Private ReadOnly Property Q As Integer
End Class")
        End Sub

        <Fact>
        Public Shared Sub SeveralEventsInOneDeclaration()
            TestConversionCSharpToVisualBasic("using System;
class A
{
    public event EventHandler E1, E2;
    event Action<int> E3;
    void M() { E1?.Invoke(this, null); E2?.Invoke(this, null); }
}",
"Class A

    Public Event E1 As EventHandler

    Public Event E2 As EventHandler

    Private Event E3 As Action(Of Integer)

    Private Sub M()
        RaiseEvent E1(Me, Nothing)
        RaiseEvent E2(Me, Nothing)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub QueryContinuationWithSelectInto()
            TestConversionCSharpToVisualBasic("using System.Linq;
class C
{
    int[] F(int[] nums)
    {
        var r = from n in nums select n * 2 into x where x > 1 select x;
        return r.ToArray();
    }
}",
"Imports System.Linq

Class C

    Private Function F(nums As Integer()) As Integer()
        Dim r As Collections.Generic.IEnumerable(Of Integer) = From n In nums Select x = n * 2 Where x > 1 Select x
        Return r.ToArray()
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UserDefinedEqualityIsNotReferenceComparison()
            TestConversionCSharpToVisualBasic("class Animal
{
    public string Name;
    public static bool operator ==(Animal a, Animal b) => a.Name == b.Name;
    public static bool operator !=(Animal a, Animal b) => !(a == b);
    public override bool Equals(object o) => true;
    public override int GetHashCode() => 0;
    bool F(Animal a, Animal b) => a == b || a != null || b == null;
}",
"Class Animal

    Public Name As String

    Public Shared Operator =(a As Animal, b As Animal) As Boolean
        Return a.Name = b.Name
    End Operator

    Public Shared Operator <>(a As Animal, b As Animal) As Boolean
        Return Not (a = b)
    End Operator

    Public Overrides Function Equals(o As Object) As Boolean
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return 0
    End Function

    Private Function F(a As Animal, b As Animal) As Boolean
        Return a = b OrElse a IsNot Nothing OrElse b Is Nothing
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub NullableOutVarOfTypeParameter()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
class C<TK, TV> where TV : struct
{
    Dictionary<TK, TV?> d = new Dictionary<TK, TV?>();
    public TV? Find(TK k) => d.TryGetValue(k, out var v) ? v : null;
}",
"Imports System.Collections.Generic

Class C(Of TK, TV As Structure)

    Private d As New Dictionary(Of TK, TV?)

    Public Function Find(k As TK) As TV?
        Dim v As TV? = Nothing
        Return If(d.TryGetValue(k, v), v, CType(Nothing, TV?))
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CountWithPredicateOnList()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using System.Linq;
class C
{
    int F(List<int> ps, int[] arr, HashSet<int> hs)
    {
        return ps.Count(p => p > 1) + arr.Count(p => p > 1) + hs.Count(p => p > 1) + ps.Count() + ps.Count;
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Class C

    Private Function F(ps As List(Of Integer), arr As Integer(), hs As HashSet(Of Integer)) As Integer
        Return System.Linq.Enumerable.Count(ps, Function(p) p > 1) + arr.Count(Function(p) p > 1) + System.Linq.Enumerable.Count(hs, Function(p) p > 1) + ps.Count() + ps.Count
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub OrderedQueryResultIsEnumerable()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
using System.Linq;
class C
{
    void F(List<string> ps)
    {
        var w = from p in ps orderby p.ToLower() select p;
        var v = from p in ps orderby p select p.Length;
        foreach (var x in w) { }
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Class C

    Private Sub F(ps As List(Of String))
        Dim w = From p In ps Order By p.ToLower() Select p
        Dim v As Collections.Generic.IEnumerable(Of Integer) = From p In ps Order By p Select p.Length
        For Each x In w
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ControlCharacterLiteralsAreChars()
            TestConversionCSharpToVisualBasic("class C
{
    char F(string s, char c)
    {
        var a = s.Length > 0 ? s[0] : '\0';
        switch (c) { case '\n': case '\t': return '\r'; }
        if (c == '\0' || c == '\b' || c == '\f' || c == '\v') return c;
        return a;
    }
}",
"Class C

    Private Function F(s As String, c1 As Char) As Char
        Dim a As Char = If(s.Length > 0, s(0), Microsoft.VisualBasic.ControlChars.NullChar)
        Select Case c1
            Case Microsoft.VisualBasic.ControlChars.Lf, Microsoft.VisualBasic.ControlChars.Tab
                Return Microsoft.VisualBasic.ControlChars.Cr
        End Select

        If c1 = Microsoft.VisualBasic.ControlChars.NullChar OrElse c1 = Microsoft.VisualBasic.ControlChars.Back OrElse c1 = Microsoft.VisualBasic.ControlChars.FormFeed OrElse c1 = Microsoft.VisualBasic.ControlChars.VerticalTab Then
            Return c1
        End If

        Return a
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub HexLongLiteralKeepsItsSuffix()
            TestConversionCSharpToVisualBasic("class C
{
    const long L = 0xFFFF_FFFFL;
    const long M = 0x7FFFFFFFFL;
    long F() { var big = 4000000000; return L + M + big; }
}",
"Class C

    Const L As Long = &HFFFF_FFFFL

    Const M As Long = &H7FFFFFFFFL

    Private Function F() As Long
        Dim big = 4000000000UI
        Return L + M + big
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub IntConstantConvertedToUnsignedKeepsTheType()
            TestConversionCSharpToVisualBasic("class C
{
    void F(uint ui, ulong ul)
    {
        var r14 = ui + 1;
        var r15 = ul * 2;
        ulong w = 5;
        ui = ui + 2;
        var c = ui > 3;
        var d = ul == 0;
    }
}",
"Class C

    Private Sub F(ui As UInteger, ul As ULong)
        Dim r14 As UInteger = ui + 1UI
        Dim r15 As ULong = ul * 2UL
        Dim w As ULong = 5UL
        ui = ui + 2UI
        Dim c1 = ui > 3UI
        Dim d = ul = 0UL
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ComplementOfSmallIntegerIsInteger()
            TestConversionCSharpToVisualBasic("class C
{
    void F(byte by, short sh, int a)
    {
        var e = ~by;
        var f = ~sh;
        var g = ~a;
    }
}",
"Class C

    Private Sub F(by As Byte, sh As Short, a As Integer)
        Dim e As Integer = Not CInt(by)
        Dim f1 As Integer = Not CInt(sh)
        Dim g = Not a
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub LongAndFloatTypesOfConditionalLocals()
            TestConversionCSharpToVisualBasic("class C
{
    void F(int a, float x)
    {
        var f = a > 0 ? (long)1 : a;
        var g = a > 0 ? x : 2f;
    }
}",
"Class C

    Private Sub F(a As Integer, x As Single)
        Dim f1 As Long = If(a > 0, CLng(Fix(1)), a)
        Dim g As Single = If(a > 0, x, 2F)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub EmptyObjectInitializerIsDropped()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
class Item { public string Name; }
class C
{
    void F()
    {
        var j = new Item() { };
        var k = new Item { };
        var l = new List<int>() { };
        var m = new List<Item> { new Item { Name = ""x"" }, new() };
    }
}",
"Imports System.Collections.Generic

Class Item

    Public Name As String
End Class

Class C

    Private Sub F()
        Dim j As New Item
        Dim k As New Item
        Dim l As New List(Of Integer)
        Dim m As New List(Of Item) From {New Item With
            {.Name = ""x""}, New Item()}
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CommentsInsideAConditionalExpression()
            TestConversionCSharpToVisualBasic("class C
{
    int F(int i)
    {
        var q = i > 0 // cond
            ? 1 // yes
            : 2; // no
        return q;
    }
}",
"Class C

    Private Function F(i As Integer) As Integer
        Dim q As Integer = If(i > 0, ' cond
            1, ' yes
            2) ' no
        Return q
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub InvokingANewDelegateDirectly()
            TestConversionCSharpToVisualBasic("using System;
class C
{
    int F()
    {
        var a = new Func<int, int>(x => x * 2)(4);
        new Action(() => Console.WriteLine(""now"")).Invoke();
        return a;
    }
}",
"Class C

    Private Function F() As Integer
        Dim a = (New Func(Of Integer, Integer)(Function(x) x * 2))(4)
        Call New Action(Sub() Console.WriteLine(""now"")).Invoke()
        Return a
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub IncrementAsLambdaBodyIsAStatement()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
class C
{
    void F()
    {
        int total = 0;
        var acts = new List<Action>();
        acts.Add(() => total++);
        acts.Add(() => --total);
        Action<Action> twice = a => { a(); a(); };
        twice(() => total++);
        Func<int> f = () => total++;
    }
}",
"Imports System.Collections.Generic

Class C

    Private Sub F()
        Dim total = 0
        Dim acts As New List(Of Action)
        acts.Add(Sub() total += 1)
        acts.Add(Sub() total -= 1)
        Dim twice As Action(Of Action) = Sub(a)
                                             a()
                                             a()
                                         End Sub
        twice(Sub() total += 1)
        Dim f1 As Func(Of Integer) = Function() Math.Min(Threading.Interlocked.Increment(total), total - 1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ConcatenatingStructClassAndEnumOperands()
            TestConversionCSharpToVisualBasic("using System;
struct Tok { public override string ToString() => ""t""; }
class P { }
enum E { A, B }
class C
{
    string F(Tok t, P p, E e, DayOfWeek d, int? n, object o, DateTime dt)
    {
        var a = ""Unexpected "" + t;
        var b = ""p"" + p + ""q"";
        var c = ""e"" + e;
        var d2 = d + ""x"";
        var f = ""n"" + n + dt + o;
        string s = ""s""; s += e; s += t;
        return a + b + c;
    }
}",
"Structure Tok

    Public Overrides Function ToString() As String
        Return ""t""
    End Function

End Structure

Class P
End Class

Enum E
    A
    B
End Enum

Class C

    Private Function F(t As Tok, p1 As P, e1 As E, d As DayOfWeek, n As Integer?, o As Object, dt As DateTime) As String
        Dim a = ""Unexpected "" & Convert.ToString(t)
        Dim b = ""p"" & Convert.ToString(p1) & ""q""
        Dim c1 = ""e"" & Convert.ToString(e1)
        Dim d2 = Convert.ToString(d) & ""x""
        Dim f1 = ""n"" & n & dt & Convert.ToString(o)
        Dim s = ""s""
        s &= Convert.ToString(e1)
        s &= Convert.ToString(t)
        Return a & b & c1
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub BitwiseCompoundWithCharOnUnsigned()
            TestConversionCSharpToVisualBasic("class C
{
    ulong Hash(string s) { ulong h = 14695981039346656037UL; foreach (char c in s) { h ^= c; h *= 1099511628211UL; } return h; }
    uint F(char c, uint u) { u |= c; u &= c; return u; }
}",
"Class C

    Private Function Hash(s As String) As ULong
        Dim h = 14695981039346656037UL
        For Each c1 In s
            h = h Xor CULng(AscW(c1))
            h *= 1099511628211UL
        Next

        Return h
    End Function

    Private Function F(c1 As Char, u As UInteger) As UInteger
        u = u Or CUInt(AscW(c1))
        u = u And CUInt(AscW(c1))
        Return u
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub NumericLiteralReceiverOfExtensionMethod()
            TestConversionCSharpToVisualBasic("public static class Ext
{
    public static void Times(this int n, System.Action<int> a) { for (int i = 0; i < n; i++) a(i); }
    public static int Twice(this int n) => n * 2;
}
public class C
{
    public void M()
    {
        5.Times(i => System.Console.WriteLine(i));
        var x = 15.Twice();
    }
}",
"Imports System.Runtime.CompilerServices

Public Module Ext

    <Extension()>
    Public Sub Times(n As Integer, a As Action(Of Integer))
        For i As Integer = 0 To n - 1
            a(i)
        Next
    End Sub
    <Extension()>
    Public Function Twice(n As Integer) As Integer
        Return n * 2
    End Function

End Module

Public Class C

    Public Sub M()
        (5).Times(Sub(i) Console.WriteLine(i))
        Dim x = (15).Twice()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionAsMethodGroupAndFloatCasts()
            TestConversionCSharpToVisualBasic("using System;
public class C
{
    public static T[] Fill<T>(int n, Func<int, T> f) { var a = new T[n]; for (int i = 0; i < n; i++) a[i] = f(i); return a; }
    public static void Local()
    {
        int Sq(int v) => v * v;
        var arr = Fill(3, Sq);
        var c = Sq(3);
        void Inner() { Console.WriteLine(arr.Length); }
        Inner();
    }
    public static byte B(double d) => (byte)(d * 2);
    public static uint U(double d) => (uint)d;
}",
"Public Class C

    Public Shared Function Fill(Of T)(n As Integer, f As Func(Of Integer, T)) As T()
        Dim a As T() = New T(n - 1) {}
        For i As Integer = 0 To n - 1
            a(i) = f(i)
        Next

        Return a
    End Function

    Public Shared Sub Local()
        ' TODO Check: Local function was replaced with Lambda
        Dim Sq As Func(Of Integer, Integer) = Function(v As Integer) As Integer
                                                  Return v * v
                                              End Function
        Dim arr = Fill(3, Sq)
        Dim c1 = Sq(3)
        ' TODO Check: Local function was replaced with Lambda
        Dim Inner As Action = Sub()
                                  Console.WriteLine(arr.Length)
                              End Sub
        Inner()
    End Sub

    Public Shared Function B(d As Double) As Byte
        Return CByte(Fix((d * 2)))
    End Function

    Public Shared Function U(d As Double) As UInteger
        Return CUInt(Fix(d))
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub DeconstructMethodOfCustomType()
            TestConversionCSharpToVisualBasic("public struct Vec
{
    public double X, Y;
    public void Deconstruct(out double x, out double y) { x = X; y = Y; }
}
public class C
{
    public double M(Vec v)
    {
        var (px, py) = v;
        return px + py;
    }
}",
"Imports System.Runtime.InteropServices

Public Structure Vec

    Public X, Y As Double
    Public Sub Deconstruct(<Out> ByRef x1 As Double, <Out> ByRef y1 As Double)
        x1 = X
        y1 = Y
    End Sub

End Structure

Public Class C

    Public Function M(v As Vec) As Double

        Dim TempVar As Vec = v
        Dim px As Double
        Dim py As Double
        Call TempVar.Deconstruct(px, py)
        Return px + py
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub SwitchGuardOnConstantAndVarLabels()
            TestConversionCSharpToVisualBasic("public class C
{
    public void Args(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case ""-v"": case ""--verbose"": System.Console.WriteLine(""v""); break;
                case ""-o"" when i + 1 < args.Length: System.Console.WriteLine(args[++i]); break;
                case var s when s.StartsWith(""-""): System.Console.WriteLine(""unknown "" + s); break;
                default: System.Console.WriteLine(args[i]); break;
            }
        }
    }
}",
"Public Class C

    Public Sub Args(args1 As String())
        For i As Integer = 0 To args1.Length - 1
            Select Case True
                Case args1(i) = ""-v"", args1(i) = ""--verbose""
                    Console.WriteLine(""v"")
                Case args1(i) = ""-o"" AndAlso i + 1 < args1.Length
                    i += 1
                    Console.WriteLine(args1(i))
                Case (args1(i)).StartsWith(""-"")
                    Dim s As String = args1(i)
                    Console.WriteLine(""unknown "" & s)
                Case Else
                    Console.WriteLine(args1(i))
            End Select
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub TypeParameterNamedLikeALocal()
            TestConversionCSharpToVisualBasic("public static class R
{
    public static string Describe(object o) { var t = o.GetType(); return t.Name; }
    public static T Create<T>() where T : new() => new T();
    public static bool Is<T>(object o) => o is T;
    public static void Swap<T>(ref T a, ref T b) { T t = a; a = b; b = t; }
}",
"Public Module R

    Public Function Describe(o As Object) As String
        Dim t = o.[GetType]()
        Return t.Name
    End Function
    Public Function Create(Of T As New)() As T
        Return New T
    End Function
    Public Function [Is](Of T)(o As Object) As Boolean
        Return TypeOf o Is T
    End Function
    Public Sub Swap(Of T)(ByRef a As T, ByRef b As T)
        Dim t1 = a
        a = b
        b = t1
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub LocalNamedLikeATypeParameter()
            TestConversionCSharpToVisualBasic("public static class R
{
    public static void Swap<T>(ref T a, ref T b) { T t = a; a = b; b = t; }
    public static T[] Fill<T>(int n, T v) { var t = new T[n]; for (int i = 0; i < n; i++) t[i] = v; return t; }
}",
"Public Module R

    Public Sub Swap(Of T)(ByRef a As T, ByRef b As T)
        Dim t1 = a
        a = b
        b = t1
    End Sub
    Public Function Fill(Of T)(n As Integer, v As T) As T()
        Dim t1 As T() = New T(n - 1) {}
        For i As Integer = 0 To n - 1
            t1(i) = v
        Next

        Return t1
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub FieldNamedLikeALocalOfAnotherType()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class Heap
{
    private List<int> a = new List<int>();
    public void Add(int x) { a.Add(x); }
    public int Take() { foreach (var x in a) return x; return 0; }
}
public struct Vec
{
    public readonly double X, Y;
    public Vec(double x, double y) { X = x; Y = y; }
    public static Vec operator +(Vec a, Vec b) => new Vec(a.X + b.X, a.Y + b.Y);
    public void Deconstruct(out double x, out double y) { x = X; y = Y; }
}",
"Imports System.Collections.Generic
Imports System.Runtime.InteropServices

Public Class Heap

    Private a As New List(Of Integer)

    Public Sub Add(x As Integer)
        a.Add(x)
    End Sub

    Public Function Take() As Integer
        For Each x In a
            Return x
        Next

        Return 0
    End Function
End Class

Public Structure Vec

    Public ReadOnly X, Y As Double
    Public Sub New(x1 As Double, y1 As Double)
        Me.X = x1
        Me.Y = y1
    End Sub
    Public Shared Operator +(a As Vec, b As Vec) As Vec
        Return New Vec(a.X + b.X, a.Y + b.Y)
    End Operator
    Public Sub Deconstruct(<Out> ByRef x1 As Double, <Out> ByRef y1 As Double)
        x1 = X
        y1 = Y
    End Sub

End Structure")
        End Sub

        <Fact>
        Public Shared Sub SystemNamespaceHiddenBySourceType()
            TestConversionCSharpToVisualBasic("using System;
namespace Misc
{
    public class Text
    {
        public static string Make() { var sb = new System.Text.StringBuilder(); sb.Append(""a""); return sb.ToString(); }
    }
}",
"Namespace Misc

    Public Class Text

        Public Shared Function Make() As String
            Dim sb As New System.Text.StringBuilder
            sb.Append(""a"")
            Return sb.ToString()
        End Function
    End Class
End Namespace")
        End Sub

        <Fact>
        Public Shared Sub LongArrayIndex()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public static class Sieve
{
    public static IEnumerable<int> Primes(int max)
    {
        var sieve = new bool[max + 1];
        for (int i = 2; i <= max; i++)
        {
            if (sieve[i]) continue;
            yield return i;
            for (long j = (long)i * i; j <= max; j += i) sieve[j] = true;
        }
    }
}",
"Imports System.Collections.Generic

Public Module Sieve

    Public Iterator Function Primes(max As Integer) As IEnumerable(Of Integer)
        Dim sieve1 As Boolean() = New Boolean(max + 1 - 1) {}
        For i As Integer = 2 To max
            If sieve1(i) Then
                Continue For
            End If

            Yield i
            Dim j As Long = CLng(Fix(i)) * i
            While j <= max
                sieve1(CInt(j)) = True
                j += i
            End While
        Next
    End Function

End Module")
        End Sub

        <Fact>
        Public Shared Sub VarNamedClass()
            TestConversionCSharpToVisualBasic("public sealed class Var { public Var(string n) { } }
public class P
{
    public object Atom(string s)
    {
        var t = s;
        return new Var(t);
    }
}",
"Public NotInheritable Class Var

    Public Sub New(n As String)
    End Sub
End Class

Public Class P

    Public Function Atom(s As String) As Object
        Dim t = s
        Return New Var(t)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub LambdaBodiesWithHoistedParts()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;
public class P { public string Last; public int Age; }
public class Q
{
    private readonly List<P> people = new List<P>();
    public Dictionary<string, List<P>> ByInitial() => people.GroupBy(p => (p.Last ?? ""?"").Substring(0, 1).ToUpper()).ToDictionary(g => g.Key, g => g.ToList());
    public Action<object> Adder() => _ => people.Add(new P { Last = ""New"", Age = 18 });
    public Predicate<object> Has() => p => p is P x && people.Contains(x);
}",
"Imports System.Collections.Generic
Imports System.Linq

Public Class P

    Public Last As String

    Public Age As Integer
End Class

Public Class Q

    Private ReadOnly people As New List(Of P)

    Public Function ByInitial() As Dictionary(Of String, List(Of P))
        Return people.GroupBy(Function(p1) (If(p1.Last, ""?"")).Substring(0, 1).ToUpper()).ToDictionary(Function(g) g.Key, Function(g) g.ToList())
    End Function

    Public Function Adder() As Action(Of Object)
        Return Sub()
                   people.Add(New P With
                       {.Last = ""New"", .Age = 18})
               End Sub
    End Function

    Public Function Has() As Predicate(Of Object)
        Return Function(p1)
                   Dim x As P = TryCast(p1, P)
                   Return x IsNot Nothing AndAlso people.Contains(x)
               End Function
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub FieldAndPropertyDifferByCase()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class Account
{
    private decimal balance; private readonly List<(DateTime At, decimal Delta, string Memo)> log = new();
    public IReadOnlyList<(DateTime At, decimal Delta, string Memo)> Log => log;
    public void Deposit(decimal amt, string memo = ""deposit"") { balance += amt; log.Add((DateTime.Now, amt, memo)); }
    public void Other(decimal amt) { log.Add((DateTime.Now, amt, ""x"")); }
}",
"Imports System.Collections.Generic

Public Class Account

    Private balance As Decimal

    Private ReadOnly _log As New List(Of (At As DateTime, Delta As Decimal, Memo As String))()

    Public ReadOnly Property Log As IReadOnlyList(Of (At As DateTime, Delta As Decimal, Memo As String))
        Get
            Return _log
        End Get
    End Property

    Public Sub Deposit(amt As Decimal, Optional memo1 As String = ""deposit"")
        balance += amt
        _log.Add((DateTime.Now, amt, memo1))
    End Sub

    Public Sub Other(amt As Decimal)
        _log.Add((DateTime.Now, amt, ""x""))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DefaultInterfaceMemberImplementation()
            TestConversionCSharpToVisualBasic("public interface IShape { double Area { get; } string Name => GetType().Name; }
public class Rect : IShape { public double Area => 1; public string Name => ""Rect!""; }",
"Public Interface IShape

    ReadOnly Property Area As Double
    ReadOnly Property Name As String

End Interface

Public Class Rect
    Implements IShape

    Public ReadOnly Property Area As Double Implements IShape.Area
        Get
            Return 1
        End Get
    End Property

    Public ReadOnly Property Name As String Implements IShape.Name
        Get
            Return ""Rect!""
        End Get
    End Property
End Class")
        End Sub

        <Fact>
        Public Shared Sub NullableRelationalComparison()
            TestConversionCSharpToVisualBasic("using System;
using System.Linq;
using System.Collections.Generic;
public class U { public DateTime? LastLogin; public int? Hp; }
public class N
{
    public U Player;
    public bool Won() => Player?.Hp > 0;
    public int Count(List<U> us, DateTime cutoff) => us.Count(u => u.LastLogin > cutoff);
    public bool Has(int? a, int b) { if (a >= b) return true; return a < b; }
}",
"Imports System.Linq
Imports System.Collections.Generic

Public Class U

    Public LastLogin As DateTime?

    Public Hp As Integer?
End Class

Public Class N

    Public Player As U

    Public Function Won() As Boolean
        Return (Player?.Hp > 0).GetValueOrDefault()
    End Function

    Public Function Count(us As List(Of U), cutoff As DateTime) As Integer
        Return System.Linq.Enumerable.Count(us, Function(u1) (u1.LastLogin > cutoff).GetValueOrDefault())
    End Function

    Public Function Has(a As Integer?, b As Integer) As Boolean
        If a >= b Then
            Return True
        End If

        Return (a < b).GetValueOrDefault()
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub OverrideRenamesTypeParameter()
            TestConversionCSharpToVisualBasic("public interface IV<out R> { R Num(int v); }
public abstract class Expr { public abstract R Accept<R>(IV<R> v); }
public class AddE : Expr { public Expr L, R; public override T Accept<T>(IV<T> v) => v.Num(1); }",
"Public Interface IV(Of Out R)

    Function Num(v As Integer) As R

End Interface

Public MustInherit Class Expr

    Public MustOverride Function Accept(Of R)(v As IV(Of R)) As R
End Class

Public Class AddE
    Inherits Expr

    Public L, R As Expr

    Public Overrides Function Accept(Of T)(v As IV(Of T)) As T
        Return v.Num(1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub GotoCaseAndDefault()
            TestConversionCSharpToVisualBasic("public enum OrderStatus { New, Paid, Shipped }
public class R
{
    public static void Handle(OrderStatus s, int n)
    {
        switch (s)
        {
            case OrderStatus.New when n == 0: break;
            case OrderStatus.New: n++; goto case OrderStatus.Paid;
            case OrderStatus.Paid: n += 2; break;
            case OrderStatus.Shipped: goto default;
            default: n = 0; break;
        }
        switch (n)
        {
            case 1: n = 5; goto case 2;
            case 2: n++; break;
        }
    }
}",
"Public Enum OrderStatus
    [New]
    Paid
    Shipped
End Enum

Public Class R

    Public Shared Sub Handle(s As OrderStatus, n As Integer)
        Select Case True
            Case s = OrderStatus.[New] AndAlso n = 0
            Case s = OrderStatus.[New]
                n += 1
                GoTo OrderStatusDot_Paid
            Case s = OrderStatus.Paid
OrderStatusDot_Paid:
                n += 2
            Case s = OrderStatus.Shipped
                GoTo _Select0_CaseDefault
            Case Else
_Select0_CaseDefault:
                n = 0
        End Select

        Select Case n
            Case 1
                n = 5
                GoTo _2
            Case 2
_2:
                n += 1
        End Select
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub AwaitInCatchBlock()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;
public class R
{
    public async Task RetryAsync(Func<Task> f, int n)
    {
        for (int i = 0; ; i++)
        {
            try { await f(); return; }
            catch (Exception) when (i < n) { await Task.Delay(1 << i); }
        }
    }
    public async Task<int> Load(Func<Task<int>> f)
    {
        try { return await f(); }
        catch (InvalidOperationException ex) { await Task.Delay(1); Console.WriteLine(ex.Message); return -1; }
        catch (ArgumentException) { return -2; }
        catch (Exception ex) when (ex.Message != null) { await Task.Yield(); throw; }
        finally { Console.WriteLine(""done""); }
    }
}",
"Imports System.Threading.Tasks

Public Class R

    Public Async Function RetryAsync(f As Func(Of Task), n As Integer) As Task
        Dim i As Integer = 0
        While True
            Dim caught As Exception = Nothing
            Try
                Await f()
                Return
            Catch __unusedException1__ As Exception When i < n
                caught = __unusedException1__
            End Try

            If caught IsNot Nothing Then
                Await Task.Delay(1 << i)
            End If

            i += 1
        End While
    End Function

    Public Async Function Load(f As Func(Of Task(Of Integer))) As Task(Of Integer)
        Try
            Dim caught1 As InvalidOperationException = Nothing
            Dim caught2 As Exception = Nothing
            Try
                Return Await f()
            Catch ex As InvalidOperationException
                caught1 = ex
            Catch __unusedArgumentException2__ As ArgumentException
                Return -2
            Catch ex As Exception When ex.Message IsNot Nothing
                caught2 = ex
            End Try

            If caught1 IsNot Nothing Then
                Await Task.Delay(1)
                Console.WriteLine(caught1.Message)
                Return -1
            End If

            If caught2 IsNot Nothing Then
                Await Task.Yield()
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(caught2).Throw()
            End If
        Finally
            Console.WriteLine(""done"")
        End Try
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AwaitInFinallyBlock()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;
public class R
{
    public async Task Run(Func<Task> f)
    {
        try { await f(); Console.WriteLine(""ok""); }
        finally { await Task.Delay(1); Console.WriteLine(""cleanup""); }
    }
    public async Task Both(Func<Task> f)
    {
        try { await f(); }
        catch (InvalidOperationException ex) { await Task.Delay(1); Console.WriteLine(ex.Message); }
        finally { await Task.Yield(); }
    }
    public async Task<int> Early(Func<Task<int>> f)
    {
        try { return await f(); }
        finally { await Task.Delay(1); }
    }
    public async Task<string> Pick(Func<Task<string>> f, bool b)
    {
        try
        {
            if (b) return ""early"";
            var s = await f();
            if (s == null) return null;
            Console.WriteLine(s);
        }
        catch (InvalidOperationException) { return ""bad""; }
        finally { await Task.Delay(1); }
        return ""end"";
    }
    public async Task Quit(Func<Task> f, bool b)
    {
        try { if (b) return; await f(); }
        finally { await Task.Yield(); }
        Console.WriteLine(""after"");
    }
}",
"Imports System.Threading.Tasks

Public Class R

    Public Async Function Run(f As Func(Of Task)) As Task
        Dim pending As Exception = Nothing
        Try
            Await f()
            Console.WriteLine(""ok"")
        Catch failure As Exception
            pending = failure
        End Try

        Await Task.Delay(1)
        Console.WriteLine(""cleanup"")
        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If
    End Function

    Public Async Function Both(f As Func(Of Task)) As Task
        Dim pending1 As Exception = Nothing
        Try
            Dim caught As InvalidOperationException = Nothing
            Try
                Await f()
            Catch ex As InvalidOperationException
                caught = ex
            End Try

            If caught IsNot Nothing Then
                Await Task.Delay(1)
                Console.WriteLine(caught.Message)
            End If
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        Await Task.Yield()
        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If
    End Function

    Public Async Function Early(f As Func(Of Task(Of Integer))) As Task(Of Integer)
        Dim returned As Boolean = False
        Dim result As Integer = Nothing
        Dim pending2 As Exception = Nothing
        Try
            result = Await f()
            returned = True
            Exit Try
        Catch failure2 As Exception
            pending2 = failure2
        End Try

        Await Task.Delay(1)
        If pending2 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
        End If

        If returned Then
            Return result
        End If
    End Function

    Public Async Function Pick(f As Func(Of Task(Of String)), b As Boolean) As Task(Of String)
        Dim returned1 As Boolean = False
        Dim result1 As String = Nothing
        Dim pending3 As Exception = Nothing
        Try
            Try
                If b Then
                    result1 = ""early""
                    returned1 = True
                    Exit Try
                End If

                Dim s As String = Await f()
                If s Is Nothing Then
                    result1 = Nothing
                    returned1 = True
                    Exit Try
                End If

                Console.WriteLine(s)
            Catch __unusedInvalidOperationException1__ As InvalidOperationException
                result1 = ""bad""
                returned1 = True
                Exit Try
            End Try
        Catch failure3 As Exception
            pending3 = failure3
        End Try

        Await Task.Delay(1)
        If pending3 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
        End If

        If returned1 Then
            Return result1
        End If

        Return ""end""
    End Function

    Public Async Function Quit(f As Func(Of Task), b As Boolean) As Task
        Dim returned2 As Boolean = False
        Dim pending4 As Exception = Nothing
        Try
            If b Then
                returned2 = True
                Exit Try
            End If

            Await f()
        Catch failure4 As Exception
            pending4 = failure4
        End Try

        Await Task.Yield()
        If pending4 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending4).Throw()
        End If

        If returned2 Then
            Return
        End If

        Console.WriteLine(""after"")
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UserDefinedIncrement()
            TestConversionCSharpToVisualBasic("public struct Counter
{
    public int Value;
    public Counter(int v) { Value = v; }
    public static Counter operator ++(Counter c) => new Counter(c.Value + 1);
    public static Counter operator --(Counter c) => new Counter(c.Value - 1);
}
public class User
{
    public Counter C;
    public Counter Prop { get; set; }
    public int Run()
    {
        var c = new Counter(1);
        c++;
        ++c;
        c--;
        var d = c++;
        var e = ++c;
        C++;
        Prop++;
        for (var i = new Counter(0); i.Value < 3; i++) { }
        return c.Value + d.Value + e.Value;
    }
}",
"Public Structure Counter

    Public Value As Integer
    Public Sub New(v As Integer)
        Value = v
    End Sub
    Public Shared Function op_Increment(c As Counter) As Counter
        Return New Counter(c.Value + 1)
    End Function
    Public Shared Function op_Decrement(c As Counter) As Counter
        Return New Counter(c.Value - 1)
    End Function

End Structure

Public Class User

    Public C As Counter

    Public Property Prop As Counter

    Public Function Run() As Integer
        Dim c1 As New Counter(1)
        c1 = Counter.op_Increment(c1)
        c1 = Counter.op_Increment(c1)
        c1 = Counter.op_Decrement(c1)
        Dim tempVar = c1
        c1 = Counter.op_Increment(c1)
        Dim d As Counter = tempVar
        c1 = Counter.op_Increment(c1)
        Dim e As Counter = c1
        C = Counter.op_Increment(C)
        Prop = Counter.op_Increment(Prop)
        Dim i = New Counter(0)
        While i.Value < 3
            i = Counter.op_Increment(i)
        End While

        Return c1.Value + d.Value + e.Value
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AsyncStreamIteratorAndForEach()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;
public class A
{
    public async IAsyncEnumerable<int> Numbers(int n)
    {
        for (int i = 0; i < n; i++)
        {
            await Task.Delay(1);
            yield return i;
        }
    }
    public async IAsyncEnumerable<string> Lines(Func<Task<string>> next)
    {
        while (true)
        {
            string line;
            try { line = await next(); }
            catch (InvalidOperationException) { yield break; }
            if (line == null) yield break;
            yield return line.Trim();
        }
    }
    public async Task<int> Sum()
    {
        int s = 0;
        await foreach (var x in Numbers(3)) s += x;
        return s;
    }
    public async Task<int> FirstOver(int limit)
    {
        await foreach (var x in Numbers(100))
        {
            if (x > 50) break;
            if (x > limit) return x;
        }
        return -1;
    }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class A

    Public Function Numbers(n As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To n - 1
                                                                       Await Task.Delay(1)
                                                                       Await channel.YieldAsync(i)
                                                                   Next
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Public Function Lines([next] As Func(Of Task(Of String))) As IAsyncEnumerable(Of String)
        Return New __AsyncStream(Of String)(Function(channel1Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of String)
                                                Dim channel1 As New __AsyncStreamEnumerator(Of String)()
                                                channel1.Start(Async Function() As Task
                                                                   While True
                                                                       Dim line As String
                                                                       Try
                                                                           line = Await [next]()
                                                                       Catch __unusedInvalidOperationException1__ As InvalidOperationException
                                                                           Return
                                                                       End Try

                                                                       If line Is Nothing Then
                                                                           Return
                                                                       End If

                                                                       Await channel1.YieldAsync(line.Trim())
                                                                   End While
                                                               End Function)
                                                Return channel1
                                            End Function)
    End Function

    Public Async Function Sum() As Task(Of Integer)
        Dim s = 0
        Dim messageEnumerator = Numbers(3).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim x = messageEnumerator.Current
                s += x
            End While
        Catch failure As Exception
            pending = failure
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        Return s
    End Function

    Public Async Function FirstOver(limit As Integer) As Task(Of Integer)
        Dim messageEnumerator1 = Numbers(100).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim returned As Boolean = False
        Dim result As Integer = Nothing
        Dim pending1 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim x = messageEnumerator1.Current
                If x > 50 Then
                    Exit While
                End If

                If x > limit Then
                    result = x
                    returned = True
                    Exit Try
                End If
            End While
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        If returned Then
            Return result
        End If

        Return -1
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub ListPatternVariables()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class L
{
    public static string Describe(int[] a) => a switch
    {
        [] => ""empty"",
        [var x] => $""one {x}"",
        [var x, var y] => $""two {x},{y}"",
        _ => $""many {a.Length}""
    };
    public static bool StartsWithOne(int[] a) => a is [1, ..];
    public static bool EndsWithTwo(int[] a) => a is [.., 2];
    public static bool IsPair(int[] a) => a is [_, _];
    public static int First(int[] a) { if (a is [var f, ..]) return f; return -1; }
    public static int Last(List<int> a) { if (a is [.., var l]) return l; return -1; }
    public static string Mid(int[] a)
    {
        switch (a)
        {
            case [1, 2, 3]: return ""123"";
            case [var h, .., var t] when h == t: return ""same ends"";
            case [> 5, ..]: return ""big start"";
            case [..]: return ""any"";
        }
    }
}",
"Imports System.Collections.Generic

Public Class L

    Public Shared Function Describe(a As Integer()) As String
        Dim tempVar As String
        Select Case True
            Case a IsNot Nothing AndAlso a.Length = 0
                tempVar = ""empty""
            Case a IsNot Nothing AndAlso a.Length = 1
                Dim x As Integer = a(0)
                tempVar = $""one {x}""
            Case a IsNot Nothing AndAlso a.Length = 2
                Dim x As Integer = a(0)
                Dim y As Integer = a(1)
                tempVar = $""two {x},{y}""
            Case Else
                tempVar = $""many {a.Length}""
        End Select

        Return tempVar
    End Function

    Public Shared Function StartsWithOne(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(0) = 1
    End Function

    Public Shared Function EndsWithTwo(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(a.Length - 1) = 2
    End Function

    Public Shared Function IsPair(a As Integer()) As Boolean
        Return a IsNot Nothing AndAlso a.Length = 2
    End Function

    Public Shared Function First(a As Integer()) As Integer
        Dim f As Integer = If(a IsNot Nothing AndAlso a.Length >= 1, a(0), Nothing)
        If a IsNot Nothing AndAlso a.Length >= 1 Then
            Return f
        End If

        Return -1
    End Function

    Public Shared Function Last(a As List(Of Integer)) As Integer
        Dim l1 As Integer = If(a IsNot Nothing AndAlso a.Count >= 1, a(a.Count - 1), Nothing)
        If a IsNot Nothing AndAlso a.Count >= 1 Then
            Return l1
        End If

        Return -1
    End Function

    Public Shared Function Mid(a As Integer()) As String
        Select Case True
            Case a IsNot Nothing AndAlso a.Length = 3 AndAlso a(0) = 1 AndAlso a(1) = 2 AndAlso a(2) = 3
                Return ""123""
            Case a IsNot Nothing AndAlso a.Length >= 2 AndAlso (a(0)) = (a(a.Length - 1))
                Dim h As Integer = a(0)
                Dim t As Integer = a(a.Length - 1)
                Return ""same ends""
            Case a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(0) > 5
                Return ""big start""
            Case a IsNot Nothing AndAlso a.Length >= 0
                Return ""any""
        End Select
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub CatchFilterPatternVariables()
            TestConversionCSharpToVisualBasic("using System;
using System.IO;
public class C
{
    public static int A(Action act)
    {
        try { act(); return 0; }
        catch (Exception ex) when (ex is IOException io && io.HResult == 5)
        { return io.HResult; }
    }
    public static string B(Action act)
    {
        try { act(); return """"; }
        catch (Exception ex) when (ex.InnerException is ArgumentException ae)
        { return ae.ParamName; }
        catch (Exception ex) when (ex.Message is string m && m.Length > 3)
        { return m; }
    }
}",
"Imports System.IO

Public Class C

    Public Shared Function A(act As Action) As Integer
        Try
            act()
            Return 0
        Catch ex As Exception When (TryCast(ex, IOException)) IsNot Nothing AndAlso (TryCast(ex, IOException)).HResult = 5
            Dim io As IOException = TryCast(ex, IOException)
            Return io.HResult
        End Try
    End Function

    Public Shared Function B(act As Action) As String
        Try
            act()
            Return """"
        Catch ex As Exception When (TryCast(ex.InnerException, ArgumentException)) IsNot Nothing
            Dim ae As ArgumentException = TryCast(ex.InnerException, ArgumentException)
            Return ae.ParamName
        Catch ex As Exception When (TryCast(ex.Message, String)) IsNot Nothing AndAlso (TryCast(ex.Message, String)).Length > 3
            Dim m As String = TryCast(ex.Message, String)
            Return m
        End Try
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedWraparound()
            TestConversionCSharpToVisualBasic("using System;
public class U
{
    public static int Hash(string s)
    {
        int h = 17;
        foreach (char c in s)
            h = unchecked(h * 31 + c);
        return h;
    }
    public static uint Wrap(uint a, uint b)
    {
        unchecked
        {
            uint r = a * b;
            r += 5;
            return r;
        }
    }
    public static int Cast(long v) => unchecked((int)v);
    public static byte Narrow(int v) { unchecked { return (byte)v; } }
    public static int Const() => unchecked((int)0xFFFFFFFF);
    public static uint Neg() => unchecked((uint)-1);
    public static long UL(ulong v) => unchecked((long)v);
    public static ulong LU(int v) => unchecked((ulong)v);
    public static int Mul(int a, int b, int c) => unchecked(a * b * c);
    public static int Compound(int a)
    {
        unchecked { a *= 65536; a += int.MaxValue; return a; }
    }
    public static long Wide(long a, long b) { unchecked { return a * b; } }
    public static void Main()
    {
        Console.WriteLine(Hash(""hello world, this is long""));
        Console.WriteLine(Wrap(4000000000, 3));
        Console.WriteLine(Cast(5000000000L) + "" "" + Cast(-5000000000L) + "" "" + Cast(long.MinValue));
        Console.WriteLine(Narrow(300) + "" "" + Narrow(-1));
        Console.WriteLine(Const() + "" "" + Neg() + "" "" + UL(ulong.MaxValue) + "" "" + LU(-2));
        Console.WriteLine(Mul(100000, 100000, 100000) + "" "" + Mul(int.MinValue, -1, 1));
        Console.WriteLine(Compound(70000) + "" "" + Compound(3));
        Console.WriteLine(Wide(3, 4));
    }
}",
"Public Class U

    Public Shared Function Hash(s As String) As Integer
        Dim h = 17
        For Each c In s
            h = CInt((((CLng(CInt((((CLng(h) * 31) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)) + AscW(c)) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Next

        Return h
    End Function

    Public Shared Function Wrap(a As UInteger, b As UInteger) As UInteger
        Dim r As UInteger = CUInt((CULng(a) * b) And &HFFFFFFFFUL)
        r = CUInt((CLng(r) + 5UI) And &HFFFFFFFFL)
        Return r
    End Function

    Public Shared Function Cast(v As Long) As Integer
        Return CInt(((CLng(v) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Function

    Public Shared Function Narrow(v As Integer) As Byte
        Return CByte((CLng(v) And &HFFL))
    End Function

    Public Shared Function [Const]() As Integer
        Return -1
    End Function

    Public Shared Function Neg() As UInteger
        Return 4294967295UI
    End Function

    Public Shared Function UL(v As ULong) As Long
        Return System.BitConverter.ToInt64(System.BitConverter.GetBytes(v), 0)
    End Function

    Public Shared Function LU(v As Integer) As ULong
        Return System.BitConverter.ToUInt64(System.BitConverter.GetBytes(CLng(v)), 0)
    End Function

    Public Shared Function Mul(a As Integer, b As Integer, c As Integer) As Integer
        Return CInt((((CLng(CInt((((CLng(a) * b) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)) * c) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Function

    Public Shared Function Compound(a As Integer) As Integer
        a = CInt((((CLng(a) * 65536) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        a = CInt((((CLng(a) + Integer.MaxValue) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Return a
    End Function

    Public Shared Function Wide(a As Long, b As Long) As Long
        Return System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(a) * b) And &HFFFFFFFFFFFFFFFFUL)), 0)
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Hash(""hello world, this is long""))
        Console.WriteLine(Wrap(4000000000UI, 3UI))
        Console.WriteLine(Cast(5000000000L) & "" "" & Cast(-5000000000L) & "" "" & Cast(Long.MinValue))
        Console.WriteLine(Narrow(300) & "" "" & Narrow(-1))
        Console.WriteLine([Const]() & "" "" & Neg() & "" "" & UL(ULong.MaxValue) & "" "" & LU(-2))
        Console.WriteLine(Mul(100000, 100000, 100000) & "" "" & Mul(Integer.MinValue, -1, 1))
        Console.WriteLine(Compound(70000) & "" "" & Compound(3))
        Console.WriteLine(Wide(3, 4))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub TrueFalseOperators()
            TestConversionCSharpToVisualBasic("using System;
public struct Tri
{
    private readonly int v;
    public Tri(int v) { this.v = v; }
    public static bool operator true(Tri t) => t.v > 0;
    public static bool operator false(Tri t) => t.v < 0;
    public static Tri operator &(Tri a, Tri b) => new Tri(Math.Min(a.v, b.v));
    public static Tri operator |(Tri a, Tri b) => new Tri(Math.Max(a.v, b.v));
    public static Tri operator !(Tri a) => new Tri(-a.v);
    public override string ToString() => v.ToString();
}
public class T
{
    public static Tri Both(Tri a, Tri b) => a && b;
    public static Tri Either(Tri a, Tri b) => a || b;
    public static string Pick(Tri a, Tri b)
    {
        if (a && b) return ""both"";
        if (a || b) return ""some"";
        while (a) { a = new Tri(0); }
        return !a ? ""no"" : ""maybe"";
    }
    public static Tri Chain(Tri a, Tri b, Tri c) => a && b && c;
}",
"Public Structure Tri

    Private ReadOnly v As Integer
    Public Sub New(v As Integer)
        Me.v = v
    End Sub
    Public Shared Operator IsTrue(t As Tri) As Boolean
        Return t.v > 0
    End Operator
    Public Shared Operator IsFalse(t As Tri) As Boolean
        Return t.v < 0
    End Operator
    Public Shared Operator And(a As Tri, b As Tri) As Tri
        Return New Tri(Math.Min(a.v, b.v))
    End Operator
    Public Shared Operator Or(a As Tri, b As Tri) As Tri
        Return New Tri(Math.Max(a.v, b.v))
    End Operator
    Public Shared Operator Not(a As Tri) As Tri
        Return New Tri(-a.v)
    End Operator
    Public Overrides Function ToString() As String
        Return v.ToString()
    End Function

End Structure

Public Class T

    Public Shared Function Both(a As Tri, b As Tri) As Tri
        Return a AndAlso b
    End Function

    Public Shared Function Either(a As Tri, b As Tri) As Tri
        Return a OrElse b
    End Function

    Public Shared Function Pick(a As Tri, b As Tri) As String
        If a AndAlso b Then
            Return ""both""
        End If

        If a OrElse b Then
            Return ""some""
        End If

        While a
            a = New Tri(0)
        End While

        Return If(Not a, ""no"", ""maybe"")
    End Function

    Public Shared Function Chain(a As Tri, b As Tri, c As Tri) As Tri
        Return a AndAlso b AndAlso c
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub RefReturns()
            TestConversionCSharpToVisualBasic("using System;
public struct P { public int X; public int Y; }
public class R
{
    private int[] data = new int[4];
    private P[] points = new P[3];
    private int single;
    public ref int At(int i) { return ref data[i]; }
    public ref int Single => ref single;
    public ref readonly int Peek(int i) => ref data[i];
    public ref P PointAt(int i) => ref points[i];
    public void Use()
    {
        At(1) = 5;
        At(2)++;
        At(3) += 7;
        ref int slot = ref At(0);
        slot = 9;
        slot += 2;
        Single = 3;
        ref int s = ref Single;
        s++;
        for (int i = 0; i < points.Length; i++)
        {
            ref P p = ref points[i];
            p.X = i;
            p.Y = i * 2;
        }
        ref var q = ref points[1];
        q.X += 100;
    }
    public string Dump() => string.Join("","", data) + ""|"" + single + ""|"" + points[1].X + "","" + points[2].Y;
    public static void Main()
    {
        var r = new R();
        r.Use();
        Console.WriteLine(r.Dump() + "" "" + r.Peek(1));
    }
}",
"Public Structure P

    Public X As Integer
    Public Y As Integer

End Structure

Public Class R

    Public Sub At_Set(i As Integer, value As Integer)
        data(i) = value
    End Sub

    Public Sub PointAt_Set(i As Integer, value As P)
        points(i) = value
    End Sub

    Private data As Integer() = New Integer(3) {}

    Private points As P() = New P(2) {}

    Private _single As Integer

    Public Function At(i As Integer) As Integer
        Return data(i)
    End Function

    Public Property [Single] As Integer
        Get
            Return _single
        End Get

        Set(value As Integer)
            _single = value
        End Set
    End Property

    Public Function Peek(i As Integer) As Integer
        Return data(i)
    End Function

    Public Function PointAt(i As Integer) As P
        Return points(i)
    End Function

    Public Sub Use()
        At_Set(1, 5)
        At_Set(2, At(2) + 1)
        At_Set(3, At(3) + 7)
        ' slot stands for At(0) below, Visual Basic has no ref locals

        At_Set(0, 9)
        At_Set(0, At(0) + 2)
        [Single] = 3
        ' s stands for Single below, Visual Basic has no ref locals

        [Single] += 1
        For i As Integer = 0 To points.Length - 1
            ' p stands for points[i] below, Visual Basic has no ref locals

            points(i).X = i
            points(i).Y = i * 2
        Next

        ' q stands for points[1] below, Visual Basic has no ref locals

        points(1).X += 100
    End Sub

    Public Function Dump() As String
        Return String.Join("","", data) & ""|"" & _single & ""|"" & points(1).X & "","" & points(2).Y
    End Function

    Public Shared Sub Main()
        Dim r1 As New R
        r1.Use()
        Console.WriteLine(r1.Dump() & "" "" & r1.Peek(1))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub PositionalPatternVariables()
            TestConversionCSharpToVisualBasic("using System;
public readonly record struct Pt(int X, int Y);
public class Shape { public int W; public int H; public void Deconstruct(out int w, out int h) { w = W; h = H; } }
public class T
{
    public static string A(Pt p) => p switch
    {
        (0, 0) => ""origin"",
        (var x, 0) => $""on x {x}"",
        (0, var y) => $""on y {y}"",
        (var x, var y) when x == y => $""diag {x}"",
        (int x, int y) => $""pt {x},{y}""
    };
    public static int B(Pt p) { if (p is (var x, var y)) return x + y; return 0; }
    public static int C(Pt p) { if (p is { X: var x, Y: > 0 }) return x; return -1; }
    public static string D(object o)
    {
        switch (o)
        {
            case Pt(var x, var y) when x > y: return ""wide "" + x;
            case Pt { X: var a } : return ""pt "" + a;
            case Shape(var w, var h): return $""shape {w}x{h}"";
            default: return ""other"";
        }
    }
    public static string E(Shape s) => s is Shape { W: var w, H: var h } ? $""{w}:{h}"" : ""none"";
    public static string F(Pt p) => p is (var x, var y) && x > y ? ""gt"" : ""le"";
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Imports System.Runtime.InteropServices

Public Structure Pt

    Public Property X As Integer
    Public Property Y As Integer
    Sub New(X As Integer, Y As Integer)
        Me.X = X
        Me.Y = Y
    End Sub
    Public Overrides Function Equals(anotherObject As Object) As Boolean
        If Not TypeOf anotherObject Is Pt Then Return False
        Return Me.Equals(DirectCast(anotherObject, Pt))
    End Function
    Public Overloads Function Equals(anotherRecord As Pt) As Boolean
        If Not Object.Equals(Me.X, anotherRecord.X) Then Return False
        If Not Object.Equals(Me.Y, anotherRecord.Y) Then Return False
        Return True
    End Function
    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.X, Me.Y)
    End Function
    Public Overrides Function ToString() As String
        Return $""Pt {{ X = {Me.X}, Y = {Me.Y} }}""
    End Function

End Structure

Public Class Shape

    Public W As Integer

    Public H As Integer

    Public Sub Deconstruct(<Out> ByRef w1 As Integer, <Out> ByRef h1 As Integer)
        w1 = W
        h1 = H
    End Sub
End Class

Public Class T

    Public Shared Function A(p As Pt) As String
        Dim tempVar As String
        Select Case True
            Case p.X = 0 AndAlso p.Y = 0
                tempVar = ""origin""
            Case p.Y = 0
                Dim x As Integer = p.X
                tempVar = $""on x {x}""
            Case p.X = 0
                Dim y As Integer = p.Y
                tempVar = $""on y {y}""
            Case (p.X) = (p.Y)
                Dim x As Integer = p.X
                Dim y As Integer = p.Y
                tempVar = $""diag {x}""
            Case Else
                Dim x As Integer = p.X
                Dim y As Integer = p.Y
                tempVar = $""pt {x},{y}""
        End Select

        Return tempVar
    End Function

    Public Shared Function B(p As Pt) As Integer
        Dim x As Integer = p.X
        Dim y As Integer = p.Y
        If True Then
            Return x + y
        End If

        Return 0
    End Function

    Public Shared Function C(p As Pt) As Integer
        Dim x As Integer = p.X
        If p.Y > 0 Then
            Return x
        End If

        Return -1
    End Function

    Public Shared Function D(o As Object) As String
        Dim deconstructedW As Integer
        Dim deconstructedH As Integer
        If TypeOf o Is Shape Then DirectCast(o, Shape).Deconstruct(deconstructedW, deconstructedH)
        Select Case True
            Case TypeOf o Is Pt AndAlso (DirectCast(o, Pt).X) > (DirectCast(o, Pt).Y)
                Dim x As Integer = DirectCast(o, Pt).X
                Dim y As Integer = DirectCast(o, Pt).Y
                Return ""wide "" & x
            Case TypeOf o Is Pt
                Dim a1 As Integer = DirectCast(o, Pt).X
                Return ""pt "" & a1
            Case TypeOf o Is Shape
                Dim w As Integer = deconstructedW
                Dim h As Integer = deconstructedH
                Return $""shape {w}x{h}""
            Case Else
                Return ""other""
        End Select
    End Function

    Public Shared Function E(s As Shape) As String
        Dim w As Integer = If(TypeOf s Is Shape, s.W, Nothing)
        Dim h As Integer = If(TypeOf s Is Shape, s.H, Nothing)
        Return If(TypeOf s Is Shape, $""{w}:{h}"", ""none"")
    End Function

    Public Shared Function F(p As Pt) As String
        Dim x As Integer = p.X
        Dim y As Integer = p.Y
        Return If((True) AndAlso x > y, ""gt"", ""le"")
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub TypedTupleDeconstruct()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class T
{
    static (int, string) Get() => (1, ""a"");
    static (int Id, string Name) Named() => (2, ""b"");
    public static void Main()
    {
        (int a, string b) = Get();
        Console.WriteLine(a + b);
        (int id, string name) = Named();
        Console.WriteLine(id + name);
        int x; string y;
        (x, y) = Get();
        Console.WriteLine(x + y);
        (var p, var q) = Get();
        Console.WriteLine(p + q);
        var (r, s) = Get();
        Console.WriteLine(r + s);
        (long big, object o) = Get();
        Console.WriteLine(big + "" "" + o);
        foreach ((int k, string v) in new List<(int, string)> { (1, ""x""), (2, ""y"") })
            Console.WriteLine(k + v);
        (int m, (string n, double d)) = (5, (""z"", 1.5));
        Console.WriteLine(m + n + d);
        (x, y) = (y.Length, x.ToString());
        Console.WriteLine(x + y);
    }
}",
"Imports System.Collections.Generic

Public Class T

    Private Shared Function [Get]() As (Integer, String)
        Return (1, ""a"")
    End Function

    Private Shared Function Named() As (Id As Integer, Name As String)
        Return (2, ""b"")
    End Function

    Public Shared Sub Main()

        Dim TupleTempVar As (Item1 As Integer, Item2 As String) = [Get]() :
        Dim a As Integer = TupleTempVar.item1 :
        Dim b As String = TupleTempVar.item2
        Console.WriteLine(a & b)

        Dim TupleTempVar1 As (Id As Integer, Name As String) = Named() :
        Dim id1 As Integer = TupleTempVar1.item1 :
        Dim name1 As String = TupleTempVar1.item2
        Console.WriteLine(id1 & name1)
        Dim x As Integer
        Dim y As String

        Dim TupleTempVar2 As (Item1 As Integer, Item2 As String) = [Get]() :
        x = TupleTempVar2.item1 :
        y = TupleTempVar2.item2
        Console.WriteLine(x & y)

        Dim TupleTempVar3 As (Item1 As Integer, Item2 As String) = [Get]() :
        Dim p As Integer = TupleTempVar3.item1 :
        Dim q As String = TupleTempVar3.item2
        Console.WriteLine(p & q)

        Dim TupleTempVar4 = [Get]()
        Dim r = TupleTempVar4.item1
        Dim s = TupleTempVar4.item2
        Console.WriteLine(r & s)

        Dim TupleTempVar5 As (Item1 As Integer, Item2 As String) = [Get]() :
        Dim big As Long = TupleTempVar5.item1 :
        Dim o As Object = TupleTempVar5.item2
        Console.WriteLine(big & "" "" & Convert.ToString(o))
        For Each tempTuple As (k As Integer, v As String) In New List(Of (Integer, String)) From {(1, ""x""), (2, ""y"")}
            Dim k = tempTuple.k, v = tempTuple.v
            Console.WriteLine(k & v)
        Next

        Dim TupleTempVar6 As (Item1 As Integer, Item2 As (Item1 As String, Item2 As Double)) = (5, (""z"", 1.5))
        Dim m As Integer = TupleTempVar6.Item1
        Dim n As String = TupleTempVar6.Item2.Item1
        Dim d As Double = TupleTempVar6.Item2.Item2
        Console.WriteLine(m & n & d)

        Dim TupleTempVar7 As (Item1 As Integer, Item2 As String) = (y.Length, x.ToString()) :
        x = TupleTempVar7.item1 :
        y = TupleTempVar7.item2
        Console.WriteLine(x & y)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ObjectStringEquality()
            TestConversionCSharpToVisualBasic("using System;
public class T
{
    static object Make(string s) => s;
    public static void Main()
    {
        object a = ""hi"";
        string b = new string(""hi"".ToCharArray());
        object c = b;
        Console.WriteLine(a == b);
        Console.WriteLine(b == a);
        Console.WriteLine(a != b);
        Console.WriteLine(a == c);
        Console.WriteLine(a.Equals(b));
        Console.WriteLine(a == ""hi"");
        Console.WriteLine(""hi"" == a);
        Console.WriteLine(Make(b) == b);
        Console.WriteLine(a == null);
        Console.WriteLine(b == null);
        object n = null;
        Console.WriteLine(n == b);
        Console.WriteLine(object.ReferenceEquals(a, b));
        if (a == b) Console.WriteLine(""eq""); else Console.WriteLine(""ne"");
        object i1 = 5, i2 = 5;
        Console.WriteLine(i1 == i2);
        Console.WriteLine(i1 != i2);
    }
}",
"Public Class T

    Private Shared Function Make(s As String) As Object
        Return s
    End Function

    Public Shared Sub Main()
        Dim a As Object = ""hi""
        Dim b As New String(""hi"".ToCharArray())
        Dim c As Object = b
        Console.WriteLine(a Is b)
        Console.WriteLine(b Is a)
        Console.WriteLine(a IsNot b)
        Console.WriteLine(a Is c)
        Console.WriteLine(a.Equals(b))
        Console.WriteLine(a Is ""hi"")
        Console.WriteLine(""hi"" Is a)
        Console.WriteLine(Make(b) Is b)
        Console.WriteLine(a Is Nothing)
        Console.WriteLine(b Is Nothing)
        Dim n As Object = Nothing
        Console.WriteLine(n Is b)
        Console.WriteLine(Object.ReferenceEquals(a, b))
        If a Is b Then
            Console.WriteLine(""eq"")
        Else
            Console.WriteLine(""ne"")
        End If

        Dim i1 As Object = 5, i2 As Object = 5
        Console.WriteLine(i1 Is i2)
        Console.WriteLine(i1 IsNot i2)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub NullableLiftedEquality()
            TestConversionCSharpToVisualBasic("using System;
public class T
{
    static int? Get(int? v) => v;
    public static void Main()
    {
        int? a = null, b = null, c = 5, d = 5, e = 6;
        int f = 5;
        Console.WriteLine(a == b);
        Console.WriteLine(a != b);
        Console.WriteLine(a == c);
        Console.WriteLine(a != c);
        Console.WriteLine(c == d);
        Console.WriteLine(c != e);
        Console.WriteLine(c == f);
        Console.WriteLine(f != c);
        Console.WriteLine(a == f);
        Console.WriteLine(a != f);
        Console.WriteLine(a == null);
        Console.WriteLine(c != null);
        Console.WriteLine(a < c);
        Console.WriteLine(a > c);
        Console.WriteLine(c <= d);
        Console.WriteLine(a >= a);
        Console.WriteLine(Get(a) == Get(b));
        if (a == c) Console.WriteLine(""yes""); else Console.WriteLine(""no"");
        bool? p = null, q = true;
        Console.WriteLine(p == q);
        Console.WriteLine(p != q);
        Console.WriteLine(p == null);
        Console.WriteLine(q == true);
        Console.WriteLine(p == false);
        DateTime? t1 = null, t2 = null;
        Console.WriteLine(t1 == t2);
        double? x = null, y = 1.5;
        Console.WriteLine(x == y);
        Console.WriteLine(x != y);
        Console.WriteLine(x < y);
        string s = ""a"";
        Console.WriteLine(c == f + 0);
        Console.WriteLine(a + 1 == null);
        Console.WriteLine((c + 1) == 6);
    }
}",
"Public Class T

    Private Shared Function [Get](v As Integer?) As Integer?
        Return v
    End Function

    Public Shared Sub Main()
        Dim a As Integer? = Nothing, b As Integer? = Nothing, c As Integer? = 5, d As Integer? = 5, e As Integer? = 6
        Dim f = 5
        Console.WriteLine(Nullable.Equals(Of Integer)(a, b))
        Console.WriteLine(Not Nullable.Equals(Of Integer)(a, b))
        Console.WriteLine(Nullable.Equals(Of Integer)(a, c))
        Console.WriteLine(Not Nullable.Equals(Of Integer)(a, c))
        Console.WriteLine(Nullable.Equals(Of Integer)(c, d))
        Console.WriteLine(Not Nullable.Equals(Of Integer)(c, e))
        Console.WriteLine(Nullable.Equals(Of Integer)(c, f))
        Console.WriteLine(Not Nullable.Equals(Of Integer)(f, c))
        Console.WriteLine(Nullable.Equals(Of Integer)(a, f))
        Console.WriteLine(Not Nullable.Equals(Of Integer)(a, f))
        Console.WriteLine(a Is Nothing)
        Console.WriteLine(c IsNot Nothing)
        Console.WriteLine((a < c).GetValueOrDefault())
        Console.WriteLine((a > c).GetValueOrDefault())
        Console.WriteLine((c <= d).GetValueOrDefault())
        Console.WriteLine((a >= a).GetValueOrDefault())
        Console.WriteLine(Nullable.Equals(Of Integer)([Get](a), [Get](b)))
        If Nullable.Equals(Of Integer)(a, c) Then
            Console.WriteLine(""yes"")
        Else
            Console.WriteLine(""no"")
        End If

        Dim p As Boolean? = Nothing, q As Boolean? = True
        Console.WriteLine(Nullable.Equals(Of Boolean)(p, q))
        Console.WriteLine(Not Nullable.Equals(Of Boolean)(p, q))
        Console.WriteLine(p Is Nothing)
        Console.WriteLine(Nullable.Equals(Of Boolean)(q, True))
        Console.WriteLine(Nullable.Equals(Of Boolean)(p, False))
        Dim t1 As DateTime? = Nothing, t2 As DateTime? = Nothing
        Console.WriteLine(Nullable.Equals(Of System.DateTime)(t1, t2))
        Dim x As Double? = Nothing, y As Double? = 1.5
        Console.WriteLine(Nullable.Equals(Of Double)(x, y))
        Console.WriteLine(Not Nullable.Equals(Of Double)(x, y))
        Console.WriteLine((x < y).GetValueOrDefault())
        Dim s = ""a""
        Console.WriteLine(Nullable.Equals(Of Integer)(c, f + 0))
        Console.WriteLine(a + 1 Is Nothing)
        Console.WriteLine(Nullable.Equals(Of Integer)((c + 1), 6))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DefaultInterfaceMembers()
            TestConversionCSharpToVisualBasic("using System;
public interface ILogger
{
    string Name { get; }
    void Log(string m) => Console.WriteLine(Name + "": "" + m);
    void Warn(string m) { Log(""WARN "" + m); }
    string Prefix => ""["" + Name + ""]"";
    int Level { get { return 1; } }
    void Abstract();
}
public class Plain : ILogger
{
    public string Name => ""plain"";
    public void Abstract() { Console.WriteLine(""abstract""); }
}
public class Over : ILogger
{
    public string Name => ""over"";
    public void Abstract() { }
    public void Log(string m) { Console.WriteLine(""custom "" + m); }
}
public struct Boxed : ILogger
{
    public string Name => ""boxed"";
    public void Abstract() { }
}
public class Derived : Plain { }
public class T
{
    public static void Main()
    {
        ILogger p = new Plain();
        p.Log(""hi"");
        p.Warn(""careful"");
        Console.WriteLine(p.Prefix + p.Level);
        p.Abstract();
        ILogger o = new Over();
        o.Log(""x"");
        o.Warn(""y"");
        ILogger st = new Boxed();
        st.Log(""struct"");
        Console.WriteLine(st.Prefix);
        ILogger d = new Derived();
        d.Warn(""derived"");
        Console.WriteLine(d.Level);
    }
}",
"Public Interface ILogger

    ReadOnly Property Name As String
    Sub Log(m As String)
    Sub Warn(m As String)
    ReadOnly Property Prefix As String
    ReadOnly Property Level As Integer
    Sub Abstract()

End Interface

Public Class Plain
    Implements ILogger

    Public ReadOnly Property Name As String Implements ILogger.Name
        Get
            Return ""plain""
        End Get
    End Property

    Public Sub Abstract() Implements ILogger.Abstract
        Console.WriteLine(""abstract"")
    End Sub

    Public Sub Log(m As String) Implements ILogger.Log
        Call Console.WriteLine(Name & "": "" & m)
    End Sub

    Public Sub Warn(m As String) Implements ILogger.Warn
        Log(""WARN "" & m)
    End Sub

    Public ReadOnly Property Prefix As String Implements ILogger.Prefix
        Get
            Return ""["" & Name & ""]""
        End Get
    End Property

    Public ReadOnly Property Level As Integer Implements ILogger.Level
        Get
            Return 1
        End Get
    End Property
End Class

Public Class Over
    Implements ILogger

    Public ReadOnly Property Name As String Implements ILogger.Name
        Get
            Return ""over""
        End Get
    End Property

    Public Sub Abstract() Implements ILogger.Abstract
    End Sub

    Public Sub Log(m As String) Implements ILogger.Log
        Console.WriteLine(""custom "" & m)
    End Sub

    Public Sub Warn(m As String) Implements ILogger.Warn
        Log(""WARN "" & m)
    End Sub

    Public ReadOnly Property Prefix As String Implements ILogger.Prefix
        Get
            Return ""["" & Name & ""]""
        End Get
    End Property

    Public ReadOnly Property Level As Integer Implements ILogger.Level
        Get
            Return 1
        End Get
    End Property
End Class

Public Structure Boxed
    Implements ILogger

    Public ReadOnly Property Name As String Implements ILogger.Name
        Get
            Return ""boxed""
        End Get
    End Property
    Public Sub Abstract() Implements ILogger.Abstract
    End Sub

    Public Sub Log(m As String) Implements ILogger.Log
        Call Console.WriteLine(Name & "": "" & m)
    End Sub

    Public Sub Warn(m As String) Implements ILogger.Warn
        Log(""WARN "" & m)
    End Sub

    Public ReadOnly Property Prefix As String Implements ILogger.Prefix
        Get
            Return ""["" & Name & ""]""
        End Get
    End Property

    Public ReadOnly Property Level As Integer Implements ILogger.Level
        Get
            Return 1
        End Get
    End Property

End Structure

Public Class Derived
    Inherits Plain

End Class

Public Class T

    Public Shared Sub Main()
        Dim p As ILogger = New Plain
        p.Log(""hi"")
        p.Warn(""careful"")
        Console.WriteLine(p.Prefix & p.Level)
        p.Abstract()
        Dim o As ILogger = New Over
        o.Log(""x"")
        o.Warn(""y"")
        Dim st As ILogger = New Boxed
        st.Log(""struct"")
        Console.WriteLine(st.Prefix)
        Dim d As ILogger = New Derived
        d.Warn(""derived"")
        Console.WriteLine(d.Level)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub StaticInterfaceMembers()
            TestConversionCSharpToVisualBasic("using System;
namespace Demo
{
    public interface ILogger
    {
        const int MaxLevel = 3;
        static string Tag = ""tag"";
        static int Count { get; set; } = 10;
        string Name { get; }
        void Log(string m) => Console.WriteLine(Tag + "":"" + Name + "":"" + m + "":"" + Count);
        static string Describe() => ""ILogger "" + Tag + MaxLevel;
        static ILogger Create(string label) => new Named(label);
        static void Bump() { Count++; Tag = Tag + ""!""; }
    }
    public class Named : ILogger
    {
        public Named(string label) { Name = label; }
        public string Name { get; }
    }
    public class T
    {
        public static void Main()
        {
            Console.WriteLine(ILogger.Describe());
            ILogger l = ILogger.Create(""x"");
            l.Log(""hi"");
            ILogger.Bump();
            ILogger.Count += 5;
            Console.WriteLine(ILogger.Count + "" "" + ILogger.Tag + "" "" + ILogger.MaxLevel);
            l.Log(""again"");
            Console.WriteLine(Demo.ILogger.Describe());
        }
    }
}",
"Namespace Demo

    Public Interface ILogger

        ReadOnly Property Name As String
        Sub Log(m As String)

    End Interface

    Public NotInheritable Class ILoggerStatics

        Public Const MaxLevel As Integer = 3

        Public Shared Tag As String = ""tag""

        Shared Property Count As Integer = 10

        Shared Function Describe() As String
            Return ""ILogger "" & ILoggerStatics.Tag & ILoggerStatics.MaxLevel
        End Function

        Shared Function Create(label As String) As ILogger
            Return New Named(label)
        End Function

        Shared Sub Bump()
            ILoggerStatics.Count += 1
            ILoggerStatics.Tag = ILoggerStatics.Tag & ""!""
        End Sub
    End Class

    Public Class Named
        Implements ILogger

        Public Sub New(label As String)
            Name = label
        End Sub

        Public ReadOnly Property Name As String Implements Demo.ILogger.Name

        Public Sub Log(m As String) Implements Demo.ILogger.Log
            Call Console.WriteLine(ILoggerStatics.Tag & "":"" & Name & "":"" & m & "":"" & ILoggerStatics.Count)
        End Sub
    End Class

    Public Class T

        Public Shared Sub Main()
            Console.WriteLine(ILoggerStatics.Describe())
            Dim l = ILoggerStatics.Create(""x"")
            l.Log(""hi"")
            ILoggerStatics.Bump()
            ILoggerStatics.Count += 5
            Console.WriteLine(ILoggerStatics.Count & "" "" & ILoggerStatics.Tag & "" "" & ILoggerStatics.MaxLevel)
            l.Log(""again"")
            Console.WriteLine(Demo.ILoggerStatics.Describe())
        End Sub
    End Class
End Namespace")
        End Sub

        <Fact>
        Public Shared Sub ConstructorParameterHidesProperty()
            TestConversionCSharpToVisualBasic("using System;
public class Named
{
    private readonly string tag;
    public Named(string name, string Tag2)
    {
        Name = name;
        tag = Tag2;
    }
    public string Name { get; }
    public string Describe() => Name + tag;
    public static void Main() { Console.WriteLine(new Named(""a"", ""b"").Describe()); }
}",
"Public Class Named

    Private ReadOnly tag As String

    Public Sub New(name1 As String, Tag2 As String)
        Me.Name = name1
        tag = Tag2
    End Sub

    Public ReadOnly Property Name As String

    Public Function Describe() As String
        Return Name & tag
    End Function

    Public Shared Sub Main()
        Console.WriteLine(New Named(""a"", ""b"").Describe())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DeconstructPatterns()
            TestConversionCSharpToVisualBasic("using System;

public class Point
{
    public int X { get; }
    public int Y { get; }
    public Point(int x, int y) { X = x; Y = y; }
    public void Deconstruct(out int a, out int b) { a = X; b = Y; }
}

public class Program
{
    public static string Describe(Point p)
    {
        if (p is (0, 0))
            return ""origin"";
        if (p is (var a, 0))
            return ""on x axis at "" + a;
        if (p is (> 5, var b) && b > 1)
            return ""far right, b="" + b;
        return ""other"";
    }

    public static string Switch(Point p)
    {
        switch (p)
        {
            case (0, 0): return ""origin"";
            case (var a, var b) when a == b: return ""diagonal "" + a;
            case (var a, _): return ""x="" + a;
        }
        return ""none"";
    }

    public static string Expr(Point p) => p switch
    {
        (0, 0) => ""origin"",
        (1, var y) => ""one,"" + y,
        (var x, var y) when x > y => ""below "" + x,
        _ => ""other""
    };

    public static void Main()
    {
        foreach (var p in new[] { new Point(0, 0), new Point(3, 0), new Point(7, 2), new Point(4, 4), new Point(1, 9), new Point(9, 2), new Point(2, 5) })
            Console.WriteLine(Describe(p) + "" | "" + Switch(p) + "" | "" + Expr(p));
    }
}",
"Imports System.Runtime.InteropServices

Public Class Point

    Public ReadOnly Property X As Integer

    Public ReadOnly Property Y As Integer

    Public Sub New(x1 As Integer, y1 As Integer)
        Me.X = x1
        Me.Y = y1
    End Sub

    Public Sub Deconstruct(<Out> ByRef a As Integer, <Out> ByRef b As Integer)
        a = X
        b = Y
    End Sub
End Class

Public Class Program

    Public Shared Function Describe(p As Point) As String
        Dim deconstructedA As Integer
        Dim deconstructedB As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA, deconstructedB)
        If p IsNot Nothing AndAlso deconstructedA = 0 AndAlso deconstructedB = 0 Then
            Return ""origin""
        End If

        Dim deconstructedA1 As Integer
        Dim deconstructedB1 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA1, deconstructedB1)
        Dim a As Integer = If(p IsNot Nothing, deconstructedA1, Nothing)
        If p IsNot Nothing AndAlso deconstructedB1 = 0 Then
            Return ""on x axis at "" & a
        End If

        Dim deconstructedA2 As Integer
        Dim deconstructedB2 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA2, deconstructedB2)
        Dim b As Integer = If(p IsNot Nothing AndAlso deconstructedA2 > 5, deconstructedB2, Nothing)
        If (p IsNot Nothing AndAlso deconstructedA2 > 5) AndAlso b > 1 Then
            Return ""far right, b="" & b
        End If

        Return ""other""
    End Function

    Public Shared Function Switch(p As Point) As String
        Dim deconstructedA3 As Integer
        Dim deconstructedB3 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA3, deconstructedB3)
        Dim deconstructedA4 As Integer
        Dim deconstructedB4 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA4, deconstructedB4)
        Dim deconstructedA5 As Integer
        Dim deconstructedB5 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA5, deconstructedB5)
        Select Case True
            Case p IsNot Nothing AndAlso deconstructedA3 = 0 AndAlso deconstructedB3 = 0
                Return ""origin""
            Case p IsNot Nothing AndAlso (deconstructedA4) = (deconstructedB4)
                Dim a As Integer = deconstructedA4
                Dim b As Integer = deconstructedB4
                Return ""diagonal "" & a
            Case p IsNot Nothing
                Dim a As Integer = deconstructedA5
                Return ""x="" & a
        End Select

        Return ""none""
    End Function

    Public Shared Function Expr(p As Point) As String
        Dim deconstructedA6 As Integer
        Dim deconstructedB6 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA6, deconstructedB6)
        Dim deconstructedA7 As Integer
        Dim deconstructedB7 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA7, deconstructedB7)
        Dim deconstructedA8 As Integer
        Dim deconstructedB8 As Integer
        If p IsNot Nothing Then p.Deconstruct(deconstructedA8, deconstructedB8)
        Dim tempVar As String
        Select Case True
            Case p IsNot Nothing AndAlso deconstructedA6 = 0 AndAlso deconstructedB6 = 0
                tempVar = ""origin""
            Case p IsNot Nothing AndAlso deconstructedA7 = 1
                Dim y As Integer = deconstructedB7
                tempVar = ""one,"" & y
            Case p IsNot Nothing AndAlso (deconstructedA8) > (deconstructedB8)
                Dim x As Integer = deconstructedA8
                Dim y As Integer = deconstructedB8
                tempVar = ""below "" & x
            Case Else
                tempVar = ""other""
        End Select

        Return tempVar
    End Function

    Public Shared Sub Main()
        For Each p In {New Point(0, 0), New Point(3, 0), New Point(7, 2), New Point(4, 4), New Point(1, 9), New Point(9, 2), New Point(2, 5)}
            Console.WriteLine(Describe(p) & "" | "" & Switch(p) & "" | "" & Expr(p))
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ListSlicePatterns()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

public class Program
{
    public static string Arr(int[] a)
    {
        if (a is [1, .. var rest])
            return ""starts with 1, rest "" + string.Join("","", rest);
        if (a is [.. var init, 9])
            return ""ends with 9, init "" + init.Length;
        if (a is [var first, .. [var x, var y], var last])
            return ""mid pair "" + first + x + y + last;
        return ""other"";
    }

    public static string Lst(List<int> a) => a switch
    {
        [] => ""empty"",
        [var h, .. var t] when t.Count > 1 => ""head "" + h + "" tail "" + t.Count,
        [.. var all] => ""all "" + all.Count
    };

    public static string Str(string s)
    {
        switch (s)
        {
            case ['a', .. var rest]: return ""a then "" + rest;
            case [.. var init, 'z']: return ""init "" + init + "" then z"";
        }
        return ""none"";
    }

    public static void Main()
    {
        Console.WriteLine(Arr(new[] { 1, 2, 3 }));
        Console.WriteLine(Arr(new[] { 5, 9 }));
        Console.WriteLine(Arr(new[] { 4, 5, 6, 7 }));
        Console.WriteLine(Arr(new[] { 4, 5 }));
        Console.WriteLine(Lst(new List<int>()));
        Console.WriteLine(Lst(new List<int> { 1, 2, 3 }));
        Console.WriteLine(Lst(new List<int> { 1, 2 }));
        Console.WriteLine(Str(""abc""));
        Console.WriteLine(Str(""xyz""));
        Console.WriteLine(Str(""xy""));
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Public Class Program

    Public Shared Function Arr(a As Integer()) As String
        Dim rest As Integer() = If(a IsNot Nothing AndAlso a.Length >= 1, System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(0, True))), Nothing)
        If a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(0) = 1 Then
            Return ""starts with 1, rest "" & String.Join("","", rest)
        End If

        Dim init As Integer() = If(a IsNot Nothing AndAlso a.Length >= 1, System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(0), New System.Index(1, True))), Nothing)
        If a IsNot Nothing AndAlso a.Length >= 1 AndAlso a(a.Length - 1) = 9 Then
            Return ""ends with 9, init "" & init.Length
        End If

        Dim first As Integer = If(a IsNot Nothing AndAlso a.Length >= 2, a(0), Nothing)
        Dim x As Integer = If(a IsNot Nothing AndAlso a.Length >= 2 AndAlso System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True))) IsNot Nothing AndAlso System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True))).Length = 2, System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True)))(0), Nothing)
        Dim y As Integer = If(a IsNot Nothing AndAlso a.Length >= 2 AndAlso System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True))) IsNot Nothing AndAlso System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True))).Length = 2, System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True)))(1), Nothing)
        Dim last As Integer = If(a IsNot Nothing AndAlso a.Length >= 2, a(a.Length - 1), Nothing)
        If a IsNot Nothing AndAlso a.Length >= 2 AndAlso System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True))) IsNot Nothing AndAlso System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(a, New System.Range(New System.Index(1), New System.Index(1, True))).Length = 2 Then
            Return ""mid pair "" & first & x & y & last
        End If

        Return ""other""
    End Function

    Public Shared Function Lst(a As List(Of Integer)) As String
        Dim tempVar As String
        Select Case True
            Case a IsNot Nothing AndAlso a.Count = 0
                tempVar = ""empty""
            Case a IsNot Nothing AndAlso a.Count >= 1 AndAlso (a.Slice(1, a.Count - 1)).Count > 1
                Dim h As Integer = a(0)
                Dim t As Collections.Generic.List(Of Integer) = a.Slice(1, a.Count - 1)
                tempVar = ""head "" & h & "" tail "" & t.Count
            Case a IsNot Nothing AndAlso a.Count >= 0
                Dim all As Collections.Generic.List(Of Integer) = a.Slice(0, a.Count - 0)
                tempVar = ""all "" & all.Count
        End Select

        Return tempVar
    End Function

    Public Shared Function Str(s As String) As String
        Select Case True
            Case s IsNot Nothing AndAlso s.Length >= 1 AndAlso s(0) = ""a""c
                Dim rest As String = s.Substring(1, s.Length - 1)
                Return ""a then "" & rest
            Case s IsNot Nothing AndAlso s.Length >= 1 AndAlso s(s.Length - 1) = ""z""c
                Dim init As String = s.Substring(0, s.Length - 1)
                Return ""init "" & init & "" then z""
        End Select

        Return ""none""
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Arr({1, 2, 3}))
        Console.WriteLine(Arr({5, 9}))
        Console.WriteLine(Arr({4, 5, 6, 7}))
        Console.WriteLine(Arr({4, 5}))
        Console.WriteLine(Lst(New List(Of Integer)))
        Console.WriteLine(Lst(New List(Of Integer) From {1, 2, 3}))
        Console.WriteLine(Lst(New List(Of Integer) From {1, 2}))
        Console.WriteLine(Str(""abc""))
        Console.WriteLine(Str(""xyz""))
        Console.WriteLine(Str(""xy""))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub AsyncIteratorKinds()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

public class Program
{
    public static async IAsyncEnumerable<int> Count(int n, [EnumeratorCancellation] CancellationToken token = default)
    {
        for (int i = 0; i < n; i++)
        {
            await Task.Delay(1, token);
            if (i == 7) yield break;
            yield return i;
        }
    }

    public static async IAsyncEnumerator<string> Names()
    {
        yield return ""a"";
        await Task.Yield();
        yield return ""b"";
    }

    public async IAsyncEnumerable<string> Items()
    {
        async IAsyncEnumerable<int> Local()
        {
            yield return 1;
            await Task.Yield();
            yield return 2;
        }
        await foreach (var x in Local())
            yield return ""item"" + x;
    }

    public static void Main() => Run().GetAwaiter().GetResult();

    public static async Task Run()
    {
        await foreach (var i in Count(10))
            Console.WriteLine(i);
        var e = Names();
        while (await e.MoveNextAsync())
            Console.WriteLine(e.Current);
        await foreach (var s in new Program().Items())
            Console.WriteLine(s);
        using var cts = new CancellationTokenSource();
        try
        {
            await foreach (var i in Count(100, cts.Token))
            {
                Console.WriteLine(""c"" + i);
                if (i == 2) cts.Cancel();
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine(""cancelled"");
        }
    }
}",
"Imports System.Collections.Generic
Imports System.Runtime.CompilerServices
Imports System.Threading
Imports System.Threading.Tasks

Public Class Program

    Public Shared Function Count(n As Integer, <EnumeratorCancellation> Optional token As CancellationToken = CType(Nothing, CancellationToken)) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim tokenCopy As System.Threading.CancellationToken = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(token, channelToken).Token
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To n - 1
                                                                       Await Task.Delay(1, tokenCopy)
                                                                       If i = 7 Then
                                                                           Return
                                                                       End If

                                                                       Await channel.YieldAsync(i)
                                                                   Next
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Public Shared Function Names() As IAsyncEnumerator(Of String)
        Return New __AsyncStream(Of String)(Function(channel1Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of String)
                                                Dim channel1 As New __AsyncStreamEnumerator(Of String)()
                                                channel1.Start(Async Function() As Task
                                                                   Await channel1.YieldAsync(""a"")
                                                                   Await Task.Yield()
                                                                   Await channel1.YieldAsync(""b"")
                                                               End Function)
                                                Return channel1
                                            End Function).GetAsyncEnumerator()
    End Function

    Public Function Items() As IAsyncEnumerable(Of String)
        Return New __AsyncStream(Of String)(Function(channel2Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of String)
                                                Dim channel2 As New __AsyncStreamEnumerator(Of String)()
                                                channel2.Start(Async Function() As Task
                                                                   ' TODO Check: Local function was replaced with Lambda
                                                                   Dim Local As Func(Of IAsyncEnumerable(Of Integer)) = Function() As IAsyncEnumerable(Of Integer)
                                                                                                                            Return New __AsyncStream(Of Integer)(Function(channel3Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                                                                                                                                     Dim channel3 As New __AsyncStreamEnumerator(Of Integer)()
                                                                                                                                                                     channel3.Start(Async Function() As Task

                                                                                                                                                                                        Await channel3.YieldAsync(1)
                                                                                                                                                                                        Await Task.Yield()
                                                                                                                                                                                        Await channel3.YieldAsync(2)
                                                                                                                                                                                    End Function)
                                                                                                                                                                     Return channel3
                                                                                                                                                                 End Function)
                                                                                                                        End Function
                                                                   Dim messageEnumerator = Local().GetAsyncEnumerator(Threading.CancellationToken.None)
                                                                   Dim pending As Exception = Nothing
                                                                   Try
                                                                       While Await messageEnumerator.MoveNextAsync
                                                                           Dim x = messageEnumerator.Current
                                                                           Await channel2.YieldAsync(""item"" & x)
                                                                       End While
                                                                   Catch failure As Exception
                                                                       pending = failure
                                                                   End Try

                                                                   If messageEnumerator IsNot Nothing Then
                                                                       Await messageEnumerator.DisposeAsync
                                                                   End If

                                                                   If pending IsNot Nothing Then
                                                                       System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
                                                                   End If
                                                               End Function)
                                                Return channel2
                                            End Function)
    End Function

    Public Shared Sub Main()
        Call Run().GetAwaiter().GetResult()
    End Sub

    Public Shared Async Function Run() As Task
        Dim messageEnumerator1 = Count(10).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending1 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim i = messageEnumerator1.Current
                Console.WriteLine(i)
            End While
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        Dim e = Names()
        While Await e.MoveNextAsync()
            Console.WriteLine(e.Current)
        End While

        Dim messageEnumerator2 = New Program().Items().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending2 As Exception = Nothing
        Try
            While Await messageEnumerator2.MoveNextAsync
                Dim s = messageEnumerator2.Current
                Console.WriteLine(s)
            End While
        Catch failure2 As Exception
            pending2 = failure2
        End Try

        If messageEnumerator2 IsNot Nothing Then
            Await messageEnumerator2.DisposeAsync
        End If

        If pending2 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
        End If

        Using cts As New CancellationTokenSource
            Try
                Dim messageEnumerator3 = Count(100, cts.Token).GetAsyncEnumerator(Threading.CancellationToken.None)
                Dim pending3 As Exception = Nothing
                Try
                    While Await messageEnumerator3.MoveNextAsync
                        Dim i = messageEnumerator3.Current
                        Console.WriteLine(""c"" & i)
                        If i = 2 Then
                            cts.Cancel()
                        End If
                    End While
                Catch failure3 As Exception
                    pending3 = failure3
                End Try

                If messageEnumerator3 IsNot Nothing Then
                    Await messageEnumerator3.DisposeAsync
                End If

                If pending3 IsNot Nothing Then
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
                End If
            Catch __unusedOperationCanceledException1__ As OperationCanceledException
                Console.WriteLine(""cancelled"")
            End Try

        End Using
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub EnumeratorCancellationToken()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

public class Program
{
    public static async IAsyncEnumerable<int> Count(int n, [EnumeratorCancellation] CancellationToken token = default)
    {
        for (int i = 0; i < n; i++)
        {
            await Task.Delay(1, token);
            yield return i;
        }
    }

    public static void Main() => Run().GetAwaiter().GetResult();

    public static async Task Run()
    {
        using var cts = new CancellationTokenSource();
        try
        {
            await foreach (var i in Count(100).WithCancellation(cts.Token))
            {
                Console.WriteLine(""w"" + i);
                if (i == 2) cts.Cancel();
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine(""cancelled"");
        }
        await foreach (var i in Count(3))
            Console.WriteLine(""n"" + i);
        await foreach (var i in Count(2))
            Console.WriteLine(""again"" + i);
    }
}",
"Imports System.Collections.Generic
Imports System.Runtime.CompilerServices
Imports System.Threading
Imports System.Threading.Tasks

Public Class Program

    Public Shared Function Count(n As Integer, <EnumeratorCancellation> Optional token As CancellationToken = CType(Nothing, CancellationToken)) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim tokenCopy As System.Threading.CancellationToken = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(token, channelToken).Token
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To n - 1
                                                                       Await Task.Delay(1, tokenCopy)
                                                                       Await channel.YieldAsync(i)
                                                                   Next
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Public Shared Sub Main()
        Call Run().GetAwaiter().GetResult()
    End Sub

    Public Shared Async Function Run() As Task
        Using cts As New CancellationTokenSource
            Try
                Dim messageEnumerator = Count(100).WithCancellation(cts.Token).GetAsyncEnumerator()
                Dim pending As Exception = Nothing
                Try
                    While Await messageEnumerator.MoveNextAsync
                        Dim i = messageEnumerator.Current
                        Console.WriteLine(""w"" & i)
                        If i = 2 Then
                            cts.Cancel()
                        End If
                    End While
                Catch failure As Exception
                    pending = failure
                End Try

                Await messageEnumerator.DisposeAsync
                If pending IsNot Nothing Then
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
                End If
            Catch __unusedOperationCanceledException1__ As OperationCanceledException
                Console.WriteLine(""cancelled"")
            End Try

            Dim messageEnumerator1 = Count(3).GetAsyncEnumerator(Threading.CancellationToken.None)
            Dim pending1 As Exception = Nothing
            Try
                While Await messageEnumerator1.MoveNextAsync
                    Dim i = messageEnumerator1.Current
                    Console.WriteLine(""n"" & i)
                End While
            Catch failure1 As Exception
                pending1 = failure1
            End Try

            If messageEnumerator1 IsNot Nothing Then
                Await messageEnumerator1.DisposeAsync
            End If

            If pending1 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
            End If

            Dim messageEnumerator2 = Count(2).GetAsyncEnumerator(Threading.CancellationToken.None)
            Dim pending2 As Exception = Nothing
            Try
                While Await messageEnumerator2.MoveNextAsync
                    Dim i = messageEnumerator2.Current
                    Console.WriteLine(""again"" & i)
                End While
            Catch failure2 As Exception
                pending2 = failure2
            End Try

            If messageEnumerator2 IsNot Nothing Then
                Await messageEnumerator2.DisposeAsync
            End If

            If pending2 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
            End If

        End Using
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub GenericLocalFunctions()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Program
{
    public static async Task Run()
    {
        async IAsyncEnumerable<T> Repeat<T>(T value, int n)
        {
            for (int i = 0; i < n; i++)
            {
                await Task.Yield();
                yield return value;
            }
        }

        T First<T>(IList<T> list) => list[0];

        await foreach (var s in Repeat(""x"", 2))
            Console.WriteLine(s);
        await foreach (var i in Repeat(7, 3))
            Console.WriteLine(i);
        Console.WriteLine(First(new[] { 4, 5 }));
        Console.WriteLine(First(new List<string> { ""a"", ""b"" }));
    }

    public static void Main() => Run().GetAwaiter().GetResult();
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class Program

    Private Shared Function Repeat(Of T)(_value As T, n As Integer) As IAsyncEnumerable(Of T)
        Return New __AsyncStream(Of T)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of T)
                                           Dim channel As New __AsyncStreamEnumerator(Of T)()
                                           channel.Start(Async Function() As Task

                                                             For i As Integer = 0 To n - 1
                                                                 Await Task.Yield()
                                                                 Await channel.YieldAsync(_value)
                                                             Next
                                                         End Function)
                                           Return channel
                                       End Function)
    End Function

    Private Shared Function First(Of T)(list As IList(Of T)) As T
        Return list(0)
    End Function

    Public Shared Async Function Run() As Task
        ' The generic local function Repeat was moved to a method
        ' The generic local function First was moved to a method
        Dim messageEnumerator = Repeat(""x"", 2).GetAsyncEnumerator(Threading.CancellationToken.None)

        Dim pending As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim s = messageEnumerator.Current
                Console.WriteLine(s)
            End While
        Catch failure As Exception
            pending = failure
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        Dim messageEnumerator1 = Repeat(7, 3).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending1 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim i = messageEnumerator1.Current
                Console.WriteLine(i)
            End While
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        Console.WriteLine(First({4, 5}))
        Console.WriteLine(First(New List(Of String) From {""a"", ""b""}))
    End Function

    Public Shared Sub Main()
        Call Run().GetAwaiter().GetResult()
    End Sub

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub GenericLocalFunctionsFlagged()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;

public class Holder
{
    public int Offset = 1;

    public int Captures(int baseValue)
    {
        T Pick<T>(IList<T> list) => list[baseValue];
        return Pick(new List<int> { 1, 2, 3 });
    }

    public IList<T> Outer<T>(T item)
    {
        IList<T> Wrap<U>(U unused) => new List<T> { item };
        return Wrap(0);
    }

    public int Writes()
    {
        int counter = 0;
        T Next<T>(T value) { counter++; return value; }
        Next(""a"");
        return counter;
    }

    public int UsesThis()
    {
        int Add<T>(T value) where T : struct => Offset + 1;
        return Add(5);
    }
}",
"Imports System.Collections.Generic

Public Class Holder

    Private Function Pick(Of T)(list As IList(Of T), baseValue As Integer) As T
        Return list(baseValue)
    End Function

    Private Function Wrap(Of U, T)(unused As U, item As T) As IList(Of T)
        Return New List(Of T) From {item}
    End Function

    Private Function Add(Of T As Structure)(_value As T) As Integer
        Return Offset + 1
    End Function

    Public Offset As Integer = 1

    Public Function Captures(baseValue As Integer) As Integer
        ' The generic local function Pick was moved to a method
        Return Pick(New List(Of Integer) From {1, 2, 3}, baseValue)
    End Function

    Public Function Outer(Of T)(item As T) As IList(Of T)
        ' The generic local function Wrap was moved to a method
        Return Wrap(Of Integer, T)(0, item)
    End Function

    Public Function Writes() As Integer
        ' TODO: Visual Basic does not support Generic local function.
        ' Original statement:
        ' T Next<T>(T value) { counter++; return value; }

        Dim counter = 0
        [Next](""a"")
        Return counter
    End Function

    Public Function UsesThis() As Integer
        ' The generic local function Add was moved to a method
        Return Add(5)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AsyncIteratorEarlyDispose()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Program
{
    public static async IAsyncEnumerable<int> Numbers()
    {
        try
        {
            for (int i = 0; ; i++)
            {
                await Task.Yield();
                yield return i;
            }
        }
        finally
        {
            Console.WriteLine(""numbers cleaned up"");
        }
    }

    public static async IAsyncEnumerator<string> Words()
    {
        try
        {
            yield return ""one"";
            yield return ""two"";
            yield return ""three"";
        }
        finally
        {
            Console.WriteLine(""words cleaned up"");
        }
    }

    public static void Main() => Run().GetAwaiter().GetResult();

    public static async Task Run()
    {
        await foreach (var n in Numbers())
        {
            Console.WriteLine(n);
            if (n == 2) break;
        }
        Console.WriteLine(""after numbers"");
        var e = Words();
        await e.MoveNextAsync();
        Console.WriteLine(e.Current);
        await e.DisposeAsync();
        Console.WriteLine(""after words"");
        await foreach (var n in Numbers())
            if (n == 1) break;
        Console.WriteLine(""done"");
    }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class Program

    Public Shared Function Numbers() As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   Try
                                                                       Dim i As Integer = 0
                                                                       While True
                                                                           Await Task.Yield()
                                                                           Await channel.YieldAsync(i)
                                                                           i += 1
                                                                       End While
                                                                   Finally
                                                                       Console.WriteLine(""numbers cleaned up"")
                                                                   End Try
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Public Shared Function Words() As IAsyncEnumerator(Of String)
        Return New __AsyncStream(Of String)(Function(channel1Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of String)
                                                Dim channel1 As New __AsyncStreamEnumerator(Of String)()
                                                channel1.Start(Async Function() As Task
                                                                   Try
                                                                       Await channel1.YieldAsync(""one"")
                                                                       Await channel1.YieldAsync(""two"")
                                                                       Await channel1.YieldAsync(""three"")
                                                                   Finally
                                                                       Console.WriteLine(""words cleaned up"")
                                                                   End Try
                                                               End Function)
                                                Return channel1
                                            End Function).GetAsyncEnumerator()
    End Function

    Public Shared Sub Main()
        Call Run().GetAwaiter().GetResult()
    End Sub

    Public Shared Async Function Run() As Task
        Dim messageEnumerator = Numbers().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim n = messageEnumerator.Current
                Console.WriteLine(n)
                If n = 2 Then
                    Exit While
                End If
            End While
        Catch failure As Exception
            pending = failure
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        Console.WriteLine(""after numbers"")
        Dim e = Words()
        Await e.MoveNextAsync()
        Console.WriteLine(e.Current)
        Await e.DisposeAsync()
        Console.WriteLine(""after words"")
        Dim messageEnumerator1 = Numbers().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending1 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim n = messageEnumerator1.Current
                If n = 1 Then
                    Exit While
                End If
            End While
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        Console.WriteLine(""done"")
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub GenericLocalFunctionCaptures()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Program
{
    public static async Task Run(string prefix, int times)
    {
        var separator = ""-"";
        async IAsyncEnumerable<string> Repeat<T>(T value)
        {
            for (int i = 0; i < times; i++)
            {
                await Task.Yield();
                yield return prefix + separator + value + i;
            }
        }

        T Pick<T>(IList<T> list) => list[times - 1];

        await foreach (var s in Repeat(""x""))
            Console.WriteLine(s);
        await foreach (var s in Repeat(5))
            Console.WriteLine(s);
        Console.WriteLine(Pick(new List<string> { ""a"", ""b"", ""c"" }));
        Console.WriteLine(Pick(new[] { 1, 2, 3 }));
    }

    public static void Main()
    {
        Run(""p"", 2).GetAwaiter().GetResult();
    }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class Program

    Private Shared Function Repeat(Of T)(_value As T, times As Integer, prefix As String, separator As String) As IAsyncEnumerable(Of String)
        Return New __AsyncStream(Of String)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of String)
                                                Dim channel As New __AsyncStreamEnumerator(Of String)()
                                                channel.Start(Async Function() As Task

                                                                  For i As Integer = 0 To times - 1
                                                                      Await Task.Yield()
                                                                      Await channel.YieldAsync(prefix & separator & Convert.ToString(_value) & i)
                                                                  Next
                                                              End Function)
                                                Return channel
                                            End Function)
    End Function

    Private Shared Function Pick(Of T)(list As IList(Of T), times As Integer) As T
        Return list(times - 1)
    End Function

    Public Shared Async Function Run(prefix As String, times As Integer) As Task
        ' The generic local function Repeat was moved to a method
        ' The generic local function Pick was moved to a method
        Dim separator = ""-""
        Dim messageEnumerator = Repeat(""x"", times, prefix, separator).GetAsyncEnumerator(Threading.CancellationToken.None)

        Dim pending As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim s = messageEnumerator.Current
                Console.WriteLine(s)
            End While
        Catch failure As Exception
            pending = failure
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        Dim messageEnumerator1 = Repeat(5, times, prefix, separator).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending1 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim s = messageEnumerator1.Current
                Console.WriteLine(s)
            End While
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        Console.WriteLine(Pick(New List(Of String) From {""a"", ""b"", ""c""}, times))
        Console.WriteLine(Pick({1, 2, 3}, times))
    End Function

    Public Shared Sub Main()
        Run(""p"", 2).GetAwaiter().GetResult()
    End Sub

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub HoistedLocalFunctionNames()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public class Program
{
    public static string Describe(string value) => ""member:"" + value;

    public static string First()
    {
        string Describe<T>(T item) => ""first:"" + item;
        string Echo<T>(T item) => ""echo1:"" + item;
        return Describe(1) + "" "" + Echo(""a"") + "" "" + Describe<string>(""s"");
    }

    public static string Second()
    {
        string echo<T>(T item) => ""echo2:"" + item;
        string Describe<T>(T item, int n) => ""second:"" + item + n;
        return echo(2.5) + "" "" + Describe('c', 3);
    }

    public static void Main()
    {
        Console.WriteLine(Describe(""x""));
        Console.WriteLine(First());
        Console.WriteLine(Second());
    }
}",
"Imports System.Collections.Generic

Public Class Program

    Private Shared Function Describe1(Of T)(item As T) As String
        Return ""first:"" & Convert.ToString(item)
    End Function

    Private Shared Function Echo(Of T)(item As T) As String
        Return ""echo1:"" & Convert.ToString(item)
    End Function

    Private Shared Function echo1(Of T)(item As T) As String
        Return ""echo2:"" & Convert.ToString(item)
    End Function

    Private Shared Function Describe2(Of T)(item As T, n As Integer) As String
        Return ""second:"" & Convert.ToString(item) & n
    End Function

    Public Shared Function Describe(_value As String) As String
        Return ""member:"" & _value
    End Function

    Public Shared Function First() As String
        ' The generic local function Describe was moved to a method
        ' The generic local function Echo was moved to a method
        Return Describe1(1) & "" "" & Echo(""a"") & "" "" & Describe1(Of String)(""s"")
    End Function

    Public Shared Function Second() As String
        ' The generic local function echo was moved to a method
        ' The generic local function Describe was moved to a method
        Return echo1(2.5) & "" "" & Describe2(""c""c, 3)
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Describe(""x""))
        Console.WriteLine(First())
        Console.WriteLine(Second())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub HoistedOuterTypeParameters()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

public class Program
{
    public static IList<T> Wrap<T>(T item, int count)
    {
        IList<T> Repeat<U>(U marker)
        {
            Console.WriteLine(""repeat "" + marker);
            return Enumerable.Repeat(item, count).ToList();
        }

        string Join<U>(IEnumerable<U> values) where U : T => string.Join("","", values) + ""/"" + typeof(T).Name;

        var items = Repeat(""m"");
        Console.WriteLine(Join(new List<T> { item }));
        return items;
    }

    public static T Largest<T>(IList<T> list) where T : IComparable<T>
    {
        T Best<U>(U unused)
        {
            T best = list[0];
            foreach (var x in list)
                if (x.CompareTo(best) > 0) best = x;
            return best;
        }
        return Best(0);
    }

    public static void Main()
    {
        Console.WriteLine(string.Join("" "", Wrap(""a"", 2)));
        Console.WriteLine(string.Join("" "", Wrap(7, 3)));
        Console.WriteLine(Largest(new List<int> { 3, 9, 4 }));
        Console.WriteLine(Largest(new List<string> { ""b"", ""z"", ""a"" }));
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Public Class Program

    Private Shared Function Repeat(Of U, T)(marker As U, item As T, count As Integer) As IList(Of T)

        Console.WriteLine(""repeat "" & Convert.ToString(marker))
        Return Enumerable.Repeat(item, count).ToList()
    End Function

    Private Shared Function Join(Of U As T, T)(values As IEnumerable(Of U)) As String
        Return String.Join("","", values) & ""/"" & GetType(T).Name
    End Function

    Private Shared Function Best(Of U, T As IComparable(Of T)
    )(unused As U, list1 As Collections.Generic.IList(Of T)) As T

        Dim best1 = list1(0)
        For Each x In list1
            If x.CompareTo(best1) > 0 Then
                best1 = x
            End If
        Next

        Return best1
    End Function

    Public Shared Function Wrap(Of T)(item As T, count As Integer) As IList(Of T)
        ' The generic local function Repeat was moved to a method
        ' The generic local function Join was moved to a method

        Dim items = Repeat(Of String, T)(""m"", item, count)
        Console.WriteLine(Join(Of T, T)(New List(Of T) From {item}))
        Return items
    End Function

    Public Shared Function Largest(Of T As IComparable(Of T)
    )(list1 As IList(Of T)) As T
        ' The generic local function Best was moved to a method
        Return Best(Of Integer, T)(0, list1)
    End Function

    Public Shared Sub Main()
        Console.WriteLine(String.Join("" "", Wrap(""a"", 2)))
        Console.WriteLine(String.Join("" "", Wrap(7, 3)))
        Console.WriteLine(Largest(New List(Of Integer) From {3, 9, 4}))
        Console.WriteLine(Largest(New List(Of String) From {""b"", ""z"", ""a""}))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub HoistedNamesNestedTypes()
            TestConversionCSharpToVisualBasic("using System;

public class Outer
{
    public static string Describe(string value) => ""outer:"" + value;
    public static string Shared(string value) => ""outer-shared:"" + value;

    public class Inner : Base
    {
        public string Local()
        {
            string Describe<T>(T item) => ""inner-local:"" + item;
            string Inherited<T>(T item) => ""inner-inherited:"" + item;
            return Describe(1) + "" "" + Inherited(2);
        }

        public string CallsOuter() => Describe(""x"") + "" "" + Shared(""y"") + "" "" + Hidden(""z"");
    }

    public class Base
    {
        public static string Hidden(string value) => ""base:"" + value;
    }

    public string Own()
    {
        string Describe<T>(T item) => ""own-local:"" + item;
        return Describe(3);
    }
}

public class Program
{
    public static void Main()
    {
        var inner = new Outer.Inner();
        Console.WriteLine(inner.Local());
        Console.WriteLine(inner.CallsOuter());
        Console.WriteLine(new Outer().Own());
    }
}",
"Public Class Outer

    Private Function Describe1(Of T)(item As T) As String
        Return ""own-local:"" & Convert.ToString(item)
    End Function

    Public Shared Function Describe(_value As String) As String
        Return ""outer:"" & _value
    End Function

    Public Shared Function [Shared](_value As String) As String
        Return ""outer-shared:"" & _value
    End Function

    Public Class Inner
        Inherits Base

        Private Function Describe1(Of T)(item As T) As String
            Return ""inner-local:"" & Convert.ToString(item)
        End Function

        Private Function Inherited(Of T)(item As T) As String
            Return ""inner-inherited:"" & Convert.ToString(item)
        End Function

        Public Function Local() As String
            ' The generic local function Describe was moved to a method
            ' The generic local function Inherited was moved to a method
            Return Describe1(1) & "" "" & Inherited(2)
        End Function

        Public Function CallsOuter() As String
            Return Describe(""x"") & "" "" & [Shared](""y"") & "" "" & Hidden(""z"")
        End Function
    End Class

    Public Class Base

        Public Shared Function Hidden(_value As String) As String
            Return ""base:"" & _value
        End Function
    End Class

    Public Function Own() As String
        ' The generic local function Describe was moved to a method
        Return Describe1(3)
    End Function
End Class

Public Class Program

    Public Shared Sub Main()
        Dim inner1 As New Outer.Inner
        Console.WriteLine(inner1.Local())
        Console.WriteLine(inner1.CallsOuter())
        Console.WriteLine(New Outer().Own())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub IteratorAccessors()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections;
using System.Collections.Generic;

public class Program
{
    private readonly int[] _data = { 3, 1, 2 };

    public IEnumerable<int> Sorted
    {
        get
        {
            var copy = (int[])_data.Clone();
            Array.Sort(copy);
            foreach (var x in copy)
                yield return x;
        }
    }

    public IEnumerable<string> Labels
    {
        get
        {
            yield return ""a"";
            yield return ""b"";
        }
    }

    public IEnumerator<int> Counter
    {
        get
        {
            for (int i = 0; i < 3; i++)
                yield return i * 10;
        }
    }

    public int this[int n]
    {
        get { return _data[n]; }
    }

    public IEnumerable<int> this[string kind]
    {
        get
        {
            if (kind == ""all"")
            {
                foreach (var x in _data) yield return x;
                yield break;
            }
            yield return -1;
        }
    }

    public static void Main()
    {
        var p = new Program();
        foreach (var x in p.Sorted) Console.WriteLine(x);
        foreach (var s in p.Labels) Console.WriteLine(s);
        var e = p.Counter;
        while (e.MoveNext()) Console.WriteLine(e.Current);
        foreach (var x in p[""all""]) Console.WriteLine(""all"" + x);
        foreach (var x in p[""none""]) Console.WriteLine(""none"" + x);
    }
}",
"Imports System.Collections
Imports System.Collections.Generic

Public Class Program

    Private ReadOnly _data As Integer() = {3, 1, 2}

    Public ReadOnly Iterator Property Sorted As IEnumerable(Of Integer)
        Get
            Dim copy = CType(_data.Clone(), Integer())
            Array.Sort(copy)
            For Each x In copy
                Yield x
            Next
        End Get
    End Property

    Public ReadOnly Iterator Property Labels As IEnumerable(Of String)
        Get
            Yield ""a""
            Yield ""b""
        End Get
    End Property

    Public ReadOnly Iterator Property Counter As IEnumerator(Of Integer)
        Get
            For i As Integer = 0 To 3 - 1
                Yield i * 10
            Next
        End Get
    End Property

    Default Public ReadOnly Property item(n As Integer) As Integer
        Get
            Return _data(n)
        End Get
    End Property

    Default Public ReadOnly Iterator Property item(kind As String) As IEnumerable(Of Integer)
        Get
            If kind = ""all"" Then
                For Each x In _data
                    Yield x
                Next

                Return
            End If

            Yield -1
        End Get
    End Property

    Public Shared Sub Main()
        Dim p As New Program
        For Each x In p.Sorted
            Console.WriteLine(x)
        Next

        For Each s In p.Labels
            Console.WriteLine(s)
        Next

        Dim e = p.Counter
        While e.MoveNext()
            Console.WriteLine(e.Current)
        End While

        For Each x In p(""all"")
            Console.WriteLine(""all"" & x)
        Next

        For Each x In p(""none"")
            Console.WriteLine(""none"" & x)
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub Unchecked64BitArithmetic()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    long total;
    public static long Hash(long seed, long prime) => unchecked(seed * prime + 17);
    public static ulong HashU(ulong seed, ulong prime) => unchecked((seed ^ 0xCBF29CE484222325UL) * prime - 3UL);
    public void Add(long v) { unchecked { total += v; total *= 31; } }
    public static void Main()
    {
        Console.WriteLine(Hash(long.MaxValue, 3));
        Console.WriteLine(Hash(long.MinValue, -1));
        Console.WriteLine(Hash(123456789012345678, 987654321098765432));
        Console.WriteLine(HashU(ulong.MaxValue, 1099511628211UL));
        Console.WriteLine(HashU(0, 0));
        var p = new Program();
        p.Add(long.MaxValue); p.Add(long.MaxValue);
        Console.WriteLine(p.total);
        long a = long.MaxValue; int b = 5; uint c = 7;
        long r = unchecked(a + b) ;
        ulong u = unchecked(ulong.MaxValue + c * 2UL);
        Console.WriteLine(r + "" "" + u);
        Console.WriteLine(unchecked(long.MinValue - 1L - b));
        unchecked { a += b; a -= 2; Console.WriteLine(a); }
    }
}",
"Public Class Program

    Private total As Long

    Public Shared Function Hash(seed As Long, prime As Long) As Long
        Return System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(seed) * prime) And &HFFFFFFFFFFFFFFFFUL)), 0)) + 17) And &HFFFFFFFFFFFFFFFFUL)), 0)
    End Function

    Public Shared Function HashU(seed As ULong, prime As ULong) As ULong
        Return CULng((New System.Numerics.BigInteger(CULng((New System.Numerics.BigInteger((seed Xor &HCBF29CE484222325UL)) * prime) And &HFFFFFFFFFFFFFFFFUL)) - 3UL) And &HFFFFFFFFFFFFFFFFUL)
    End Function

    Public Sub Add(v As Long)
        total = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(total) + v) And &HFFFFFFFFFFFFFFFFUL)), 0)
        total = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(total) * 31) And &HFFFFFFFFFFFFFFFFUL)), 0)
    End Sub

    Public Shared Sub Main()
        Console.WriteLine(Hash(Long.MaxValue, 3))
        Console.WriteLine(Hash(Long.MinValue, -1))
        Console.WriteLine(Hash(123456789012345678, 987654321098765432))
        Console.WriteLine(HashU(ULong.MaxValue, 1099511628211UL))
        Console.WriteLine(HashU(0UL, 0UL))
        Dim p As New Program
        p.Add(Long.MaxValue)
        p.Add(Long.MaxValue)
        Console.WriteLine(p.total)
        Dim a = Long.MaxValue
        Dim b = 5
        Dim c As UInteger = 7UI
        Dim r As Long = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(a) + b) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Dim u As ULong = CULng((New System.Numerics.BigInteger(ULong.MaxValue) + (CULng((New System.Numerics.BigInteger(c) * 2UL) And &HFFFFFFFFFFFFFFFFUL))) And &HFFFFFFFFFFFFFFFFUL)
        Console.WriteLine(r & "" "" & u)
        Console.WriteLine(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(9223372036854775807L) - b) And &HFFFFFFFFFFFFFFFFUL)), 0))
        a = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(a) + b) And &HFFFFFFFFFFFFFFFFUL)), 0)
        a = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(a) - 2) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Console.WriteLine(a)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedIncrementDecrement()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    int counter = int.MaxValue;
    public long big = long.MaxValue;
    public void Tick() { unchecked { counter++; big++; } }
    public static void Main()
    {
        int i = int.MaxValue; uint u = 0; long l = long.MinValue; ulong ul = ulong.MaxValue;
        byte b = 255; sbyte sb = 127; short s = short.MinValue; ushort us = 0;
        unchecked
        {
            i++; Console.WriteLine(i);
            --u; Console.WriteLine(u);
            l--; Console.WriteLine(l);
            ++ul; Console.WriteLine(ul);
            b++; sb++; s--; us--;
            Console.WriteLine(b + "" "" + sb + "" "" + s + "" "" + us);
            for (byte k = 250; k != 3; k++) Console.Write(k + "","");
            Console.WriteLine();
        }
        var p = new Program(); p.Tick();
        Console.WriteLine(p.counter + "" "" + p.big);
    }
}",
"Public Class Program

    Private counter As Integer = Integer.MaxValue

    Public big As Long = Long.MaxValue

    Public Sub Tick()
        counter = CInt((((CLng(counter) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        big = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(big) + 1) And &HFFFFFFFFFFFFFFFFUL)), 0)
    End Sub

    Public Shared Sub Main()
        Dim i = Integer.MaxValue
        Dim u As UInteger = 0UI
        Dim l = Long.MinValue
        Dim ul = ULong.MaxValue
        Dim b As Byte = 255
        Dim sb As SByte = 127
        Dim s = Short.MinValue
        Dim us As UShort = 0
        i = CInt((((CLng(i) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(i)
        u = CUInt((CLng(u) - 1) And &HFFFFFFFFL)
        Console.WriteLine(u)
        l = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(l) - 1) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Console.WriteLine(l)
        ul = CULng((New System.Numerics.BigInteger(ul) + 1) And &HFFFFFFFFFFFFFFFFUL)
        Console.WriteLine(ul)
        b = CByte((CInt(b) + 1) And &HFFL)
        sb = CSByte((((CInt(sb) + 1) And &HFFL) Xor &H80L) - &H80L)
        s = CShort((((CInt(s) - 1) And &HFFFFL) Xor &H8000L) - &H8000L)
        us = CUShort((CInt(us) - 1) And &HFFFFL)
        Console.WriteLine(b & "" "" & sb & "" "" & s & "" "" & us)
        Dim k As Byte = 250
        While k <> 3
            Console.Write(k & "","")
            k = CByte((CInt(k) + 1) And &HFFL)
        End While

        Console.WriteLine()
        Dim p As New Program
        p.Tick()
        Console.WriteLine(p.counter & "" "" & p.big)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedIncrementValues()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int seq = int.MaxValue - 1;
    public static int Next() { unchecked { return seq++; } }
    public static void Main()
    {
        int i = int.MaxValue;
        long l = long.MaxValue;
        byte b = 255;
        unchecked
        {
            int a = i++;
            Console.WriteLine(a + "" "" + i);
            long m = ++l;
            Console.WriteLine(m + "" "" + l);
            int c = --i - 1;
            Console.WriteLine(c + "" "" + i);
            byte old = b++; Console.WriteLine(old + "" "" + b);
        }
        Console.WriteLine(Next() + "" "" + Next() + "" "" + Next());
    }
}",
"Public Class Program

    Shared seq As Integer = Integer.MaxValue - 1

    Public Shared Function [Next]() As Integer
        Dim tempVar = seq
        seq = CInt((((CLng(seq) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Return tempVar
    End Function

    Public Shared Sub Main()
        Dim i = Integer.MaxValue
        Dim l = Long.MaxValue
        Dim b As Byte = 255
        Dim tempVar1 = i
        i = CInt((((CLng(i) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Dim a As Integer = tempVar1
        Console.WriteLine(a & "" "" & i)
        l = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(l) + 1) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Dim m = l
        Console.WriteLine(m & "" "" & l)
        i = CInt((((CLng(i) - 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Dim c = CInt((((CLng(i) - 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(c & "" "" & i)
        Dim tempVar2 = b
        b = CByte((CInt(b) + 1) And &HFFL)
        Dim old As Byte = tempVar2
        Console.WriteLine(old & "" "" & b)
        Console.WriteLine([Next]() & "" "" & [Next]() & "" "" & [Next]())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedCompoundValues()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int total = int.MaxValue;
    long[] arr = { long.MaxValue, 1 };
    public int Bump(int d) { unchecked { return total += d; } }
    public static void Main()
    {
        int i = int.MaxValue; long l = long.MaxValue; byte b = 250;
        unchecked
        {
            int a = (i += 2);
            Console.WriteLine(a + "" "" + i);
            long m = l *= 3;
            Console.WriteLine(m + "" "" + l);
            Console.WriteLine(b += 10);
            var p = new Program();
            p.arr[0] += 5;
            p.arr[1] -= 3;
            Console.WriteLine(p.arr[0] + "" "" + p.arr[1]);
            Console.WriteLine(p.Bump(4));
        }
    }
}",
"Public Class Program

    Shared total As Integer = Integer.MaxValue

    Private arr As Long() = {Long.MaxValue, 1}

    Public Function Bump(d As Integer) As Integer
        total = CInt((((CLng(total) + d) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Return total
    End Function

    Public Shared Sub Main()
        Dim i = Integer.MaxValue
        Dim l = Long.MaxValue
        Dim b As Byte = 250
        i = CInt((((CLng(i) + 2) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Dim a As Integer = i
        Console.WriteLine(a & "" "" & i)
        l = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(l) * 3) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Dim m As Long = l
        Console.WriteLine(m & "" "" & l)
        b = CByte((CInt(b) + 10) And &HFFL)
        Console.WriteLine(b)
        Dim p As New Program
        p.arr(0) = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(p.arr(0)) + 5) And &HFFFFFFFFFFFFFFFFUL)), 0)
        p.arr(1) = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(p.arr(1)) - 3) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Console.WriteLine(p.arr(0) & "" "" & p.arr(1))
        Console.WriteLine(p.Bump(4))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CompoundAssignmentValues()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    public static void Main()
    {
        int i = 5; byte b = 250; string s = ""a""; double d = 1.5; int j = 17;
        int a = (i += 2);
        Console.WriteLine(a + "" "" + i);
        Console.WriteLine(b);
        Console.WriteLine(s += ""x"");
        Console.WriteLine(d *= 2);
        Console.WriteLine(j /= 5);
        Console.WriteLine(j <<= 2);
    }
}",
"Public Class Program

    Public Shared Sub Main()
        Dim i = 5
        Dim b As Byte = 250
        Dim s = ""a""
        Dim d = 1.5
        Dim j = 17
        i += 2
        Dim a As Integer = i
        Console.WriteLine(a & "" "" & i)
        Console.WriteLine(b)
        s &= ""x""
        Console.WriteLine(s)
        d *= 2
        Console.WriteLine(d)
        j \= 5
        Console.WriteLine(j)
        j <<= 2
        Console.WriteLine(j)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CompoundAssignmentFallback()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int calls;
    static int Idx() { calls++; return 1; }
    public static void Main()
    {
        int i = 0, j = 10; long big = long.MaxValue; string s = """";
        int[] arr = { 1, 2, 3 };
        while ((i += 3) < 10) Console.Write(i + "","");
        Console.WriteLine();
        bool both = i > 0 && (j *= 2) > 0;
        Console.WriteLine(both + "" "" + j);
        int pick = j > 5 ? (j -= 1) : 0;
        Console.WriteLine(pick + "" "" + j);
        Console.WriteLine(arr[Idx()] += 40);
        Console.WriteLine(calls + "" "" + arr[1]);
        Func<int> f = () => i += 100;
        Console.WriteLine(f() + "" "" + i);
        Console.WriteLine(i > 0 ? s += ""x"" : s);
        unchecked
        {
            Console.WriteLine(arr[Idx()] > 0 ? big += 1 : 0);
            Console.WriteLine(arr[Idx()] += int.MaxValue);
        }
        Console.WriteLine(calls);
    }
}",
"Public Class Program

    Shared calls As Integer

    Private Shared Function Idx() As Integer
        calls += 1
        Return 1
    End Function

    Public Shared Sub Main()
        Dim i = 0, j = 10
        Dim big = Long.MaxValue
        Dim s = """"
        Dim arr As Integer() = {1, 2, 3}
        While __InlineCompoundHelper(i, 3, Function(__current, __operand)
                                               __current += __operand
                                               Return __current
                                           End Function) < 10
            Console.Write(i & "","")
        End While

        Console.WriteLine()
        Dim both = i > 0 AndAlso __InlineCompoundHelper(j, 2, Function(__current, __operand)
                                                                  __current *= __operand
                                                                  Return __current
                                                              End Function) > 0
        Console.WriteLine(both & "" "" & j)
        Dim pick As Integer = If(j > 5, __InlineCompoundHelper(j, 1, Function(__current, __operand)
                                                                         __current -= __operand
                                                                         Return __current
                                                                     End Function), 0)
        Console.WriteLine(pick & "" "" & j)
        Console.WriteLine(__InlineCompoundHelper(arr(Idx()), 40, Function(__current, __operand)
                                                                     __current += __operand
                                                                     Return __current
                                                                 End Function))
        Console.WriteLine(calls & "" "" & arr(1))
        Dim f As Func(Of Integer) = Function()
                                        Return __InlineCompoundHelper(i, 100, Function(__current, __operand)
                                                                                  __current += __operand
                                                                                  Return __current
                                                                              End Function)
                                    End Function
        Console.WriteLine(f() & "" "" & i)
        Console.WriteLine(If(i > 0, __InlineCompoundHelper(s, ""x"", Function(__current, __operand)
                                                                       __current &= __operand
                                                                       Return __current
                                                                   End Function), s))
        Console.WriteLine(If(arr(Idx()) > 0, __InlineCompoundHelper(big, 1, Function(__current, __operand)
                                                                                __current = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(__current) + __operand) And &HFFFFFFFFFFFFFFFFUL)), 0)
                                                                                Return __current
                                                                            End Function), 0))
        Console.WriteLine(__InlineCompoundHelper(arr(Idx()), Integer.MaxValue, Function(__current, __operand)
                                                                                   __current = CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                                                                   Return __current
                                                                               End Function))
        Console.WriteLine(calls)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
    Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        target = update(target, operand)
        Return target
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub SmallIntegerCompound()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    byte field = 200;
    public static void Main()
    {
        byte b = 20; sbyte sb = -100; short s = 1000; ushort us = 60000;
        b += 3; b -= 1; b *= 2; b /= 3; b %= 7; b |= 8; b &= 14; b ^= 5;
        sb -= 20; sb += 5; sb /= 3;
        s += 5; s *= 3; s <<= 2; s >>= 1;
        us += 100; us -= (ushort)7; us /= 4;
        int n = 3;
        b += (byte)n; s -= (short)n;
        Console.WriteLine(b + "" "" + sb + "" "" + s + "" "" + us);
        var p = new Program();
        p.field -= 50; p.field += 1;
        Console.WriteLine(p.field);
        byte[] arr = { 1, 2 };
        arr[1] += 250; 
        Console.WriteLine(arr[1]);
    }
}",
"Public Class Program

    Private field As Byte = 200

    Public Shared Sub Main()
        Dim b As Byte = 20
        Dim sb As SByte = -100
        Dim s As Short = 1000
        Dim us As UShort = 60000
        b = CByte(b + (3))
        b = CByte(b - (1))
        b = CByte(b * (2))
        b = CByte(b \ (3))
        b = CByte(b Mod (7))
        b = CByte(b Or (8))
        b = CByte(b And (14))
        b = CByte(b Xor (5))
        sb = CSByte(sb - (20))
        sb = CSByte(sb + (5))
        sb = CSByte(sb \ (3))
        s = CShort(s + (5))
        s = CShort(s * (3))
        s <<= 2
        s >>= 1
        us = CUShort(us + (100))
        us = CUShort(us - (CUShort(7)))
        us = CUShort(us \ (4))
        Dim n = 3
        b = CByte(b + (CByte(n)))
        s = CShort(s - (CShort(Fix(n))))
        Console.WriteLine(b & "" "" & sb & "" "" & s & "" "" & us)
        Dim p As New Program
        p.field = CByte(p.field - (50))
        p.field = CByte(p.field + (1))
        Console.WriteLine(p.field)
        Dim arr As Byte() = {1, 2}
        arr(1) = CByte(arr(1) + (250))
        Console.WriteLine(arr(1))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DefaultWraparound()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int Hash(string s)
    {
        int h = 17;
        foreach (char c in s) h = h * 31 + c;
        return h;
    }

    static long Mix(long a, long b)
    {
        long r = a * b + 7;
        r += a;
        return r - b;
    }

    public static void Main()
    {
        Console.WriteLine(Hash(""the quick brown fox jumps over the lazy dog""));
        Console.WriteLine(Mix(long.MaxValue, 3));
        int i = int.MaxValue; byte b = 255; uint u = 0;
        i++;
        b++;
        u--;
        Console.WriteLine(i + "" "" + b + "" "" + u);
        long big = 5000000000;
        int narrowed = (int)big;
        Console.WriteLine(narrowed);
        try
        {
            int k = int.MaxValue;
            Console.WriteLine(checked(k + 1));
        }
        catch (OverflowException) { Console.WriteLine(""overflow""); }
        int x = i - 1;
        Console.WriteLine(x);
    }
}",
"Public Class Program

    Private Shared Function Hash(s As String) As Integer
        Dim h = 17
        For Each c In s
            h = CInt((((CLng(CInt((((CLng(h) * 31) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)) + AscW(c)) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Next

        Return h
    End Function

    Private Shared Function Mix(a As Long, b As Long) As Long
        Dim r = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(a) * b) And &HFFFFFFFFFFFFFFFFUL)), 0)) + 7) And &HFFFFFFFFFFFFFFFFUL)), 0)
        r = System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(r) + a) And &HFFFFFFFFFFFFFFFFUL)), 0)
        Return System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(r) - b) And &HFFFFFFFFFFFFFFFFUL)), 0)
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Hash(""the quick brown fox jumps over the lazy dog""))
        Console.WriteLine(Mix(Long.MaxValue, 3))
        Dim i = Integer.MaxValue
        Dim b As Byte = 255
        Dim u As UInteger = 0UI
        i = CInt((((CLng(i) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        b = CByte((CInt(b) + 1) And &HFFL)
        u = CUInt((CLng(u) - 1) And &HFFFFFFFFL)
        Console.WriteLine(i & "" "" & b & "" "" & u)
        Dim big = 5000000000
        Dim narrowed = CInt(((CLng(big) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(narrowed)
        Try
            Dim k = Integer.MaxValue
            Console.WriteLine(k + 1)
        Catch __unusedOverflowException1__ As OverflowException
            Console.WriteLine(""overflow"")
        End Try

        Dim x = CInt((((CLng(i) - 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(x)
    End Sub
End Class", wrapOverflow:=True)
        End Sub

        <Fact>
        Public Shared Sub UncheckedRemainingGaps()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int calls;
    static int Idx() { calls++; return 0; }
    static int[] data = { int.MaxValue, 1 };
    int prop;
    public int Prop { get { return prop; } set { prop = value; } }
    static long Neg(int x) { return unchecked(-x); }
    public static void Main()
    {
        int i = int.MaxValue, j = 3;
        char c = 'a';
        var p = new Program { prop = int.MaxValue };
        unchecked
        {
            data[Idx()] += 5;
            data[Idx()]++;
            p.Prop += 10;
            p.Prop++;
            Console.WriteLine(data[0] + "" "" + calls + "" "" + p.Prop);
            i += c;
            Console.WriteLine(i);
            int k = int.MinValue;
            Console.WriteLine(-k);
            Console.WriteLine(Neg(int.MinValue));
            Console.WriteLine(j > 0 && j++ > 1 ? j : 0);
            Console.WriteLine(checked(j + 1));
            checked { j = j + 1; }
            Console.WriteLine(j);
        }
    }
}",
"Public Class Program

    Shared calls As Integer

    Private Shared Function Idx() As Integer
        calls += 1
        Return 0
    End Function

    Shared data As Integer() = {Integer.MaxValue, 1}

    Private _prop As Integer

    Public Property Prop As Integer
        Get
            Return _prop
        End Get

        Set(value As Integer)
            _prop = value
        End Set
    End Property

    Private Shared Function Neg(x As Integer) As Long
        Return CInt(((-CLng(x) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Function

    Public Shared Sub Main()
        Dim i = Integer.MaxValue, j = 3
        Dim c = ""a""c
        Dim p As New Program With
            {.prop = Integer.MaxValue}
        __InlineCompoundHelper(data(Idx()), 5, Function(__current, __operand)
                                                   __current = CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                                   Return __current
                                               End Function)
        __InlineCompoundHelper(data(Idx()), 1, Function(__current, __operand)
                                                   Return CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                               End Function)
        p.Prop = CInt((((CLng(p.Prop) + 10) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        p.Prop = CInt((((CLng(p.Prop) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(data(0) & "" "" & calls & "" "" & p.Prop)
        i = CInt((((CLng(i) + AscW(c)) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(i)
        Dim k = Integer.MinValue
        Console.WriteLine(CInt(((-CLng(k) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L))
        Console.WriteLine(Neg(Integer.MinValue))
        Console.WriteLine(If(j > 0 AndAlso __InlinePostfixHelper(j, 1, Function(__current, __operand)
                                                                           Return CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                                                       End Function) > 1, j, 0))
        Console.WriteLine(j + 1)
        ' BEGIN TODO: Visual Basic Default Is checked math, check that this works for you!
        j = j + 1

        ' END TODO: Visual Basic Default Is checked math, check that this works for you!
        Console.WriteLine(j)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
    Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        target = update(target, operand)
        Return target
    End Function

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline increment in VB!"")>
    Private Shared Function __InlinePostfixHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        Dim previous As T = target
        target = update(previous, operand)
        Return previous
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub HelperByRefCapture()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int calls;
    static int Idx() { calls++; return 0; }
    static int Next() { calls += 10; return 3; }

    static void Add(ref int amount, int[] data)
    {
        unchecked { data[Idx()] += amount; }
        amount += 1;
    }

    static int Pick(ref int amount, int[] data, bool flag)
    {
        return flag ? (data[Idx()] += amount) : amount;
    }

    static void Mix(out int result, int[] data)
    {
        result = 7;
        data[Idx()] -= result;
        data[Idx()] += Next();
        data[Idx()]++;
        unchecked { data[Idx()] += result; data[Idx()]++; }
    }

    public static void Main()
    {
        int[] data = { int.MaxValue - 5, 10 };
        int amount = 10;
        Add(ref amount, data);
        Console.WriteLine(data[0] + "" "" + amount + "" "" + calls);
        Console.WriteLine(Pick(ref amount, data, true) + "" "" + data[0] + "" "" + calls);
        Mix(out int r, data);
        Console.WriteLine(r + "" "" + data[0] + "" "" + calls);
    }
}",
"Imports System.Runtime.InteropServices

Public Class Program

    Shared calls As Integer

    Private Shared Function Idx() As Integer
        calls += 1
        Return 0
    End Function

    Private Shared Function [Next]() As Integer
        calls += 10
        Return 3
    End Function

    Private Shared Sub Add(ByRef amount As Integer, data As Integer())
        __InlineCompoundHelper(data(Idx()), amount, Function(__current, __operand)
                                                        __current = CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                                        Return __current
                                                    End Function)
        amount += 1
    End Sub

    Private Shared Function Pick(ByRef amount As Integer, data As Integer(), flag As Boolean) As Integer
        Return If(flag, __InlineCompoundHelper(data(Idx()), amount, Function(__current, __operand)
                                                                        __current += __operand
                                                                        Return __current
                                                                    End Function), amount)
    End Function

    Private Shared Sub Mix(<Out> ByRef result As Integer, data As Integer())
        result = 7
        data(Idx()) -= result
        data(Idx()) += [Next]()
        data(Idx()) += 1
        __InlineCompoundHelper(data(Idx()), result, Function(__current, __operand)
                                                        __current = CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                                        Return __current
                                                    End Function)
        __InlineCompoundHelper(data(Idx()), 1, Function(__current, __operand)
                                                   Return CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                               End Function)
    End Sub

    Public Shared Sub Main()
        Dim data As Integer() = {Integer.MaxValue - 5, 10}
        Dim amount = 10
        Add(amount, data)
        Console.WriteLine(data(0) & "" "" & amount & "" "" & calls)
        Console.WriteLine(Pick(amount, data, True) & "" "" & data(0) & "" "" & calls)
        Dim r As Integer = Nothing
        Mix(r, data)
        Console.WriteLine(r & "" "" & data(0) & "" "" & calls)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
    Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        target = update(target, operand)
        Return target
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedProbe()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static readonly int Seed = unchecked(int.MaxValue * 2);
    static int Twice(int x) => unchecked(x * 2);
    static int? Maybe(int? a, int? b) => unchecked(a + b);
    enum Level : byte { Low = 250, High = 5 }

    public static void Main()
    {
        Console.WriteLine(Seed);
        Console.WriteLine(Twice(int.MaxValue));
        Console.WriteLine(Maybe(int.MaxValue, 5));
        unchecked
        {
            for (int i = int.MaxValue - 1; i > 0; i++) Console.Write(i + "";"");
            Console.WriteLine();
            int? n = int.MaxValue;
            n++;
            n += 3;
            Console.WriteLine(n);
            int x = (int)3000000000L;
            uint u = (uint)-5;
            Console.WriteLine(x + "" "" + u);
            Level l = (Level)(Level.Low + 10);
            Console.WriteLine(l);
            int[] arr = new int[2];
            arr[Math.Abs(-1)] += int.MaxValue;
            arr[1] += int.MaxValue;
            Console.WriteLine(arr[1]);
            Func<int, int> f = v => v * 1000000;
            Console.WriteLine(f(5000));
            long big = long.MaxValue;
            Console.WriteLine(big + 1 > 0);
            short s = short.MaxValue;
            s++;
            Console.WriteLine(s);
            ulong ul = ulong.MaxValue;
            ul += 2;
            Console.WriteLine(ul);
        }
    }
}",
"Public Class Program

    Shared ReadOnly Seed As Integer = -2

    Private Shared Function Twice(x As Integer) As Integer
        Return CInt((((CLng(x) * 2) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
    End Function

    Private Shared Function Maybe(a As Integer?, b As Integer?) As Integer?
        Return If(a.HasValue AndAlso b.HasValue, New Integer?(CInt((((CLng(a.Value) + b.Value) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
    End Function

    Private Enum Level As Byte
        Low = 250
        High = 5
    End Enum

    Public Shared Sub Main()
        Console.WriteLine(Seed)
        Console.WriteLine(Twice(Integer.MaxValue))
        Console.WriteLine(Maybe(Integer.MaxValue, 5))
        Dim i As Integer = Integer.MaxValue - 1
        While i > 0
            Console.Write(i & "";"")
            i = CInt((((CLng(i) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        End While

        Console.WriteLine()
        Dim n As Integer? = Integer.MaxValue
        n = If(n.HasValue, New Integer?(CInt((((CLng(n.Value) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
        n = If(n.HasValue, New Integer?(CInt((((CLng(n.Value) + 3) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
        Console.WriteLine(n)
        Dim x = -1294967296
        Dim u = 4294967291UI
        Console.WriteLine(x & "" "" & u)
        Dim l = CType(CType(4, Program.Level), Level)
        Console.WriteLine(CObj(l))
        Dim arr As Integer() = New Integer(1) {}
        __InlineCompoundHelper(arr(Math.Abs(-1)), Integer.MaxValue, Function(__current, __operand)
                                                                        __current = CInt((((CLng(__current) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
                                                                        Return __current
                                                                    End Function)
        arr(1) = CInt((((CLng(arr(1)) + Integer.MaxValue) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(arr(1))
        Dim f As Func(Of Integer, Integer) = Function(v) CInt((((CLng(v) * 1000000) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)
        Console.WriteLine(f(5000))
        Dim big = Long.MaxValue
        Console.WriteLine(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(big) + 1) And &HFFFFFFFFFFFFFFFFUL)), 0) > 0)
        Dim s = Short.MaxValue
        s = CShort((((CInt(s) + 1) And &HFFFFL) Xor &H8000L) - &H8000L)
        Console.WriteLine(s)
        Dim ul = ULong.MaxValue
        ul = CULng((New System.Numerics.BigInteger(ul) + 2UL) And &HFFFFFFFFFFFFFFFFUL)
        Console.WriteLine(ul)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
    Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        target = update(target, operand)
        Return target
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedEnumArithmetic()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    enum Small : byte { A = 250, B = 3 }
    enum Wide : long { Max = long.MaxValue, One = 1 }
    enum Count : int { Top = int.MaxValue, Zero = 0 }
    [Flags] enum Bits : ushort { None = 0, All = 0xFFFF }

    static Small Shift(Small s, byte by) => unchecked(s + by);

    public static void Main()
    {
        Small s = Small.A;
        Wide w = Wide.Max;
        Count c = Count.Top;
        Bits b = Bits.All;
        unchecked
        {
            Console.WriteLine(s + 10);
            Console.WriteLine(Shift(Small.A, 20));
            Console.WriteLine(w + 1);
            Console.WriteLine(1 + c);
            Console.WriteLine((int)(b + 1));
            Console.WriteLine(Small.B - s);
            s += 12;
            Console.WriteLine(s);
            c++;
            Console.WriteLine(c);
            w -= 5;
            w--;
            Console.WriteLine(w);
            b += 2;
            Console.WriteLine(b);
            Small t = s - 1;
            Console.WriteLine(t);
        }
    }
}",
"Public Class Program

    Private Enum Small As Byte
        A = 250
        B = 3
    End Enum

    Private Enum Wide As Long
        Max = Long.MaxValue
        One = 1
    End Enum

    Private Enum Count As Integer
        Top = Integer.MaxValue
        Zero = 0
    End Enum

    <Flags>
    Private Enum Bits As UShort
        None = 0
        All = &HFFFF
    End Enum

    Private Shared Function Shift(s As Small, by As Byte) As Small
        Return CType(CByte((CInt(s) + by) And &HFFL), Program.Small)
    End Function

    Public Shared Sub Main()
        Dim s = Small.A
        Dim w = Wide.Max
        Dim c = Count.Top
        Dim b1 = Bits.All
        Console.WriteLine(CObj(CType(CByte((CInt(s) + 10) And &HFFL), Program.Small)))
        Console.WriteLine(CObj(Shift(Small.A, 20)))
        Console.WriteLine(CObj(CType(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(w) + 1) And &HFFFFFFFFFFFFFFFFUL)), 0), Program.Wide)))
        Console.WriteLine(CObj(CType(CInt((((CLng(1) + c) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L), Program.Count)))
        Console.WriteLine(CInt(CType(CUShort((CInt(b1) + 1) And &HFFFFL), Program.Bits)))
        Console.WriteLine(CByte((CInt(Small.B) - s) And &HFFL))
        s = CType(CByte((CInt(s) + 12) And &HFFL), Program.Small)
        Console.WriteLine(CObj(s))
        c = CType(CInt((((CLng(c) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L), Program.Count)
        Console.WriteLine(CObj(c))
        w = CType(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(w) - 5) And &HFFFFFFFFFFFFFFFFUL)), 0), Program.Wide)
        w = CType(System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(w) - 1) And &HFFFFFFFFFFFFFFFFUL)), 0), Program.Wide)
        Console.WriteLine(CObj(w))
        b1 = CType(CUShort((CInt(b1) + 2) And &HFFFFL), Program.Bits)
        Console.WriteLine(CObj(b1))
        Dim t As Small = CType(CByte((CInt(s) - 1) And &HFFL), Program.Small)
        Console.WriteLine(CObj(t))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedEnumNullableHelpers()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    enum Small : byte { A = 250, B = 3 }
    static int calls;
    static int Idx() { calls++; return 1; }

    public static void Main()
    {
        Small[] letters = { Small.B, Small.A };
        int?[] numbers = { 1, int.MaxValue, null };
        int? n = int.MaxValue;
        Small s = Small.A;
        unchecked
        {
            letters[Idx()] += 12;
            letters[Idx()]++;
            Console.WriteLine((int)letters[1] + "" "" + calls);
            numbers[Idx()] += 5;
            numbers[Idx()]++;
            numbers[2]++;
            Console.WriteLine(numbers[1] + "" "" + numbers[2] + "" "" + calls);
            int? m = (n += 3);
            int? old = n++;
            Console.WriteLine(m + "" "" + old + "" "" + n);
            Small t = s++;
            Small u = ++s;
            Console.WriteLine((int)t + "" "" + (int)u + "" "" + (int)s);
            s += 20;
            Console.WriteLine((int)(letters[0] - s));
        }
    }
}",
"Public Class Program

    Private Enum Small As Byte
        A = 250
        B = 3
    End Enum

    Shared calls As Integer

    Private Shared Function Idx() As Integer
        calls += 1
        Return 1
    End Function

    Public Shared Sub Main()
        Dim letters As Small() = {Small.B, Small.A}
        Dim numbers As Integer?() = {1, Integer.MaxValue, Nothing}
        Dim n As Integer? = Integer.MaxValue
        Dim s = Small.A
        __InlineCompoundHelper(letters(Idx()), 12, Function(__current, __operand)
                                                       __current = CType(CByte((CInt(__current) + __operand) And &HFFL), Program.Small)
                                                       Return __current
                                                   End Function)
        __InlineCompoundHelper(letters(Idx()), 1, Function(__current, __operand)
                                                      Return CType(CByte((CInt(__current) + __operand) And &HFFL), Program.Small)
                                                  End Function)
        Console.WriteLine(CInt(letters(1)) & "" "" & calls)
        __InlineCompoundHelper(numbers(Idx()), 5, Function(__current, __operand)
                                                      __current = If(__current.HasValue, New Integer?(CInt((((CLng(__current.Value) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
                                                      Return __current
                                                  End Function)
        __InlineCompoundHelper(numbers(Idx()), 1, Function(__current, __operand)
                                                      Return If(__current.HasValue, New Integer?(CInt((((CLng(__current.Value) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
                                                  End Function)
        numbers(2) = If(numbers(2).HasValue, New Integer?(CInt((((CLng(numbers(2).Value) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
        Console.WriteLine(numbers(1) & "" "" & numbers(2) & "" "" & calls)
        n = If(n.HasValue, New Integer?(CInt((((CLng(n.Value) + 3) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
        Dim m As Integer? = n
        Dim old As Integer? = __InlinePostfixHelper(n, 1, Function(__current, __operand)
                                                              Return If(__current.HasValue, New Integer?(CInt((((CLng(__current.Value) + __operand) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing)
                                                          End Function)
        Console.WriteLine(m & "" "" & old & "" "" & n)
        Dim t As Small = __InlinePostfixHelper(s, 1, Function(__current, __operand)
                                                         Return CType(CByte((CInt(__current) + __operand) And &HFFL), Program.Small)
                                                     End Function)
        Dim u As Small = __InlineCompoundHelper(s, 1, Function(__current, __operand)
                                                          Return CType(CByte((CInt(__current) + __operand) And &HFFL), Program.Small)
                                                      End Function)
        Console.WriteLine(CInt(t) & "" "" & CInt(u) & "" "" & CInt(s))
        s = CType(CByte((CInt(s) + 20) And &HFFL), Program.Small)
        Console.WriteLine(CInt((CByte((CInt(letters(0)) - s) And &HFFL))))
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
    Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        target = update(target, operand)
        Return target
    End Function

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline increment in VB!"")>
    Private Shared Function __InlinePostfixHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        Dim previous As T = target
        target = update(previous, operand)
        Return previous
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedNullableOperands()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static int calls;
    static int? Get(int? v) { calls++; return v; }
    int?[] values = { int.MaxValue, 5, null };
    long? big = long.MaxValue;
    uint? small = 7;

    public static void Main()
    {
        var p = new Program();
        unchecked
        {
            Console.WriteLine(Get(int.MaxValue) + Get(2));
            Console.WriteLine(Get(null) * Get(3));
            Console.WriteLine(p.values[0] + Get(1) + p.values[1]);
            Console.WriteLine(Get(int.MaxValue) * 4);
            Console.WriteLine(3 - Get(int.MinValue));
            Console.WriteLine(Get(7) - p.small);
            Console.WriteLine(p.big + Get(1));
            Console.WriteLine(p.small * 1000000000u + Get(5));
            Console.WriteLine(calls);
        }
    }
}",
"Public Class Program

    Shared calls As Integer

    Private Shared Function [Get](v As Integer?) As Integer?
        calls += 1
        Return v
    End Function

    Private values As Integer?() = {Integer.MaxValue, 5, Nothing}

    Private big As Long? = Long.MaxValue

    Private small As UInteger? = 7

    Public Shared Sub Main()
        Dim p As New Program
        Console.WriteLine(__InlineNullableHelper(Of Integer, Integer, Integer)([Get](Integer.MaxValue), [Get](2), Function(__left, __right) CInt((((CLng(__left) + __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)))
        Console.WriteLine(__InlineNullableHelper(Of Integer, Integer, Integer)([Get](Nothing), [Get](3), Function(__left, __right) CInt((((CLng(__left) * __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)))
        Console.WriteLine(__InlineNullableHelper(Of Integer, Integer, Integer)(__InlineNullableHelper(Of Integer, Integer, Integer)(p.values(0), [Get](1), Function(__left, __right) CInt((((CLng(__left) + __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), p.values(1), Function(__left, __right) CInt((((CLng(__left) + __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)))
        Console.WriteLine(__InlineNullableHelper(Of Integer, Integer, Integer)([Get](Integer.MaxValue), 4, Function(__left, __right) CInt((((CLng(__left) * __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)))
        Console.WriteLine(__InlineNullableHelper(Of Integer, Integer, Integer)(3, [Get](Integer.MinValue), Function(__left, __right) CInt((((CLng(__left) - __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)))
        Console.WriteLine(__InlineNullableHelper(Of Integer, UInteger, Long)([Get](7), p.small, Function(__left, __right) System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(__left) - __right) And &HFFFFFFFFFFFFFFFFUL)), 0)))
        Console.WriteLine(__InlineNullableHelper(Of Long, Integer, Long)(p.big, [Get](1), Function(__left, __right) System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(__left) + __right) And &HFFFFFFFFFFFFFFFFUL)), 0)))
        Console.WriteLine(__InlineNullableHelper(Of UInteger, Integer, Long)(If(p.small.HasValue, New UInteger?(CUInt((CULng(p.small.Value) * 1000000000UI) And &HFFFFFFFFUL)), Nothing), [Get](5), Function(__left, __right) System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((New System.Numerics.BigInteger(__left) + __right) And &HFFFFFFFFFFFFFFFFUL)), 0)))
        Console.WriteLine(calls)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to compute with Nullable operands once in VB!"")>
    Private Shared Function __InlineNullableHelper(Of T As Structure, U As Structure, R As Structure)(left As T?, right As U?, compute As Func(Of T, U, R)) As R?
        If left.HasValue AndAlso right.HasValue Then
            Return compute(left.Value, right.Value)
        End If

        Return Nothing
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedCharIncrement()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    static char[] marks = { 'a', '\uffff' };
    static int Idx() { return 1; }

    public static void Main()
    {
        char top = '\uffff';
        char bottom = '\0';
        ulong hash = 14695981039346656037UL;
        uint small = 17;
        unchecked
        {
            top++;
            bottom--;
            Console.WriteLine((int)top + "" "" + (int)bottom);
            top = '\uffff';
            top += (char)2;
            Console.WriteLine((int)top);
            marks[1]++;
            Console.WriteLine((int)marks[1]);
            char c = 'x';
            ulong h2 = (hash ^= c);
            uint h3 = (small |= c);
            Console.WriteLine(h2 + "" "" + h3);
            Console.WriteLine(hash == h2);
        }
        char normal = 'a';
        normal++;
        Console.WriteLine(normal);
    }
}",
"Public Class Program

    Shared marks As Char() = {""a""c, ChrW(&Hffff)}

    Private Shared Function Idx() As Integer
        Return 1
    End Function

    Public Shared Sub Main()
        Dim top = ChrW(&Hffff)
        Dim bottom = Microsoft.VisualBasic.ControlChars.NullChar
        Dim hash = 14695981039346656037UL
        Dim small As UInteger = 17UI
        top = ChrW((AscW(top) + 1) And &HFFFFI)
        bottom = ChrW((AscW(bottom) - 1) And &HFFFFI)
        Console.WriteLine(AscW(top) & "" "" & AscW(bottom))
        top = ChrW(&Hffff)
        top = ChrW((AscW(top) + 2) And &HFFFFI)
        Console.WriteLine(AscW(top))
        marks(1) = ChrW((AscW(marks(1)) + 1) And &HFFFFI)
        Console.WriteLine(AscW(marks(1)))
        Dim c = ""x""c
        hash = hash Xor CULng(AscW(c))
        Dim h2 As ULong = hash
        small = small Or CUInt(AscW(c))
        Dim h3 As UInteger = small
        Console.WriteLine(h2 & "" "" & h3)
        Console.WriteLine(hash = h2)
        Dim normal = ""a""c
        normal = ChrW(AscW(normal) + 1)
        Console.WriteLine(normal)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub CompoundAssignmentCharOperand()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    public static void Main()
    {
        ulong hash = 1469598103934665603UL;
        uint small = 17;
        long signed = 5;
        char c = 'x';
        bool flag = hash > 0;
        ulong a = flag ? (hash ^= c) : 0UL;
        uint b = flag ? (small |= c) : 0u;
        long d = flag ? (signed &= c) : 0L;
        Console.WriteLine(a + "" "" + b + "" "" + d);
    }
}",
"Public Class Program

    Public Shared Sub Main()
        Dim hash = 1469598103934665603UL
        Dim small As UInteger = 17UI
        Dim signed As Long = 5
        Dim c = ""x""c
        Dim flag = hash > 0UL
        Dim a As ULong = If(flag, __InlineCompoundHelper(hash, CULng(AscW(c)), Function(__current, __operand)
                                                                                   __current = __current Xor __operand
                                                                                   Return __current
                                                                               End Function), 0UL)
        Dim b As UInteger = If(flag, __InlineCompoundHelper(small, CUInt(AscW(c)), Function(__current, __operand)
                                                                                       __current = __current Or __operand
                                                                                       Return __current
                                                                                   End Function), 0UI)
        Dim d As Long = If(flag, __InlineCompoundHelper(signed, CLng(AscW(c)), Function(__current, __operand)
                                                                                   __current = __current And __operand
                                                                                   Return __current
                                                                               End Function), 0L)
        Console.WriteLine(a & "" "" & b & "" "" & d)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to simulate an inline compound assignment in VB!"")>
    Private Shared Function __InlineCompoundHelper(Of T, U)(ByRef target As T, operand As U, update As Func(Of T, U, T)) As T
        target = update(target, operand)
        Return target
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub UncheckedNullableCharEnum()
            TestConversionCSharpToVisualBasic("using System;

public class Program
{
    enum Small : byte { A = 250, B = 3 }
    static int calls;
    static char? Pick(char? c) { calls++; return c; }
    static Small? PickS(Small? s) { calls++; return s; }

    public static void Main()
    {
        char? c = 'a';
        char? none = null;
        char? top = '\uffff';
        Small? s = Small.A;
        Small? noneS = null;
        unchecked
        {
            Console.WriteLine(c + 1);
            Console.WriteLine(none + 1);
            Console.WriteLine(Pick('b') * 2);
            Console.WriteLine(top + top);
            Console.WriteLine(s + 10);
            Console.WriteLine(noneS + 10);
            Console.WriteLine(PickS(Small.A) + 20);
            s += 10;
            Console.WriteLine(s);
            s++;
            Console.WriteLine(s);
            Console.WriteLine(calls);
        }
    }
}",
"Public Class Program

    Private Enum Small As Byte
        A = 250
        B = 3
    End Enum

    Shared calls As Integer

    Private Shared Function Pick(c As Char?) As Char?
        calls += 1
        Return c
    End Function

    Private Shared Function PickS(s As Small?) As Small?
        calls += 1
        Return s
    End Function

    Public Shared Sub Main()
        Dim c As Char? = ""a""c
        Dim none As Char? = Nothing
        Dim top As Char? = ChrW(&Hffff)
        Dim s As Small? = Small.A
        Dim noneS As Small? = Nothing
        Console.WriteLine(If(c.HasValue, New Integer?(CInt((((CLng(AscW(c.Value)) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing))
        Console.WriteLine(If(none.HasValue, New Integer?(CInt((((CLng(AscW(none.Value)) + 1) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing))
        Console.WriteLine(__InlineNullableHelper(Of Char, Integer, Integer)(Pick(""b""c), 2, Function(__left, __right) CInt((((CLng(AscW(__left)) * __right) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)))
        Console.WriteLine(If(top.HasValue AndAlso top.HasValue, New Integer?(CInt((((CLng(AscW(top.Value)) + AscW(top.Value)) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)), Nothing))
        Console.WriteLine(If(s.HasValue, New Program.Small?(CType(CByte((CInt(s.Value) + 10) And &HFFL), Program.Small)), Nothing))
        Console.WriteLine(If(noneS.HasValue, New Program.Small?(CType(CByte((CInt(noneS.Value) + 10) And &HFFL), Program.Small)), Nothing))
        Console.WriteLine(__InlineNullableHelper(Of Program.Small, Integer, Program.Small)(PickS(Small.A), 20, Function(__left, __right) CType(CByte((CInt(__left) + __right) And &HFFL), Program.Small)))
        s = If(s.HasValue, New Program.Small?(CType(CByte((CInt(s.Value) + 10) And &HFFL), Program.Small)), Nothing)
        Console.WriteLine(s)
        s = If(s.HasValue, New Program.Small?(CType(CByte((CInt(s.Value) + 1) And &HFFL), Program.Small)), Nothing)
        Console.WriteLine(s)
        Console.WriteLine(calls)
    End Sub

    <Obsolete(""Please refactor code that uses this function, it is a simple work-around to compute with Nullable operands once in VB!"")>
    Private Shared Function __InlineNullableHelper(Of T As Structure, U As Structure, R As Structure)(left As T?, right As U?, compute As Func(Of T, U, R)) As R?
        If left.HasValue AndAlso right.HasValue Then
            Return compute(left.Value, right.Value)
        End If

        Return Nothing
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AsyncIteratorLazyHandshake()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

public class Program
{
    static async IAsyncEnumerable<int> Ticks(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Console.WriteLine($""produce {i}"");
            yield return i;
        }
        Console.WriteLine(""producer done"");
    }

    static async IAsyncEnumerable<int> Guarded()
    {
        try
        {
            try
            {
                yield return 1;
                yield return 2;
                Console.WriteLine(""not reached when disposed early"");
            }
            finally
            {
                await Task.Delay(1);
                Console.WriteLine(""inner finally"");
            }
        }
        finally
        {
            Console.WriteLine(""outer finally"");
        }
        Console.WriteLine(""after the try, not reached when disposed early"");
    }

    static async IAsyncEnumerable<int> Countdown(int n)
    {
        while (n > 0)
        {
            yield return n;
            n--;
        }
    }

    static async IAsyncEnumerable<int> Fails()
    {
        yield return 1;
        throw new InvalidOperationException(""boom"");
    }

    static async IAsyncEnumerable<string> WithToken(string prefix, [EnumeratorCancellation] CancellationToken token = default)
    {
        for (int i = 0; i < 2; i++)
        {
            token.ThrowIfCancellationRequested();
            yield return prefix + i;
            prefix += ""!"";
        }
    }

    public static void Main()
    {
        Run().GetAwaiter().GetResult();
    }

    static async Task Run()
    {
        Console.WriteLine(""-- lazy"");
        var ticks = Ticks(3);
        Console.WriteLine(""created"");
        var e = ticks.GetAsyncEnumerator();
        try
        {
            Console.WriteLine(""moving"");
            await e.MoveNextAsync();
            Console.WriteLine($""got {e.Current}"");
            Console.WriteLine(""between"");
            await e.MoveNextAsync();
            Console.WriteLine($""got {e.Current}"");
        }
        finally
        {
            await e.DisposeAsync();
        }
        Console.WriteLine(""-- nested finally, disposed early"");
        await foreach (var x in Guarded())
        {
            Console.WriteLine(x);
            break;
        }
        Console.WriteLine(""-- nested finally, run out"");
        await foreach (var x in Guarded())
        {
            Console.WriteLine(x);
        }
        Console.WriteLine(""-- parameters per enumeration"");
        var countdown = Countdown(3);
        for (int round = 0; round < 2; round++)
        {
            await foreach (var x in countdown)
            {
                Console.Write(x + "" "");
            }
            Console.WriteLine();
        }
        var tokenStream = WithToken(""a"");
        for (int round = 0; round < 2; round++)
        {
            await foreach (var x in tokenStream)
            {
                Console.Write(x + "" "");
            }
            Console.WriteLine();
        }
        Console.WriteLine(""-- failure"");
        try
        {
            await foreach (var x in Fails())
            {
                Console.WriteLine(x);
            }
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine(""caught "" + ex.Message);
        }
        Console.WriteLine(""-- cancelled"");
        using var source = new CancellationTokenSource();
        try
        {
            await foreach (var x in WithToken(""c"").WithCancellation(source.Token))
            {
                Console.WriteLine(x);
                source.Cancel();
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine(""cancelled"");
        }
    }
}",
"Imports System.Collections.Generic
Imports System.Runtime.CompilerServices
Imports System.Threading
Imports System.Threading.Tasks

Public Class Program

    Private Shared Function Ticks(count As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To count - 1
                                                                       Console.WriteLine($""produce {i}"")
                                                                       Await channel.YieldAsync(i)
                                                                   Next

                                                                   Console.WriteLine(""producer done"")
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Private Shared Function Guarded() As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channel1Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel1 As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel1.Start(Async Function() As Task
                                                                    Try
                                                                        Dim pending As Exception = Nothing
                                                                        Try
                                                                            Await channel1.YieldAsync(1)
                                                                            Await channel1.YieldAsync(2)
                                                                            Console.WriteLine(""not reached when disposed early"")
                                                                        Catch failure As Exception
                                                                            pending = failure
                                                                        End Try

                                                                        Await Task.Delay(1)
                                                                        Console.WriteLine(""inner finally"")
                                                                        If pending IsNot Nothing Then
                                                                            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
                                                                        End If
                                                                    Finally
                                                                        Console.WriteLine(""outer finally"")
                                                                    End Try

                                                                    Console.WriteLine(""after the try, not reached when disposed early"")
                                                                End Function)
                                                 Return channel1
                                             End Function)
    End Function

    Private Shared Function Countdown(n As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channel2Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim nCopy As Integer = n
                                                 Dim channel2 As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel2.Start(Async Function() As Task
                                                                    While nCopy > 0
                                                                        Await channel2.YieldAsync(nCopy)
                                                                        nCopy -= 1
                                                                    End While
                                                                End Function)
                                                 Return channel2
                                             End Function)
    End Function

    Private Shared Function Fails() As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channel3Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel3 As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel3.Start(Async Function() As Task
                                                                    Await channel3.YieldAsync(1)
                                                                    Throw New InvalidOperationException(""boom"")
                                                                End Function)
                                                 Return channel3
                                             End Function)
    End Function

    Private Shared Function WithToken(prefix As String, <EnumeratorCancellation> Optional token As CancellationToken = CType(Nothing, CancellationToken)) As IAsyncEnumerable(Of String)
        Return New __AsyncStream(Of String)(Function(channel4Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of String)
                                                Dim prefixCopy As String = prefix
                                                Dim tokenCopy As System.Threading.CancellationToken = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(token, channel4Token).Token
                                                Dim channel4 As New __AsyncStreamEnumerator(Of String)()
                                                channel4.Start(Async Function() As Task
                                                                   For i As Integer = 0 To 2 - 1
                                                                       tokenCopy.ThrowIfCancellationRequested()
                                                                       Await channel4.YieldAsync(prefixCopy & i)
                                                                       prefixCopy &= ""!""
                                                                   Next
                                                               End Function)
                                                Return channel4
                                            End Function)
    End Function

    Public Shared Sub Main()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Run() As Task
        Console.WriteLine(""-- lazy"")
        Dim ticks1 = Ticks(3)
        Console.WriteLine(""created"")
        Dim e = ticks1.GetAsyncEnumerator()
        Dim pending1 As Exception = Nothing
        Try
            Console.WriteLine(""moving"")
            Await e.MoveNextAsync()
            Console.WriteLine($""got {e.Current}"")
            Console.WriteLine(""between"")
            Await e.MoveNextAsync()
            Console.WriteLine($""got {e.Current}"")
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        Await e.DisposeAsync()
        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        Console.WriteLine(""-- nested finally, disposed early"")
        Dim messageEnumerator = Guarded().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending2 As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim x = messageEnumerator.Current
                Console.WriteLine(x)
                Exit While
            End While
        Catch failure2 As Exception
            pending2 = failure2
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending2 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
        End If

        Console.WriteLine(""-- nested finally, run out"")
        Dim messageEnumerator1 = Guarded().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending3 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim x = messageEnumerator1.Current
                Console.WriteLine(x)
            End While
        Catch failure3 As Exception
            pending3 = failure3
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending3 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
        End If

        Console.WriteLine(""-- parameters per enumeration"")
        Dim countdown1 = Countdown(3)
        For round As Integer = 0 To 2 - 1
            Dim messageEnumerator2 = countdown1.GetAsyncEnumerator(Threading.CancellationToken.None)
            Dim pending4 As Exception = Nothing
            Try
                While Await messageEnumerator2.MoveNextAsync
                    Dim x = messageEnumerator2.Current
                    Console.Write(x & "" "")
                End While
            Catch failure4 As Exception
                pending4 = failure4
            End Try

            If messageEnumerator2 IsNot Nothing Then
                Await messageEnumerator2.DisposeAsync
            End If

            If pending4 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending4).Throw()
            End If

            Console.WriteLine()
        Next

        Dim tokenStream = WithToken(""a"")
        For round As Integer = 0 To 2 - 1
            Dim messageEnumerator3 = tokenStream.GetAsyncEnumerator(Threading.CancellationToken.None)
            Dim pending5 As Exception = Nothing
            Try
                While Await messageEnumerator3.MoveNextAsync
                    Dim x = messageEnumerator3.Current
                    Console.Write(x & "" "")
                End While
            Catch failure5 As Exception
                pending5 = failure5
            End Try

            If messageEnumerator3 IsNot Nothing Then
                Await messageEnumerator3.DisposeAsync
            End If

            If pending5 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending5).Throw()
            End If

            Console.WriteLine()
        Next

        Console.WriteLine(""-- failure"")
        Try
            Dim messageEnumerator4 = Fails().GetAsyncEnumerator(Threading.CancellationToken.None)
            Dim pending6 As Exception = Nothing
            Try
                While Await messageEnumerator4.MoveNextAsync
                    Dim x = messageEnumerator4.Current
                    Console.WriteLine(x)
                End While
            Catch failure6 As Exception
                pending6 = failure6
            End Try

            If messageEnumerator4 IsNot Nothing Then
                Await messageEnumerator4.DisposeAsync
            End If

            If pending6 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending6).Throw()
            End If
        Catch ex As InvalidOperationException
            Console.WriteLine(""caught "" & ex.Message)
        End Try

        Console.WriteLine(""-- cancelled"")
        Using source As New CancellationTokenSource
            Try
                Dim messageEnumerator5 = WithToken(""c"").WithCancellation(source.Token).GetAsyncEnumerator()
                Dim pending7 As Exception = Nothing
                Try
                    While Await messageEnumerator5.MoveNextAsync
                        Dim x = messageEnumerator5.Current
                        Console.WriteLine(x)
                        source.Cancel()
                    End While
                Catch failure7 As Exception
                    pending7 = failure7
                End Try

                Await messageEnumerator5.DisposeAsync
                If pending7 IsNot Nothing Then
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending7).Throw()
                End If
            Catch __unusedOperationCanceledException1__ As OperationCanceledException
                Console.WriteLine(""cancelled"")
            End Try

        End Using
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub AsyncIteratorTopLevel()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

async IAsyncEnumerable<int> Countdown(int n)
{
    while (n > 0)
    {
        yield return n;
        n--;
    }
}

var stream = Countdown(3);
for (int round = 0; round < 2; round++)
{
    await foreach (var x in stream)
    {
        Console.Write(x + "" "");
    }
    Console.WriteLine();
}
var e = Countdown(5).GetAsyncEnumerator();
await e.MoveNextAsync();
Console.WriteLine(e.Current);
await e.DisposeAsync();",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Module Program

    Sub Main(args As String())
        MainAsync(args).GetAwaiter().GetResult()
    End Sub

    Async Function MainAsync(args As String()) As System.Threading.Tasks.Task

        Dim stream = Countdown(3)
        For round As Integer = 0 To 2 - 1
            Dim messageEnumerator = stream.GetAsyncEnumerator(Threading.CancellationToken.None)
            Dim pending As Exception = Nothing
            Try
                While Await messageEnumerator.MoveNextAsync
                    Dim x = messageEnumerator.Current
                    Console.Write(x & "" "")
                End While
            Catch failure As Exception
                pending = failure
            End Try

            If messageEnumerator IsNot Nothing Then
                Await messageEnumerator.DisposeAsync
            End If

            If pending IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
            End If

            Console.WriteLine()
        Next

        Dim e = Countdown(5).GetAsyncEnumerator()
        Await e.MoveNextAsync()
        Console.WriteLine(e.Current)
        Await e.DisposeAsync()
    End Function
    Function Countdown(n As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim nCopy As Integer = n
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task

                                                                   While nCopy > 0
                                                                       Await channel.YieldAsync(nCopy)
                                                                       nCopy -= 1
                                                                   End While
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function
    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class

End Module")
        End Sub

        <Fact>
        Public Shared Sub AwaitUsingConversion()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;

public class Res : IAsyncDisposable
{
    private readonly string _name;
    public Res(string name) { _name = name; Console.WriteLine(""open "" + name); }
    public string Name => _name;
    public async ValueTask DisposeAsync()
    {
        await Task.Delay(1);
        Console.WriteLine(""close "" + _name);
    }
}

public struct Slot : IAsyncDisposable
{
    public ValueTask DisposeAsync()
    {
        Console.WriteLine(""close slot"");
        return default;
    }
}

public class Program
{
    public static void Main()
    {
        Run().GetAwaiter().GetResult();
    }

    static async Task<int> Early(int n)
    {
        for (int i = 0; i < 3; i++)
        {
            await using (var r = new Res(""r"" + i))
            {
                if (i == 1) continue;
                if (i == n) return i;
                Console.WriteLine(""body "" + i);
            }
        }
        return -1;
    }

    static async Task Run()
    {
        Console.WriteLine(await Early(2));
        await using (var a = new Res(""a""))
        {
            Console.WriteLine(""using "" + a.Name);
        }
        await using (var b = new Res(""b""))
        await using (var c = new Res(""c""))
        {
            Console.WriteLine(""using "" + b.Name + c.Name);
        }
        await using (new Res(""d""))
        {
            Console.WriteLine(""anonymous"");
        }
        await using (var s = new Slot())
        {
            Console.WriteLine(""struct"");
        }
        try
        {
            await using (var e = new Res(""e""))
            {
                throw new InvalidOperationException(""boom"");
            }
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine(""caught "" + ex.Message);
        }
        await using (Res f = null)
        {
            Console.WriteLine(""null"");
        }
        await using (Res g = new Res(""g""), h = new Res(""h""))
        {
            Console.WriteLine(""two"");
        }
    }
}",
"Imports System.Threading.Tasks

Public Class Res
    Implements IAsyncDisposable

    Private Async Function DisposeAsyncCore() As Task
        Await Task.Delay(1)
        Console.WriteLine(""close "" & _name)
    End Function

    Private ReadOnly _name As String

    Public Sub New(name As String)
        _name = name
        Console.WriteLine(""open "" & name)
    End Sub

    Public ReadOnly Property Name As String
        Get
            Return _name
        End Get
    End Property

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return New ValueTask(DisposeAsyncCore())
    End Function
End Class

Public Structure Slot
    Implements IAsyncDisposable

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Console.WriteLine(""close slot"")
        Return CType(Nothing, ValueTask)
    End Function

End Structure

Public Class Program

    Public Shared Sub Main()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Early(n As Integer) As Task(Of Integer)
        For i As Integer = 0 To 3 - 1
            Dim r = New Res(""r"" & i)
            Dim outcome As (Integer, Integer) = Nothing
            Dim pending As Exception = Nothing
            Try
                outcome = Await (Async Function() As Task(Of (Integer, Integer))
                                     If i = 1 Then
                                         Return (2, Nothing)
                                     End If

                                     If i = n Then
                                         Return (1, i)
                                     End If

                                     Console.WriteLine(""body "" & i)
                                     Return (0, Nothing)
                                 End Function)()
            Catch failure As Exception
                pending = failure
            End Try

            If r IsNot Nothing Then
                Await r.DisposeAsync()
            End If

            If pending IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
            End If

            If outcome.Item1 = 1 Then
                Return outcome.Item2
            End If

            If outcome.Item1 = 2 Then
                Continue For
            End If
        Next

        Return -1
    End Function

    Private Shared Async Function Run() As Task
        Console.WriteLine(Await Early(2))
        Dim a = New Res(""a"")
        Dim pending1 As Exception = Nothing
        Try
            Console.WriteLine(""using "" & a.Name)
        Catch failure1 As Exception
            pending1 = failure1
        End Try

        If a IsNot Nothing Then
            Await a.DisposeAsync()
        End If

        If pending1 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
        End If

        Dim b = New Res(""b"")
        Dim pending3 As Exception = Nothing
        Try
            Dim c = New Res(""c"")
            Dim pending2 As Exception = Nothing
            Try
                Console.WriteLine(""using "" & b.Name & c.Name)
            Catch failure2 As Exception
                pending2 = failure2
            End Try

            If c IsNot Nothing Then
                Await c.DisposeAsync()
            End If

            If pending2 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
            End If
        Catch failure3 As Exception
            pending3 = failure3
        End Try

        If b IsNot Nothing Then
            Await b.DisposeAsync()
        End If

        If pending3 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
        End If

        Dim resource = New Res(""d"")
        Dim pending4 As Exception = Nothing
        Try
            Console.WriteLine(""anonymous"")
        Catch failure4 As Exception
            pending4 = failure4
        End Try

        If resource IsNot Nothing Then
            Await resource.DisposeAsync()
        End If

        If pending4 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending4).Throw()
        End If

        Dim s = New Slot
        Dim pending5 As Exception = Nothing
        Try
            Console.WriteLine(""struct"")
        Catch failure5 As Exception
            pending5 = failure5
        End Try

        Await s.DisposeAsync()
        If pending5 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending5).Throw()
        End If

        Try
            Dim e = New Res(""e"")
            Dim pending6 As Exception = Nothing
            Try
                Throw New InvalidOperationException(""boom"")
            Catch failure6 As Exception
                pending6 = failure6
            End Try

            If e IsNot Nothing Then
                Await e.DisposeAsync()
            End If

            If pending6 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending6).Throw()
            End If
        Catch ex As InvalidOperationException
            Console.WriteLine(""caught "" & ex.Message)
        End Try

        Dim f As Res = Nothing
        Dim pending7 As Exception = Nothing
        Try
            Console.WriteLine(""null"")
        Catch failure7 As Exception
            pending7 = failure7
        End Try

        If f IsNot Nothing Then
            Await f.DisposeAsync()
        End If

        If pending7 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending7).Throw()
        End If

        Dim g As Res = New Res(""g""), h As Res = New Res(""h"")
        Dim pending9 As Exception = Nothing
        Try
            Dim pending8 As Exception = Nothing
            Try
                Console.WriteLine(""two"")
            Catch failure8 As Exception
                pending8 = failure8
            End Try

            If h IsNot Nothing Then
                Await h.DisposeAsync()
            End If

            If pending8 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending8).Throw()
            End If
        Catch failure9 As Exception
            pending9 = failure9
        End Try

        If g IsNot Nothing Then
            Await g.DisposeAsync()
        End If

        If pending9 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending9).Throw()
        End If
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AwaitUsingNameScope()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;

public class Res : IAsyncDisposable
{
    private readonly string _name;
    public Res(string name) { _name = name; Console.WriteLine(""open "" + name); }
    public string Name => _name;
    public async ValueTask DisposeAsync()
    {
        await Task.Delay(1);
        Console.WriteLine(""close "" + _name);
    }
}

public class Program
{
    public static void Main()
    {
        Run().GetAwaiter().GetResult();
    }

    static async Task Run()
    {
        await using (var held = new Res(""first""))
        {
            Console.WriteLine(""using "" + held.Name);
        }
        await using (var held = new Res(""second""))
        {
            Console.WriteLine(""using "" + held.Name);
            await using (var inner = new Res(held.Name + ""-inner""))
            {
                Console.WriteLine(inner.Name);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            await using (Res entry = new Res(""loop"" + i), other = new Res(""other"" + i))
            {
                Console.WriteLine(entry.Name + other.Name);
            }
        }
        var later = ""later"";
        await using (var later2 = new Res(later))
        {
            Console.WriteLine(later2.Name);
        }
        string inner2 = ""x"";
        Console.WriteLine(inner2);
    }
}",
"Imports System.Threading.Tasks

Public Class Res
    Implements IAsyncDisposable

    Private Async Function DisposeAsyncCore() As Task
        Await Task.Delay(1)
        Console.WriteLine(""close "" & _name)
    End Function

    Private ReadOnly _name As String

    Public Sub New(name As String)
        _name = name
        Console.WriteLine(""open "" & name)
    End Sub

    Public ReadOnly Property Name As String
        Get
            Return _name
        End Get
    End Property

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return New ValueTask(DisposeAsyncCore())
    End Function
End Class

Public Class Program

    Public Shared Sub Main()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Run() As Task
        If True Then
            Dim held = New Res(""first"")
            Dim pending As Exception = Nothing
            Try
                Console.WriteLine(""using "" & held.Name)
            Catch failure As Exception
                pending = failure
            End Try

            If held IsNot Nothing Then
                Await held.DisposeAsync()
            End If

            If pending IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
            End If
        End If

        If True Then
            Dim held = New Res(""second"")
            Dim pending2 As Exception = Nothing
            Try
                Console.WriteLine(""using "" & held.Name)
                Dim inner = New Res(held.Name & ""-inner"")
                Dim pending1 As Exception = Nothing
                Try
                    Console.WriteLine(inner.Name)
                Catch failure1 As Exception
                    pending1 = failure1
                End Try

                If inner IsNot Nothing Then
                    Await inner.DisposeAsync()
                End If

                If pending1 IsNot Nothing Then
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
                End If
            Catch failure2 As Exception
                pending2 = failure2
            End Try

            If held IsNot Nothing Then
                Await held.DisposeAsync()
            End If

            If pending2 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
            End If
        End If

        For i As Integer = 0 To 2 - 1
            Dim entry As Res = New Res(""loop"" & i), other As Res = New Res(""other"" & i)
            Dim pending4 As Exception = Nothing
            Try
                Dim pending3 As Exception = Nothing
                Try
                    Console.WriteLine(entry.Name & other.Name)
                Catch failure3 As Exception
                    pending3 = failure3
                End Try

                If other IsNot Nothing Then
                    Await other.DisposeAsync()
                End If

                If pending3 IsNot Nothing Then
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
                End If
            Catch failure4 As Exception
                pending4 = failure4
            End Try

            If entry IsNot Nothing Then
                Await entry.DisposeAsync()
            End If

            If pending4 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending4).Throw()
            End If
        Next

        Dim later = ""later""
        Dim later2 = New Res(later)
        Dim pending5 As Exception = Nothing
        Try
            Console.WriteLine(later2.Name)
        Catch failure5 As Exception
            pending5 = failure5
        End Try

        If later2 IsNot Nothing Then
            Await later2.DisposeAsync()
        End If

        If pending5 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending5).Throw()
        End If

        Dim inner2 = ""x""
        Console.WriteLine(inner2)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub TypeNameVariableClash()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;

public class Res : IAsyncDisposable
{
    public string Name = ""n"";
    public ValueTask DisposeAsync() { return default; }
}

public class Program
{
    static async Task Run()
    {
        await using (var res = new Res())
        {
            Console.WriteLine(res.Name);
        }
        await using (var res = new Res())
        {
            Console.WriteLine(res.Name);
        }
    }
}",
"Imports System.Threading.Tasks

Public Class Res
    Implements IAsyncDisposable

    Public Name As String = ""n""

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return CType(Nothing, ValueTask)
    End Function
End Class

Public Class Program

    Private Shared Async Function Run() As Task
        If True Then
            Dim res1 = New Res
            Dim pending As Exception = Nothing
            Try
                Console.WriteLine(res1.Name)
            Catch failure As Exception
                pending = failure
            End Try

            If res1 IsNot Nothing Then
                Await res1.DisposeAsync()
            End If

            If pending IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
            End If
        End If

        If True Then
            Dim res1 = New Res
            Dim pending1 As Exception = Nothing
            Try
                Console.WriteLine(res1.Name)
            Catch failure1 As Exception
                pending1 = failure1
            End Try

            If res1 IsNot Nothing Then
                Await res1.DisposeAsync()
            End If

            If pending1 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
            End If
        End If
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AsyncDisposalForms()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Res : IAsyncDisposable
{
    private readonly string _name;
    public Res(string name) { _name = name; Console.WriteLine(""open "" + name); }
    public string Name => _name;
    public async ValueTask DisposeAsync()
    {
        await Task.Delay(1);
        Console.WriteLine(""close "" + _name);
    }
}

public class Both : IDisposable, IAsyncDisposable
{
    public void Dispose() { Console.WriteLine(""sync dispose""); }
    public ValueTask DisposeAsync() { Console.WriteLine(""async dispose""); return default; }
}

public class Program
{
    public static void Main()
    {
        Run().GetAwaiter().GetResult();
    }

    static async Task<int> Declaration()
    {
        await using var a = new Res(""decl-a"");
        await using var b = new Res(""decl-b"");
        Console.WriteLine(""in declaration scope"");
        if (a.Name == ""x"") return 1;
        return 2;
    }

    static async Task Both1()
    {
        await using (var x = new Both()) { Console.WriteLine(""both""); }
        using (var y = new Both()) { Console.WriteLine(""both sync""); }
    }

    static async IAsyncEnumerable<int> Iter()
    {
        await using (var r = new Res(""iter""))
        {
            yield return 1;
            yield return 2;
        }
    }

    static async Task Generic<T>(T value) where T : IAsyncDisposable
    {
        await using (value)
        {
            Console.WriteLine(""generic"");
        }
    }

    static async Task<string> Returns(int n)
    {
        await using (var r = new Res(""ret"" + n))
        {
            if (n == 0) return ""zero"";
            if (n == 1)
            {
                for (int i = 0; i < 3; i++) { if (i == 1) return ""loop"" + i; }
            }
            Console.WriteLine(""body "" + n);
        }
        return ""end"";
    }

    static async Task VoidReturn(bool skip)
    {
        await using var r = new Res(""void"");
        if (skip) return;
        Console.WriteLine(""late"");
    }

    static async Task Outer()
    {
        for (int i = 0; i < 3; i++)
        {
            await using (var r = new Res(""outer"" + i))
            {
                if (i == 0) continue;
                if (i == 1) break;
            }
        }
    }

    static async IAsyncEnumerable<int> Early(int stop)
    {
        await using var r = new Res(""early"");
        for (int i = 0; i < 5; i++)
        {
            if (i == stop) yield break;
            yield return i;
        }
    }

    static async Task Run()
    {
        Console.WriteLine(await Declaration());
        await Both1();
        await foreach (var i in Iter()) { Console.WriteLine(i); }
        await foreach (var i in Iter()) { Console.WriteLine(i); break; }
        await Generic(new Res(""gen""));
        Console.WriteLine(await Returns(0));
        Console.WriteLine(await Returns(1));
        Console.WriteLine(await Returns(2));
        await VoidReturn(true);
        await VoidReturn(false);
        await Outer();
        await foreach (var i in Early(2)) Console.WriteLine(i);
        await foreach (var i in Early(9)) Console.WriteLine(i);
        await foreach (var i in Early(9)) { Console.WriteLine(i); break; }
    }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class Res
    Implements IAsyncDisposable

    Private Async Function DisposeAsyncCore() As Task
        Await Task.Delay(1)
        Console.WriteLine(""close "" & _name)
    End Function

    Private ReadOnly _name As String

    Public Sub New(name As String)
        _name = name
        Console.WriteLine(""open "" & name)
    End Sub

    Public ReadOnly Property Name As String
        Get
            Return _name
        End Get
    End Property

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return New ValueTask(DisposeAsyncCore())
    End Function
End Class

Public Class Both
    Implements IDisposable, IAsyncDisposable

    Public Sub Dispose() Implements IDisposable.Dispose
        Console.WriteLine(""sync dispose"")
    End Sub

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Console.WriteLine(""async dispose"")
        Return CType(Nothing, ValueTask)
    End Function
End Class

Public Class Program

    Public Shared Sub Main()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Declaration() As Task(Of Integer)
        Dim a As New Res(""decl-a"")
        Dim outcome As (Integer, Integer) = Nothing
        Dim pending As Exception = Nothing
        Try
            outcome = Await (Async Function() As Task(Of (Integer, Integer))
                                 Dim b As New Res(""decl-b"")
                                 Dim outcome1 As (Integer, Integer) = Nothing
                                 Dim pending1 As Exception = Nothing
                                 Try
                                     outcome1 = Await (Async Function() As Task(Of (Integer, Integer))
                                                           Console.WriteLine(""in declaration scope"")
                                                           If a.Name = ""x"" Then
                                                               Return (1, 1)
                                                           End If

                                                           Return (1, 2)
                                                           Return (0, Nothing)
                                                       End Function)()
                                 Catch failure1 As Exception
                                     pending1 = failure1
                                 End Try

                                 If b IsNot Nothing Then
                                     Await b.DisposeAsync()
                                 End If

                                 If pending1 IsNot Nothing Then
                                     System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
                                 End If

                                 If outcome1.Item1 = 1 Then
                                     Return (1, outcome1.Item2)
                                 End If

                                 Return (0, Nothing)
                             End Function)()
        Catch failure As Exception
            pending = failure
        End Try

        If a IsNot Nothing Then
            Await a.DisposeAsync()
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        If outcome.Item1 = 1 Then
            Return outcome.Item2
        End If
    End Function

    Private Shared Async Function Both1() As Task
        Dim x = New Both
        Dim pending2 As Exception = Nothing
        Try
            Console.WriteLine(""both"")
        Catch failure2 As Exception
            pending2 = failure2
        End Try

        If x IsNot Nothing Then
            Await x.DisposeAsync()
        End If

        If pending2 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
        End If

        Using y As New Both
            Console.WriteLine(""both sync"")
        End Using
    End Function

    Private Shared Function Iter() As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   Dim r = New Res(""iter"")
                                                                   Dim pending3 As Exception = Nothing
                                                                   Try
                                                                       Await channel.YieldAsync(1)
                                                                       Await channel.YieldAsync(2)
                                                                   Catch failure3 As Exception
                                                                       pending3 = failure3
                                                                   End Try

                                                                   If r IsNot Nothing Then
                                                                       Await r.DisposeAsync()
                                                                   End If

                                                                   If pending3 IsNot Nothing Then
                                                                       System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
                                                                   End If
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Private Shared Async Function Generic(Of T As IAsyncDisposable)(_value As T) As Task
        Dim resource = _value
        Dim pending4 As Exception = Nothing
        Try
            Console.WriteLine(""generic"")
        Catch failure4 As Exception
            pending4 = failure4
        End Try

        If resource IsNot Nothing Then
            Await resource.DisposeAsync()
        End If

        If pending4 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending4).Throw()
        End If
    End Function

    Private Shared Async Function Returns(n As Integer) As Task(Of String)
        Dim r = New Res(""ret"" & n)
        Dim outcome2 As (Integer, String) = Nothing
        Dim pending5 As Exception = Nothing
        Try
            outcome2 = Await (Async Function() As Task(Of (Integer, String))
                                  If n = 0 Then
                                      Return (1, ""zero"")
                                  End If

                                  If n = 1 Then
                                      For i As Integer = 0 To 3 - 1
                                          If i = 1 Then
                                              Return (1, ""loop"" & i)
                                          End If
                                      Next
                                  End If

                                  Console.WriteLine(""body "" & n)
                                  Return (0, Nothing)
                              End Function)()
        Catch failure5 As Exception
            pending5 = failure5
        End Try

        If r IsNot Nothing Then
            Await r.DisposeAsync()
        End If

        If pending5 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending5).Throw()
        End If

        If outcome2.Item1 = 1 Then
            Return outcome2.Item2
        End If

        Return ""end""
    End Function

    Private Shared Async Function VoidReturn(skip As Boolean) As Task
        Dim r As New Res(""void"")
        Dim outcome3 As Integer = Nothing
        Dim pending6 As Exception = Nothing
        Try
            outcome3 = Await (Async Function() As Task(Of Integer)
                                  If skip Then
                                      Return 1
                                  End If

                                  Console.WriteLine(""late"")
                                  Return 0
                              End Function)()
        Catch failure6 As Exception
            pending6 = failure6
        End Try

        If r IsNot Nothing Then
            Await r.DisposeAsync()
        End If

        If pending6 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending6).Throw()
        End If

        If outcome3 = 1 Then
            Return
        End If
    End Function

    Private Shared Async Function Outer() As Task
        For i As Integer = 0 To 3 - 1
            Dim r = New Res(""outer"" & i)
            Dim outcome4 As Integer = Nothing
            Dim pending7 As Exception = Nothing
            Try
                outcome4 = Await (Async Function() As Task(Of Integer)
                                      If i = 0 Then
                                          Return 2
                                      End If

                                      If i = 1 Then
                                          Return 3
                                      End If

                                      Return 0
                                  End Function)()
            Catch failure7 As Exception
                pending7 = failure7
            End Try

            If r IsNot Nothing Then
                Await r.DisposeAsync()
            End If

            If pending7 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending7).Throw()
            End If

            If outcome4 = 2 Then
                Continue For
            End If

            If outcome4 = 3 Then
                Exit For
            End If
        Next
    End Function

    Private Shared Function Early([stop] As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channel1Token As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel1 As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel1.Start(Async Function() As Task
                                                                    Dim r As New Res(""early"")
                                                                    Dim outcome5 As Integer = Nothing
                                                                    Dim pending8 As Exception = Nothing
                                                                    Try
                                                                        outcome5 = Await (Async Function() As Task(Of Integer)
                                                                                              For i As Integer = 0 To 5 - 1
                                                                                                  If i = [stop] Then
                                                                                                      Return 1
                                                                                                  End If

                                                                                                  Await channel1.YieldAsync(i)
                                                                                              Next

                                                                                              Return 0
                                                                                          End Function)()
                                                                    Catch failure8 As Exception
                                                                        pending8 = failure8
                                                                    End Try

                                                                    If r IsNot Nothing Then
                                                                        Await r.DisposeAsync()
                                                                    End If

                                                                    If pending8 IsNot Nothing Then
                                                                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending8).Throw()
                                                                    End If

                                                                    If outcome5 = 1 Then
                                                                        Return
                                                                    End If
                                                                End Function)
                                                 Return channel1
                                             End Function)
    End Function

    Private Shared Async Function Run() As Task
        Console.WriteLine(Await Declaration())
        Await Both1()
        Dim messageEnumerator = Iter().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending9 As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim i = messageEnumerator.Current
                Console.WriteLine(i)
            End While
        Catch failure9 As Exception
            pending9 = failure9
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending9 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending9).Throw()
        End If

        Dim messageEnumerator1 = Iter().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending10 As Exception = Nothing
        Try
            While Await messageEnumerator1.MoveNextAsync
                Dim i = messageEnumerator1.Current
                Console.WriteLine(i)
                Exit While
            End While
        Catch failure10 As Exception
            pending10 = failure10
        End Try

        If messageEnumerator1 IsNot Nothing Then
            Await messageEnumerator1.DisposeAsync
        End If

        If pending10 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending10).Throw()
        End If

        Await Generic(New Res(""gen""))
        Console.WriteLine(Await Returns(0))
        Console.WriteLine(Await Returns(1))
        Console.WriteLine(Await Returns(2))
        Await VoidReturn(True)
        Await VoidReturn(False)
        Await Outer()
        Dim messageEnumerator2 = Early(2).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending11 As Exception = Nothing
        Try
            While Await messageEnumerator2.MoveNextAsync
                Dim i = messageEnumerator2.Current
                Console.WriteLine(i)
            End While
        Catch failure11 As Exception
            pending11 = failure11
        End Try

        If messageEnumerator2 IsNot Nothing Then
            Await messageEnumerator2.DisposeAsync
        End If

        If pending11 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending11).Throw()
        End If

        Dim messageEnumerator3 = Early(9).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending12 As Exception = Nothing
        Try
            While Await messageEnumerator3.MoveNextAsync
                Dim i = messageEnumerator3.Current
                Console.WriteLine(i)
            End While
        Catch failure12 As Exception
            pending12 = failure12
        End Try

        If messageEnumerator3 IsNot Nothing Then
            Await messageEnumerator3.DisposeAsync
        End If

        If pending12 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending12).Throw()
        End If

        Dim messageEnumerator4 = Early(9).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending13 As Exception = Nothing
        Try
            While Await messageEnumerator4.MoveNextAsync
                Dim i = messageEnumerator4.Current
                Console.WriteLine(i)
                Exit While
            End While
        Catch failure13 As Exception
            pending13 = failure13
        End Try

        If messageEnumerator4 IsNot Nothing Then
            Await messageEnumerator4.DisposeAsync
        End If

        If pending13 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending13).Throw()
        End If
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub AwaitUsingLoopJumps()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Res : IAsyncDisposable
{
    private readonly string _name;
    public Res(string name) { _name = name; Console.WriteLine(""open "" + name); }
    public async ValueTask DisposeAsync()
    {
        await Task.Delay(1);
        Console.WriteLine(""close "" + _name);
    }
}

public class Program
{
    public static void Main()
    {
        Run().GetAwaiter().GetResult();
    }

    static async Task Loops()
    {
        for (int i = 0; i < 4; i++)
        {
            await using (var r = new Res(""for"" + i))
            {
                if (i == 0) continue;
                if (i == 2) break;
                Console.WriteLine(""body "" + i);
            }
        }
        int n = 0;
        while (n < 4)
        {
            n++;
            await using var w = new Res(""while"" + n);
            if (n == 1) continue;
            if (n == 3) break;
            Console.WriteLine(""w body "" + n);
        }
        foreach (var item in new[] { ""a"", ""b"", ""c"" })
        {
            await using (var f = new Res(item))
            {
                switch (item)
                {
                    case ""a"": break;
                    case ""b"": continue;
                    default: Console.WriteLine(""default""); break;
                }
                Console.WriteLine(""after switch "" + item);
            }
        }
    }

    static async Task<int> Mixed(int n)
    {
        for (int i = 0; i < 5; i++)
        {
            await using (var m = new Res(""mixed"" + i))
            {
                if (i == n) return i * 10;
                if (i < 2) continue;
                if (i == 3) break;
            }
        }
        return -1;
    }

    static async IAsyncEnumerable<int> Gen()
    {
        for (int i = 0; i < 4; i++)
        {
            await using (var g = new Res(""gen"" + i))
            {
                if (i == 1) continue;
                if (i == 3) break;
                yield return i;
            }
        }
    }

    static async Task Run()
    {
        await Loops();
        Console.WriteLine(await Mixed(1));
        Console.WriteLine(await Mixed(2));
        Console.WriteLine(await Mixed(4));
        Console.WriteLine(await Mixed(9));
        await foreach (var x in Gen()) Console.WriteLine(x);
    }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class Res
    Implements IAsyncDisposable

    Private Async Function DisposeAsyncCore() As Task
        Await Task.Delay(1)
        Console.WriteLine(""close "" & _name)
    End Function

    Private ReadOnly _name As String

    Public Sub New(name As String)
        _name = name
        Console.WriteLine(""open "" & name)
    End Sub

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return New ValueTask(DisposeAsyncCore())
    End Function
End Class

Public Class Program

    Public Shared Sub Main()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Loops() As Task
        For i As Integer = 0 To 4 - 1
            Dim r = New Res(""for"" & i)
            Dim outcome As Integer = Nothing
            Dim pending As Exception = Nothing
            Try
                outcome = Await (Async Function() As Task(Of Integer)
                                     If i = 0 Then
                                         Return 2
                                     End If

                                     If i = 2 Then
                                         Return 3
                                     End If

                                     Console.WriteLine(""body "" & i)
                                     Return 0
                                 End Function)()
            Catch failure As Exception
                pending = failure
            End Try

            If r IsNot Nothing Then
                Await r.DisposeAsync()
            End If

            If pending IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
            End If

            If outcome = 2 Then
                Continue For
            End If

            If outcome = 3 Then
                Exit For
            End If
        Next

        Dim n = 0
        While n < 4
            n += 1
            Dim w As New Res(""while"" & n)
            Dim outcome1 As Integer = Nothing
            Dim pending1 As Exception = Nothing
            Try
                outcome1 = Await (Async Function() As Task(Of Integer)
                                      If n = 1 Then
                                          Return 2
                                      End If

                                      If n = 3 Then
                                          Return 3
                                      End If

                                      Console.WriteLine(""w body "" & n)
                                      Return 0
                                  End Function)()
            Catch failure1 As Exception
                pending1 = failure1
            End Try

            If w IsNot Nothing Then
                Await w.DisposeAsync()
            End If

            If pending1 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
            End If

            If outcome1 = 2 Then
                Continue While
            End If

            If outcome1 = 3 Then
                Exit While
            End If
        End While

        For Each item In {""a"", ""b"", ""c""}
            Dim f = New Res(item)
            Dim outcome2 As Integer = Nothing
            Dim pending2 As Exception = Nothing
            Try
                outcome2 = Await (Async Function() As Task(Of Integer)
                                      Select Case item
                                          Case ""a""
                                          Case ""b""
                                              Return 2
                                          Case Else
                                              Console.WriteLine(""default"")
                                      End Select

                                      Console.WriteLine(""after switch "" & item)
                                      Return 0
                                  End Function)()
            Catch failure2 As Exception
                pending2 = failure2
            End Try

            If f IsNot Nothing Then
                Await f.DisposeAsync()
            End If

            If pending2 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
            End If

            If outcome2 = 2 Then
                Continue For
            End If
        Next
    End Function

    Private Shared Async Function Mixed(n As Integer) As Task(Of Integer)
        For i As Integer = 0 To 5 - 1
            Dim m = New Res(""mixed"" & i)
            Dim outcome3 As (Integer, Integer) = Nothing
            Dim pending3 As Exception = Nothing
            Try
                outcome3 = Await (Async Function() As Task(Of (Integer, Integer))
                                      If i = n Then
                                          Return (1, i * 10)
                                      End If

                                      If i < 2 Then
                                          Return (2, Nothing)
                                      End If

                                      If i = 3 Then
                                          Return (3, Nothing)
                                      End If

                                      Return (0, Nothing)
                                  End Function)()
            Catch failure3 As Exception
                pending3 = failure3
            End Try

            If m IsNot Nothing Then
                Await m.DisposeAsync()
            End If

            If pending3 IsNot Nothing Then
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
            End If

            If outcome3.Item1 = 1 Then
                Return outcome3.Item2
            End If

            If outcome3.Item1 = 2 Then
                Continue For
            End If

            If outcome3.Item1 = 3 Then
                Exit For
            End If
        Next

        Return -1
    End Function

    Private Shared Function Gen() As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To 4 - 1
                                                                       Dim g = New Res(""gen"" & i)
                                                                       Dim outcome4 As Integer = Nothing
                                                                       Dim pending4 As Exception = Nothing
                                                                       Try
                                                                           outcome4 = Await (Async Function() As Task(Of Integer)
                                                                                                 If i = 1 Then
                                                                                                     Return 2
                                                                                                 End If

                                                                                                 If i = 3 Then
                                                                                                     Return 3
                                                                                                 End If

                                                                                                 Await channel.YieldAsync(i)
                                                                                                 Return 0
                                                                                             End Function)()
                                                                       Catch failure4 As Exception
                                                                           pending4 = failure4
                                                                       End Try

                                                                       If g IsNot Nothing Then
                                                                           Await g.DisposeAsync()
                                                                       End If

                                                                       If pending4 IsNot Nothing Then
                                                                           System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending4).Throw()
                                                                       End If

                                                                       If outcome4 = 2 Then
                                                                           Continue For
                                                                       End If

                                                                       If outcome4 = 3 Then
                                                                           Exit For
                                                                       End If
                                                                   Next
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Private Shared Async Function Run() As Task
        Await Loops()
        Console.WriteLine(Await Mixed(1))
        Console.WriteLine(Await Mixed(2))
        Console.WriteLine(Await Mixed(4))
        Console.WriteLine(Await Mixed(9))
        Dim messageEnumerator = Gen().GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending5 As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim x = messageEnumerator.Current
                Console.WriteLine(x)
            End While
        Catch failure5 As Exception
            pending5 = failure5
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending5 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending5).Throw()
        End If
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub AwaitUsingGotoJumps()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;

public class Res : IAsyncDisposable
{
    private readonly string _name;
    public Res(string name) { _name = name; Console.WriteLine(""open "" + name); }
    public async ValueTask DisposeAsync()
    {
        await Task.Delay(1);
        Console.WriteLine(""close "" + _name);
    }
}

public class Program
{
    public static void Main()
    {
        Run().GetAwaiter().GetResult();
    }

    static async Task<int> Jumps(int n)
    {
        int attempts = 0;
    retry:
        attempts++;
        await using (var r = new Res(""try"" + attempts))
        {
            if (attempts < n) goto retry;
            if (n == 9) goto done;
            Console.WriteLine(""body "" + attempts);
        }
        return attempts;
    done:
        Console.WriteLine(""done"");
        return -attempts;
    }

    static async Task Inner(int n)
    {
        await using (var a = new Res(""a"" + n))
        {
            await using (var b = new Res(""b"" + n))
            {
                switch (n)
                {
                    case 0:
                        Console.WriteLine(""zero"");
                        goto case 1;
                    case 1:
                        Console.WriteLine(""one"");
                        break;
                    default:
                        goto end;
                }
                int k = 0;
            again:
                k++;
                if (k < 2) goto again;
                Console.WriteLine(""k "" + k);
            }
            Console.WriteLine(""after b"");
        }
    end:
        Console.WriteLine(""end "" + n);
    }

    static async Task Run()
    {
        Console.WriteLine(await Jumps(1));
        Console.WriteLine(await Jumps(3));
        Console.WriteLine(await Jumps(9));
        await Inner(0);
        await Inner(5);
    }
}",
"Imports System.Threading.Tasks

Public Class Res
    Implements IAsyncDisposable

    Private Async Function DisposeAsyncCore() As Task
        Await Task.Delay(1)
        Console.WriteLine(""close "" & _name)
    End Function

    Private ReadOnly _name As String

    Public Sub New(name As String)
        _name = name
        Console.WriteLine(""open "" & name)
    End Sub

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return New ValueTask(DisposeAsyncCore())
    End Function
End Class

Public Class Program

    Public Shared Sub Main()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Jumps(n As Integer) As Task(Of Integer)
        Dim attempts = 0
retry:
        attempts += 1
        Dim r = New Res(""try"" & attempts)
        Dim outcome As Integer = Nothing
        Dim pending As Exception = Nothing
        Try
            outcome = Await (Async Function() As Task(Of Integer)
                                 If attempts < n Then
                                     Return 2
                                 End If

                                 If n = 9 Then
                                     Return 3
                                 End If

                                 Console.WriteLine(""body "" & attempts)
                                 Return 0
                             End Function)()
        Catch failure As Exception
            pending = failure
        End Try

        If r IsNot Nothing Then
            Await r.DisposeAsync()
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If

        If outcome = 2 Then
            GoTo retry
        End If

        If outcome = 3 Then
            GoTo done
        End If

        Return attempts
done:
        Console.WriteLine(""done"")
        Return -attempts
    End Function

    Private Shared Async Function Inner(n As Integer) As Task
        Dim a = New Res(""a"" & n)
        Dim outcome2 As Integer = Nothing
        Dim pending2 As Exception = Nothing
        Try
            outcome2 = Await (Async Function() As Task(Of Integer)
                                  Dim b = New Res(""b"" & n)
                                  Dim outcome1 As Integer = Nothing
                                  Dim pending1 As Exception = Nothing
                                  Try
                                      outcome1 = Await (Async Function() As Task(Of Integer)
                                                            Select Case n
                                                                Case 0
                                                                    Console.WriteLine(""zero"")
                                                                    GoTo _1
                                                                Case 1
_1:
                                                                    Console.WriteLine(""one"")
                                                                Case Else
                                                                    Return 2
                                                            End Select

                                                            Dim k = 0
again:
                                                            k += 1
                                                            If k < 2 Then
                                                                GoTo again
                                                            End If

                                                            Console.WriteLine(""k "" & k)
                                                            Return 0
                                                        End Function)()
                                  Catch failure1 As Exception
                                      pending1 = failure1
                                  End Try

                                  If b IsNot Nothing Then
                                      Await b.DisposeAsync()
                                  End If

                                  If pending1 IsNot Nothing Then
                                      System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
                                  End If

                                  If outcome1 = 2 Then
                                      Return 2
                                  End If

                                  Console.WriteLine(""after b"")
                                  Return 0
                              End Function)()
        Catch failure2 As Exception
            pending2 = failure2
        End Try

        If a IsNot Nothing Then
            Await a.DisposeAsync()
        End If

        If pending2 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
        End If

        If outcome2 = 2 Then
            GoTo [end]
        End If

[end]:
        Console.WriteLine(""end "" & n)
    End Function

    Private Shared Async Function Run() As Task
        Console.WriteLine(Await Jumps(1))
        Console.WriteLine(Await Jumps(3))
        Console.WriteLine(Await Jumps(9))
        Await Inner(0)
        Await Inner(5)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub AwaitUsingReturnTypes()
            TestConversionCSharpToVisualBasic("using System;
using System.Threading.Tasks;

Func<int, Task<int>> doubled = async n =>
{
    await using (var r = new Res(""lambda"" + n))
    {
        if (n > 1) return n * 2;
    }
    return -1;
};

Func<bool, Task> maybe = async stop =>
{
    await using var r = new Res(""void-lambda"");
    if (stop) return;
    Console.WriteLine(""not stopped"");
};

async ValueTask<string> Local(int n)
{
    await using (var r = new Res(""local"" + n))
    {
        if (n == 0) return ""zero"";
    }
    return ""other"";
}

Console.WriteLine(await doubled(1));
Console.WriteLine(await doubled(4));
await maybe(true);
await maybe(false);
Console.WriteLine(await Local(0));
Console.WriteLine(await Local(1));

await using (var top = new Res(""top""))
{
    if (args.Length == 0) return 3;
}
return 0;

class Res : IAsyncDisposable
{
    private readonly string _name;
    public Res(string name) { _name = name; Console.WriteLine(""open "" + name); }
    public async ValueTask DisposeAsync()
    {
        await Task.Delay(1);
        Console.WriteLine(""close "" + _name);
    }
}",
"Imports System.Threading.Tasks

Module Program

    Function Main(args As String()) As Integer
        Return MainAsync(args).GetAwaiter().GetResult()
    End Function

    Async Function MainAsync(args As String()) As System.Threading.Tasks.Task(Of Integer)

        Dim doubled As Func(Of Integer, Task(Of Integer)) = Async Function(n) As Threading.Tasks.Task(Of Integer)
                                                                Dim r = New Res(""lambda"" & n)
                                                                Dim outcome As (Integer, Integer) = Nothing
                                                                Dim pending As Exception = Nothing
                                                                Try
                                                                    outcome = Await (Async Function() As Task(Of (Integer, Integer))
                                                                                         If n > 1 Then
                                                                                             Return (1, n * 2)
                                                                                         End If

                                                                                         Return (0, Nothing)
                                                                                     End Function)()
                                                                Catch failure As Exception
                                                                    pending = failure
                                                                End Try

                                                                If r IsNot Nothing Then
                                                                    Await r.DisposeAsync()
                                                                End If

                                                                If pending IsNot Nothing Then
                                                                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
                                                                End If

                                                                If outcome.Item1 = 1 Then
                                                                    Return outcome.Item2
                                                                End If

                                                                Return -1
                                                            End Function

        Dim maybe As Func(Of Boolean, Task) = Async Function([stop]) As System.Threading.Tasks.Task
                                                  Dim r As New Res(""void-lambda"")
                                                  Dim outcome1 As Integer = Nothing
                                                  Dim pending1 As Exception = Nothing
                                                  Try
                                                      outcome1 = Await (Async Function() As Task(Of Integer)
                                                                            If [stop] Then
                                                                                Return 1
                                                                            End If

                                                                            Console.WriteLine(""not stopped"")
                                                                            Return 0
                                                                        End Function)()
                                                  Catch failure1 As Exception
                                                      pending1 = failure1
                                                  End Try

                                                  If r IsNot Nothing Then
                                                      Await r.DisposeAsync()
                                                  End If

                                                  If pending1 IsNot Nothing Then
                                                      System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending1).Throw()
                                                  End If

                                                  If outcome1 = 1 Then
                                                      Return
                                                  End If
                                              End Function

        Console.WriteLine(Await doubled(1))
        Console.WriteLine(Await doubled(4))
        Await maybe(True)
        Await maybe(False)
        Console.WriteLine(Await Local(0))
        Console.WriteLine(Await Local(1))

        Dim top = New Res(""top"")
        Dim outcome3 As (Integer, Integer) = Nothing
        Dim pending3 As Exception = Nothing
        Try
            outcome3 = Await (Async Function() As Task(Of (Integer, Integer))
                                  If args.Length = 0 Then
                                      Return (1, 3)
                                  End If

                                  Return (0, Nothing)
                              End Function)()
        Catch failure3 As Exception
            pending3 = failure3
        End Try

        If top IsNot Nothing Then
            Await top.DisposeAsync()
        End If

        If pending3 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending3).Throw()
        End If

        If outcome3.Item1 = 1 Then
            Return outcome3.Item2
        End If

        Return 0
    End Function

    Async Function Local(n As Integer) As Task(Of String)

        Dim r = New Res(""local"" & n)
        Dim outcome2 As (Integer, String) = Nothing
        Dim pending2 As Exception = Nothing
        Try
            outcome2 = Await (Async Function() As Task(Of (Integer, String))
                                  If n = 0 Then
                                      Return (1, ""zero"")
                                  End If

                                  Return (0, Nothing)
                              End Function)()
        Catch failure2 As Exception
            pending2 = failure2
        End Try

        If r IsNot Nothing Then
            Await r.DisposeAsync()
        End If

        If pending2 IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending2).Throw()
        End If

        If outcome2.Item1 = 1 Then
            Return outcome2.Item2
        End If

        Return ""other""
    End Function

End Module

Class Res
    Implements IAsyncDisposable

    Private Async Function DisposeAsyncCore() As Task
        Await Task.Delay(1)
        Console.WriteLine(""close "" & _name)
    End Function

    Private ReadOnly _name As String

    Public Sub New(name As String)
        _name = name
        Console.WriteLine(""open "" & name)
    End Sub

    Public Function DisposeAsync() As ValueTask Implements System.IAsyncDisposable.DisposeAsync
        Return New ValueTask(DisposeAsyncCore())
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub MethodParameterCaseClash()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Program
{
    static void Other(bool early)
    {
        if (early) Console.WriteLine(""early"");
    }

    static int Early(int n) { return n + 1; }

    static int Both(int early)
    {
        return Early(early) + early;
    }

    static async Task Quiet(bool later)
    {
        if (later) Console.WriteLine(""later"");
        await Task.Delay(1);
    }

    static async IAsyncEnumerable<int> Later(int stop)
    {
        for (int i = 0; i < 3; i++)
        {
            if (i == stop) yield break;
            yield return i;
        }
    }

    public static void Main()
    {
        Other(true);
        Console.WriteLine(Early(5));
        Console.WriteLine(Both(2));
        Quiet(true).GetAwaiter().GetResult();
        Run().GetAwaiter().GetResult();
    }

    static async Task Run()
    {
        await foreach (var i in Later(2)) Console.WriteLine(i);
    }
}",
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Class Program

    Private Shared Sub Other(early As Boolean)
        If early Then
            Console.WriteLine(""early"")
        End If
    End Sub

    Private Shared Function Early(n As Integer) As Integer
        Return n + 1
    End Function

    Private Shared Function Both(early1 As Integer) As Integer
        Return Early(early1) + early1
    End Function

    Private Shared Async Function Quiet(later As Boolean) As Task
        If later Then
            Console.WriteLine(""later"")
        End If

        Await Task.Delay(1)
    End Function

    Private Shared Function Later([stop] As Integer) As IAsyncEnumerable(Of Integer)
        Return New __AsyncStream(Of Integer)(Function(channelToken As System.Threading.CancellationToken) As System.Collections.Generic.IAsyncEnumerator(Of Integer)
                                                 Dim channel As New __AsyncStreamEnumerator(Of Integer)()
                                                 channel.Start(Async Function() As Task
                                                                   For i As Integer = 0 To 3 - 1
                                                                       If i = [stop] Then
                                                                           Return
                                                                       End If

                                                                       Await channel.YieldAsync(i)
                                                                   Next
                                                               End Function)
                                                 Return channel
                                             End Function)
    End Function

    Public Shared Sub Main()
        Other(True)
        Console.WriteLine(Early(5))
        Console.WriteLine(Both(2))
        Quiet(True).GetAwaiter().GetResult()
        Run().GetAwaiter().GetResult()
    End Sub

    Private Shared Async Function Run() As Task
        Dim messageEnumerator = Later(2).GetAsyncEnumerator(Threading.CancellationToken.None)
        Dim pending As Exception = Nothing
        Try
            While Await messageEnumerator.MoveNextAsync
                Dim i = messageEnumerator.Current
                Console.WriteLine(i)
            End While
        Catch failure As Exception
            pending = failure
        End Try

        If messageEnumerator IsNot Nothing Then
            Await messageEnumerator.DisposeAsync
        End If

        If pending IsNot Nothing Then
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(pending).Throw()
        End If
    End Function

    Private NotInheritable Class __AsyncStream(Of T)
        Implements System.Collections.Generic.IAsyncEnumerable(Of T)

        Private ReadOnly _start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T))

        Public Sub New(start As Func(Of System.Threading.CancellationToken, System.Collections.Generic.IAsyncEnumerator(Of T)))
            _start = start
        End Sub

        Public Function GetAsyncEnumerator(Optional cancellationToken As System.Threading.CancellationToken = Nothing) As System.Collections.Generic.IAsyncEnumerator(Of T) Implements System.Collections.Generic.IAsyncEnumerable(Of T).GetAsyncEnumerator
            Return _start(cancellationToken)
        End Function
    End Class

    Private NotInheritable Class __AsyncStreamEnumerator(Of T)
        Implements System.Collections.Generic.IAsyncEnumerator(Of T)

        Private NotInheritable Class StopException
            Inherits Exception

        End Class

        Private _body As Func(Of Task)

        Private _bodyTask As Task

        Private _current As T

        Private _signal As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _resume As System.Threading.Tasks.TaskCompletionSource(Of Boolean)

        Private _done As Boolean

        Private Disposing As Boolean

        Public Sub Start(body As Func(Of Task))
            _body = body
        End Sub

        Public ReadOnly Property Current As T Implements System.Collections.Generic.IAsyncEnumerator(Of T).Current
            Get
                Return _current
            End Get
        End Property

        Public Function MoveNextAsync() As ValueTask(Of Boolean) Implements System.Collections.Generic.IAsyncEnumerator(Of T).MoveNextAsync
            Return New ValueTask(Of Boolean)(MoveNextCore())
        End Function

        Private Async Function MoveNextCore() As Task(Of Boolean)
            If _done Then
                Return False
            End If

            Dim signal As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _signal = signal
            If _bodyTask Is Nothing Then
                _bodyTask = Run()
            Else
                Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
                _resume = Nothing
                waiting.SetResult(True)
            End If

            Return Await signal.Task
        End Function

        Private Async Function Run() As Task
            Try
                Await _body()
            Catch ex As StopException
            Catch ex As Exception When Not Disposing
                _done = True
                _signal.SetException(ex)
                Return
            End Try

            _done = True
            _signal.TrySetResult(False)
        End Function

        Public Async Function YieldAsync(value As T) As Task
            _current = value
            Dim waiting As New System.Threading.Tasks.TaskCompletionSource(Of Boolean)(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously)
            _resume = waiting
            _signal.SetResult(True)
            Await waiting.Task
            If Disposing Then
                Throw New StopException()
            End If
        End Function

        Public Function DisposeAsync() As ValueTask Implements IAsyncDisposable.DisposeAsync
            Return New ValueTask(DisposeCore())
        End Function

        Private Async Function DisposeCore() As Task
            If _done Then
                Return
            End If

            If _bodyTask Is Nothing Then
                _done = True
                Return
            End If

            Disposing = True
            Dim waiting As System.Threading.Tasks.TaskCompletionSource(Of Boolean) = _resume
            _resume = Nothing
            If waiting IsNot Nothing Then
                waiting.SetResult(True)
            End If

            Await _bodyTask
            _done = True
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub MethodLocalCaseClash()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public class Program
{
    static void Other()
    {
        int early = 3;
        Console.WriteLine(early);
    }

    static int Early(int n) { return n + 1; }

    static int Both()
    {
        int early = 4;
        var items = new List<int> { early };
        foreach (var total in items) { early += total; }
        return Early(early) + early;
    }

    static int Total() { return 7; }

    static int Sum()
    {
        var total = Total();
        return total + Total();
    }

    static int Property { get { return 1; } }

    static int Use()
    {
        int property = 2;
        return Property + property;
    }

    public static void Main()
    {
        Other();
        Console.WriteLine(Early(5));
        Console.WriteLine(Both());
        Console.WriteLine(Sum());
        Console.WriteLine(Use());
    }
}",
"Imports System.Collections.Generic

Public Class Program

    Private Shared Sub Other()
        Dim early = 3
        Console.WriteLine(early)
    End Sub

    Private Shared Function Early(n As Integer) As Integer
        Return n + 1
    End Function

    Private Shared Function Both() As Integer
        Dim early1 = 4
        Dim items As New List(Of Integer) From {early1}
        For Each total As Integer In items
            early1 += total
        Next

        Return Early(early1) + early1
    End Function

    Private Shared Function Total() As Integer
        Return 7
    End Function

    Private Shared Function Sum() As Integer
        Dim total1 = Total()
        Return total1 + Total()
    End Function

    Private Shared ReadOnly Property [Property] As Integer
        Get
            Return 1
        End Get
    End Property

    Private Shared Function Use() As Integer
        Dim property1 = 2
        Return [Property] + property1
    End Function

    Public Shared Sub Main()
        Other()
        Console.WriteLine(Early(5))
        Console.WriteLine(Both())
        Console.WriteLine(Sum())
        Console.WriteLine(Use())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub MethodLocalCaseClashForms()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public class Program
{
    static int Total() { return 7; }
    static int Count() { return 2; }
    static bool Parse(string s, out int value) { return int.TryParse(s, out value); }
    static string Name() { return ""n""; }
    static int Item() { return 1; }

    static int Locals(object o)
    {
        int sum = 0;
        for (var total = 0; total < 3; total++) { sum += total; }
        if (Parse(""5"", out var count)) { sum += count; }
        if (o is string name) { sum += name.Length; }
        try { throw new Exception(""x""); }
        catch (Exception item) { sum += item.Message.Length; }
        foreach (var (key, total) in new Dictionary<string, int> { [""a""] = 4 }) { sum += total; }
        Func<int, int> f = count2 => count2 + 1;
        return sum + f(1) + Total() + Count() + Item() + Name().Length;
    }

    public static void Main()
    {
        Console.WriteLine(Locals(""abc""));
    }
}",
"Imports System.Collections.Generic
Imports System.Runtime.InteropServices

Public Class Program

    Private Shared Function Total() As Integer
        Return 7
    End Function

    Private Shared Function Count() As Integer
        Return 2
    End Function

    Private Shared Function Parse(s As String, <Out> ByRef _value As Integer) As Boolean
        Return Integer.TryParse(s, _value)
    End Function

    Private Shared Function Name() As String
        Return ""n""
    End Function

    Private Shared Function Item() As Integer
        Return 1
    End Function

    Private Shared Function Locals(o As Object) As Integer
        Dim sum = 0
        For total1 = 0 To 3 - 1
            sum += total1
        Next

        Dim count1 As Integer = Nothing
        If Parse(""5"", count1) Then
            sum += count1
        End If

        Dim name1 As String = TryCast(o, String)
        If name1 IsNot Nothing Then
            sum += name1.Length
        End If

        Try
            Throw New Exception(""x"")
        Catch item1 As Exception
            sum += item1.Message.Length
        End Try

        For Each tempTuple In New Dictionary(Of String, Integer) From {{""a"", 4}
        }
            Dim key As String
            Dim total1 As Integer
            Call tempTuple.Deconstruct(key, total1)
            sum += total1
        Next

        Dim f As Func(Of Integer, Integer) = Function(count2) count2 + 1
        Return sum + f(1) + Total() + Count() + Item() + Name().Length
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Locals(""abc""))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub NameClashCoverage()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public class Program
{
    static int Total() { return 7; }
    static int Count() { return 2; }
    static int Size { get { return 3; } }
    static int Name() { return 1; }
    static int Label() { return 2; }
    static int Width() { return 3; }

    static int Patterns(object o, (int, int) pair)
    {
        int sum = 0;
        var text = o switch { string total => total.Length, int count => count, _ => 0 };
        sum += text;
        var (size, label) = pair;
        sum += size + label;
        (int width, int total2) = pair;
        sum += width + total2;
        foreach (var (name, count) in new[] { (1, 2) }) { sum += name + count; }
        int Local(int total, int size2) { return total + size2; }
        sum += Local(1, 2);
        Func<int, int, int> g = (width2, label2) => width2 + label2;
        sum += g(1, 2);
        using (var total3 = new System.IO.StringReader(""ab"")) { sum += total3.ReadToEnd().Length; }
        return sum + Total() + Count() + Size + Name() + Label() + Width();
    }

    public static void Main()
    {
        Console.WriteLine(Patterns(""abc"", (4, 5)));
        Console.WriteLine(Patterns(6, (4, 5)));
    }
}",
"Imports System.Collections.Generic

Public Class Program

    Private Shared Function Total() As Integer
        Return 7
    End Function

    Private Shared Function Count() As Integer
        Return 2
    End Function

    Private Shared ReadOnly Property Size As Integer
        Get
            Return 3
        End Get
    End Property

    Private Shared Function Name() As Integer
        Return 1
    End Function

    Private Shared Function Label() As Integer
        Return 2
    End Function

    Private Shared Function Width() As Integer
        Return 3
    End Function

    Private Shared Function Patterns(o As Object, pair As (Integer, Integer)) As Integer
        Dim sum = 0
        Dim tempVar As Integer
        Select True
            Case TypeOf o Is String
                Dim total1 As String = DirectCast(o, String)
                tempVar = total1.Length
            Case TypeOf o Is Integer
                Dim count1 As Integer = DirectCast(o, Integer)
                tempVar = count1
            Case Else
                tempVar = 0
        End Select

        Dim text As Integer = tempVar
        sum += text

        Dim TupleTempVar = pair
        Dim size1 = TupleTempVar.item1
        Dim label1 = TupleTempVar.item2
        sum += size1 + label1

        Dim TupleTempVar1 As (Item1 As Integer, Item2 As Integer) = pair :
        Dim width1 As Integer = TupleTempVar1.item1 :
        Dim total2 As Integer = TupleTempVar1.item2
        sum += width1 + total2
        For Each tempTuple In {(1, 2)}
            Dim name1 As Integer = tempTuple.Item1
            Dim count1 As Integer = tempTuple.Item2
            sum += name1 + count1
        Next

        ' TODO Check: Local function was replaced with Lambda
        Dim Local As Func(Of Integer, Integer, Integer) = Function(total3 As Integer, size2 As Integer) As Integer
                                                              Return total3 + size2
                                                          End Function
        sum += Local(1, 2)
        Dim g As Func(Of Integer, Integer, Integer) = Function(width2, label2) width2 + label2
        sum += g(1, 2)
        Using total3 As New IO.StringReader(""ab"")
            sum += total3.ReadToEnd().Length
        End Using

        Return sum + Total() + Count() + Size + Name() + Label() + Width()
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Patterns(""abc"", (4, 5)))
        Console.WriteLine(Patterns(6, (4, 5)))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub NameClashCoverageUses()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

public class Program
{
    static int Total() { return 7; }
    static int Size { get { return 3; } }
    static int limit = 10;
    static string Name() { return ""n""; }
    class Item { public int V = 1; }

    static int Lambdas()
    {
        Func<int, int> f = total => total + Total();
        Func<int, int> g = size => size + Size;
        Func<int, int> h = limit => limit + Program.limit;
        int Local(int name) { return name + Name().Length; }
        return f(1) + g(2) + h(3) + Local(4);
    }

    static int Patterns(object o)
    {
        switch (o)
        {
            case string total when total.Length > Total(): return 1;
            case string size: return size.Length + Size;
            case int limit: return limit + Program.limit;
            default: return 0;
        }
    }

    static int Linq()
    {
        var items = new[] { 1, 2, 3 };
        var total = items.Where(size => size > Size - 2).Select(name => name * 2).Sum();
        return total + Total();
    }

    static int Types()
    {
        var item = new Item();
        Item other = item;
        return item.V + other.V;
    }

    static int Tuples((int, int) pair)
    {
        var (total, size) = pair;
        var (limit2, name) = pair;
        return total + size + Total() + Size + limit2 + name;
    }

    public static void Main()
    {
        Console.WriteLine(Lambdas());
        Console.WriteLine(Patterns(""abcdefghij""));
        Console.WriteLine(Patterns(""ab""));
        Console.WriteLine(Patterns(5));
        Console.WriteLine(Linq());
        Console.WriteLine(Types());
        Console.WriteLine(Tuples((1, 2)));
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Public Class Program

    Private Shared Function Total() As Integer
        Return 7
    End Function

    Private Shared ReadOnly Property Size As Integer
        Get
            Return 3
        End Get
    End Property

    Shared limit As Integer = 10

    Private Shared Function Name() As String
        Return ""n""
    End Function

    Private Class Item

        Public V As Integer = 1
    End Class

    Private Shared Function Lambdas() As Integer
        Dim f As Func(Of Integer, Integer) = Function(total1) total1 + Total()
        Dim g As Func(Of Integer, Integer) = Function(size1) size1 + Size
        Dim h As Func(Of Integer, Integer) = Function(limit) limit + Program.limit
        ' TODO Check: Local function was replaced with Lambda
        Dim Local As Func(Of Integer, Integer) = Function(name1 As Integer) As Integer
                                                     Return name1 + Name().Length
                                                 End Function
        Return f(1) + g(2) + h(3) + Local(4)
    End Function

    Private Shared Function Patterns(o As Object) As Integer
        Select Case True
            Case TypeOf o Is String AndAlso (DirectCast(o, String)).Length > Total()
                Dim total1 As String = CType(o, String)
                Return 1
            Case TypeOf o Is String
                Dim size1 As String = CType(o, String)
                Return size1.Length + Size
            Case TypeOf o Is Integer
                Dim limit As Integer = CType(o, Integer)
                Return limit + Program.limit
            Case Else
                Return 0
        End Select
    End Function

    Private Shared Function Linq() As Integer
        Dim items = {1, 2, 3}
        Dim total1 = items.Where(Function(size1) size1 > Size - 2).[Select](Function(name1) name1 * 2).Sum()
        Return total1 + Total()
    End Function

    Private Shared Function Types() As Integer
        Dim item1 As New Item
        Dim other = item1
        Return item1.V + other.V
    End Function

    Private Shared Function Tuples(pair As (Integer, Integer)) As Integer

        Dim TupleTempVar = pair
        Dim total1 = TupleTempVar.item1
        Dim size1 = TupleTempVar.item2

        Dim TupleTempVar1 = pair
        Dim limit2 = TupleTempVar1.item1
        Dim name1 = TupleTempVar1.item2
        Return total1 + size1 + Total() + Size + limit2 + name1
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Lambdas())
        Console.WriteLine(Patterns(""abcdefghij""))
        Console.WriteLine(Patterns(""ab""))
        Console.WriteLine(Patterns(5))
        Console.WriteLine(Linq())
        Console.WriteLine(Types())
        Console.WriteLine(Tuples((1, 2)))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub NameClashCoverageInherited()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public class Base
{
    protected int Total() { return 7; }
    protected int Size { get; set; } = 3;
    public event EventHandler Changed;
    protected void Raise() { Changed?.Invoke(this, EventArgs.Empty); }
    protected static int Limit = 5;
}

public enum Color { Red, Green }

public class Derived : Base
{
    int Run(int total, int size)
    {
        var limit = 2;
        var changed = 0;
        Changed += (s, e) => changed++;
        Raise();
        return total + size + Total() + Size + limit + Limit + changed;
    }

    int Locals()
    {
        int total = Total();
        int size = Size;
        foreach (var limit in new[] { 1, 2 }) { total += limit; }
        for (var raise = 0; raise < 2; raise++) { size += raise; }
        return total + size + Limit;
    }

    Color Pick(int color)
    {
        var red = color > 0 ? Color.Green : Color.Red;
        return red;
    }

    public static void Main()
    {
        var d = new Derived();
        Console.WriteLine(d.Run(1, 2));
        Console.WriteLine(d.Locals());
        Console.WriteLine(d.Pick(1));
    }
}",
"Imports System.Collections.Generic

Public Class Base

    Protected Function Total() As Integer
        Return 7
    End Function

    Protected Property Size As Integer = 3

    Public Event Changed As EventHandler

    Protected Sub Raise()
        RaiseEvent Changed(Me, EventArgs.Empty)
    End Sub

    Protected Shared Limit As Integer = 5
End Class

Public Enum Color
    Red
    Green
End Enum

Public Class Derived
    Inherits Base

    Private Function Run(total1 As Integer, size1 As Integer) As Integer
        Dim limit1 = 2
        Dim changed1 = 0
        AddHandler Changed, Sub(s, e) changed1 += 1
        Raise()
        Return total1 + size1 + Total() + Size + limit1 + Limit + changed1
    End Function

    Private Function Locals() As Integer
        Dim total1 = Total()
        Dim size1 = Size
        For Each limit1 In {1, 2}
            total1 += limit1
        Next

        For raise1 = 0 To 2 - 1
            size1 += raise1
        Next

        Return total1 + size1 + Limit
    End Function

    Private Function Pick(color1 As Integer) As Color
        Dim red1 As Color = If(color1 > 0, Color.Green, Color.Red)
        Return red1
    End Function

    Public Shared Sub Main()
        Dim d As New Derived
        Console.WriteLine(d.Run(1, 2))
        Console.WriteLine(d.Locals())
        Console.WriteLine(CObj(d.Pick(1)))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub EnumBoxedToObjectOverload()
            TestConversionCSharpToVisualBasic("using System;

public enum Color { Red, Green }

public class Program
{
    static void Show(object value) { Console.WriteLine(""object "" + value); }
    static void Show(int value) { Console.WriteLine(""int "" + value); }

    public static void Main()
    {
        Color c = Color.Green;
        Console.WriteLine(c);
        Console.WriteLine(Color.Red);
        Console.WriteLine(""{0}"", c);
        Show(c);
        Show((int)c);
        Console.WriteLine(c.ToString());
    }
}",
"Public Enum Color
    Red
    Green
End Enum

Public Class Program

    Private Shared Sub Show(_value As Object)
        Console.WriteLine(""object "" & Convert.ToString(_value))
    End Sub

    Private Shared Sub Show(_value As Integer)
        Console.WriteLine(""int "" & _value)
    End Sub

    Public Shared Sub Main()
        Dim c = Color.Green
        Console.WriteLine(CObj(c))
        Console.WriteLine(CObj(Color.Red))
        Console.WriteLine(""{0}"", CObj(c))
        Show(CObj(c))
        Show(CInt(c))
        Console.WriteLine(c.ToString())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub OverloadResolutionNumericKinds()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public class Program
{
    static void F(long v) { Console.WriteLine(""long "" + v); }
    static void F(double v) { Console.WriteLine(""double "" + v); }
    static void G(object o) { Console.WriteLine(""obj "" + o); }
    static void G(string s) { Console.WriteLine(""str "" + s); }
    static void H(char c) { Console.WriteLine(""char "" + c); }
    static void H(int i) { Console.WriteLine(""int "" + i); }
    static void K(byte b) { Console.WriteLine(""byte "" + b); }
    static void K(int i) { Console.WriteLine(""int "" + i); }

    public static void Main()
    {
        int i = 3; short s = 2; float f = 1.5f; char c = 'x'; byte b = 7; uint u = 5;
        F(i); F(s); F(f); F(u); F(c);
        G(null); G(""a""); G((object)""a""); G(i);
        H(c); H('y'); H(c + 1); H((char)(c + 1));
        K(b); K(1); K((byte)1); K(b + 1);
        Console.WriteLine(c);
        Console.WriteLine(c + 1);
        Console.WriteLine((char)(c + 1));
        Console.WriteLine('a' + 'b');
        Console.WriteLine("""" + c + 1);
        object o = c;
        Console.WriteLine(o);
        Console.WriteLine(i / 2 + "" "" + i / 2.0 + "" "" + (double)i / 2 + "" "" + 7 % 3 + "" "" + -7 / 2 + "" "" + -7 % 3);
        var list = new List<int> { 3, 1, 2 };
        list.Remove(1); list.RemoveAt(0);
        Console.WriteLine(string.Join("","", list));
        Console.WriteLine(1 + 2 + ""x"" + 1 + 2);
        Console.WriteLine(i == 3 ? 1 : 2.5);
        long big = int.MaxValue; big++;
        Console.WriteLine(big);
        Console.WriteLine(5 / 2 * 2.0);
        Console.WriteLine((int)3.7 + "" "" + (int)-3.7 + "" "" + Math.Round(2.5) + "" "" + (int)Math.Round(3.5));
    }
}",
"Imports System.Collections.Generic

Public Class Program

    Private Shared Sub F(v As Long)
        Console.WriteLine(""long "" & v)
    End Sub

    Private Shared Sub F(v As Double)
        Console.WriteLine(""double "" & v)
    End Sub

    Private Shared Sub G(o As Object)
        Console.WriteLine(""obj "" & Convert.ToString(o))
    End Sub

    Private Shared Sub G(s As String)
        Console.WriteLine(""str "" & s)
    End Sub

    Private Shared Sub H(c As Char)
        Console.WriteLine(""char "" & c)
    End Sub

    Private Shared Sub H(i As Integer)
        Console.WriteLine(""int "" & i)
    End Sub

    Private Shared Sub K(b As Byte)
        Console.WriteLine(""byte "" & b)
    End Sub

    Private Shared Sub K(i As Integer)
        Console.WriteLine(""int "" & i)
    End Sub

    Public Shared Sub Main()
        Dim i = 3
        Dim s As Short = 2
        Dim f1 = 1.5F
        Dim c = ""x""c
        Dim b As Byte = 7
        Dim u As UInteger = 5UI
        F(i)
        F(s)
        F(f1)
        F(u)
        F(AscW(c))
        G(Nothing)
        G(""a"")
        G(CObj(""a""))
        G(i)
        H(c)
        H(""y""c)
        H(AscW(c) + 1)
        H(ChrW((AscW(c) + 1)))
        K(b)
        K(1)
        K(CByte(1))
        K(b + 1)
        Console.WriteLine(c)
        Console.WriteLine(AscW(c) + 1)
        Console.WriteLine(ChrW((AscW(c) + 1)))
        Console.WriteLine(AscW(""a""c) + AscW(""b""c))
        Console.WriteLine("""" & c & 1)
        Dim o As Object = c
        Console.WriteLine(o)
        Console.WriteLine(i \ 2 & "" "" & i / 2.0 & "" "" & CDbl(i) / 2 & "" "" & 7 Mod 3 & "" "" & -7 \ 2 & "" "" & -7 Mod 3)
        Dim list1 As New List(Of Integer) From {3, 1, 2}
        list1.Remove(1)
        list1.RemoveAt(0)
        Console.WriteLine(String.Join("","", list1))
        Console.WriteLine(1 + 2 & ""x"" & 1 & 2)
        Console.WriteLine(If(i = 3, 1, 2.5))
        Dim big As Long = Integer.MaxValue
        big += 1
        Console.WriteLine(big)
        Console.WriteLine((5 \ 2) * 2.0)
        Console.WriteLine(CInt(Fix(3.7)) & "" "" & CInt(Fix(-3.7)) & "" "" & Math.Round(2.5) & "" "" & CInt(Fix(Math.Round(3.5))))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub RecordHierarchyEqualityAndPatterns()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public record Point(int X, int Y);
public abstract record Shape;
public record Circle(double R) : Shape;
public record Rect(double W, double H) : Shape;

public class Program
{
    static string Describe(object o) => o switch
    {
        null => ""null"",
        int n when n < 0 => ""neg "" + n,
        int n => ""int "" + n,
        string { Length: 0 } => ""empty"",
        string s => ""str "" + s,
        Point { X: 0, Y: 0 } => ""origin"",
        Point(var x, var y) when x == y => ""diag "" + x,
        Point p => ""pt "" + p.X + "","" + p.Y,
        Circle { R: > 10 } => ""big circle"",
        Circle c => ""circle "" + c.R,
        Rect r => ""rect "" + r.W * r.H,
        int[] { Length: > 2 } arr => ""arr "" + arr[0],
        IList<int> l => ""list "" + l.Count,
        _ => ""other""
    };

    static string Range(int n) => n switch { < 0 => ""neg"", >= 0 and < 10 => ""small"", 10 or 11 => ""ten"", _ => ""big"" };

    public static void Main()
    {
        foreach (var o in new object[] { null, -1, 5, """", ""hi"", new Point(0, 0), new Point(2, 2), new Point(1, 2), new Circle(11), new Circle(2), new Rect(2, 3), new int[] { 1, 2, 3 }, new List<int> { 1 }, 3.5 })
            Console.WriteLine(Describe(o));
        foreach (var n in new[] { -5, 0, 9, 10, 11, 50 })
            Console.WriteLine(Range(n));
        object x = 42;
        if (x is int i && i > 40) Console.WriteLine(""big "" + i);
        if (x is not string) Console.WriteLine(""not string"");
        if (x is int or long) Console.WriteLine(""integral"");
        var p = new Point(1, 2);
        var q = p with { Y = 5 };
        Console.WriteLine(p + "" "" + q + "" "" + (p == q) + "" "" + p.Equals(new Point(1, 2)));
        var (a, b) = p;
        Console.WriteLine(a + b);
        Shape sh = new Rect(1, 2);
        switch (sh)
        {
            case Circle { R: var r }: Console.WriteLine(""c"" + r); break;
            case Rect { W: var w, H: var h } when w < h: Console.WriteLine(""tall""); break;
            default: Console.WriteLine(""d""); break;
        }
        (int, string) tup = (1, ""a"");
        var msg = tup switch { (1, ""a"") => ""match"", (_, _) => ""no"" };
        Console.WriteLine(msg);
    }
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Imports System.Collections.Generic

Public Class Point

    Public Property X As Integer

    Public Property Y As Integer

    Sub New(X As Integer, Y As Integer)
        Me.X = X
        Me.Y = Y
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Point
        Return DirectCast(Me.MemberwiseClone, Point)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Point = TryCast(anotherObject, Point)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Point) As Boolean
        If Not Object.Equals(Me.X, anotherRecord.X) Then Return False
        If Not Object.Equals(Me.Y, anotherRecord.Y) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.X, Me.Y)
    End Function

    Public Overrides Function ToString() As String
        Return $""Point {{ X = {Me.X}, Y = {Me.Y} }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public MustInherit Class Shape

    Sub New
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Shape
        Return DirectCast(Me.MemberwiseClone, Shape)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Shape = TryCast(anotherObject, Shape)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Shape) As Boolean
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return MyBase.GetHashCode()
    End Function

    Public Overrides Function ToString() As String
        Return $""Shape {{ }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Circle
    Inherits Shape

    Public Property R As Double

    Sub New(R As Double)
        MyBase.New()
        Me.R = R
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Circle = TryCast(anotherObject, Circle)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Circle) As Boolean
        If Not Object.Equals(Me.R, anotherRecord.R) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.R)
    End Function

    Public Overrides Function ToString() As String
        Return $""Circle {{ R = {Me.R} }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Rect
    Inherits Shape

    Public Property W As Double

    Public Property H As Double

    Sub New(W As Double, H As Double)
        MyBase.New()
        Me.W = W
        Me.H = H
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Rect = TryCast(anotherObject, Rect)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Rect) As Boolean
        If Not Object.Equals(Me.W, anotherRecord.W) Then Return False
        If Not Object.Equals(Me.H, anotherRecord.H) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.W, Me.H)
    End Function

    Public Overrides Function ToString() As String
        Return $""Rect {{ W = {Me.W}, H = {Me.H} }}""
    End Function
End Class

Public Class Program

    Private Shared Function Describe(o As Object) As String
        Dim tempVar As String
        Select Case True
            Case o Is Nothing
                tempVar = ""null""
            Case TypeOf o Is Integer AndAlso DirectCast(o, Integer) < 0
                Dim n As Integer = DirectCast(o, Integer)
                tempVar = ""neg "" & n
            Case TypeOf o Is Integer
                Dim n As Integer = DirectCast(o, Integer)
                tempVar = ""int "" & n
            Case TypeOf o Is String AndAlso DirectCast(o, String).Length = 0
                tempVar = ""empty""
            Case TypeOf o Is String
                Dim s As String = DirectCast(o, String)
                tempVar = ""str "" & s
            Case TypeOf o Is Point AndAlso DirectCast(o, Point).X = 0 AndAlso DirectCast(o, Point).Y = 0
                tempVar = ""origin""
            Case TypeOf o Is Point AndAlso (DirectCast(o, Point).X) = (DirectCast(o, Point).Y)
                Dim x As Integer = DirectCast(o, Point).X
                Dim y As Integer = DirectCast(o, Point).Y
                tempVar = ""diag "" & x
            Case TypeOf o Is Point
                Dim p As Point = DirectCast(o, Point)
                tempVar = ""pt "" & p.X & "","" & p.Y
            Case TypeOf o Is Circle AndAlso DirectCast(o, Circle).R > 10
                tempVar = ""big circle""
            Case TypeOf o Is Circle
                Dim c As Circle = DirectCast(o, Circle)
                tempVar = ""circle "" & c.R
            Case TypeOf o Is Rect
                Dim r As Rect = DirectCast(o, Rect)
                tempVar = ""rect "" & r.W * r.H
            Case TypeOf o Is Integer() AndAlso DirectCast(o, Integer()).Length > 2
                Dim arr As Integer() = DirectCast(o, Integer())
                tempVar = ""arr "" & arr(0)
            Case TypeOf o Is IList(Of Integer)
                Dim l As IList(Of Integer) = DirectCast(o, IList(Of Integer))
                tempVar = ""list "" & l.Count
            Case Else
                tempVar = ""other""
        End Select

        Return tempVar
    End Function

    Private Shared Function Range(n As Integer) As String
        Dim tempVar1 As String
        Select Case True
            Case n < 0
                tempVar1 = ""neg""
            Case n >= 0 AndAlso n < 10
                tempVar1 = ""small""
            Case n = 10 OrElse n = 11
                tempVar1 = ""ten""
            Case Else
                tempVar1 = ""big""
        End Select

        Return tempVar1
    End Function

    Public Shared Sub Main()
        For Each o In New Object() {Nothing, -1, 5, """", ""hi"", New Point(0, 0), New Point(2, 2), New Point(1, 2), New Circle(11), New Circle(2), New Rect(2, 3), New Integer() {1, 2, 3}, New List(Of Integer) From {1}, 3.5}
            Console.WriteLine(Describe(o))
        Next

        For Each n In {-5, 0, 9, 10, 11, 50}
            Console.WriteLine(Range(n))
        Next

        Dim x As Object = 42
        Dim i As Integer = If(TypeOf x Is Integer, DirectCast(x, Integer), Nothing)
        If TypeOf x Is Integer AndAlso i > 40 Then
            Console.WriteLine(""big "" & i)
        End If

        If Not TypeOf x Is String Then
            Console.WriteLine(""not string"")
        End If

        If TypeOf x Is Integer OrElse TypeOf x Is Long Then
            Console.WriteLine(""integral"")
        End If

        Dim p As New Point(1, 2)
        Dim q As Point = Function(_p1 As Point) As Point
                             Dim temp As Point = _p1.Clone
                             With temp
                                 .Y = 5
                             End With
                             Return temp
                         End Function(p)
        Console.WriteLine(Convert.ToString(p) & "" "" & Convert.ToString(q) & "" "" & Object.Equals(p, q) & "" "" & p.Equals(New Point(1, 2)))

        Dim TempVar2 As Point = p
        Dim a = TempVar2.X
        Dim b = TempVar2.Y
        Console.WriteLine(a + b)
        Dim sh As Shape = New Rect(1, 2)
        Select Case True
            Case TypeOf sh Is Circle
                Dim r As Double = DirectCast(sh, Circle).R
                Console.WriteLine(""c"" & r)
            Case TypeOf sh Is Rect AndAlso (DirectCast(sh, Rect).W) < (DirectCast(sh, Rect).H)
                Dim w1 As Double = DirectCast(sh, Rect).W
                Dim h1 As Double = DirectCast(sh, Rect).H
                Console.WriteLine(""tall"")
            Case Else
                Console.WriteLine(""d"")
        End Select

        Dim tup As (Integer, String) = (1, ""a"")
        Dim tempVar3 As String
        Select Case True
            Case tup.Item1 = 1 AndAlso tup.Item2 = ""a""
                tempVar3 = ""match""
            Case Else
                tempVar3 = ""no""
        End Select

        Dim msg As String = tempVar3
        Console.WriteLine(msg)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub SwitchExpressionDesignatedRecursivePatterns()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public record Point(int X, int Y);
public record Circle(double R);
public class Program
{
    static string M0(object o) => o switch { int n when n < 0 => ""a"", _ => ""z"" };
    static string M1(object o) => o switch { string { Length: 0 } => ""a"", _ => ""z"" };
    static string M2(object o) => o switch { Point { X: 0, Y: 0 } => ""a"", _ => ""z"" };
    static string M3(object o) => o switch { Point(var x, var y) when x == y => ""a"" + x, _ => ""z"" };
    static string M4(object o) => o switch { Point p => ""a"" + p.X, _ => ""z"" };
    static string M5(object o) => o switch { Circle { R: > 10 } => ""a"", _ => ""z"" };
    static string M6(object o) => o switch { Circle c => ""a"" + c.R, _ => ""z"" };
    static string M7(object o) => o switch { int[] { Length: > 2 } arr => ""a"" + arr[0], _ => ""z"" };
    static string M8(object o) => o switch { IList<int> l => ""a"" + l.Count, _ => ""z"" };
    static string M9(object o) => o switch { null => ""a"", _ => ""z"" };
    public static void Main() { }
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Imports System.Collections.Generic

Public Class Point

    Public Property X As Integer

    Public Property Y As Integer

    Sub New(X As Integer, Y As Integer)
        Me.X = X
        Me.Y = Y
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Point
        Return DirectCast(Me.MemberwiseClone, Point)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Point = TryCast(anotherObject, Point)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Point) As Boolean
        If Not Object.Equals(Me.X, anotherRecord.X) Then Return False
        If Not Object.Equals(Me.Y, anotherRecord.Y) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.X, Me.Y)
    End Function

    Public Overrides Function ToString() As String
        Return $""Point {{ X = {Me.X}, Y = {Me.Y} }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Circle

    Public Property R As Double

    Sub New(R As Double)
        Me.R = R
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Circle
        Return DirectCast(Me.MemberwiseClone, Circle)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Circle = TryCast(anotherObject, Circle)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Circle) As Boolean
        If Not Object.Equals(Me.R, anotherRecord.R) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.R)
    End Function

    Public Overrides Function ToString() As String
        Return $""Circle {{ R = {Me.R} }}""
    End Function
End Class

Public Class Program

    Private Shared Function M0(o As Object) As String
        Dim tempVar As String
        Select Case True
            Case TypeOf o Is Integer AndAlso DirectCast(o, Integer) < 0
                Dim n As Integer = DirectCast(o, Integer)
                tempVar = ""a""
            Case Else
                tempVar = ""z""
        End Select

        Return tempVar
    End Function

    Private Shared Function M1(o As Object) As String
        Dim tempVar1 As String
        Select Case True
            Case TypeOf o Is String AndAlso DirectCast(o, String).Length = 0
                tempVar1 = ""a""
            Case Else
                tempVar1 = ""z""
        End Select

        Return tempVar1
    End Function

    Private Shared Function M2(o As Object) As String
        Dim tempVar2 As String
        Select Case True
            Case TypeOf o Is Point AndAlso DirectCast(o, Point).X = 0 AndAlso DirectCast(o, Point).Y = 0
                tempVar2 = ""a""
            Case Else
                tempVar2 = ""z""
        End Select

        Return tempVar2
    End Function

    Private Shared Function M3(o As Object) As String
        Dim tempVar3 As String
        Select Case True
            Case TypeOf o Is Point AndAlso (DirectCast(o, Point).X) = (DirectCast(o, Point).Y)
                Dim x As Integer = DirectCast(o, Point).X
                Dim y As Integer = DirectCast(o, Point).Y
                tempVar3 = ""a"" & x
            Case Else
                tempVar3 = ""z""
        End Select

        Return tempVar3
    End Function

    Private Shared Function M4(o As Object) As String
        Dim tempVar4 As String
        Select True
            Case TypeOf o Is Point
                Dim p As Point = DirectCast(o, Point)
                tempVar4 = ""a"" & p.X
            Case Else
                tempVar4 = ""z""
        End Select

        Return tempVar4
    End Function

    Private Shared Function M5(o As Object) As String
        Dim tempVar5 As String
        Select Case True
            Case TypeOf o Is Circle AndAlso DirectCast(o, Circle).R > 10
                tempVar5 = ""a""
            Case Else
                tempVar5 = ""z""
        End Select

        Return tempVar5
    End Function

    Private Shared Function M6(o As Object) As String
        Dim tempVar6 As String
        Select True
            Case TypeOf o Is Circle
                Dim c As Circle = DirectCast(o, Circle)
                tempVar6 = ""a"" & c.R
            Case Else
                tempVar6 = ""z""
        End Select

        Return tempVar6
    End Function

    Private Shared Function M7(o As Object) As String
        Dim tempVar7 As String
        Select Case True
            Case TypeOf o Is Integer() AndAlso DirectCast(o, Integer()).Length > 2
                Dim arr As Integer() = DirectCast(o, Integer())
                tempVar7 = ""a"" & arr(0)
            Case Else
                tempVar7 = ""z""
        End Select

        Return tempVar7
    End Function

    Private Shared Function M8(o As Object) As String
        Dim tempVar8 As String
        Select True
            Case TypeOf o Is IList(Of Integer)
                Dim l As IList(Of Integer) = DirectCast(o, IList(Of Integer))
                tempVar8 = ""a"" & l.Count
            Case Else
                tempVar8 = ""z""
        End Select

        Return tempVar8
    End Function

    Private Shared Function M9(o As Object) As String
        Dim tempVar9 As String
        Select True
            Case o Is Nothing
                tempVar9 = ""a""
            Case Else
                tempVar9 = ""z""
        End Select

        Return tempVar9
    End Function

    Public Shared Sub Main()
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub GenericsNullablesAndShadowingLocalFunctions()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

public interface IShape { double Area { get; } }
public class Sq : IShape { public double S; public double Area => S * S; }
public struct Pt : IComparable<Pt> { public int X; public int CompareTo(Pt o) => X.CompareTo(o.X); }

public class Box<T> where T : class, new()
{
    public T Make() => new T();
}

public class Program
{
    static T Max<T>(IEnumerable<T> items) where T : IComparable<T>
    {
        T best = default;
        bool first = true;
        foreach (var i in items) { if (first || i.CompareTo(best) > 0) { best = i; first = false; } }
        return best;
    }
    static double Total<T>(IList<T> shapes) where T : IShape
    {
        double t = 0;
        foreach (var s in shapes) t += s.Area;
        return t;
    }
    static T Create<T>() where T : struct => default;
    static int? Parse(string s) => int.TryParse(s, out var n) ? n : null;

    public static void Main()
    {
        Console.WriteLine(Max(new[] { 3, 9, 2 }));
        Console.WriteLine(Max(new[] { new Pt { X = 2 }, new Pt { X = 5 } }).X);
        Console.WriteLine(Total(new List<Sq> { new Sq { S = 2 }, new Sq { S = 3 } }));
        Console.WriteLine(new Box<List<int>>().Make().Count);
        Console.WriteLine(Create<int>());

        int counter = 0;
        Func<int> next = () => ++counter;
        next(); next();
        Console.WriteLine(counter);
        int Local(int a) { counter += a; return counter; }
        Console.WriteLine(Local(5));
        var fs = new List<Func<int>>();
        for (int i = 0; i < 3; i++) { int j = i; fs.Add(() => j * 10); }
        Console.WriteLine(string.Join("","", fs.Select(f => f())));
        static int Fact(int n) => n <= 1 ? 1 : n * Fact(n - 1);
        Console.WriteLine(Fact(5));

        int? a = 5, b = null;
        Console.WriteLine(a + b);
        Console.WriteLine(a > b);
        Console.WriteLine(a < b);
        Console.WriteLine(a == b);
        Console.WriteLine(a ?? 0);
        Console.WriteLine(b ?? -1);
        Console.WriteLine(a.HasValue + "" "" + b.HasValue);
        Console.WriteLine(Parse(""12"") + "" "" + Parse(""x""));
        Console.WriteLine(Parse(""7"")?.ToString() ?? ""none"");
        Console.WriteLine(Parse(""z"")?.ToString() ?? ""none"");
        bool? flag = null;
        Console.WriteLine(flag == true);
        Console.WriteLine(flag ?? false);
        if (a is int v) Console.WriteLine(v);
        string s = null;
        Console.WriteLine(s?.Length);
        Console.WriteLine(s?.Length ?? 0);
        s ??= ""dflt"";
        Console.WriteLine(s);
        int? c = a; c += 1; c++;
        Console.WriteLine(c);
        double? d = a;
        Console.WriteLine(d / 2);
        Console.WriteLine(a.GetValueOrDefault() + b.GetValueOrDefault());
        var arr = new int?[] { 1, null, 3 };
        Console.WriteLine(arr.Sum());
        Console.WriteLine(arr.Count(x => x == null));
    }
}",
"Imports System.Collections.Generic
Imports System.Linq

Public Interface IShape

    ReadOnly Property Area As Double

End Interface

Public Class Sq
    Implements IShape

    Public S As Double

    Public ReadOnly Property Area As Double Implements IShape.Area
        Get
            Return S * S
        End Get
    End Property
End Class

Public Structure Pt
    Implements IComparable(Of Pt)

    Public X As Integer
    Public Function CompareTo(o As Pt) As Integer Implements IComparable(Of Pt).CompareTo
        Return X.CompareTo(o.X)
    End Function

End Structure

Public Class Box(Of T As {Class, New})

    Public Function Make() As T
        Return New T
    End Function
End Class

Public Class Program

    Private Shared Function Max(Of T As IComparable(Of T)
    )(items As IEnumerable(Of T)) As T
        Dim best As T = CType(Nothing, T)
        Dim first = True
        For Each i In items
            If first OrElse i.CompareTo(best) > 0 Then
                best = i
                first = False
            End If
        Next

        Return best
    End Function

    Private Shared Function Total(Of T As IShape)(shapes As IList(Of T)) As Double
        Dim t1 As Double = 0
        For Each s In shapes
            t1 += s.Area
        Next

        Return t1
    End Function

    Private Shared Function Create(Of T As Structure)() As T
        Return Nothing
    End Function

    Private Shared Function Parse(s As String) As Integer?
        Dim n As Integer = Nothing
        Return If(Integer.TryParse(s, n), n, CType(Nothing, Integer?))
    End Function

    Public Shared Sub Main()
        Console.WriteLine(Max({3, 9, 2}))
        Console.WriteLine(Max({New Pt With
            {.X = 2}, New Pt With
            {.X = 5}}).X)
        Console.WriteLine(Total(New List(Of Sq) From {New Sq With
            {.S = 2}, New Sq With
            {.S = 3}}))
        Console.WriteLine(New Box(Of List(Of Integer))().Make().Count)
        Console.WriteLine(Create(Of Integer)())

        Dim counter = 0
        Dim [next] As Func(Of Integer) = Function() Threading.Interlocked.Increment(counter)
        [next]()
        [next]()
        Console.WriteLine(counter)
        ' TODO Check: Local function was replaced with Lambda
        Dim Local As Func(Of Integer, Integer) = Function(a1 As Integer) As Integer
                                                     counter += a1
                                                     Return counter
                                                 End Function
        Console.WriteLine(Local(5))
        Dim fs As New List(Of Func(Of Integer))
        For i As Integer = 0 To 3 - 1
            Dim j = i
            fs.Add(Function() j * 10)
        Next

        Console.WriteLine(String.Join("","", fs.[Select](Function(f) f())))
        Dim Fact As Func(Of Integer, Integer) = Function(n As Integer) As Integer
                                                    Return If(n <= 1, 1, n * Fact(n - 1))
                                                End Function
        Console.WriteLine(Fact(5))

        Dim a As Integer? = 5, b As Integer? = Nothing
        Console.WriteLine(a + b)
        Console.WriteLine((a > b).GetValueOrDefault())
        Console.WriteLine((a < b).GetValueOrDefault())
        Console.WriteLine(Nullable.Equals(Of Integer)(a, b))
        Console.WriteLine(If(a, 0))
        Console.WriteLine(If(b, -1))
        Console.WriteLine(a.HasValue & "" "" & b.HasValue)
        Console.WriteLine(Parse(""12"") & "" "" & Parse(""x""))
        Console.WriteLine(If(Parse(""7"")?.ToString(), ""none""))
        Console.WriteLine(If(Parse(""z"")?.ToString(), ""none""))
        Dim flag As Boolean? = Nothing
        Console.WriteLine(Nullable.Equals(Of Boolean)(flag, True))
        Console.WriteLine(If(flag, False))
        Dim v As Integer = If(a.HasValue, a.Value, Nothing)
        If a.HasValue Then
            Console.WriteLine(v)
        End If

        Dim s As String = Nothing
        Console.WriteLine(s?.Length)
        Console.WriteLine(If(s?.Length, 0))
        s = If(s, ""dflt"")
        Console.WriteLine(s)
        Dim c = a
        c += 1
        c += 1
        Console.WriteLine(c)
        Dim d As Double? = a
        Console.WriteLine(d / 2)
        Console.WriteLine(a.GetValueOrDefault() + b.GetValueOrDefault())
        Dim arr As Integer?() = New Integer?() {1, Nothing, 3}
        Console.WriteLine(arr.Sum())
        Console.WriteLine(arr.Count(Function(x1) x1 Is Nothing))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub StructsRefsRangesAndFormatting()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public readonly struct Money
{
    public readonly decimal Amount;
    public Money(decimal a) { Amount = a; }
    public static Money operator +(Money a, Money b) => new Money(a.Amount + b.Amount);
    public static implicit operator Money(decimal d) => new Money(d);
    public static explicit operator decimal(Money m) => m.Amount;
    public override string ToString() => Amount.ToString(""F2"");
}

public class Program
{
    static int Sum(int[] s) { int t = 0; foreach (var x in s) t += x; return t; }
    static void Swap<T>(ref T a, ref T b) { var t = a; a = b; b = t; }
    static ref int Pick(int[] arr, int i) => ref arr[i];
    static void Fill(out int a, out string b) { a = 4; b = ""four""; }
    static int Inc(in int v) => v + 1;
    static (int Min, int Max) Bounds(int[] a) { var mn = a[0]; var mx = a[0]; foreach (var x in a) { if (x < mn) mn = x; if (x > mx) mx = x; } return (mn, mx); }

    public static void Main()
    {
        int[] data = { 1, 2, 3, 4, 5 };
        Console.WriteLine(Sum(data));
        string text = ""hello world"";
        int p = 1, q = 2;
        Swap(ref p, ref q);
        Console.WriteLine(p + """" + q);
        Pick(data, 2) = 99;
        Console.WriteLine(data[2]);
        Fill(out var n, out var str);
        Console.WriteLine(n + str);
        Console.WriteLine(Inc(in p));
        var (lo, hi) = Bounds(data);
        Console.WriteLine(lo + "".."" + hi);
        var r = Bounds(data);
        Console.WriteLine(r.Min + r.Max);
        Money m = 1.5m;
        m += 2.25m;
        Console.WriteLine(m + "" "" + (decimal)m);
        Console.WriteLine(data[^1] + data[^2]);
        Console.WriteLine(string.Join("","", data[1..3]));
        Console.WriteLine(text[2..5] + text[^3..]);
        var idx = new Dictionary<string, int> { [""a""] = 1, [""b""] = 2 };
        foreach (var (k, v) in idx) Console.Write(k + v);
        Console.WriteLine();
        Console.WriteLine($""{p,5}|{q,-5}|{3.14159:F2}|{255:X}"");
        char cc = 'a'; cc++; cc += (char)1;
        Console.WriteLine(cc);
        uint u = 4000000000; Console.WriteLine(u + 1);
        long l = 1L << 40; Console.WriteLine(l >> 38);
        Console.WriteLine(7 >>> 1);
    }
}",
"Imports System.Collections.Generic
Imports System.Runtime.InteropServices

Public Structure Money

    Public ReadOnly Amount As Decimal
    Public Sub New(a As Decimal)
        Amount = a
    End Sub
    Public Shared Operator +(a As Money, b As Money) As Money
        Return New Money(a.Amount + b.Amount)
    End Operator
    Public Shared Widening Operator CType(d As Decimal) As Money
        Return New Money(d)
    End Operator
    Public Shared Narrowing Operator CType(m As Money) As Decimal
        Return m.Amount
    End Operator
    Public Overrides Function ToString() As String
        Return Amount.ToString(""F2"")
    End Function

End Structure

Public Class Program

    Private Shared Sub Pick_Set(arr As Integer(), i As Integer, value As Integer)
        arr(i) = value
    End Sub

    Private Shared Function Sum(s As Integer()) As Integer
        Dim t = 0
        For Each x In s
            t += x
        Next

        Return t
    End Function

    Private Shared Sub Swap(Of T)(ByRef a As T, ByRef b As T)
        Dim t1 = a
        a = b
        b = t1
    End Sub

    Private Shared Function Pick(arr As Integer(), i As Integer) As Integer
        Return arr(i)
    End Function

    Private Shared Sub Fill(<Out> ByRef a As Integer, <Out> ByRef b As String)
        a = 4
        b = ""four""
    End Sub

    Private Shared Function Inc(v As Integer) As Integer
        Return v + 1
    End Function

    Private Shared Function Bounds(a As Integer()) As (Min As Integer, Max As Integer)
        Dim mn = a(0)
        Dim mx = a(0)
        For Each x In a
            If x < mn Then
                mn = x
            End If

            If x > mx Then
                mx = x
            End If
        Next

        Return (mn, mx)
    End Function

    Public Shared Sub Main()
        Dim data As Integer() = {1, 2, 3, 4, 5}
        Console.WriteLine(Sum(data))
        Dim text = ""hello world""
        Dim p = 1, q = 2
        Swap(p, q)
        Console.WriteLine(p & """" & q)
        Pick_Set(data, 2, 99)
        Console.WriteLine(data(2))
        Dim n As Integer = Nothing
        Dim str As String = Nothing
        Fill(n, str)
        Console.WriteLine(n & str)
        Console.WriteLine(Inc(p))

        Dim TupleTempVar = Bounds(data)
        Dim lo = TupleTempVar.item1
        Dim hi = TupleTempVar.item2
        Console.WriteLine(lo & "".."" & hi)
        Dim r = Bounds(data)
        Console.WriteLine(r.Min + r.Max)
        Dim m As Money = 1.5D
        m += 2.25D
        Console.WriteLine(Convert.ToString(m) & "" "" & CDec(m))
        Console.WriteLine(data(data.Length - 1) + data(data.Length - 2))
        Console.WriteLine(String.Join("","", System.Runtime.CompilerServices.RuntimeHelpers.GetSubArray(data, New Range(1, 3))))
        Console.WriteLine(text.Substring(2, 3) & text.Substring(text.Length - 3))
        Dim idx As New Dictionary(Of String, Integer) From {{""a"", 1}, {""b"", 2}
        }
        For Each tempTuple In idx
            Dim k As String
            Dim v As Integer
            Call tempTuple.Deconstruct(k, v)
            Console.Write(k & v)
        Next

        Console.WriteLine()
        Console.WriteLine($""{p,5}|{q,-5}|{3.14159:F2}|{255:X}"")
        Dim cc = ""a""c
        cc = ChrW(AscW(cc) + 1)
        cc = ChrW(AscW(cc) + 1)
        Console.WriteLine(cc)
        Dim u = 4000000000UI
        Console.WriteLine(u + 1UI)
        Dim l = 1L << 40
        Console.WriteLine(l >> 38)
        Console.WriteLine(CInt((CLng(7) And &HFFFFFFFFL) >> 1))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub LinqQueriesAndOperators()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

public record Person(string Name, int Age, string City);

public class Program
{
    public static void Main()
    {
        var people = new List<Person>
        {
            new(""Ann"", 30, ""Oslo""), new(""Bob"", 25, ""Rome""), new(""Cy"", 35, ""Oslo""),
            new(""Di"", 28, ""Rome""), new(""Ed"", 41, ""Paris"")
        };
        var q1 = from p in people where p.Age > 26 orderby p.Name descending select p.Name;
        Console.WriteLine(string.Join("","", q1));
        var q2 = from p in people group p by p.City into g orderby g.Key select new { City = g.Key, Count = g.Count(), Avg = g.Average(x => x.Age) };
        foreach (var r in q2) Console.WriteLine(r.City + "" "" + r.Count + "" "" + r.Avg);
        var q3 = from p in people
                 let decade = p.Age / 10
                 where decade >= 3
                 select (p.Name, decade);
        foreach (var (n, d) in q3) Console.WriteLine(n + d);
        var cities = new[] { new { Name = ""Oslo"", Country = ""NO"" }, new { Name = ""Rome"", Country = ""IT"" } };
        var q4 = from p in people join c in cities on p.City equals c.Name select p.Name + c.Country;
        Console.WriteLine(string.Join("","", q4));
        var q5 = from p in people join c in cities on p.City equals c.Name into cs from c in cs.DefaultIfEmpty() select p.Name + (c?.Country ?? ""??"");
        Console.WriteLine(string.Join("","", q5));
        var q6 = from a in new[] { 1, 2 } from b in new[] { 10, 20 } select a * b;
        Console.WriteLine(string.Join("","", q6));
        var q7 = (from p in people orderby p.City, p.Age descending select p.Name).Skip(1).Take(3).ToList();
        Console.WriteLine(string.Join("","", q7));
        Console.WriteLine(people.Where(p => p.City == ""Oslo"").Sum(p => p.Age));
        Console.WriteLine(people.Any(p => p.Age > 40) + "" "" + people.All(p => p.Age > 26));
        Console.WriteLine(people.Select((p, i) => i + p.Name).Last());
        var lookup = people.ToLookup(p => p.City);
        Console.WriteLine(lookup[""Oslo""].Count());
        var dict = people.ToDictionary(p => p.Name, p => p.Age);
        Console.WriteLine(dict[""Cy""]);
        Console.WriteLine(people.OrderBy(p => p.City).ThenByDescending(p => p.Age).First().Name);
        Console.WriteLine(people.Max(p => p.Age) + "" "" + people.Min(p => p.Name));
        var agg = people.Aggregate(0, (acc, p) => acc + p.Age);
        Console.WriteLine(agg);
        Console.WriteLine(string.Join("","", people.GroupBy(p => p.City).Select(g => g.Key + g.Count())));
        Console.WriteLine(string.Join("","", Enumerable.Range(1, 5).Where(x => x % 2 == 1).Select(x => x * x)));
        var anon = new { A = 1, B = ""x"" };
        Console.WriteLine(anon);
        Console.WriteLine(anon.A + anon.B);
    }
}",
"' C# record: its Equals, GetHashCode, ToString and Clone are written out
Imports System.Collections.Generic
Imports System.Linq

Public Class Person

    Public Property Name As String

    Public Property Age As Integer

    Public Property City As String

    Sub New(Name As String, Age As Integer, City As String)
        Me.Name = Name
        Me.Age = Age
        Me.City = City
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Person
        Return DirectCast(Me.MemberwiseClone, Person)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Person = TryCast(anotherObject, Person)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Person) As Boolean
        If Not Object.Equals(Me.Name, anotherRecord.Name) Then Return False
        If Not Object.Equals(Me.Age, anotherRecord.Age) Then Return False
        If Not Object.Equals(Me.City, anotherRecord.City) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Name, Me.Age, Me.City)
    End Function

    Public Overrides Function ToString() As String
        Return $""Person {{ Name = {Me.Name}, Age = {Me.Age}, City = {Me.City} }}""
    End Function
End Class

Public Class Program

    Public Shared Sub Main()
        Dim people As New List(Of Person) From { _
            New Person(""Ann"", 30, ""Oslo""), New Person(""Bob"", 25, ""Rome""), New Person(""Cy"", 35, ""Oslo""),
            New Person(""Di"", 28, ""Rome""), New Person(""Ed"", 41, ""Paris"")
        }
        Dim q1 As Collections.Generic.IEnumerable(Of String) = From p In people Where p.Age > 26 Order By p.Name Descending Select p.Name
        Console.WriteLine(String.Join("","", q1))
        Dim q2 = From p In people Group p By Key = p.City Into g = Group Order By Key Select New With {Key .City = Key, Key .Count = g.Count(), Key .Avg = g.Average(Function(x) x.Age)}
        For Each r In q2
            Console.WriteLine(r.City & "" "" & r.Count & "" "" & r.Avg)
        Next

        Dim q3 As Collections.Generic.IEnumerable(Of (Name As String, decade As Integer)) = From p In people
                                                                                            Let decade = p.Age \ 10
                                                                                            Where decade >= 3
                                                                                            Select (p.Name, decade)
        For Each tempTuple In q3
            Dim n As String = tempTuple.Item1
            Dim d As Integer = tempTuple.Item2
            Console.WriteLine(n & d)
        Next

        Dim cities = {New With {Key .Name = ""Oslo"", Key .Country = ""NO""}, New With {Key .Name = ""Rome"", Key .Country = ""IT""}}
        Dim q4 As Collections.Generic.IEnumerable(Of String) = From p In people Join c In cities On p.City Equals c.Name Select p.Name & c.Country
        Console.WriteLine(String.Join("","", q4))
        Dim q5 As Collections.Generic.IEnumerable(Of String) = From p In people Group Join c In cities On p.City Equals c.Name Into cs = Group From c In cs.DefaultIfEmpty() Select p.Name & (If(c?.Country, ""??""))
        Console.WriteLine(String.Join("","", q5))
        Dim q6 As Collections.Generic.IEnumerable(Of Integer) = From a In {1, 2} From b In {10, 20} Select a * b
        Console.WriteLine(String.Join("","", q6))
        Dim q7 = (From p In people Order By p.City, p.Age Descending Select p.Name).Skip(1).Take(3).ToList()
        Console.WriteLine(String.Join("","", q7))
        Console.WriteLine(people.Where(Function(p) p.City = ""Oslo"").Sum(Function(p) p.Age))
        Console.WriteLine(people.Any(Function(p) p.Age > 40) & "" "" & people.All(Function(p) p.Age > 26))
        Console.WriteLine(people.[Select](Function(p, i) i & p.Name).Last())
        Dim lookup = people.ToLookup(Function(p) p.City)
        Console.WriteLine(lookup(""Oslo"").Count())
        Dim dict = people.ToDictionary(Function(p) p.Name, Function(p) p.Age)
        Console.WriteLine(dict(""Cy""))
        Console.WriteLine(people.OrderBy(Function(p) p.City).ThenByDescending(Function(p) p.Age).First().Name)
        Console.WriteLine(people.Max(Function(p) p.Age) & "" "" & people.Min(Function(p) p.Name))
        Dim agg = people.Aggregate(0, Function(acc, p) acc + p.Age)
        Console.WriteLine(agg)
        Console.WriteLine(String.Join("","", people.GroupBy(Function(p) p.City).[Select](Function(g) g.Key & g.Count())))
        Console.WriteLine(String.Join("","", Enumerable.Range(1, 5).Where(Function(x) x Mod 2 = 1).[Select](Function(x) x * x)))
        Dim anon As New With {Key .A = 1, Key .B = ""x""}
        Console.WriteLine(anon)
        Console.WriteLine(anon.A & anon.B)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DelegatesAndEventsWithMethodGroups()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;

public delegate int Op(int a, int b);
public delegate void Notify(string msg);

public class Counter
{
    public event EventHandler Changed;
    public event Action<int> Reached;
    public event Notify Said;
    private int _n;
    public int N
    {
        get => _n;
        set { _n = value; Changed?.Invoke(this, EventArgs.Empty); if (_n == 3) Reached?.Invoke(_n); }
    }
    public void Say(string s) { Said?.Invoke(s); }
    public static event Action Static;
    public static void Fire() { Static?.Invoke(); }
}

public class Listener
{
    public int Hits;
    public void OnChanged(object sender, EventArgs e) { Hits++; Console.WriteLine(""changed "" + ((Counter)sender).N); }
    public static void OnStatic() { Console.WriteLine(""static""); }
}

public class Program
{
    static int Add(int a, int b) => a + b;
    static int Mul(int a, int b) => a * b;

    public static void Main()
    {
        Op op = Add;
        Console.WriteLine(op(2, 3));
        op = Mul;
        Console.WriteLine(op(2, 3));
        op += Add;
        Console.WriteLine(op(4, 5));
        Console.WriteLine(op.GetInvocationList().Length);
        Op lam = (x, y) => x - y;
        Console.WriteLine(lam(9, 4));
        Func<int, int> sq = x => x * x;
        Action<string> pr = Console.WriteLine;
        pr(""sq "" + sq(7));
        Predicate<int> even = x => x % 2 == 0;
        Console.WriteLine(even(4) + "" "" + even(5));
        Comparison<string> cmp = (a, b) => a.Length - b.Length;
        var words = new List<string> { ""ccc"", ""a"", ""bb"" };
        words.Sort(cmp);
        Console.WriteLine(string.Join("","", words));

        var c = new Counter();
        var l = new Listener();
        c.Changed += l.OnChanged;
        c.Reached += n => Console.WriteLine(""reached "" + n);
        c.Said += s => Console.WriteLine(""said "" + s);
        Counter.Static += Listener.OnStatic;
        c.N = 1; c.N = 3;
        c.Say(""hi"");
        Counter.Fire();
        c.Changed -= l.OnChanged;
        c.N = 4;
        Console.WriteLine(l.Hits);
        EventHandler h = delegate (object s, EventArgs e) { Console.WriteLine(""anon""); };
        c.Changed += h;
        c.N = 5;
        Func<int, Func<int, int>> adder = a => b => a + b;
        Console.WriteLine(adder(3)(4));
        Action multi = () => Console.Write(""1"");
        multi += () => Console.Write(""2"");
        multi();
        Console.WriteLine();
        Delegate d = new Func<int>(() => 42);
        Console.WriteLine(d.DynamicInvoke());
    }
}",
"Imports System.Collections.Generic

Public Delegate Function Op(a As Integer, b As Integer) As Integer

Public Delegate Sub Notify(msg As String)

Public Class Counter

    Public Event Changed As EventHandler

    Public Event Reached As Action(Of Integer)

    Public Event Said As Notify

    Private _n As Integer

    Public Property N As Integer
        Get
            Return _n
        End Get

        Set(value As Integer)
            _n = value
            RaiseEvent Changed(Me, EventArgs.Empty)
            If _n = 3 Then
                RaiseEvent Reached(_n)
            End If
        End Set
    End Property

    Public Sub Say(s As String)
        RaiseEvent Said(s)
    End Sub

    Public Shared Event [Static] As Action

    Public Shared Sub Fire()
        RaiseEvent [Static]()
    End Sub
End Class

Public Class Listener

    Public Hits As Integer

    Public Sub OnChanged(sender As Object, e As EventArgs)
        Hits += 1
        Console.WriteLine(""changed "" & CType(sender, Counter).N)
    End Sub

    Public Shared Sub OnStatic()
        Console.WriteLine(""static"")
    End Sub
End Class

Public Class Program

    Private Shared Function Add(a As Integer, b As Integer) As Integer
        Return a + b
    End Function

    Private Shared Function Mul(a As Integer, b As Integer) As Integer
        Return a * b
    End Function

    Public Shared Sub Main()
        Dim op1 As Op = AddressOf Add
        Console.WriteLine(op1(2, 3))
        op1 = AddressOf Mul
        Console.WriteLine(op1(2, 3))
        op1 = CType([Delegate].Combine(op1, CType(AddressOf Add, Op)), Op)
        Console.WriteLine(op1(4, 5))
        Console.WriteLine(op1.GetInvocationList().Length)
        Dim lam As Op = Function(x, y) x - y
        Console.WriteLine(lam(9, 4))
        Dim sq As Func(Of Integer, Integer) = Function(x) x * x
        Dim pr As Action(Of String) = AddressOf Console.WriteLine
        pr(""sq "" & sq(7))
        Dim even As Predicate(Of Integer) = Function(x) x Mod 2 = 0
        Console.WriteLine(even(4) & "" "" & even(5))
        Dim cmp As Comparison(Of String) = Function(a, b) a.Length - b.Length
        Dim words As New List(Of String) From {""ccc"", ""a"", ""bb""}
        words.Sort(cmp)
        Console.WriteLine(String.Join("","", words))

        Dim c As New Counter
        Dim l As New Listener
        AddHandler c.Changed, AddressOf l.OnChanged
        AddHandler c.Reached, Sub(n) Console.WriteLine(""reached "" & n)
        AddHandler c.Said, Sub(s) Console.WriteLine(""said "" & s)
        AddHandler Counter.[Static], AddressOf Listener.OnStatic
        c.N = 1
        c.N = 3
        c.Say(""hi"")
        Counter.Fire()
        RemoveHandler c.Changed, AddressOf l.OnChanged
        c.N = 4
        Console.WriteLine(l.Hits)
        Dim h As EventHandler = Sub(s As Object, e As EventArgs)
                                    Console.WriteLine(""anon"")
                                End Sub
        AddHandler c.Changed, h
        c.N = 5
        Dim adder As Func(Of Integer, Func(Of Integer, Integer)) = Function(a) Function(b) a + b
        Console.WriteLine(adder(3)(4))
        Dim multi As Action = Sub() Console.Write(""1"")
        multi = CType([Delegate].Combine(multi, CType(Sub() Console.Write(""2""), Action)), Action)
        multi()
        Console.WriteLine()
        Dim d As [Delegate] = New Func(Of Integer)(Function() 42)
        Console.WriteLine(d.DynamicInvoke())
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub FileScopedNamespaceUsingStaticAndAttributes()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using static System.Math;
using static System.Console;
using Dict = System.Collections.Generic.Dictionary<string, int>;
using Alias = Shapes.Geometry.Point;

[assembly: System.Runtime.InteropServices.ComVisible(false)]

namespace Shapes.Geometry;

public class Point
{
    public int X { get; init; }
    public int Y { get; init; }
    public double Length => Sqrt(X * X + Y * Y);
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class TagAttribute : Attribute
{
    public string Name { get; }
    public int Level { get; set; }
    public TagAttribute(string name) { Name = name; }
}

[Tag(""holder"", Level = 2)]
public class Holder
{
    [Tag(""m"")] [Obsolete(""old"")]
    public static void Old() { }

    public const int Max = 10;
    public static readonly string Name = ""holder"";
    private static int _count;
    public static int Count => ++_count;
    static Holder() { _count = 100; }

    public static void Main()
    {
        var p = new Alias { X = 3, Y = 4 };
        WriteLine(p.Length);
        WriteLine(Max(3, 9) + "" "" + Abs(-4) + "" "" + PI.ToString(""F2""));
        var d = new Dict { [""a""] = 1 };
        WriteLine(d[""a""]);
        WriteLine(Count + "" "" + Count);
        var attr = (TagAttribute)Attribute.GetCustomAttribute(typeof(Holder), typeof(TagAttribute));
        WriteLine(attr.Name + attr.Level);
        WriteLine(typeof(Holder).Namespace);
        WriteLine(nameof(Holder.Max) + nameof(Shapes));
    }
}",
"Imports System.Collections.Generic
Imports System.Math
Imports System.Console
Imports Dict = System.Collections.Generic.Dictionary(Of String, Integer)
Imports [Alias] = Shapes.Geometry.Point

<Assembly: Runtime.InteropServices.ComVisible(False)>

Namespace Shapes.Geometry

    Public Class Point

        Public Property X As Integer

        Public Property Y As Integer

        Public ReadOnly Property Length As Double
            Get
                Return Sqrt(X * X + Y * Y)
            End Get
        End Property
    End Class

    <AttributeUsage(AttributeTargets.[Class] Or AttributeTargets.Method, AllowMultiple:=False)>
    Public NotInheritable Class TagAttribute
        Inherits Attribute

        Public ReadOnly Property Name As String

        Public Property Level As Integer

        Public Sub New(name1 As String)
            Me.Name = name1
        End Sub
    End Class

    <Tag(""holder"", Level:=2)>
    Public Class Holder

        <Tag(""m"")> _
        <Obsolete(""old"")>
        Public Shared Sub Old()
        End Sub

        Public Const Max As Integer = 10

        Public Shared ReadOnly Name As String = ""holder""

        Private Shared _count As Integer

        Public Shared ReadOnly Property Count As Integer
            Get
                Return Threading.Interlocked.Increment(_count)
            End Get
        End Property

        Shared Sub New()
            _count = 100
        End Sub

        Public Shared Sub Main()
            Dim p As New [Alias] With
                {.X = 3, .Y = 4}
            WriteLine(p.Length)
            WriteLine(Math.Max(3, 9) & "" "" & Abs(-4) & "" "" & PI.ToString(""F2""))
            Dim d As New Dict From {{""a"", 1}
            }
            WriteLine(d(""a""))
            WriteLine(Count & "" "" & Count)
            Dim attr = CType(Attribute.GetCustomAttribute(GetType(Holder), GetType(TagAttribute)), TagAttribute)
            WriteLine(attr.Name & attr.Level)
            WriteLine(GetType(Holder).[Namespace])
            WriteLine(NameOf(Holder.Max) & NameOf(Shapes))
        End Sub
    End Class
End Namespace")
        End Sub

        <Fact>
        Public Shared Sub TopLevelStatementsWithLocalFunctionsAndGoto()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

var items = new List<int> { 5, 3, 8 };
Console.WriteLine(Total(items));
Console.WriteLine(args.Length);
var h = new Helper(""x"");
h.Show();
foreach (var s in Names()) Console.Write(s);
Console.WriteLine();
int local = 4;
Console.WriteLine(Twice(local));
if (items.Count > 2) goto done;
Console.WriteLine(""skipped"");
done:
Console.WriteLine(""end"");
return items.Sum() > 10 ? 0 : 1;

static int Total(IEnumerable<int> xs) => xs.Sum();
static IEnumerable<string> Names() { yield return ""a""; yield return ""b""; }
int Twice(int v) => v * 2;

class Helper
{
    private readonly string _n;
    public Helper(string n) => _n = n;
    public void Show() => Console.WriteLine(""helper "" + _n);
}",
"Imports System.Collections.Generic
Imports System.Linq

Module Program

    Function Main(args As String()) As Integer

        Dim items As New List(Of Integer) From {5, 3, 8}
        Console.WriteLine(Total(items))
        Console.WriteLine(args.Length)
        Dim h As New Helper(""x"")
        h.Show()
        For Each s In Names()
            Console.Write(s)
        Next

        Console.WriteLine()
        Dim local = 4
        Console.WriteLine(Twice(local))
        If items.Count > 2 Then
            GoTo done
        End If

        Console.WriteLine(""skipped"")
done:
        Console.WriteLine(""end"")
        Return If(items.Sum() > 10, 0, 1)
    End Function
    Function Total(xs As IEnumerable(Of Integer)) As Integer
        Return xs.Sum()
    End Function
    Iterator Function Names() As IEnumerable(Of String)
        Yield ""a""
        Yield ""b""
    End Function
    Function Twice(v As Integer) As Integer
        Return v * 2
    End Function

End Module

Class Helper

    Private ReadOnly _n As String

    Public Sub New(n As String)
        _n = n
    End Sub

    Public Sub Show()
        Call Console.WriteLine(""helper "" & _n)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub ClassesInterfacesOperatorsAndPartials()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections;
using System.Collections.Generic;

public interface IAnimal { string Name { get; } string Speak(); }
public interface IPet : IAnimal { void Feed(int amount); }
public interface IFactory<out T> { T Create(); }

public abstract class Animal : IAnimal
{
    public string Name { get; protected set; }
    protected Animal(string name) { Name = name; }
    public abstract string Speak();
    public virtual string Describe() => Name + "" says "" + Speak();
    public override string ToString() => ""Animal("" + Name + "")"";
}

public class Dog : Animal, IPet
{
    private int _fed;
    public Dog(string name) : base(name) { }
    public override string Speak() => ""woof"";
    public void Feed(int amount) { _fed += amount; }
    public int Fed => _fed;
    public override string Describe() => base.Describe() + ""!"" + _fed;
}

public class Puppy : Dog
{
    public Puppy() : this(""pup"") { }
    public Puppy(string n) : base(n) { }
    public new string Speak() => ""yip"";
    public sealed override string ToString() => ""Puppy:"" + base.ToString();
}

public class Logger : IAnimal, IDisposable
{
    string IAnimal.Name => ""logger"";
    string IAnimal.Speak() => ""log"";
    public string Speak() => ""public log"";
    void IDisposable.Dispose() { Console.WriteLine(""disposed""); }
}

public class Matrix : IEnumerable<int>
{
    private readonly int[,] _d = new int[2, 2];
    public int this[int r, int c] { get => _d[r, c]; set => _d[r, c] = value; }
    public int this[string key] => key.Length;
    public static Matrix operator +(Matrix a, Matrix b)
    {
        var m = new Matrix();
        for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) m[i, j] = a[i, j] + b[i, j];
        return m;
    }
    public static bool operator ==(Matrix a, Matrix b) => ReferenceEquals(a, b) || (a[0, 0] == b[0, 0]);
    public static bool operator !=(Matrix a, Matrix b) => !(a == b);
    public override bool Equals(object o) => ReferenceEquals(this, o);
    public override int GetHashCode() => 1;
    public static implicit operator int(Matrix m) => m[0, 0];
    public static Matrix operator -(Matrix a) { var m = new Matrix(); m[0, 0] = -a[0, 0]; return m; }
    public static Matrix operator ++(Matrix a) { a[0, 0]++; return a; }
    public IEnumerator<int> GetEnumerator() { foreach (var x in _d) yield return x; }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public partial class Part { public int A = 1; partial void Hook(); public void Run() { Hook(); Console.WriteLine(""run "" + A + B); } }
public partial class Part { public int B = 2; partial void Hook() { Console.WriteLine(""hook""); } }

public class Gen<T, U> where T : IAnimal where U : struct
{
    public T Item; public U Val;
    public Gen(T t, U u) { Item = t; Val = u; }
    public override string ToString() => Item.Name + ""/"" + Val;
    public class Nested { public int Z = 9; }
    public static int Counter;
}

public class Program
{
    public static void Main()
    {
        Animal a = new Dog(""rex"");
        Console.WriteLine(a.Describe());
        ((IPet)a).Feed(3);
        Console.WriteLine(a.Describe());
        var p = new Puppy();
        Console.WriteLine(p.Speak() + ((Dog)p).Speak() + p);
        IAnimal an = p;
        Console.WriteLine(an.Speak() + an.Name);
        var lg = new Logger();
        Console.WriteLine(((IAnimal)lg).Speak() + lg.Speak() + ((IAnimal)lg).Name);
        using (lg) { }
        var m1 = new Matrix(); m1[0, 0] = 2; m1[1, 1] = 5;
        var m2 = m1 + m1;
        Console.WriteLine(m2[1, 1] + "" "" + m2[""abc""] + "" "" + (m1 == m2) + "" "" + (m1 != m2) + "" "" + (int)m2 + "" "" + (-m2)[0, 0]);
        m2++;
        Console.WriteLine(m2[0, 0]);
        foreach (var x in m2) Console.Write(x + "";"");
        Console.WriteLine();
        new Part().Run();
        var g = new Gen<Dog, int>(new Dog(""d""), 4);
        Console.WriteLine(g + "" "" + new Gen<Dog, int>.Nested().Z);
        Gen<Dog, int>.Counter++; Gen<Dog, long>.Counter += 5;
        Console.WriteLine(Gen<Dog, int>.Counter + "" "" + Gen<Dog, long>.Counter);
        IFactory<IAnimal> f = new Fac();
        Console.WriteLine(f.Create().Speak());
        object o = a;
        Console.WriteLine((o as IPet)?.GetType().Name + (o is Puppy) + (o as string == null));
    }
    class Fac : IFactory<Dog> { public Dog Create() => new Dog(""f""); }
}",
"Imports System.Collections
Imports System.Collections.Generic

Public Interface IAnimal

    ReadOnly Property Name As String
    Function Speak() As String

End Interface

Public Interface IPet
    Inherits IAnimal

    Sub Feed(amount As Integer)

End Interface

Public Interface IFactory(Of Out T)

    Function Create() As T

End Interface

Public MustInherit Class Animal
    Implements IAnimal

    Private _name As String

    Public Property Name As String Implements IAnimal.Name
        Get
            Return _name
        End Get

        Protected Set(value As String)
            _name = value
        End Set
    End Property

    Protected Sub New(name1 As String)
        Me.Name = name1
    End Sub

    Public MustOverride Function Speak() As String Implements IAnimal.Speak

    Public Overridable Function Describe() As String
        Return Name & "" says "" & Speak()
    End Function

    Public Overrides Function ToString() As String
        Return ""Animal("" & Name & "")""
    End Function
End Class

Public Class Dog
    Inherits Animal
    Implements IPet

    Private _fed As Integer

    Public Sub New(name As String)
        MyBase.New(name)
    End Sub

    Public Overrides Function Speak() As String Implements IAnimal.Speak
        Return ""woof""
    End Function

    Public Sub Feed(amount As Integer) Implements IPet.Feed
        _fed += amount
    End Sub

    Public ReadOnly Property Fed As Integer
        Get
            Return _fed
        End Get
    End Property

    Public Overrides Function Describe() As String
        Return MyBase.Describe() & ""!"" & _fed
    End Function
End Class

Public Class Puppy
    Inherits Dog

    Public Sub New()
        Me.New(""pup"")
    End Sub

    Public Sub New(n As String)
        MyBase.New(n)
    End Sub

    Public Shadows Function Speak() As String
        Return ""yip""
    End Function

    Public NotOverridable Overrides Function ToString() As String
        Return ""Puppy:"" & MyBase.ToString()
    End Function
End Class

Public Class Logger
    Implements IAnimal, IDisposable

    Private ReadOnly Property IAnimal_Name As String Implements IAnimal.Name
        Get
            Return ""logger""
        End Get
    End Property

    Private Function Speak1() As String Implements IAnimal.Speak
        Return ""log""
    End Function

    Public Function Speak() As String
        Return ""public log""
    End Function

    Private Sub Dispose() Implements IDisposable.Dispose
        Console.WriteLine(""disposed"")
    End Sub
End Class

Public Class Matrix
    Implements IEnumerable(Of Integer)

    Private ReadOnly _d As Integer(,) = New Integer(1, 1) {}

    Default Public Property item(r As Integer, c As Integer) As Integer
        Get
            Return _d(r, c)
        End Get

        Set(value As Integer)
            _d(r, c) = value
        End Set
    End Property

    Default Public ReadOnly Property item(key As String) As Integer
        Get
            Return key.Length
        End Get
    End Property

    Public Shared Operator +(a As Matrix, b As Matrix) As Matrix
        Dim m As New Matrix
        For i As Integer = 0 To 2 - 1
            For j As Integer = 0 To 2 - 1
                m(i, j) = a(i, j) + b(i, j)
            Next
        Next

        Return m
    End Operator

    Public Shared Operator =(a As Matrix, b As Matrix) As Boolean
        Return ReferenceEquals(a, b) OrElse (a(0, 0) = b(0, 0))
    End Operator

    Public Shared Operator <>(a As Matrix, b As Matrix) As Boolean
        Return Not (a = b)
    End Operator

    Public Overrides Function Equals(o As Object) As Boolean
        Return ReferenceEquals(Me, o)
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return 1
    End Function

    Public Shared Widening Operator CType(m As Matrix) As Integer
        Return m(0, 0)
    End Operator

    Public Shared Operator -(a As Matrix) As Matrix
        Dim m As New Matrix
        m(0, 0) = -a(0, 0)
        Return m
    End Operator

    Public Shared Function op_Increment(a As Matrix) As Matrix
        a(0, 0) += 1
        Return a
    End Function

    Public Iterator Function GetEnumerator() As IEnumerator(Of Integer) Implements Collections.Generic.IEnumerable(Of Integer).GetEnumerator
        For Each x In _d
            Yield x
        Next
    End Function

    Private Function GetEnumerator1() As IEnumerator Implements Collections.IEnumerable.GetEnumerator
        Return GetEnumerator()
    End Function
End Class

Public Partial Class Part

    Public A As Integer = 1

    Private Partial Sub Hook()
    End Sub

    Public Sub Run()
        Hook()
        Console.WriteLine(""run "" & A & B)
    End Sub
End Class

Public Partial Class Part

    Public B As Integer = 2

    Private Sub Hook()
        Console.WriteLine(""hook"")
    End Sub
End Class

Public Class Gen(Of T As IAnimal, U As Structure)

    Public Item As T

    Public Val As U

    Public Sub New(t1 As T, u1 As U)
        Item = t1
        Val = u1
    End Sub

    Public Overrides Function ToString() As String
        Return Item.Name & ""/"" & Convert.ToString(Val)
    End Function

    Public Class Nested

        Public Z As Integer = 9
    End Class

    Public Shared Counter As Integer
End Class

Public Class Program

    Public Shared Sub Main()
        Dim a As Animal = New Dog(""rex"")
        Console.WriteLine(a.Describe())
        CType(a, IPet).Feed(3)
        Console.WriteLine(a.Describe())
        Dim p As New Puppy
        Console.WriteLine(p.Speak() & CType(p, Dog).Speak() & Convert.ToString(p))
        Dim an As IAnimal = p
        Console.WriteLine(an.Speak() & an.Name)
        Dim lg As New Logger
        Console.WriteLine(CType(lg, IAnimal).Speak() & lg.Speak() & CType(lg, IAnimal).Name)
        Using lg
        End Using

        Dim m1 As New Matrix
        m1(0, 0) = 2
        m1(1, 1) = 5
        Dim m2 As Matrix = m1 + m1
        ' TODO: Check, VB does not directly support MemberAccess off a Conditional If Expression
        Dim tempVar = -m2
        Console.WriteLine(m2(1, 1) & "" "" & m2(""abc"") & "" "" & (m1 = m2) & "" "" & (m1 <> m2) & "" "" & CInt(m2) & "" "" & tempVar(0, 0))
        m2 = Matrix.op_Increment(m2)
        Console.WriteLine(m2(0, 0))
        For Each x In m2
            Console.Write(x & "";"")
        Next

        Console.WriteLine()
        Call New Part().Run()
        Dim g As New Gen(Of Dog, Integer)(New Dog(""d""), 4)
        Console.WriteLine(Convert.ToString(g) & "" "" & New Gen(Of Dog, Integer).Nested().Z)
        Gen(Of Dog, Integer).Counter += 1
        Gen(Of Dog, Long).Counter += 5
        Console.WriteLine(Gen(Of Dog, Integer).Counter & "" "" & Gen(Of Dog, Long).Counter)
        Dim f As IFactory(Of IAnimal) = New Fac
        Console.WriteLine(f.Create().Speak())
        Dim o As Object = a
        Console.WriteLine(TryCast(o, IPet)?.[GetType]().Name & (TypeOf o Is Puppy) & (TryCast(o, String) Is Nothing))
    End Sub

    Private Class Fac
        Implements IFactory(Of Dog)

        Public Function Create() As Dog Implements IFactory(Of Dog).Create
            Return New Dog(""f"")
        End Function
    End Class
End Class")
        End Sub

        <Fact>
        Public Shared Sub ExceptionFiltersAndFinallyFlow()
            TestConversionCSharpToVisualBasic("using System;
using System.IO;

public class AppException : Exception
{
    public int Code { get; }
    public AppException(string m, int code, Exception inner = null) : base(m, inner) { Code = code; }
}

public class Program
{
    static int depth;
    static int Risky(int n)
    {
        try
        {
            if (n == 0) throw new InvalidOperationException(""zero"");
            if (n == 1) throw new AppException(""one"", 11);
            if (n == 2) return 2;
            if (n == 3) throw new ArgumentNullException(""arg"");
            return n * 10;
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith(""z""))
        {
            Console.WriteLine(""caught "" + ex.Message);
            return -1;
        }
        catch (AppException ex) when (ex.Code > 100)
        {
            return -2;
        }
        catch (AppException ex)
        {
            Console.WriteLine(""app "" + ex.Code);
            throw new AppException(""wrapped"", 7, ex);
        }
        catch (ArgumentException)
        {
            Console.WriteLine(""arg"");
            throw;
        }
        finally
        {
            depth++;
            Console.WriteLine(""finally "" + n);
        }
    }

    static string Flow(int n)
    {
        string r = """";
        for (int i = 0; i < n; i++)
        {
            try
            {
                if (i == 1) continue;
                if (i == 3) break;
                r += i;
            }
            finally { r += ""f""; }
        }
        return r;
    }

    static int Nested()
    {
        try
        {
            try { throw new Exception(""inner""); }
            finally { Console.WriteLine(""inner finally""); }
        }
        catch (Exception e) { Console.WriteLine(e.Message); return 5; }
    }

    public static void Main()
    {
        foreach (var n in new[] { 0, 2, 5 }) Console.WriteLine(Risky(n));
        try { Risky(1); } catch (AppException e) { Console.WriteLine(e.Message + e.Code + e.InnerException.Message); }
        try { Risky(3); } catch (Exception e) { Console.WriteLine(e.GetType().Name); }
        Console.WriteLine(Flow(5));
        Console.WriteLine(Nested());
        Console.WriteLine(depth);
        try { int[] a = new int[2]; a[2] = 1; } catch (IndexOutOfRangeException) { Console.WriteLine(""range""); }
        try { object s = ""x""; var i = (int)s; } catch (InvalidCastException) { Console.WriteLine(""cast""); }
        try { checked { int big = int.MaxValue; big++; } } catch (OverflowException) { Console.WriteLine(""overflow""); }
        try { Console.WriteLine(10 / int.Parse(""0"")); } catch (DivideByZeroException) { Console.WriteLine(""div""); }
        using var sw = new StringWriter();
        sw.Write(""abc"");
        Console.WriteLine(sw.ToString());
        lock (sw) { Console.WriteLine(""locked""); }
        string t = ""q"";
        Console.WriteLine(t ?? throw new Exception(""never""));
    }
}",
"Imports System.IO

Public Class AppException
    Inherits Exception

    Public ReadOnly Property Code As Integer

    Public Sub New(m As String, code1 As Integer, Optional inner As Exception = Nothing)
        MyBase.New(m, inner)
        Me.Code = code1
    End Sub
End Class

Public Class Program

    Shared depth As Integer

    Private Shared Function Risky(n As Integer) As Integer
        Try
            If n = 0 Then
                Throw New InvalidOperationException(""zero"")
            End If

            If n = 1 Then
                Throw New AppException(""one"", 11)
            End If

            If n = 2 Then
                Return 2
            End If

            If n = 3 Then
                Throw New ArgumentNullException(""arg"")
            End If

            Return n * 10
        Catch ex As InvalidOperationException When ex.Message.StartsWith(""z"")
            Console.WriteLine(""caught "" & ex.Message)
            Return -1
        Catch ex As AppException When ex.Code > 100
            Return -2
        Catch ex As AppException
            Console.WriteLine(""app "" & ex.Code)
            Throw New AppException(""wrapped"", 7, ex)
        Catch __unusedArgumentException4__ As ArgumentException
            Console.WriteLine(""arg"")
            Throw
        Finally
            depth += 1
            Console.WriteLine(""finally "" & n)
        End Try
    End Function

    Private Shared Function Flow(n As Integer) As String
        Dim r = """"
        For i As Integer = 0 To n - 1
            Try
                If i = 1 Then
                    Continue For
                End If

                If i = 3 Then
                    Exit For
                End If

                r &= i
            Finally
                r &= ""f""
            End Try
        Next

        Return r
    End Function

    Private Shared Function Nested() As Integer
        Try
            Try
                Throw New Exception(""inner"")
            Finally
                Console.WriteLine(""inner finally"")
            End Try
        Catch e As Exception
            Console.WriteLine(e.Message)
            Return 5
        End Try
    End Function

    Public Shared Sub Main()
        For Each n In {0, 2, 5}
            Console.WriteLine(Risky(n))
        Next

        Try
            Risky(1)
        Catch e As AppException
            Console.WriteLine(e.Message & e.Code & e.InnerException.Message)
        End Try

        Try
            Risky(3)
        Catch e As Exception
            Console.WriteLine(e.[GetType]().Name)
        End Try

        Console.WriteLine(Flow(5))
        Console.WriteLine(Nested())
        Console.WriteLine(depth)
        Try
            Dim a As Integer() = New Integer(1) {}
            a(2) = 1
        Catch __unusedIndexOutOfRangeException1__ As IndexOutOfRangeException
            Console.WriteLine(""range"")
        End Try

        Try
            Dim s As Object = ""x""
            Dim i = DirectCast(s, Integer)
        Catch __unusedInvalidCastException1__ As InvalidCastException
            Console.WriteLine(""cast"")
        End Try

        Try
            Dim big = Integer.MaxValue
            big += 1

            ' END TODO: Visual Basic Default Is checked math, check that this works for you!

        Catch __unusedOverflowException1__ As OverflowException
            Console.WriteLine(""overflow"")
        End Try

        Try
            Console.WriteLine(10 \ Integer.Parse(""0""))
        Catch __unusedDivideByZeroException1__ As DivideByZeroException
            Console.WriteLine(""div"")
        End Try

        Using sw As New StringWriter
            sw.Write(""abc"")
            Console.WriteLine(sw.ToString())
            SyncLock sw
                Console.WriteLine(""locked"")
            End SyncLock

            Dim t = ""q""
            If t Is Nothing Then Throw New Exception(""never"")
            Console.WriteLine(t)
        End Using
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub InterfacePropertyImplementedWithOtherSetterAccess()
            TestConversionCSharpToVisualBasic("public interface IAnimal { string Name { get; } }
public abstract class A1 : IAnimal { public string Name { get; protected set; } }
public abstract class A2 : IAnimal { public string Name { get; set; } }
public abstract class A3 : IAnimal { public string Name { get; private set; } }
public class A4 : IAnimal { public string Name { get; protected set; } }",
"Public Interface IAnimal

    ReadOnly Property Name As String

End Interface

Public MustInherit Class A1
    Implements IAnimal

    Private _name As String

    Public Property Name As String Implements IAnimal.Name
        Get
            Return _name
        End Get

        Protected Set(value As String)
            _name = value
        End Set
    End Property
End Class

Public MustInherit Class A2
    Implements IAnimal

    Public Property Name As String Implements IAnimal.Name
End Class

Public MustInherit Class A3
    Implements IAnimal

    Private _name As String

    Public Property Name As String Implements IAnimal.Name
        Get
            Return _name
        End Get

        Private Set(value As String)
            _name = value
        End Set
    End Property
End Class

Public Class A4
    Implements IAnimal

    Private _name As String

    Public Property Name As String Implements IAnimal.Name
        Get
            Return _name
        End Get

        Protected Set(value As String)
            _name = value
        End Set
    End Property
End Class")
        End Sub

        <Fact>
        Public Shared Sub NewestFeaturesPrimaryConstructorsAndSpreads()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;

public class Person(string name, int age)
{
    public string Name { get; } = name;
    public int Age { get; set; } = age;
    public string Greet() => $""Hi {name}, {age}"";
    public override string ToString() => Name + "":"" + Age;
}

public class Student(string name, int age, string school) : Person(name, age)
{
    public string School => school;
}

public struct Vec(double x, double y)
{
    public double X { get; } = x;
    public double Y { get; } = y;
    public double Len => Math.Sqrt(X * X + Y * Y);
}

public class Config
{
    public required string Host { get; init; }
    public int Port { get; init; } = 80;
    public string[] Tags { get; init; } = [];
}

public interface IMoney { int Cents { get; } }

public readonly record struct Money(int Cents) : IMoney
{
    public static Money operator +(Money a, Money b) => new(a.Cents + b.Cents);
}

public record Named(string Name);

public record Tagged(string Label) : Named(""t""), IMoney
{
    public int Cents => 3;
}

public static class Ext
{
    public static Money Sum(this IEnumerable<Money> items)
    {
        var total = new Money(0);
        foreach (var i in items) total = total + i;
        return total;
    }
    public static string Shout(this string s) => s.ToUpper() + ""!"";
    public static int Twice(this int n) => n * 2;
}

public class Program
{
    static int Total(params int[] xs) => xs.Sum();
    static int Count(params IEnumerable<int> xs) => xs.Count();

    public static void Main()
    {
        var s = new Student(""Ann"", 20, ""MIT"");
        Console.WriteLine(s.Greet() + "" "" + s.School + "" "" + s);
        var v = new Vec(3, 4);
        Console.WriteLine(v.Len);
        var cfg = new Config { Host = ""h"", Tags = [""a"", ""b""] };
        Console.WriteLine(cfg.Host + cfg.Port + string.Join("""", cfg.Tags));
        List<int> list = [1, 2, 3];
        int[] arr = [.. list, 4, 5];
        Console.WriteLine(arr.Length + "" "" + string.Join("","", arr));
        Console.WriteLine(new[] { new Money(5), new Money(7) }.Sum().Cents);
        IMoney im = new Tagged(""L"");
        Console.WriteLine(im.Cents + ((Tagged)im).Label + ((Named)im).Name);
        Console.WriteLine(""abc"".Shout() + 4.Twice());
        var raw = """"""
            Hello ""raw""
              indented
            """""";
        Console.WriteLine(raw);
        var name = ""x"";
        Console.WriteLine($$""""""{ ""n"": ""{{name}}"" }"""""");
        Console.WriteLine(Total(1, 2, 3) + "" "" + Count(4, 5));
        Console.WriteLine(Total());
        int? maybe = null;
        Console.WriteLine(maybe is null ? ""none"" : ""some"");
        string text = ""a,b;c"";
        var parts = text.Split(',', ';');
        Console.WriteLine(parts.Length);
        Func<int, int> inc = static x => x + 1;
        Console.WriteLine(inc(1));
        var tuple = (A: 1, B: ""x"");
        var (aa, bb) = tuple;
        Console.WriteLine(aa + bb + tuple.A);
        Console.WriteLine(nameof(Person.Name));
        char c = 'x';
        Console.WriteLine(c is >= 'a' and <= 'z');
        Console.WriteLine(arr is [1, .., 5]);
        Console.WriteLine(arr[^1]);
        var sorted = arr.OrderByDescending(x => x).ToArray();
        Console.WriteLine(sorted[0]);
    }
}",
"Imports System.Collections.Generic
Imports System.Linq
Imports System.Runtime.CompilerServices

Public Class Person

    Private m_name As String

    Private m_age As Integer

    Public Sub New(name As String, age As Integer)
        m_name = name
        m_age = age
        Me.Name = name
        Me.Age = age
    End Sub

    Public ReadOnly Property Name As String

    Public Property Age As Integer

    Public Function Greet() As String
        Return $""Hi {m_name}, {m_age}""
    End Function

    Public Overrides Function ToString() As String
        Return Name & "":"" & Age
    End Function
End Class

Public Class Student
    Inherits Person

    Private m_school As String

    Public Sub New(name As String, age As Integer, school As String)
        MyBase.New(name, age)
        m_school = school
    End Sub

    Public ReadOnly Property School As String
        Get
            Return m_school
        End Get
    End Property
End Class

Public Structure Vec

    Public Sub New(x As Double, y As Double)
        Me.X = x
        Me.Y = y
    End Sub
    Public ReadOnly Property X As Double
    Public ReadOnly Property Y As Double
    Public ReadOnly Property Len As Double
        Get
            Return Math.Sqrt(X * X + Y * Y)
        End Get
    End Property

End Structure

Public Class Config

    Public Property Host As String

    Public Property Port As Integer = 80

    Public Property Tags As String() = New String() {}
End Class

Public Interface IMoney

    ReadOnly Property Cents As Integer

End Interface

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Structure Money
    Implements IMoney

    Public Shared Operator +(a As Money, b As Money) As Money
        Return New Money(a.Cents + b.Cents)
    End Operator
    Public Property Cents As Integer Implements IMoney.Cents
    Sub New(Cents As Integer)
        Me.Cents = Cents
    End Sub
    Public Overrides Function Equals(anotherObject As Object) As Boolean
        If Not TypeOf anotherObject Is Money Then Return False
        Return Me.Equals(DirectCast(anotherObject, Money))
    End Function
    Public Overloads Function Equals(anotherRecord As Money) As Boolean
        If Not Object.Equals(Me.Cents, anotherRecord.Cents) Then Return False
        Return True
    End Function
    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Cents)
    End Function
    Public Overrides Function ToString() As String
        Return $""Money {{ Cents = {Me.Cents} }}""
    End Function

End Structure

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Named

    Public Property Name As String

    Sub New(Name As String)
        Me.Name = Name
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Friend Function Clone() As Named
        Return DirectCast(Me.MemberwiseClone, Named)
    End Function

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Named = TryCast(anotherObject, Named)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Named) As Boolean
        If Not Object.Equals(Me.Name, anotherRecord.Name) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(Me.Name)
    End Function

    Public Overrides Function ToString() As String
        Return $""Named {{ Name = {Me.Name} }}""
    End Function
End Class

' C# record: its Equals, GetHashCode, ToString and Clone are written out
Public Class Tagged
    Inherits Named
    Implements IMoney

    Public ReadOnly Property Cents As Integer Implements IMoney.Cents
        Get
            Return 3
        End Get
    End Property

    Public Property Label As String

    Sub New(Label As String)
        MyBase.New(""t"")
        Me.Label = Label
    End Sub

    Protected Overrides Sub Finalize()
        MyBase.Finalize()
    End Sub

    Public Overrides Function Equals(anotherObject As Object) As Boolean
        Dim anotherRecord As Tagged = TryCast(anotherObject, Tagged)
        If anotherRecord Is Nothing Then Return False
        Return Me.Equals(anotherRecord)
    End Function

    Public Overloads Function Equals(anotherRecord As Tagged) As Boolean
        If Not Object.Equals(Me.Label, anotherRecord.Label) Then Return False
        Return True
    End Function

    Public Overrides Function GetHashCode() As Integer
        Return HashCode.Combine(MyBase.GetHashCode(), Me.Label)
    End Function

    Public Overrides Function ToString() As String
        Return $""Tagged {{ Label = {Me.Label} }}""
    End Function
End Class

Public Module Ext

    <Extension()>
    Public Function Sum(items As IEnumerable(Of Money)) As Money
        Dim total As New Money(0)
        For Each i In items
            total = total + i
        Next

        Return total
    End Function
    <Extension()>
    Public Function Shout(s As String) As String
        Return s.ToUpper() & ""!""
    End Function
    <Extension()>
    Public Function Twice(n As Integer) As Integer
        Return n * 2
    End Function

End Module

Public Class Program

    Private Shared Function Total(ParamArray xs As Integer()) As Integer
        Return xs.Sum()
    End Function

    Private Shared Function Count(ParamArray xs As Integer()) As Integer
        Return xs.Count()
    End Function

    Public Shared Sub Main()
        Dim s As New Student(""Ann"", 20, ""MIT"")
        Console.WriteLine(s.Greet() & "" "" & s.School & "" "" & Convert.ToString(s))
        Dim v As New Vec(3, 4)
        Console.WriteLine(v.Len)
        Dim cfg As New Config With
            {.Host = ""h"", .Tags = New String() {""a"", ""b""}}
        Console.WriteLine(cfg.Host & cfg.Port & String.Join("""", cfg.Tags))
        Dim list1 As New List(Of Integer) From {1, 2, 3}
        Dim arr As Integer() = System.Linq.Enumerable.ToArray(Of Integer)(System.Linq.Enumerable.Concat(Of Integer)((list1), New Integer() {4, 5}))
        Console.WriteLine(arr.Length & "" "" & String.Join("","", arr))
        Dim tempVar = {New Money(5), New Money(7)}
        Console.WriteLine(tempVar.Sum().Cents)
        Dim im As IMoney = New Tagged(""L"")
        Console.WriteLine(im.Cents & CType(im, Tagged).Label & CType(im, Named).Name)
        Console.WriteLine(""abc"".Shout() & (4).Twice())
        Dim raw = ""Hello """"raw""""
  indented""
        Console.WriteLine(raw)
        Dim name1 = ""x""
        Console.WriteLine($""{{ """"n"""": """"{name1}"""" }}"")
        Console.WriteLine(Total(1, 2, 3) & "" "" & Count(4, 5))
        Console.WriteLine(Total())
        Dim maybe As Integer? = Nothing
        Console.WriteLine(If(maybe Is Nothing, ""none"", ""some""))
        Dim text = ""a,b;c""
        Dim parts = text.Split("",""c, "";""c)
        Console.WriteLine(parts.Length)
        Dim inc As Func(Of Integer, Integer) = Function(x) x + 1
        Console.WriteLine(inc(1))
        Dim tuple As (A As Integer, B As String) = (A:=1, B:=""x"")

        Dim TupleTempVar = tuple
        Dim aa = TupleTempVar.item1
        Dim bb = TupleTempVar.item2
        Console.WriteLine(aa & bb & tuple.A)
        Console.WriteLine(NameOf(Person.Name))
        Dim c = ""x""c
        Console.WriteLine(c >= ""a""c AndAlso c <= ""z""c)
        Console.WriteLine(arr IsNot Nothing AndAlso arr.Length >= 2 AndAlso arr(0) = 1 AndAlso arr(arr.Length - 1) = 5)
        Console.WriteLine(arr(arr.Length - 1))
        Dim sorted = arr.OrderByDescending(Function(x) x).ToArray()
        Console.WriteLine(sorted(0))
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub OverrideGetOnlyAndFieldNamedLikeBackingField()
            TestConversionCSharpToVisualBasic("namespace dnlib { public class Item { } }
namespace App.Dnlib
{
    public class UsesIt { public dnlib.Item A; }
}
namespace Lib { public class Q { } }
namespace App.Lib2
{
    public class Z { public global::Lib.Q Q; }
}
public class MethodBase0 { public virtual int Count { get; set; } public virtual System.Collections.Generic.IList<int> Items { get; set; } }
public class Derived0 : MethodBase0
{
    int _count = 3;
    public override int Count => _count;
    public override System.Collections.Generic.IList<int> Items => new System.Collections.Generic.List<int>();
}
public abstract class StackEntry0
{
    public int TreeID { get; }
    private static int _treeID = 0;
    protected StackEntry0() { TreeID = _treeID++; }
}",
"Namespace dnlib

    Public Class Item
    End Class
End Namespace

Namespace App.Dnlib

    Public Class UsesIt

        Public A As Global.dnlib.Item
    End Class
End Namespace

Namespace [Lib]

    Public Class Q
    End Class
End Namespace

Namespace App.Lib2

    Public Class Z

        Public Q As Global.[Lib].Q
    End Class
End Namespace

Public Class MethodBase0

    Public Overridable Property Count As Integer

    Public Overridable Property Items As Collections.Generic.IList(Of Integer)
End Class

Public Class Derived0
    Inherits MethodBase0

    Private _count As Integer = 3

    Public Overrides Property Count As Integer
        Get
            Return _count
        End Get

        Set(value As Integer)
            MyBase.Count = value
        End Set
    End Property

    Public Overrides Property Items As Collections.Generic.IList(Of Integer)
        Get
            Return New Collections.Generic.List(Of Integer)
        End Get

        Set(value As Collections.Generic.IList(Of Integer))
            MyBase.Items = value
        End Set
    End Property
End Class

Public MustInherit Class StackEntry0

    Public ReadOnly Property TreeID As Integer

    Private Shared _treeID1 As Integer = 0

    Protected Sub New()
        Dim tempVar = _treeID1
        _treeID1 += 1
        TreeID = tempVar
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub TypeNameBesideLocalOfOtherCaseInAnotherMember()
            TestConversionCSharpToVisualBasic("public class InstantiatedType { }
public class Resolver
{
    public int Use(InstantiatedType inst, InstantiatedType other)
    {
        InstantiatedType instantiatedType = inst;
        return instantiatedType == other ? 1 : 0;
    }
    private InstantiatedType Make(int n) { return new InstantiatedType(); }
}",
"Public Class InstantiatedType
End Class

Public Class Resolver

    Public Function Use(inst As InstantiatedType, other As InstantiatedType) As Integer
        Dim instantiatedType1 = inst
        Return If(instantiatedType1 Is other, 1, 0)
    End Function

    Private Function Make(n As Integer) As InstantiatedType
        Return New InstantiatedType
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub SampleOneFromLargeProject()
            TestConversionCSharpToVisualBasic("public class Ent { }
public class NoEnt : Ent { }
public class T1
{
    public bool A(Ent x) => x is not NoEnt;
    public bool B(Ent x) { if (x is not NoEnt) return true; return false; }
    public bool C(Ent x) => x is NoEnt;
    public uint D(uint u) { u -= 1; ushort s = 3; s += 1; return u + s; }
    public int E(long n) { var a = new Ent[n]; return a.Length; }
    public void F() { System.Console.Error.WriteLine(""x""); }
    public ushort H(ushort a, ushort b) { return (ushort)(a + b); }
    public void I(System.Collections.Generic.IList<int> l, int[] arr) { var z = l[^1]; var y = arr[^1]; }
}",
"Public Class Ent
End Class

Public Class NoEnt
    Inherits Ent

End Class

Public Class T1

    Public Function A(x As Ent) As Boolean
        Return Not TypeOf x Is NoEnt
    End Function

    Public Function B(x As Ent) As Boolean
        If Not TypeOf x Is NoEnt Then
            Return True
        End If

        Return False
    End Function

    Public Function C(x As Ent) As Boolean
        Return TypeOf x Is NoEnt
    End Function

    Public Function D(u As UInteger) As UInteger
        u -= 1UI
        Dim s As UShort = 3
        s = CUShort(s + (1))
        Return u + s
    End Function

    Public Function E(n As Long) As Integer
        Dim a1 As Ent() = New Ent(CInt(n - 1)) {}
        Return a1.Length
    End Function

    Public Sub F()
        Console.[Error].WriteLine(""x"")
    End Sub

    Public Function H(a1 As UShort, b1 As UShort) As UShort
        Return CUShort((a1 + b1))
    End Function

    Public Sub I(l As Collections.Generic.IList(Of Integer), arr As Integer())
        Dim z = l(l.Count - 1)
        Dim y = arr(arr.Length - 1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub PatternVariablesNamedLikeTheirTypes()
            TestConversionCSharpToVisualBasic("public class Leaf { public int N; public Leaf Next; }
public class Walker
{
    public int Count(object tree, System.Collections.Generic.List<Leaf> leaves)
    {
        int total = 0;
        if (tree is Leaf leaf)
        {
            if (leaf.Next is Leaf nextLeaf) total += nextLeaf.N;
            total += leaf.N;
        }
        foreach (Leaf item in leaves) total += item.N;
        try { total++; }
        catch (System.Exception exception) { total += exception.Message.Length; }
        return total;
    }
}",
"Public Class Leaf

    Public N As Integer

    Public [Next] As Leaf
End Class

Public Class Walker

    Public Function Count(tree As Object, leaves As Collections.Generic.List(Of Leaf)) As Integer
        Dim total = 0
        Dim leaf1 As Leaf = TryCast(tree, Leaf)
        If leaf1 IsNot Nothing Then
            Dim nextLeaf As Leaf = TryCast(leaf1.[Next], Leaf)
            If nextLeaf IsNot Nothing Then
                total += nextLeaf.N
            End If

            total += leaf1.N
        End If

        For Each item In leaves
            total += item.N
        Next

        Try
            total += 1
        Catch exception1 As Exception
            total += exception1.Message.Length
        End Try

        Return total
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub SmallAndUnsignedIncrementsAndEnumArithmetic()
            TestConversionCSharpToVisualBasic("public enum Op { Add, Sub, Mul }
public enum Code { A, B, C }
public class T3
{
    static ushort _p = 1;
    byte _b;
    uint _u = 5;
    public ushort Next() { var v = _p++; return v; }
    public int Walk(int[] arr) { uint i = 3; int t = 0; while (i >= 1) { t += arr[i--]; } return t; }
    public void Bump() { _b++; _u--; ++_p; }
    public Op M(Code c) => Op.Add + (c - Code.A);
    public void N(ref Code c) { c += (Code.B - Code.A); }
    public ushort Pick(int k) => k switch { 1 => 0x5200, 2 => 0x100, _ => throw new System.ArgumentException(""bad"") };
}",
"Public Enum Op
    Add
    [Sub]
    Mul
End Enum

Public Enum Code
    A
    B
    C
End Enum

Public Class T3

    Shared _p As UShort = 1

    Private _b As Byte

    Private _u As UInteger = 5UI

    Public Function [Next]() As UShort
        Dim tempVar = _p
        _p = CUShort(_p + 1)
        Dim v As UShort = tempVar
        Return v
    End Function

    Public Function Walk(arr As Integer()) As Integer
        Dim i As UInteger = 3UI
        Dim t = 0
        While i >= 1UI
            Dim tempVar1 = i
            i = i - 1UI
            t += arr(CInt(tempVar1))
        End While

        Return t
    End Function

    Public Sub Bump()
        _b = CByte(_b + 1)
        _u = _u - 1UI
        _p = CUShort(_p + 1)
    End Sub

    Public Function M(c As Code) As Op
        Return CType(Op.Add + (c - Code.A), Op)
    End Function

    Public Sub N(ByRef c As Code)
        c = CType(c + ((Code.B - Code.A)), Code)
    End Sub

    Public Function Pick(k As Integer) As UShort
        Dim tempVar2 As UShort
        Select k
            Case = 1
                tempVar2 = &H5200
            Case = 2
                tempVar2 = &H100
            Case Else
                Throw New ArgumentException(""bad"")
        End Select

        Return tempVar2
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub MixedSwitchArmsDiscardsAndLocalNamedLikeItsFunction()
            TestConversionCSharpToVisualBasic("#nullable enable
using System;
public class Holder<T> { public T? Value; }
public class Finder
{
    public Holder<string>? GetParent(out Holder<string>? use) { use = null; return null; }
    public object Describe(object o) => o switch
    {
        string s => s.Length,
        double d => d,
        _ => o
    };
    public double Mixed(int k) => k switch { 1 => 1, 2 => 2.5, _ => 0 };
    public int MethodNode()
    {
        int methodNode = 3;
        return methodNode;
    }
    public void Use() { var p = GetParent(out _); Console.WriteLine(p); }
}",
"' TODO: Skipped Null-able Directive enable 
Imports System.Runtime.InteropServices

Public Class Holder(Of T)

    Public Value As T
End Class

Public Class Finder

    Public Function GetParent(<Out> ByRef use As Holder(Of String)) As Holder(Of String)
        use = Nothing
        Return Nothing
    End Function

    Public Function Describe(o As Object) As Object
        Dim tempVar As Object
        Select True
            Case TypeOf o Is String
                Dim s As String = DirectCast(o, String)
                tempVar = s.Length
            Case TypeOf o Is Double
                Dim d As Double = DirectCast(o, Double)
                tempVar = d
            Case Else
                tempVar = o
        End Select

        Return tempVar
    End Function

    Public Function Mixed(k As Integer) As Double
        Dim tempVar1 As Double
        Select k
            Case = 1
                tempVar1 = 1
            Case = 2
                tempVar1 = 2.5
            Case Else
                tempVar1 = 0
        End Select

        Return tempVar1
    End Function

    Public Function MethodNode() As Integer
        Dim methodNode1 = 3
        Return methodNode1
    End Function

    Public Sub Use()
        Dim discard As Holder(Of String)
        Dim p = GetParent(discard)
        Console.WriteLine(p)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DelegatePropertyInvocationAndBranchesOfOtherTypes()
            TestConversionCSharpToVisualBasic("using System;
public class Base1 { }
public class A1 : Base1 { }
public class B1 : Base1 { }
public class WalkData
{
    public Func<int, WalkData, bool>? Visitor { get; init; }
    public Func<int, bool> Plain;
}
public class Walker
{
    private readonly WalkData _data = new WalkData();
    public bool Visit(int use) { return _data.Visitor!(use, _data); }
    public bool VisitPlain(int use) { return _data.Plain(use); }
    public Base1 Pick(bool b) => b ? new A1() : new B1();
}",
"Public Class Base1
End Class

Public Class A1
    Inherits Base1

End Class

Public Class B1
    Inherits Base1

End Class

Public Class WalkData

    Public Property Visitor As Func(Of Integer, WalkData, Boolean)

    Public Plain As Func(Of Integer, Boolean)
End Class

Public Class Walker

    Private ReadOnly _data As New WalkData

    Public Function Visit(use As Integer) As Boolean
        Return _data.Visitor(use, _data)
    End Function

    Public Function VisitPlain(use As Integer) As Boolean
        Return _data.Plain(use)
    End Function

    Public Function Pick(b As Boolean) As Base1
        Return If(b, CType(New A1, Base1), New B1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub MethodNamedLikeAnInheritedOverload()
            TestConversionCSharpToVisualBasic("public class Pile<T> { public void Push(T item) { } public void Push(T a, T b) { } }
public class IntPile : Pile<int>
{
    public void Push(string kind, int value) { Push(value); }
    public new void Push(int a, int b) { }
}
public class Other : IntPile
{
    public void Push(long x) { Push(1); }
}",
"Public Class Pile(Of T)

    Public Sub Push(item As T)
    End Sub

    Public Sub Push(a As T, b As T)
    End Sub
End Class

Public Class IntPile
    Inherits Pile(Of Integer)

    Public Overloads Sub Push(kind As String, _value As Integer)
        Push(_value)
    End Sub

    Public Shadows Sub Push(a As Integer, b As Integer)
    End Sub
End Class

Public Class Other
    Inherits IntPile

    Public Overloads Sub Push(x As Long)
        Push(1)
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub LocalFunctionsDeclaredInsideLoopBodies()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
public class Rem
{
    static bool Visit(List<int> l, int n, Func<int, bool> f) { return f(n); }
    public void Run(List<int> loops, List<int> list)
    {
        foreach (var loop in loops)
        {
            var lclNum = loop + 1;
            if (lclNum > 10) continue;

            bool Visitor(int block) => block == lclNum;

            if (!Visit(list, lclNum, Visitor))
            {
                continue;
            }

            bool Remove(int block)
            {
                list.Remove(block);
                return true;
            }

            Visit(list, lclNum, Remove);
        }
    }
}",
"Imports System.Collections.Generic

Public Class [Rem]

    Private Shared Function Visit(l As List(Of Integer), n As Integer, f As Func(Of Integer, Boolean)) As Boolean
        Return f(n)
    End Function

    Public Sub Run(loops As List(Of Integer), list1 As List(Of Integer))
        For Each [loop] In loops
            Dim lclNum = [loop] + 1
            If lclNum > 10 Then
                Continue For
            End If

            ' TODO Check: Local function was replaced with Lambda
            Dim Visitor As Func(Of Integer, Boolean) = Function(block As Integer) As Boolean
                                                           Return block = lclNum
                                                       End Function

            If Not Visit(list1, lclNum, Visitor) Then
                Continue For
            End If

            ' TODO Check: Local function was replaced with Lambda
            Dim Remove As Func(Of Integer, Boolean) = Function(block As Integer) As Boolean

                                                          list1.Remove(block)
                                                          Return True
                                                      End Function

            Visit(list1, lclNum, Remove)
        Next
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub PatternVariableAndLocalOfTheSameNameInABlock()
            TestConversionCSharpToVisualBasic("public class Sc { }
public class Cn : Sc { public int Value; }
public class Fold
{
    public Sc Simplify(Sc op1, Sc op2)
    {
        if (op1 is Cn && op2 is Cn)
        {
            Cn cns1 = (Cn)op1;
            Cn cns2 = (Cn)op2;
            return new Cn { Value = cns1.Value + cns2.Value };
        }
        else if (op2 is Cn cns2)
        {
            return cns2.Value == 0 ? op1 : op2;
        }
        return op1;
    }
}",
"Public Class Sc
End Class

Public Class Cn
    Inherits Sc

    Public Value As Integer
End Class

Public Class Fold

    Public Function Simplify(op1 As Sc, op2 As Sc) As Sc
        Dim cns21 As Cn = TryCast(op2, Cn)
        If TypeOf op1 Is Cn AndAlso TypeOf op2 Is Cn Then
            Dim cns1 = CType(op1, Cn)
            Dim cns2 = CType(op2, Cn)
            Return New Cn With
                {.Value = cns1.Value + cns2.Value}
        ElseIf cns21 IsNot Nothing Then
            Return If(cns21.Value = 0, op1, op2)
        End If

        Return op1
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub LocalOfALambdaWithTheNameOfAParameterAround()
            TestConversionCSharpToVisualBasic("using System;
public class Shadow
{
    public int Use(int tree, Func<int, int> f) { return f(tree); }
    public int Run(int tree)
    {
        Func<int, int> g = use =>
        {
            var tree = use + 1;
            return tree * 2;
        };
        return Use(tree, g);
    }
}",
"Public Class Shadow

    Public Function Use(tree As Integer, f As Func(Of Integer, Integer)) As Integer
        Return f(tree)
    End Function

    Public Function Run(tree As Integer) As Integer
        Dim g As Func(Of Integer, Integer) = Function(use1) As Integer
                                                 Dim tree1 = use1 + 1
                                                 Return tree1 * 2
                                             End Function
        Return Use(tree, g)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub EmptyCollectionExpressionUserConversionInComparisonAndNullCoalescedMemberAccess()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public enum Reg { A, HL }
public struct Reg16
{
    public Reg Value;
    public static implicit operator Reg(Reg16 r) => r.Value;
}
public class Gaps
{
    public int Count(Reg16 target)
    {
        Stack<int> stack = [];
        stack.Push(1);
        return target == Reg.HL ? stack.Count : 0;
    }
    public string Text(int? value, int other)
    {
        return (value ?? other).ToString();
    }
}",
"Imports System.Collections.Generic

Public Enum Reg
    A
    HL
End Enum

Public Structure Reg16

    Public Value As Reg
    Public Shared Widening Operator CType(r As Reg16) As Reg
        Return r.Value
    End Operator

End Structure

Public Class Gaps

    Public Function Count(target As Reg16) As Integer
        Dim stack1 As New Stack(Of Integer)()
        stack1.Push(1)
        Return If(CType(target, Reg) = Reg.HL, stack1.Count, 0)
    End Function

    Public Function Text(_value As Integer?, other As Integer) As String
        Dim tempVar = _value
        ' TODO: Check, VB does not directly support MemberAccess off a Conditional If Expression
        If tempVar Is Nothing Then
            tempVar = other
        End If

        Return tempVar.ToString()
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub TypeBesideImportedNamespaceLoopVariableLikeStaticAndInferredTypeArguments()
            TestConversionCSharpToVisualBasic("using System;
using System.Collections.Generic;
using System.Linq;
using Lib.Logging;
using static Registers;

namespace Lib.Logging.Console { public class Sink { } }

public static class Registers
{
    public static readonly byte B = 1;
}

public static class Ext
{
    public static int Total<T>(this IEnumerable<T> items, Func<T, int> f) => items.Select(f).Sum();
}

public class Imported
{
    public int Run(List<string> words, byte[] bytes)
    {
        Console.WriteLine(""x"");
        int count = 0;
        foreach (var b in bytes)
        {
            count += b;
        }
        return count + words.Total<string>(w => w.Length);
    }
}",
"Imports System.Collections.Generic
Imports System.Linq
Imports Lib.Logging
Imports Registers
Imports System.Runtime.CompilerServices

Namespace [Lib].Logging.Console

    Public Class Sink
    End Class
End Namespace

Public Module Registers

    Public ReadOnly B As Byte = 1

End Module

Public Module Ext

    <Extension()>
    Public Function Total(Of T)(items As IEnumerable(Of T), f As Func(Of T, Integer)) As Integer
        Return items.[Select](f).Sum()
    End Function

End Module

Public Class Imported

    Public Function Run(words As List(Of String), bytes As Byte()) As Integer
        Global.System.Console.WriteLine(""x"")
        Dim count = 0
        For Each b As Byte In bytes
            count += b
        Next

        Return count + words.Total(Function(w) w.Length)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub LoopVariableNamedLikeAMemberOfAModuleOfAnImportedNamespace()
            TestConversionCSharpToVisualBasic("namespace Emit
{
    public static class Registers
    {
        public static readonly byte B = 1;
    }
}

namespace App
{
    using Emit;

    public class Loop
    {
        public int Sum(byte[] bytes)
        {
            int count = 0;
            foreach (var b in bytes)
            {
                count += b;
            }
            return count;
        }
    }
}",
"Imports Emit

Namespace Emit

    Public Module Registers

        Public ReadOnly B As Byte = 1

    End Module
End Namespace

Namespace App

    Public Class [Loop]

        Public Function Sum(bytes As Byte()) As Integer
            Dim count = 0
            For Each b As Byte In bytes
                count += b
            Next

            Return count
        End Function
    End Class
End Namespace")
        End Sub

        <Fact>
        Public Shared Sub DeepConditionsDirectivesInModifiersAndNullConditionalAssignmentsOfEvents()
            TestConversionCSharpToVisualBasic("using System;
using System.IO;
using System.Runtime.CompilerServices;

public class Trivia
{
    public event Action<int> Begin;
    public string Text { get; set; }
    public int N;
}

public struct Slice
{
    public int Start { readonly get; set; }
#if NET
    public
#else
    internal
#endif
    readonly int Current
    {
        get { return Start; }
    }
}

public class Holder
{
    private Trivia _trivia;
    public event Action<int> Begun
    {
        add => _trivia.Begin += value;
        remove => _trivia?.Begin -= value;
    }
    public void Set(string s)
    {
        _trivia?.Text = s;
        _trivia?.N += 2;
    }
    public bool Many(int c)
    {
        return c == 1 ||
            c == 2 ||
            c == 3 ||
            c == 4 ||
            c == 5 ||
            c == 6 ||
            c == 7 ||
            c == 8 ||
            c == 9 ||
            c == 10 ||
            c == 11 ||
            c == 12 ||
            c == 13 ||
            c == 14 ||
            c == 15 ||
            c == 16 ||
            c == 17 ||
            c == 18 ||
            c == 19 ||
            c == 20 ||
            c == 21 ||
            c == 22 ||
            c == 23 ||
            c == 24 ||
            c == 25 ||
            c == 26 ||
            c == 27 ||
            c == 28 ||
            c == 29 ||
            c == 30 ||
            c == 31 ||
            c == 32 ||
            c == 33 ||
            c == 34 ||
            c == 35 ||
            c == 36 ||
            c == 37 ||
            c == 38 ||
            c == 39 ||
            c == 40 ||
            c == 41 ||
            c == 42 ||
            c == 43 ||
            c == 44 ||
            c == 45;
    }
    public string Name(Uri uri)
    {
        string path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.ToString();
        return Path.GetFileName(path);
    }
}",
"Imports System.IO
Imports System.Runtime.CompilerServices

Public Class Trivia

    Public Event Begin As Action(Of Integer)

    Public Property Text As String

    Public N As Integer
End Class

Public Structure Slice

    Public Property Start As Integer
    Friend ReadOnly Property Current As Integer
        Get
            Return Start
        End Get
    End Property

End Structure

Public Class Holder

    Private _trivia As Trivia

    Public Custom Event Begun As Action(Of Integer)
        AddHandler(value As Action(Of Integer))
            AddHandler _trivia.Begin, value
        End AddHandler

        RemoveHandler(value As Action(Of Integer))
            If _trivia IsNot Nothing Then RemoveHandler _trivia.Begin, value
        End RemoveHandler

        RaiseEvent(obj As Integer)
        End RaiseEvent
    End Event

    Public Sub [Set](s As String)
        If _trivia IsNot Nothing Then _trivia.Text = s
        If _trivia IsNot Nothing Then _trivia.N += 2
    End Sub

    Public Function Many(c As Integer) As Boolean
        Return c = 1 OrElse _
        c = 2 OrElse _
        c = 3 OrElse _
        c = 4 OrElse _
        c = 5 OrElse _
        c = 6 OrElse _
        c = 7 OrElse _
        c = 8 OrElse _
        c = 9 OrElse _
        c = 10 OrElse _
        c = 11 OrElse _
        c = 12 OrElse _
        c = 13 OrElse _
        c = 14 OrElse _
        c = 15 OrElse _
        c = 16 OrElse _
        c = 17 OrElse _
        c = 18 OrElse _
        c = 19 OrElse _
        c = 20 OrElse _
        c = 21 OrElse _
        c = 22 OrElse _
        c = 23 OrElse _
        c = 24 OrElse _
        c = 25 OrElse _
        c = 26 OrElse _
        c = 27 OrElse _
        c = 28 OrElse _
        c = 29 OrElse _
        c = 30 OrElse _
        c = 31 OrElse _
        c = 32 OrElse _
        c = 33 OrElse _
        c = 34 OrElse _
        c = 35 OrElse _
        c = 36 OrElse _
        c = 37 OrElse _
        c = 38 OrElse _
        c = 39 OrElse _
        c = 40 OrElse _
        c = 41 OrElse _
        c = 42 OrElse _
        c = 43 OrElse _
        c = 44 OrElse _
        c = 45
    End Function

    Public Function Name(uri1 As Uri) As String
        Dim path1 As String = If(uri1.IsAbsoluteUri, uri1.AbsolutePath, uri1.ToString())
        Return Path.GetFileName(path1)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub ConditionalModifierOfAPropertyWithTheSymbolDefined()
            TestConversionCSharpToVisualBasic("#define NET
public struct Slice
{
    public int Start;
#if NET
    public
#else
    internal
#endif
    readonly int Current
    {
        get
        {
            return Start;
        }
    }
}",
"#Const NET = True

Public Structure Slice

    Public Start As Integer
    Public ReadOnly Property Current As Integer
        Get
            Return Start
        End Get
    End Property

End Structure")
        End Sub

        <Fact>
        Public Shared Sub QuoteCharLiteralsTargetTypedCollectionAndEscapedPrimaryParameter()
            TestConversionCSharpToVisualBasic("using System.Collections.Generic;
public class Quotes
{
    public static readonly Dictionary<char, string> Map = new()
    {
        { 'ï¼‚', ""\"""" },
        { 'â€œ', ""x"" },
        { 'ï¼ƒ', ""#"" },
    };
    public static bool IsFull(char c) => c == 'ï¼‚';
}
public class Tree<T>
{
    public Tree(int a, int b) { }
    public void Add(string s, T t) { }
}
public class Holder
{
    private static readonly Tree<int> Tags = new(67, 96)
    {
        { ""address"", 0 },
        { ""article"", 1 },
    };
}
public static class Mod
{
    private static readonly string[] Table = new string[4];
    static Mod()
    {
        for (int i = 0; i < Table.Length; i++) Table[i] = ""x"";
    }
}
public class Rw(string? next)
{
    private readonly string? _x = next;
    public string Get() => next is null ? """" : next;
}",
"Imports System.Collections.Generic

Public Class Quotes

    Public Shared ReadOnly Map As New Dictionary(Of Char, String)() From { _
        {""ï""c, """"""""},
        {""â""c, ""x""},
        {""ï""c, ""#""}
    }

    Public Shared Function IsFull(c As Char) As Boolean
        Return c = ""ï""c
    End Function
End Class

Public Class Tree(Of T)

    Public Sub New(a As Integer, b As Integer)
    End Sub

    Public Sub Add(s As String, t1 As T)
    End Sub
End Class

Public Class Holder

    Private Shared ReadOnly Tags As New Tree(Of Integer)(67, 96) From { _
        {""address"", 0},
        {""article"", 1}
    }
End Class

Public Module [Mod]

    Private ReadOnly Table As String() = New String(3) {}
    Sub New()
        For i As Integer = 0 To Table.Length - 1
            Table(i) = ""x""
        Next
    End Sub

End Module

Public Class Rw

    Private _next As String

    Public Sub New([next] As String)
        _next = [next]
        Me._x = [next]
    End Sub

    Private ReadOnly _x As String

    Public Function [Get]() As String
        Return If(_next Is Nothing, """", _next)
    End Function
End Class")
        End Sub

        <Fact>
        Public Shared Sub ConditionalDirectiveInTheMiddleOfAStatement()
            TestConversionCSharpToVisualBasic("#define NET
using System;
public static class Helper
{
    public static void Copy(string s, char[] dest)
    {
        s
#if !NET
            .Trim()
#endif
            .CopyTo(0, dest, 0, 1);
    }
}",
"Public Module Helper

    Public Sub Copy(s As String, dest As Char())
        s _
        .CopyTo(0, dest, 0, 1)
    End Sub

End Module")
        End Sub

        <Fact>
        Public Shared Sub InterfaceMembersOfABaseClassAndConstantInterpolatedAttribute()
            TestConversionCSharpToVisualBasic("using System.Diagnostics;
public interface IPost { bool PostProcess(int a, int b); }
public class Parser : IPost
{
    public bool PostProcess(int a) => true;
    bool IPost.PostProcess(int a, int b) => a > b;
}
public interface IBlock { int Line { get; set; } void Reset(int to); }
public class Base { public int Line { get; set; } public void Reset(int to) { Line = to; } }
[DebuggerDisplay($""{{{nameof(Display)},nq}}"")]
public class Block : Base, IBlock
{
    private string Display => ""x"";
}",
"Imports System.Diagnostics

Public Interface IPost

    Function PostProcess(a As Integer, b As Integer) As Boolean

End Interface

Public Class Parser
    Implements IPost

    Public Function PostProcess(a As Integer) As Boolean
        Return True
    End Function

    Private Function PostProcess1(a As Integer, b As Integer) As Boolean Implements IPost.PostProcess
        Return a > b
    End Function
End Class

Public Interface IBlock

    Property Line As Integer
    Sub Reset([to] As Integer)

End Interface

Public Class Base

    Public Property Line As Integer

    Public Sub Reset([to] As Integer)
        Line = [to]
    End Sub
End Class

<DebuggerDisplay(""{Display,nq}"")>
Public Class Block
    Inherits Base
    Implements IBlock

    Private ReadOnly Property Display As String
        Get
            Return ""x""
        End Get
    End Property

    Private Property IBlock_Line As Integer Implements IBlock.Line
        Get
            Return Me.Line
        End Get

        Set(value As Integer)
            Me.Line = value
        End Set
    End Property

    Private Sub IBlock_Reset([to] As Integer) Implements IBlock.Reset
        Me.Reset([to])
    End Sub
End Class")
        End Sub

        <Fact>
        Public Shared Sub DelegateWithDefaultParameterAndReadonlyStructProperties()
            TestConversionCSharpToVisualBasic("public delegate string Maker(string a, object? child = null);
public struct Span2
{
    public int Start;
    public readonly int Length => Start + 1;
    public readonly bool IsEmpty => Start == 0;
}",
"Public Delegate Function Maker(a As String, child As Object) As String

Public Structure Span2

    Public Start As Integer
    Public ReadOnly Property Length As Integer
        Get
            Return Start + 1
        End Get
    End Property
    Public ReadOnly Property IsEmpty As Boolean
        Get
            Return Start = 0
        End Get
    End Property

End Structure")
        End Sub

    End Class

End Namespace
