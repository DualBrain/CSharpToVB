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
    Public Const PropertyDebuggerAttributes As String = "PropertyDebuggerAttributes"
    Public Const InlineAssignLambda As String = "InlineAssignLambda"
    Public Const RefElementCall As String = "RefElementCall"
    Public Const ThrowInSwitchArm As String = "ThrowInSwitchArm"
    Public Const ExpressionTreeStringEquality As String = "ExpressionTreeStringEquality"
    Public Const ContinueRunsIncrement As String = "ContinueRunsIncrement"
    Public Const ElementIdentity As String = "ElementIdentity"
    Public Const ObjectToUserConversion As String = "ObjectToUserConversion"
    Public Const RenamedMemberNameAttribute As String = "RenamedMemberNameAttribute"
    Public Const SpanFrameworkCalls As String = "SpanFrameworkCalls"
    Public Const ObjectNullAmongStructureOverloads As String = "ObjectNullAmongStructureOverloads"
    Public Const CharCastWrapping As String = "CharCastWrapping"
    Public Const StringNullVersusEmpty As String = "StringNullVersusEmpty"
    Public Const NullThroughUserConversion As String = "NullThroughUserConversion"
    Public Const RefElementCallInStructure As String = "RefElementCallInStructure"
    Public Const LooseFilesTogether As String = "LooseFilesTogether"
    Public Const EventNullCheck As String = "EventNullCheck"
    Public Const ChainedPropertyAssignment As String = "ChainedPropertyAssignment"
    Public Const FieldNamedLikeInheritedMember As String = "FieldNamedLikeInheritedMember"
    Public Const LooseFilesProject As String = "LooseFilesProject"
    Public Const SharedProjectItems As String = "SharedProjectItems"
    Public Const BaseHashCodeInStructure As String = "BaseHashCodeInStructure"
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
        New RewriterInfo(PropertyDebuggerAttributes, "Debugger attributes of a property",
                         "DebuggerHidden, DebuggerStepThrough and DebuggerNonUserCode on a property are written on its Get and Set, where VB applies them."),
        New RewriterInfo(InlineAssignLambda, "Lambdas that are an assignment",
                         "A lambda whose body is an assignment used as a value is written as a function that assigns and returns it, instead of a call to the obsolete inline assignment method."),
        New RewriterInfo(RefElementCall, "Methods called on a structure that a ref indexer gives",
                         "A method that changes a structure and is called on an element that an indexer returns as a ref is called through a handle that reads the element, calls the method on it and stores it, as VB would change a copy."),
        New RewriterInfo(ObjectToUserConversion, "Object to a structure with a conversion operator",
                         "An Object that C# converts to a structure with the implicit operator of the structure is passed to the operator, as VB would cast it."),
        New RewriterInfo(ElementIdentity, "Unsafe.AreSame of elements (projects)",
                         "Unsafe.AreSame of two elements of arrays or spans compares the arrays and the indices, as VB would compare copies of the values."),
        New RewriterInfo(ContinueRunsIncrement, "continue in a for loop written as While",
                         "A continue in a for loop that is written as While runs the increment of the loop first, as C# does, since the increment is the last statement of the While."),
        New RewriterInfo(ExpressionTreeStringEquality, "String comparison in an expression tree",
                         "== and != of two strings inside a lambda that is an expression tree are written as calls of the operator methods of String, as C# has them in the tree."),
        New RewriterInfo(ThrowInSwitchArm, "Throw in a conditional of a switch expression arm",
                         "An arm of a switch expression that is a conditional with a throw (c ? x : throw ...) throws only when that arm is chosen, so the check is written inside the arm."),
        New RewriterInfo(RenamedMemberNameAttribute, "Attribute name of a member renamed for a nested type",
                         "A method or property that is renamed because it only differs by case from a nested type, and has an attribute with a settable name (like AVM2ExportTrait), gets name := the original name, as the name is read by reflection."),
        New RewriterInfo(SpanFrameworkCalls, "Framework methods that fill a span (projects)",
                         "random.NextBytes(span) is written as a call of the module of the span stand-ins, as VB would pass a copy of the span to the method that takes an array."),
        New RewriterInfo(ObjectNullAmongStructureOverloads, "null for an Object among overloads that take a structure",
                         "null that is given to an Object parameter, where another overload takes a structure (Equals(object) and Equals(QName)), is written as CType(Nothing, Object), as VB would pick the structure."),
        New RewriterInfo(CharCastWrapping, "Number to Char casts that wrap around",
                         "(char) of an int, uint or long that is not a constant keeps the lower 16 bits as C# does, ChrW throws for a number below 0 or above 65535."),
        New RewriterInfo(StringNullVersusEmpty, "String comparison of null and empty (projects)",
                         "== and != of two strings that are not a constant with text are written as String.Equals, as VB takes Nothing and an empty string as equal in = and <>."),
        New RewriterInfo(NullThroughUserConversion, "null converted by an implicit operator",
                         "null that C# converts to a structure with an implicit operator from a reference type (x.Equals(null) with an operator from string) is written as a call of the operator, VB would use the default value of the structure."),
        New RewriterInfo(RefElementCallInStructure, "Method that changes a ref indexer element, in a structure",
                         "In a structure, where a lambda can't use the instance, a statement that calls a method that changes a structure of a ref indexer works on a copy of the element that is stored again. Needs the ref element call and ref handle rewriters."),
        New RewriterInfo(LooseFilesTogether, "C# files without a project, compiled together",
                         "The C# files of a folder that no project lists are known to each other when they are converted (as csc compiles the files it is given), so an event, a base class or a type in another file is found."),
        New RewriterInfo(EventNullCheck, "Event compared with null",
                         "A field-like event that is compared with null (if (Changed != null)) is written as the field VB makes for it (ChangedEvent), as VB can't test an event."),
        New RewriterInfo(ChainedPropertyAssignment, "Chained assignment of members",
                         "a.X = b.X = value as a statement is written as two statements (b.X = value, then a.X = b.X) and not with the obsolete __InlineAssignHelper."),
        New RewriterInfo(FieldNamedLikeInheritedMember, "Field named like an inherited member",
                         "A field that only differs by case from a member of its base class (layout and Layout) is declared Shadows, as VB ignores case and warns that it hides the member."),
        New RewriterInfo(LooseFilesProject, "Infer a .vbproj from a csc build script",
                         "A script that gives the C# files to csc gets a Visual Basic project file next to it that compiles the converted files, and the script is written for vbc."),
        New RewriterInfo(SharedProjectItems, "Shared project items name the Visual Basic files",
                         "The .projitems file of a shared project lists the C# files that the projects importing it compile; the items of the files that were converted name the .vb files."),
        New RewriterInfo(BaseHashCodeInStructure, "base.GetHashCode() in a structure",
                         "MyBase is not valid in a Visual Basic structure; base.GetHashCode() in a structure is written as the hashes of the instance fields combined with Xor."),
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
