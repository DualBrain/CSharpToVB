Imports Helpers
Imports Xunit

Namespace Tests.CSharpToVB

    ''' <summary>
    ''' Trivia that used to stop a file: the #warning directive and documentation comments with XML that has no Visual Basic form.
    ''' </summary>
    <TestClass()> Public Class WarningDirectiveTests
        Inherits ConverterTestBase

        <Fact>
        Public Shared Sub CSharpToVbWarningDirectiveBeforeExternAlias()
            TestConversionCSharpToVisualBasic("#warning Warning message
extern alias Foo;
using System;
class C { }",
"' TODO: Check VB does not support Warning Directive trivia, Original Directive #warning Warning message
' TODO: Visual Basic does not support Extern Alias.
' Original statement:
' extern alias Foo;
Option Explicit Off
Option Infer On
Option Strict Off

Class C
End Class")
        End Sub

        <Fact>
        Public Shared Sub CSharpToVbDocumentationCommentWithAXmlComment()
            TestConversionCSharpToVisualBasic("/// <summary>
/// Whatever
/// </summary>
/// <!-- c -->
/// <![CDATA[c]]> //
/// <code></code>
class C { }",
"''' <summary>
''' Whatever
''' </summary>
''' 
''' <![CDATA[c]]>  //
''' <code></code>
Class C
End Class")
        End Sub

    End Class
End Namespace
