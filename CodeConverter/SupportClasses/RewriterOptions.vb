' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

''' <summary>One rewriter: a conversion that goes beyond what a straight Roslyn style C# to VB translation does.</summary>
Public NotInheritable Class RewriterInfo

    Public Sub New(key As String, title As String, description As String)
        Me.Key = key
        Me.Title = title
        Me.Description = description
    End Sub

    Public ReadOnly Property Key As String
    Public ReadOnly Property Title As String
    Public ReadOnly Property Description As String

End Class

''' <summary>
''' The rewriters that can be switched off, one by one. All of them are on by default: a rewriter that VB makes unnecessary
''' (a language version that has what it stood in for) can be switched off, and so can one that is not wanted for a goal.
''' </summary>
Public NotInheritable Class RewriterOptions

    Public Const SpanShim As String = "SpanShim"
    Public Const RefHandles As String = "RefHandles"
    Public Const LocalFunctionHoisting As String = "LocalFunctionHoisting"
    Public Const IndexInitializerExpansion As String = "IndexInitializerExpansion"
    Public Const ConstructorInitializerInlining As String = "ConstructorInitializerInlining"
    Public Const RefConditionalExpansion As String = "RefConditionalExpansion"
    Public Const UsingAliasQualification As String = "UsingAliasQualification"
    Public Const UncheckedWrapping As String = "UncheckedWrapping"
    Public Const ControlCharsAsChrW As String = "ControlCharsAsChrW"
    Public Const ExpressionTreeLambdas As String = "ExpressionTreeLambdas"
    Public Const InheritedDefaults As String = "InheritedDefaults"
    Public Const NestedTypeNameClash As String = "NestedTypeNameClash"
    Public Const LocalFunctionPlacement As String = "LocalFunctionPlacement"
    Public Const ByRefParameterCopy As String = "ByRefParameterCopy"
    Public Const RefHandleParameters As String = "RefHandleParameters"
    Public Const VolatileAccess As String = "VolatileAccess"
    Public Const RefStructAsStructure As String = "RefStructAsStructure"
    Public Const UnassignedLocalInitialization As String = "UnassignedLocalInitialization"
    Public Const LoopVariableCopy As String = "LoopVariableCopy"
    Public Const InfiniteLoopAsDo As String = "InfiniteLoopAsDo"
    Public Const SourceGenerators As String = "SourceGenerators"
    Public Const ReferencedProjectSources As String = "ReferencedProjectSources"

    Public Shared ReadOnly Property Catalog As IReadOnlyList(Of RewriterInfo) = New List(Of RewriterInfo) From {
        New RewriterInfo(SpanShim, "Span and ReadOnlySpan stand-ins",
                         "VB has no ref structs. Span(Of T) and ReadOnlySpan(Of T) are replaced by structures over an array that are written into the converted project (Span.vb), so code that uses them keeps working."),
        New RewriterInfo(RefHandles, "Ref returns and ref locals as handles",
                         "VB has no ref returns or ref locals. A method that returns a ref returns a RefCompat(Of T) handle, and a ref local is the Value of a handle (RefCompat.vb is written into the project)."),
        New RewriterInfo(LocalFunctionHoisting, "Local functions as methods",
                         "A local function that does not need to be a lambda is moved to a method of the type, with what it captures passed as parameters. When off, every local function becomes a lambda."),
        New RewriterInfo(IndexInitializerExpansion, "Index initializers of a type without Add",
                         "An initializer like { [key] = value } on a type that has no Add method is written as statements that set each item."),
        New RewriterInfo(ConstructorInitializerInlining, "Variables of a constructor initializer",
                         "A variable that a pattern declares inside a call of this(...) or base(...) is written where it is used, because VB wants the call to be the first statement."),
        New RewriterInfo(RefConditionalExpansion, "Ref conditional expressions",
                         "A ref conditional (cond ? ref a : ref b) is written as an If statement, or as a conditional of handles."),
        New RewriterInfo(UsingAliasQualification, "Using aliases written in full",
                         "A using alias inside a namespace is written with the full name of its type, because VB writes it above the namespace where the names of the namespace are not seen."),
        New RewriterInfo(UncheckedWrapping, "Unchecked arithmetic",
                         "VB can only turn the overflow check off for the whole project. Arithmetic, casts and compound assignments inside unchecked(...) are written so that they wrap around as they do in C#."),
        New RewriterInfo(ControlCharsAsChrW, "Control characters as ChrW (projects)",
                         "A character like '
' is written as ChrW(10) instead of ControlChars.Lf, because the Visual Basic runtime that is embedded in a netstandard project has no ControlChars."),
        New RewriterInfo(ExpressionTreeLambdas, "Lambdas of expression trees on one line",
                         "A lambda that becomes an Expression(Of T) is written on one line (VB does not allow a statement lambda there), a new() in its body is written out."),
        New RewriterInfo(InheritedDefaults, "Defaults and constraints of overrides",
                         "An override gets the default values of the parameters of the method that it overrides, and no class or structure constraint that the overridden method does not have."),
        New RewriterInfo(NestedTypeNameClash, "Members and types of the same name",
                         "A member that has the name of a nested type is renamed, and a static class stays a Class (not a Module) when its nested type would hide another type of the namespace."),
        New RewriterInfo(LocalFunctionPlacement, "Local functions placed before their first use",
                         "A local function that is written below the code that uses it is written before its first use, after the variables that it captures."),
        New RewriterInfo(ByRefParameterCopy, "ByRef parameters used in lambdas",
                         "A VB lambda can't use a ByRef parameter of its method. The parameter is copied to a variable of the same name at the start of the method and stored back when the method ends."),
        New RewriterInfo(RefHandleParameters, "Ref parameters that a method hands out",
                         "A method that returns a ref to one of its own ref parameters takes that parameter as a RefCompat(Of T) handle, and the callers pass a handle of the variable (a VB lambda can't use a ByRef parameter)."),
        New RewriterInfo(VolatileAccess, "Volatile fields",
                         "VB has no volatile modifier. A read of a volatile field is written as Volatile.Read of it and an assignment as Volatile.Write (an enumeration or structure goes through methods that put a barrier around the access)."),
        New RewriterInfo(RefStructAsStructure, "ref and unsafe structures without a remark",
                         "A ref struct or unsafe struct is written as a plain Structure (pointers and spans are written by other rewriters). When off, a TODO remark is left above it."),
        New RewriterInfo(UnassignedLocalInitialization, "Locals that a call assigns",
                         "A local of a reference type or a structure whose first use is as an argument of a call (an out argument in C#) is declared with Nothing, so VB does not warn that it is used before it has a value."),
        New RewriterInfo(LoopVariableCopy, "Loop variables that a lambda uses",
                         "A lambda that uses the variable of a for loop that VB writes as For uses a copy of it that is made in each iteration, as VB warns that the variable is shared by the iterations."),
        New RewriterInfo(InfiniteLoopAsDo, "while (true) as Do ... Loop",
                         "A while (true) loop without a break is written as Do ... Loop, which VB knows never ends, so a function that has no return after it is not warned about."),
        New RewriterInfo(SourceGenerators, "Run source generators (projects)",
                         "The source generators of a project are run and what they write is converted to VB."),
        New RewriterInfo(ReferencedProjectSources, "Sources of referenced projects (projects)",
                         "The C# sources of the projects that a project refers to are used for the types that the project reads from them.")
    }

    Private ReadOnly _disabled As New HashSet(Of String)(StringComparer.Ordinal)

    Public Sub New()
    End Sub

    ''' <param name="disabledKeys">The keys of the rewriters that are off.</param>
    Public Sub New(disabledKeys As IEnumerable(Of String))
        If disabledKeys IsNot Nothing Then
            For Each key As String In disabledKeys
                If Not String.IsNullOrWhiteSpace(key) Then
                    _disabled.Add(key.Trim())
                End If
            Next
        End If
    End Sub

    ''' <summary>The options from the text that <see cref="ToSetting"/> writes: the keys of the rewriters that are off, separated by semicolons.</summary>
    Public Shared Function FromSetting(text As String) As RewriterOptions
        Return New RewriterOptions(If(text, "").Split({";"c}, StringSplitOptions.RemoveEmptyEntries))
    End Function

    Public Function ToSetting() As String
        Return String.Join(";", _disabled.OrderBy(Function(k As String) k, StringComparer.Ordinal))
    End Function

    Public Function IsEnabled(key As String) As Boolean
        Return Not _disabled.Contains(key)
    End Function

    Public ReadOnly Property DisabledKeys As IEnumerable(Of String)
        Get
            Return _disabled
        End Get
    End Property

    ''' <summary>A copy with a rewriter switched off or on.</summary>
    Public Function With_(key As String, enabled As Boolean) As RewriterOptions
        Dim keys As New HashSet(Of String)(_disabled, StringComparer.Ordinal)
        If enabled Then
            keys.Remove(key)
        Else
            keys.Add(key)
        End If
        Return New RewriterOptions(keys)
    End Function

End Class
