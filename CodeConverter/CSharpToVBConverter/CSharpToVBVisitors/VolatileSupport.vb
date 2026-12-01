' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VB = Microsoft.CodeAnalysis.VisualBasic
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public Class CSharpConverter

        Partial Friend Class NodesVisitor

            ''' <summary>
            ''' VB has no volatile modifier. A read of a volatile field is Volatile.Read of it and an assignment to it is Volatile.Write, the types
            ''' that Volatile has no method for (an enumeration, a structure) go through a pair of methods of the type that put a barrier around the access.
            ''' </summary>
            Private Function GetVolatileField(node As CSS.ExpressionSyntax) As IFieldSymbol
                If Not Me.IsRewriterOn(RewriterOptions.VolatileAccess) OrElse node.SyntaxTree IsNot _semanticModel.SyntaxTree Then
                    Return Nothing
                End If
                Dim field As IFieldSymbol = TryCast(_semanticModel.GetSymbolInfo(node).Symbol, IFieldSymbol)
                If field Is Nothing OrElse Not field.IsVolatile OrElse field.IsConst Then
                    Return Nothing
                End If
                Return field
            End Function

            Private Shared Function VolatileHasMethodFor(type As ITypeSymbol) As Boolean
                If type.IsReferenceType AndAlso type.TypeKind <> TypeKind.TypeParameter Then
                    Return True
                End If
                Select Case type.SpecialType
                    Case SpecialType.System_Boolean, SpecialType.System_Byte, SpecialType.System_SByte, SpecialType.System_Int16, SpecialType.System_UInt16,
                         SpecialType.System_Int32, SpecialType.System_UInt32, SpecialType.System_Int64, SpecialType.System_UInt64, SpecialType.System_IntPtr,
                         SpecialType.System_UIntPtr, SpecialType.System_Single, SpecialType.System_Double
                        Return True
                End Select
                Return False
            End Function

            ''' <summary>True when the expression only reads the field: it is not assigned, passed by reference, incremented or named.</summary>
            Private Shared Function IsVolatileRead(node As CSS.ExpressionSyntax) As Boolean
                Dim parent As SyntaxNode = node.Parent
                Select Case True
                    Case TypeOf parent Is CSS.AssignmentExpressionSyntax
                        Return Not DirectCast(parent, CSS.AssignmentExpressionSyntax).Left Is node
                    Case TypeOf parent Is CSS.ArgumentSyntax
                        Return Not DirectCast(parent, CSS.ArgumentSyntax).RefKindKeyword.IsKind(CS.SyntaxKind.RefKeyword, CS.SyntaxKind.OutKeyword)
                    Case TypeOf parent Is CSS.PrefixUnaryExpressionSyntax
                        Return Not parent.IsKind(CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression, CS.SyntaxKind.AddressOfExpression)
                    Case TypeOf parent Is CSS.PostfixUnaryExpressionSyntax
                        Return Not parent.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression)
                    Case TypeOf parent Is CSS.MemberAccessExpressionSyntax
                        Return DirectCast(parent, CSS.MemberAccessExpressionSyntax).Expression Is node
                    Case TypeOf parent Is CSS.RefExpressionSyntax, TypeOf parent Is CSS.NameColonSyntax, TypeOf parent Is CSS.NameEqualsSyntax
                        Return False
                End Select
                Return Not node.Ancestors().OfType(Of CSS.InvocationExpressionSyntax)().Take(3).Any(Function(i As CSS.InvocationExpressionSyntax) TypeOf i.Expression Is CSS.IdentifierNameSyntax AndAlso DirectCast(i.Expression, CSS.IdentifierNameSyntax).Identifier.ValueText = "nameof")
            End Function

            ''' <summary>The converted read of a field, as Volatile.Read of it when the field is volatile.</summary>
            Friend Function WrapVolatileRead(node As CSS.ExpressionSyntax, converted As VB.VisualBasicSyntaxNode) As VB.VisualBasicSyntaxNode
                Dim vbExpression As VBS.ExpressionSyntax = TryCast(converted, VBS.ExpressionSyntax)
                If vbExpression Is Nothing OrElse Not IsVolatileRead(node) Then
                    Return converted
                End If
                Dim field As IFieldSymbol = Me.GetVolatileField(node)
                If field Is Nothing Then
                    Return converted
                End If
                Dim text As String = vbExpression.WithoutTrivia.ToString
                If VolatileHasMethodFor(field.Type) Then
                    Return Factory.ParseExpression($"System.Threading.Volatile.Read({text})").WithTriviaFrom(vbExpression)
                End If
                If field.Type.TypeKind = TypeKind.TypeParameter AndAlso Not field.Type.IsReferenceType Then
                    Return converted
                End If
                Return Factory.ParseExpression($"VolatileRead{Me.EnsureVolatileHelpers(node)}({text})").WithTriviaFrom(vbExpression)
            End Function

            ''' <summary>The statement for an assignment to a volatile field, Nothing when it is not one.</summary>
            Friend Function TryConvertVolatileWrite(node As CSS.AssignmentExpressionSyntax) As VBS.StatementSyntax
                If Not node.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) Then
                    Return Nothing
                End If
                Dim field As IFieldSymbol = Me.GetVolatileField(node.Left)
                If field Is Nothing OrElse (field.Type.TypeKind = TypeKind.TypeParameter AndAlso Not field.Type.IsReferenceType) Then
                    Return Nothing
                End If
                Dim left As String = node.Left.Accept(Me).WithoutTrivia.ToString
                Dim right As String = node.Right.Accept(Me).WithoutTrivia.ToString
                If VolatileHasMethodFor(field.Type) Then
                    Return Factory.ParseExecutableStatement($"System.Threading.Volatile.Write({left}, {right})")
                End If
                Return Factory.ParseExecutableStatement($"VolatileWrite{Me.EnsureVolatileHelpers(node.Left)}({left}, {right})")
            End Function

            ''' <summary>True when a type has a ref field or a fixed-size buffer, which the structure that is written for it does not keep.</summary>
            Friend Shared Function HasRefOrFixedFields(node As CSS.TypeDeclarationSyntax) As Boolean
                Return node.Members.OfType(Of CSS.FieldDeclarationSyntax)().Any(Function(f As CSS.FieldDeclarationSyntax) TypeOf f.Declaration.Type Is CSS.RefTypeSyntax OrElse f.Modifiers.Any(CS.SyntaxKind.FixedKeyword))
            End Function

            Private ReadOnly _volatileHelpersWritten As New HashSet(Of ISymbol)(SymbolEqualityComparer.Default)

            ''' <summary>Writes the methods that read and write a field with a barrier into the type, once. Returns what follows their names.</summary>
            Private Function EnsureVolatileHelpers(node As CSS.ExpressionSyntax) As String
                Dim typeNode As CSS.TypeDeclarationSyntax = node.GetAncestor(Of CSS.TypeDeclarationSyntax)()
                Dim typeSymbol As INamedTypeSymbol = If(typeNode Is Nothing, Nothing, TryCast(_semanticModel.GetDeclaredSymbol(typeNode), INamedTypeSymbol))
                ' the parts of a partial type are converted one file at a time, each part gets methods of its own name
                Dim suffix As String = ""
                If typeSymbol IsNot Nothing AndAlso typeSymbol.DeclaringSyntaxReferences.Length > 1 Then
                    Dim place As Integer = typeSymbol.DeclaringSyntaxReferences.ToList().FindIndex(Function(r As SyntaxReference) r.SyntaxTree Is node.SyntaxTree OrElse (r.SyntaxTree.FilePath.Length > 0 AndAlso String.Equals(r.SyntaxTree.FilePath, node.SyntaxTree.FilePath, StringComparison.OrdinalIgnoreCase)))
                    suffix = "_" & Math.Max(0, place).ToString(Globalization.CultureInfo.InvariantCulture)
                End If
                If typeNode IsNot Nothing AndAlso typeSymbol IsNot Nothing AndAlso _volatileHelpersWritten.Add(typeSymbol) Then
                    Dim sharedKeyword As String = If(Me.IsModule, "", "Shared ")
                    Dim code As String =
                        $"Private {sharedKeyword}Function VolatileRead{suffix}(Of TVolatile)(ByRef location As TVolatile) As TVolatile" & vbCrLf &
                        "    Dim value As TVolatile = location" & vbCrLf &
                        "    System.Threading.Thread.MemoryBarrier()" & vbCrLf &
                        "    Return value" & vbCrLf &
                        "End Function" & vbCrLf & vbCrLf &
                        $"Private {sharedKeyword}Sub VolatileWrite{suffix}(Of TVolatile)(ByRef location As TVolatile, value As TVolatile)" & vbCrLf &
                        "    System.Threading.Thread.MemoryBarrier()" & vbCrLf &
                        "    location = value" & vbCrLf &
                        "End Sub" & vbCrLf
                    Dim parsed As VBS.CompilationUnitSyntax = VB.SyntaxFactory.ParseCompilationUnit("Class X" & vbCrLf & code & "End Class")
                    For Each member As VBS.StatementSyntax In parsed.Members.OfType(Of VBS.ClassBlockSyntax).First().Members.OfType(Of VBS.StatementSyntax)()
                        typeNode.AddMarker(member.WithTrailingTrivia(VbEolTrivia), StatementHandlingOption.AddMethod, True)
                    Next
                End If
                Return suffix
            End Function

        End Class

    End Class

End Namespace
