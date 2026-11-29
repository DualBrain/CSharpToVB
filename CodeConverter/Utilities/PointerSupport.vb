' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax

''' <summary>
''' Visual Basic has no pointers. The common use of them in an unsafe method, a pointer into a locked buffer (the pixels of a
''' bitmap, say) that is read and written by index and moved along, is written with an IntPtr and the Marshal methods, which
''' do the same to the same memory. Anything else about pointers is left to be flagged.
''' </summary>
Friend Module PointerSupport

    ''' <summary>How an element of a pointer's type is read and written with the Marshal class.</summary>
    Friend NotInheritable Class PointerElement
        Friend ReadOnly ReadMethod As String
        Friend ReadOnly WriteMethod As String
        Friend ReadOnly ConvertFunction As String
        Friend ReadOnly Size As Integer

        Friend Sub New(readMethod As String, writeMethod As String, convertFunction As String, size As Integer)
            Me.ReadMethod = readMethod
            Me.WriteMethod = writeMethod
            Me.ConvertFunction = convertFunction
            Me.Size = size
        End Sub
    End Class

    Private ReadOnly s_convertible As New System.Runtime.CompilerServices.ConditionalWeakTable(Of SyntaxNode, Object)

    ''' <summary>Whether the pointers of the method a node is in are written with IntPtr (cached for the method).</summary>
    Friend Function ConvertsPointers(model As SemanticModel, node As SyntaxNode) As Boolean
        Dim method As CSS.MethodDeclarationSyntax = node.AncestorsAndSelf().OfType(Of CSS.MethodDeclarationSyntax).FirstOrDefault
        If method Is Nothing Then
            Return False
        End If
        Dim cached As Object = Nothing
        SyncLock s_convertible
            If s_convertible.TryGetValue(method, cached) Then
                Return CBool(cached)
            End If
            Dim result As Boolean = UnsafeMethodIsConvertible(model, method)
            s_convertible.Add(method, result)
            Return result
        End SyncLock
    End Function

    Private Const MarshalName As String = "System.Runtime.InteropServices.Marshal"

    ''' <summary>The Marshal methods for what the pointer points at, Nothing when the type is not one of those that are supported.</summary>
    Friend Function ElementFor(pointedAt As ITypeSymbol) As PointerElement
        If pointedAt Is Nothing Then
            Return Nothing
        End If
        Select Case pointedAt.SpecialType
            Case SpecialType.System_Byte
                Return New PointerElement("ReadByte", "WriteByte", "CByte", 1)
            Case SpecialType.System_Int16
                Return New PointerElement("ReadInt16", "WriteInt16", "CShort", 2)
            Case SpecialType.System_Int32
                Return New PointerElement("ReadInt32", "WriteInt32", "CInt", 4)
            Case SpecialType.System_Int64
                Return New PointerElement("ReadInt64", "WriteInt64", "CLng", 8)
            Case Else
                Return Nothing
        End Select
    End Function

    ''' <summary>The element a pointer-typed expression points at, Nothing when it is not a pointer or not a supported one.</summary>
    Friend Function ElementOfPointer(model As SemanticModel, expression As CSS.ExpressionSyntax) As PointerElement
        If expression.SyntaxTree IsNot model.SyntaxTree Then
            Return Nothing
        End If
        Dim pointer As IPointerTypeSymbol = TryCast(model.GetTypeInfo(expression).Type, IPointerTypeSymbol)
        Return If(pointer Is Nothing, Nothing, ElementFor(pointer.PointedAtType))
    End Function

    ''' <summary>The byte offset of element [index] of a pointer.</summary>
    Friend Function OffsetText(index As String, element As PointerElement) As String
        Return If(element.Size = 1, index, $"({index}) * {element.Size}")
    End Function

    Friend Function ReadText(pointer As String, index As String, element As PointerElement) As String
        Return $"{MarshalName}.{element.ReadMethod}({pointer}, {OffsetText(index, element)})"
    End Function

    Friend Function WriteText(pointer As String, index As String, element As PointerElement, value As String) As String
        Return $"{MarshalName}.{element.WriteMethod}({pointer}, {OffsetText(index, element)}, {element.ConvertFunction}({value}))"
    End Function

    ''' <summary>pointer + count elements, as an IntPtr.</summary>
    Friend Function MovedText(pointer As String, count As String, element As PointerElement, subtract As Boolean) As String
        Dim bytes As String = If(element.Size = 1, count, $"({count}) * {element.Size}")
        Return $"IntPtr.Add({pointer}, {If(subtract, "-", "")}CInt({bytes}))"
    End Function

    Private Function IsStatementLevel(node As CSS.ExpressionSyntax) As Boolean
        Return TypeOf node.Parent Is CSS.ExpressionStatementSyntax
    End Function

    Private Function IsPointerCast(node As SyntaxNode) As Boolean
        Dim cast As CSS.CastExpressionSyntax = TryCast(node, CSS.CastExpressionSyntax)
        Return cast IsNot Nothing AndAlso TypeOf cast.Type Is CSS.PointerTypeSyntax
    End Function

    ''' <summary>
    ''' Whether every use of a pointer in the method is one of those that can be written with an IntPtr: a local
    ''' <c>byte* p = (byte*)ptr;</c>, <c>p[i]</c> and <c>*p</c> read or assigned, <c>p++</c>, <c>p += n</c> and <c>p -= n</c> as statements.
    ''' </summary>
    Friend Function UnsafeMethodIsConvertible(model As SemanticModel, method As CSS.MethodDeclarationSyntax) As Boolean
        If method.Body Is Nothing OrElse method.SyntaxTree IsNot model.SyntaxTree Then
            Return False
        End If
        If method.ParameterList.Parameters.Any(Function(p As CSS.ParameterSyntax) p.Type IsNot Nothing AndAlso p.Type.DescendantNodesAndSelf().OfType(Of CSS.PointerTypeSyntax).Any) OrElse
           method.ReturnType.DescendantNodesAndSelf().OfType(Of CSS.PointerTypeSyntax).Any Then
            Return False
        End If
        Dim pointerUses As Integer = 0
        For Each node As SyntaxNode In method.Body.DescendantNodes()
            If TypeOf node Is CSS.FixedStatementSyntax OrElse TypeOf node Is CSS.StackAllocArrayCreationExpressionSyntax OrElse
               TypeOf node Is CSS.ImplicitStackAllocArrayCreationExpressionSyntax OrElse
               node.IsKind(CS.SyntaxKind.PointerMemberAccessExpression) OrElse node.IsKind(CS.SyntaxKind.AddressOfExpression) OrElse
               node.IsKind(CS.SyntaxKind.SizeOfExpression) OrElse TypeOf node Is CSS.FunctionPointerTypeSyntax Then
                Return False
            End If
            Dim pointerType As CSS.PointerTypeSyntax = TryCast(node, CSS.PointerTypeSyntax)
            If pointerType IsNot Nothing Then
                pointerUses += 1
                Dim declaration As CSS.VariableDeclarationSyntax = TryCast(pointerType.Parent, CSS.VariableDeclarationSyntax)
                If Not (TypeOf pointerType.Parent Is CSS.CastExpressionSyntax OrElse (declaration IsNot Nothing AndAlso TypeOf declaration.Parent Is CSS.LocalDeclarationStatementSyntax)) Then
                    Return False
                End If
                If ElementFor(model.GetTypeInfo(pointerType.ElementType).Type) Is Nothing Then
                    Return False
                End If
                Continue For
            End If
            Dim expression As CSS.ExpressionSyntax = TryCast(node, CSS.ExpressionSyntax)
            If expression Is Nothing OrElse TypeOf expression Is CSS.TypeSyntax Then
                Continue For
            End If
            If Not (TypeOf model.GetTypeInfo(expression).Type Is IPointerTypeSymbol) Then
                Continue For
            End If
            If TypeOf expression Is CSS.AssignmentExpressionSyntax OrElse
               expression.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
                ' p += n has the type of p, it is the operands that are checked
                Continue For
            End If
            pointerUses += 1
            If Not PointerUseIsSupported(model, expression) Then
                Return False
            End If
        Next
        Return pointerUses > 0
    End Function

    Private Function PointerUseIsSupported(model As SemanticModel, expression As CSS.ExpressionSyntax) As Boolean
        If ElementOfPointer(model, expression) Is Nothing Then
            Return False
        End If
        If IsPointerCast(expression) Then
            Dim operandType As ITypeSymbol = model.GetTypeInfo(DirectCast(expression, CSS.CastExpressionSyntax).Expression).Type
            If Not (operandType IsNot Nothing AndAlso (operandType.SpecialType = SpecialType.System_IntPtr OrElse TypeOf operandType Is IPointerTypeSymbol)) Then
                Return False
            End If
        End If
        Dim parent As SyntaxNode = expression.Parent
        If TypeOf parent Is CSS.ElementAccessExpressionSyntax Then
            Dim access As CSS.ElementAccessExpressionSyntax = DirectCast(parent, CSS.ElementAccessExpressionSyntax)
            Return access.Expression Is expression AndAlso access.ArgumentList.Arguments.Count = 1 AndAlso ElementAccessUseIsSupported(model, access)
        End If
        If parent.IsKind(CS.SyntaxKind.PointerIndirectionExpression) Then
            Return IndirectionUseIsSupported(DirectCast(parent, CSS.PrefixUnaryExpressionSyntax))
        End If
        If parent.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
            Return IsStatementLevel(DirectCast(parent, CSS.ExpressionSyntax))
        End If
        Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(parent, CSS.AssignmentExpressionSyntax)
        If assignment IsNot Nothing Then
            If assignment.Left Is expression Then
                Return IsStatementLevel(assignment) AndAlso assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression, CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression)
            End If
            Return assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression) AndAlso IsStatementLevel(assignment) AndAlso
                   (TypeOf expression Is CSS.IdentifierNameSyntax OrElse IsPointerCast(expression)) AndAlso TypeOf model.GetTypeInfo(assignment.Left).Type Is IPointerTypeSymbol
        End If
        Dim equals As CSS.EqualsValueClauseSyntax = TryCast(parent, CSS.EqualsValueClauseSyntax)
        If equals IsNot Nothing Then
            Return TypeOf equals.Parent Is CSS.VariableDeclaratorSyntax AndAlso TypeOf equals.Parent.Parent Is CSS.VariableDeclarationSyntax AndAlso
                   TypeOf equals.Parent.Parent.Parent Is CSS.LocalDeclarationStatementSyntax AndAlso (TypeOf expression Is CSS.IdentifierNameSyntax OrElse IsPointerCast(expression))
        End If
        Return False
    End Function

    ''' <summary>p[i] read as a value, or assigned (= += -=) as a statement, but not changed by ++ or --.</summary>
    Private Function ElementAccessUseIsSupported(model As SemanticModel, access As CSS.ElementAccessExpressionSyntax) As Boolean
        Dim parent As SyntaxNode = access.Parent
        If parent.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
            Return False
        End If
        Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(parent, CSS.AssignmentExpressionSyntax)
        If assignment IsNot Nothing AndAlso assignment.Left Is access Then
            Return IsStatementLevel(assignment) AndAlso assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression, CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression)
        End If
        Return True
    End Function

    ''' <summary>*p read as a value, or assigned as a statement.</summary>
    Private Function IndirectionUseIsSupported(indirection As CSS.PrefixUnaryExpressionSyntax) As Boolean
        Dim parent As SyntaxNode = indirection.Parent
        If parent.IsKind(CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression, CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression) Then
            Return False
        End If
        Dim assignment As CSS.AssignmentExpressionSyntax = TryCast(parent, CSS.AssignmentExpressionSyntax)
        If assignment IsNot Nothing AndAlso assignment.Left Is indirection Then
            Return IsStatementLevel(assignment) AndAlso assignment.IsKind(CS.SyntaxKind.SimpleAssignmentExpression, CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression)
        End If
        Return True
    End Function

End Module
