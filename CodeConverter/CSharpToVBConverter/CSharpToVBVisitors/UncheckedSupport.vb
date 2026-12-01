' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Numerics
Imports Microsoft.CodeAnalysis
Imports CS = Microsoft.CodeAnalysis.CSharp
Imports CSS = Microsoft.CodeAnalysis.CSharp.Syntax
Imports Factory = Microsoft.CodeAnalysis.VisualBasic.SyntaxFactory
Imports VBS = Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace CSharpToVBConverter.CSharpToVBVisitors

    Partial Public Class CSharpConverter

        Partial Friend Class NodesVisitor

            ''' <summary>
            ''' VB checks for overflow, so inside unchecked() math that wraps around has to be written out.
            ''' </summary>
            ''' <param name="wrapUnsigned">
            ''' The math is on an unsigned integer, where going below zero is a common thing (x - 'A', (uint)negative) and is an
            ''' <see cref="OverflowException"/> in VB, so it is written out even when WrapOverflow is off.
            ''' </param>
            Friend Function IsInUncheckedContext(node As SyntaxNode, Optional explicitOnly As Boolean = False, Optional wrapUnsigned As Boolean = False) As Boolean
                If Not Me.IsRewriterOn(RewriterOptions.UncheckedWrapping) Then
                    Return False
                End If
                For Each ancestor As SyntaxNode In node.Ancestors
                    Dim checkedExpression As CSS.CheckedExpressionSyntax = TryCast(ancestor, CSS.CheckedExpressionSyntax)
                    If checkedExpression IsNot Nothing Then
                        Return checkedExpression.Keyword.IsKind(CS.SyntaxKind.UncheckedKeyword)
                    End If
                    Dim checkedStatement As CSS.CheckedStatementSyntax = TryCast(ancestor, CSS.CheckedStatementSyntax)
                    If checkedStatement IsNot Nothing Then
                        Return checkedStatement.Keyword.IsKind(CS.SyntaxKind.UncheckedKeyword)
                    End If
                    If TypeOf ancestor Is CSS.MemberDeclarationSyntax Then
                        Exit For
                    End If
                Next
                ' without checked or unchecked C# wraps around, unless the converter was asked to leave the math alone
                Return Not explicitOnly AndAlso (wrapUnsigned OrElse (_defaultVbOptions IsNot Nothing AndAlso _defaultVbOptions.WrapOverflow))
            End Function

            ''' <summary>
            ''' uint, or a Nullable one: the 32 bit math that wraps below zero. The 64 bit math is written with BigInteger, which is left to WrapOverflow.
            ''' </summary>
            Private Shared Function IsUnsigned32(type As ITypeSymbol) As Boolean
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Return GetShapeAndNullability(type, shape, nullable) AndAlso Not shape.Signed AndAlso shape.Bits = 32
            End Function

            ''' <summary>
            ''' Whether the arithmetic of an unsigned node can only wrap below zero or above the top by a lot: adding a small constant does not realistically.
            ''' </summary>
            Private Function IsSmallConstantAddition(kind As CS.SyntaxKind, left As CSS.ExpressionSyntax, right As CSS.ExpressionSyntax) As Boolean
                If kind <> CS.SyntaxKind.AddExpression AndAlso kind <> CS.SyntaxKind.AddAssignmentExpression Then
                    Return False
                End If
                For Each operand As CSS.ExpressionSyntax In {left, right}
                    Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(operand)
                    If constant.HasValue AndAlso constant.Value IsNot Nothing AndAlso Not TypeOf constant.Value Is String Then
                        Try
                            Dim number As BigInteger = ToBigInteger(constant.Value)
                            If number >= 0 AndAlso number <= &HFFFF Then
                                Return True
                            End If
                        Catch ex As Exception When TypeOf ex Is InvalidCastException OrElse TypeOf ex Is OverflowException
                            ' not a number
                        End Try
                    End If
                Next
                Return False
            End Function

            ''' <summary>
            ''' x &amp; mask and x % constant of a value that fits the type the cast goes to, which a cast does not change.
            ''' </summary>
            Private Function CastValueFits(node As CSS.CastExpressionSyntax, target As ITypeSymbol) As Boolean
                Dim target1 As IntegerShape
                If Not GetIntegerShape(target, target1) OrElse target1.Bits > 32 Then
                    Return False
                End If
                Dim binary As CSS.BinaryExpressionSyntax = TryCast(StripParentheses(node.Expression), CSS.BinaryExpressionSyntax)
                If binary Is Nothing OrElse Not binary.IsKind(CS.SyntaxKind.BitwiseAndExpression, CS.SyntaxKind.ModuloExpression) Then
                    Return False
                End If
                Dim limit As BigInteger = BigInteger.Pow(2, target1.Bits) - 1
                For Each operand As CSS.ExpressionSyntax In If(binary.IsKind(CS.SyntaxKind.BitwiseAndExpression), {binary.Left, binary.Right}, {binary.Right})
                    Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(operand)
                    If constant.HasValue AndAlso constant.Value IsNot Nothing AndAlso Not TypeOf constant.Value Is String Then
                        Try
                            Dim number As BigInteger = ToBigInteger(constant.Value)
                            If number >= 0 AndAlso number <= limit Then
                                Return True
                            End If
                        Catch ex As Exception When TypeOf ex Is InvalidCastException OrElse TypeOf ex Is OverflowException
                            ' not a number
                        End Try
                    End If
                Next
                Return False
            End Function

            ''' <summary>
            ''' The type of a cast that C# truncates and VB checks: any unsigned integer.
            ''' </summary>
            Private Shared Function IsUnsignedInteger(type As ITypeSymbol) As Boolean
                Dim shape As IntegerShape
                Return GetIntegerShape(type, shape) AndAlso Not shape.Signed
            End Function

            ''' <summary>
            ''' The last node that was rewritten to wrap around, so unchecked() knows it needs no warning.
            ''' </summary>
            Friend _lastUncheckedWrapped As SyntaxNode

            Friend Shared Function StripParentheses(expression As CSS.ExpressionSyntax) As SyntaxNode
                Dim current As CSS.ExpressionSyntax = expression
                Do While TypeOf current Is CSS.ParenthesizedExpressionSyntax
                    current = DirectCast(current, CSS.ParenthesizedExpressionSyntax).Expression
                Loop
                Return current
            End Function

            Private Structure IntegerShape
                Friend Bits As Integer
                Friend Signed As Boolean
                Friend Keyword As String
            End Structure

            Private Shared Function GetIntegerShape(type As ITypeSymbol, ByRef shape As IntegerShape) As Boolean
                If type Is Nothing Then
                    Return False
                End If
                Select Case type.SpecialType
                    Case SpecialType.System_SByte
                        shape = New IntegerShape With {.Bits = 8, .Signed = True, .Keyword = "CSByte"}
                    Case SpecialType.System_Byte
                        shape = New IntegerShape With {.Bits = 8, .Signed = False, .Keyword = "CByte"}
                    Case SpecialType.System_Int16
                        shape = New IntegerShape With {.Bits = 16, .Signed = True, .Keyword = "CShort"}
                    Case SpecialType.System_UInt16
                        shape = New IntegerShape With {.Bits = 16, .Signed = False, .Keyword = "CUShort"}
                    Case SpecialType.System_Int32
                        shape = New IntegerShape With {.Bits = 32, .Signed = True, .Keyword = "CInt"}
                    Case SpecialType.System_UInt32
                        shape = New IntegerShape With {.Bits = 32, .Signed = False, .Keyword = "CUInt"}
                    Case SpecialType.System_Int64
                        shape = New IntegerShape With {.Bits = 64, .Signed = True, .Keyword = "CLng"}
                    Case SpecialType.System_UInt64
                        shape = New IntegerShape With {.Bits = 64, .Signed = False, .Keyword = "CULng"}
                    Case Else
                        Return False
                End Select
                Return True
            End Function

            ''' <summary>
            ''' The shape of an integer or of a Nullable one.
            ''' </summary>
            Private Shared Function GetShapeAndNullability(type As ITypeSymbol, ByRef shape As IntegerShape, ByRef nullable As Boolean) As Boolean
                nullable = False
                If type Is Nothing Then
                    Return False
                End If
                If type.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    nullable = True
                    Dim underlying As ITypeSymbol = DirectCast(type, INamedTypeSymbol).TypeArguments(0)
                    Return GetIntegerShape(underlying, shape) OrElse GetEnumShape(underlying, shape)
                End If
                Return GetIntegerShape(type, shape)
            End Function

            ''' <summary>
            ''' The shape of the underlying type of an enum.
            ''' </summary>
            Private Shared Function GetEnumShape(type As ITypeSymbol, ByRef shape As IntegerShape) As Boolean
                If type Is Nothing OrElse type.TypeKind <> TypeKind.Enum Then
                    Return False
                End If
                Return GetIntegerShape(DirectCast(type, INamedTypeSymbol).EnumUnderlyingType, shape)
            End Function

            ''' <summary>
            ''' The VB name of the enum when a type is a Nullable enum, else Nothing.
            ''' </summary>
            Private Shared Function NullableEnumName(type As ITypeSymbol) As String
                If type Is Nothing OrElse type.OriginalDefinition.SpecialType <> SpecialType.System_Nullable_T Then
                    Return Nothing
                End If
                Dim underlying As ITypeSymbol = DirectCast(type, INamedTypeSymbol).TypeArguments(0)
                Return If(underlying.TypeKind = TypeKind.Enum, underlying.ConvertToType.WithoutTrivia.ToString, Nothing)
            End Function

            Private Function IsNullableChar(operand As CSS.ExpressionSyntax) As Boolean
                Dim type As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                Return type IsNot Nothing AndAlso type.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T AndAlso DirectCast(type, INamedTypeSymbol).TypeArguments(0).SpecialType = SpecialType.System_Char
            End Function

            Private Function IsRepeatableIfNullable(operand As CSS.ExpressionSyntax) As Boolean
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Return Not Me.IsNullableValue(operand) OrElse IsRepeatableCSharp(operand)
            End Function

            Private Shared Function VbTypeName(shape As IntegerShape) As String
                Select Case shape.Bits
                    Case 8
                        Return If(shape.Signed, "SByte", "Byte")
                    Case 16
                        Return If(shape.Signed, "Short", "UShort")
                    Case 32
                        Return If(shape.Signed, "Integer", "UInteger")
                End Select
                Return If(shape.Signed, "Long", "ULong")
            End Function

            ''' <summary>
            ''' The math with Nullable operands: Nothing when one of them is, else the wrapped result. The operands are written more than once.
            ''' </summary>
            Private Shared Function WrapNullableArithmeticText(kind As CS.SyntaxKind, shape As IntegerShape, left As String, leftNullable As Boolean, right As String, rightNullable As Boolean, Optional enumName As String = Nothing, Optional leftChar As Boolean = False, Optional rightChar As Boolean = False) As String
                Dim leftValue As String = If(leftNullable, $"{Operand(left)}.Value", left)
                Dim rightValue As String = If(rightNullable, $"{Operand(right)}.Value", right)
                If leftChar Then
                    leftValue = $"AscW({leftValue})"
                End If
                If rightChar Then
                    rightValue = $"AscW({rightValue})"
                End If
                Dim conditions As New List(Of String)
                If leftNullable Then
                    conditions.Add($"{Operand(left)}.HasValue")
                End If
                If rightNullable Then
                    conditions.Add($"{Operand(right)}.HasValue")
                End If
                Dim value As String = WrapArithmeticText(kind, shape, leftValue, rightValue)
                If enumName IsNot Nothing Then
                    value = $"CType({value}, {enumName})"
                End If
                If conditions.Count = 0 Then
                    Return value
                End If
                Return $"If({String.Join(" AndAlso ", conditions)}, New {If(enumName, VbTypeName(shape))}?({value}), Nothing)"
            End Function

            ''' <summary>
            ''' ChrW of a code point, which wraps around inside unchecked code (ChrW(65536) throws).
            ''' </summary>
            Friend Function ChrWText(node As SyntaxNode, codePoint As String) As String
                Return If(IsInUncheckedContext(node), $"ChrW(({codePoint}) And &HFFFFI)", $"ChrW({codePoint})")
            End Function

            Private Shared Function MaskText(bits As Integer, unsigned As Boolean) As String
                Dim digits As String = New String("F"c, bits \ 4)
                Return $"&H{digits}{If(unsigned, "UL", "L")}"
            End Function

            Private Shared Function SignBitText(bits As Integer) As String
                Return $"&H8{New String("0"c, bits \ 4 - 1)}L"
            End Function

            ''' <summary>
            ''' True when the arithmetic of an unchecked node is something TryWrapUncheckedArithmetic or TryWrapUncheckedCast rewrites, or needs no rewriting.
            ''' </summary>
            Friend Function IsUncheckedHandled(node As SyntaxNode) As Boolean
                Dim shape As IntegerShape
                Select Case CS.CSharpExtensions.Kind(node)
                    Case CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression, CS.SyntaxKind.MultiplyExpression
                        Dim binary As CSS.BinaryExpressionSyntax = DirectCast(node, CSS.BinaryExpressionSyntax)
                        Dim nullable As Boolean
                        If Not GetShapeAndNullability(_semanticModel.GetTypeInfo(node).Type, shape, nullable) Then
                            Return True
                        End If
                        If Not nullable Then
                            Return True
                        End If
                        ' a Nullable operand is looked at twice
                        Dim leftTypeText As String = Nothing
                        Dim rightTypeText As String = Nothing
                        Return (Me.IsRepeatableIfNullable(binary.Left) AndAlso Me.IsRepeatableIfNullable(binary.Right)) OrElse Me.TryGetNullableOperandTypes(binary, leftTypeText, rightTypeText)
                    Case CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression, CS.SyntaxKind.MultiplyAssignmentExpression,
                         CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression, CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression
                        ' written out, through a helper when it can't be written twice
                        Return True
                End Select
                Return True
            End Function

            ''' <summary>
            ''' An expression that can be written twice without changing what happens: a variable or field, a field of one, or an element of one at a variable or constant index.
            ''' </summary>
            Private Function IsRepeatableCSharp(expression As CSS.ExpressionSyntax) As Boolean
                Select Case True
                    Case TypeOf expression Is CSS.IdentifierNameSyntax
                        Return True
                    Case TypeOf expression Is CSS.ThisExpressionSyntax
                        Return True
                    Case TypeOf expression Is CSS.MemberAccessExpressionSyntax
                        Dim member As CSS.MemberAccessExpressionSyntax = DirectCast(expression, CSS.MemberAccessExpressionSyntax)
                        Dim symbol As ISymbol = _semanticModel.GetSymbolInfo(member).Symbol
                        Return (TypeOf symbol Is IFieldSymbol OrElse (TypeOf symbol Is IPropertySymbol AndAlso Not DirectCast(symbol, IPropertySymbol).IsIndexer)) AndAlso IsRepeatableCSharp(member.Expression)
                    Case TypeOf expression Is CSS.ElementAccessExpressionSyntax
                        Dim element As CSS.ElementAccessExpressionSyntax = DirectCast(expression, CSS.ElementAccessExpressionSyntax)
                        If Not (TypeOf _semanticModel.GetTypeInfo(element.Expression).Type Is IArrayTypeSymbol) OrElse Not IsRepeatableCSharp(element.Expression) Then
                            Return False
                        End If
                        Return element.ArgumentList.Arguments.All(Function(a As CSS.ArgumentSyntax) IsPureIndex(a.Expression))
                End Select
                Return False
            End Function

            Private Function IsPureIndex(index As CSS.ExpressionSyntax) As Boolean
                If index.IsKind(CS.SyntaxKind.NumericLiteralExpression) Then
                    Return True
                End If
                Dim symbol As ISymbol = If(TypeOf index Is CSS.IdentifierNameSyntax, _semanticModel.GetSymbolInfo(index).Symbol, Nothing)
                Return TypeOf symbol Is ILocalSymbol OrElse TypeOf symbol Is IParameterSymbol
            End Function

            ''' <summary>
            ''' Whether an unchecked block holds anything that is still checked in the VB it becomes.
            ''' </summary>
            Friend Function HasUncheckedLeftovers(block As SyntaxNode) As Boolean
                For Each node As SyntaxNode In block.DescendantNodes
                    Select Case CS.CSharpExtensions.Kind(node)
                        Case CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression, CS.SyntaxKind.MultiplyExpression,
                             CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression, CS.SyntaxKind.MultiplyAssignmentExpression,
                             CS.SyntaxKind.PreIncrementExpression, CS.SyntaxKind.PreDecrementExpression, CS.SyntaxKind.PostIncrementExpression, CS.SyntaxKind.PostDecrementExpression
                            If Not Me.IsUncheckedHandled(node) Then
                                Return True
                            End If
                        Case CS.SyntaxKind.CheckedExpression, CS.SyntaxKind.CheckedStatement
                            ' a nested checked region is checked, which is what VB does
                    End Select
                Next
                Return False
            End Function

            ''' <summary>
            ''' a + b, a - b and a * b of 32 bit integers, computed wide and cut back to 32 bits.
            ''' </summary>
            Friend Function TryWrapUncheckedArithmetic(node As CSS.BinaryExpressionSyntax) As VBS.ExpressionSyntax
                If Not node.IsKind(CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression, CS.SyntaxKind.MultiplyExpression) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Dim nodeType As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                If Not IsInUncheckedContext(node, wrapUnsigned:=IsUnsigned32(nodeType) AndAlso Not Me.IsSmallConstantAddition(node.Kind, node.Left, node.Right)) Then
                    Return Nothing
                End If
                If nodeType IsNot Nothing AndAlso nodeType.TypeKind = TypeKind.Enum Then
                    ' a constant of an enum that wrapped around in its underlying type
                    Dim enumConstant As [Optional](Of Object) = _semanticModel.GetConstantValue(node)
                    If enumConstant.HasValue AndAlso enumConstant.Value IsNot Nothing AndAlso IsInUncheckedContext(node, explicitOnly:=True) AndAlso Me.OverflowedConstant(node, enumConstant.Value) Then
                        _lastUncheckedWrapped = node
                        Return Factory.ParseExpression($"CType({Convert.ToString(enumConstant.Value, Globalization.CultureInfo.InvariantCulture)}, {nodeType.ConvertToType.WithoutTrivia})")
                    End If
                    If Not enumConstant.HasValue AndAlso GetEnumShape(nodeType, shape) AndAlso node.IsKind(CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression) Then
                        ' computed in the underlying type and turned back into the enum
                        Dim enumText As String = $"CType({WrapArithmeticText(node.Kind, shape, Me.IntegerOperandText(node.Left), Me.IntegerOperandText(node.Right))}, {nodeType.ConvertToType.WithoutTrivia})"
                        _lastUncheckedWrapped = node
                        Return Factory.ParseExpression(enumText)
                    End If
                    Return Nothing
                End If
                If Not GetShapeAndNullability(nodeType, shape, nullable) Then
                    Return Nothing
                End If
                Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(node)
                If constant.HasValue Then
                    If Not nullable AndAlso constant.Value IsNot Nothing AndAlso IsInUncheckedContext(node, explicitOnly:=True) Then
                        Return Me.WrapOverflowingConstant(node, shape, constant.Value)
                    End If
                    Return Nothing
                End If
                Dim left As String = Me.IntegerOperandText(node.Left)
                Dim right As String = Me.IntegerOperandText(node.Right)
                Dim text As String
                If nullable Then
                    Dim leftNullable As Boolean = Me.IsNullableValue(node.Left)
                    Dim rightNullable As Boolean = Me.IsNullableValue(node.Right)
                    Dim leftChar As Boolean = Me.IsNullableChar(node.Left)
                    Dim rightChar As Boolean = Me.IsNullableChar(node.Right)
                    Dim enumName As String = NullableEnumName(nodeType)
                    If (leftNullable AndAlso Not IsRepeatableCSharp(node.Left)) OrElse (rightNullable AndAlso Not IsRepeatableCSharp(node.Right)) Then
                        ' the operands are worked out once, by a helper
                        Dim leftTypeText As String = Nothing
                        Dim rightTypeText As String = Nothing
                        If Not Me.TryGetNullableOperandTypes(node, leftTypeText, rightTypeText) Then
                            Return Nothing
                        End If
                        _inlineNullableHelperMarkers.Add(node.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault())
                        _lastUncheckedWrapped = node
                        Dim body As String = WrapArithmeticText(node.Kind, shape, If(leftChar, "AscW(__left)", "__left"), If(rightChar, "AscW(__right)", "__right"))
                        If enumName IsNot Nothing Then
                            body = $"CType({body}, {enumName})"
                        End If
                        Return Factory.ParseExpression($"__InlineNullableHelper(Of {leftTypeText}, {rightTypeText}, {If(enumName, VbTypeName(shape))})({left}, {right}, Function(__left, __right) {body})")
                    End If
                    text = WrapNullableArithmeticText(node.Kind, shape, left, leftNullable, right, rightNullable, enumName, leftChar, rightChar)
                Else
                    text = WrapArithmeticText(node.Kind, shape, left, right)
                End If
                Dim result As VBS.ExpressionSyntax = Factory.ParseExpression(text)
                _lastUncheckedWrapped = node
                Return result
            End Function

            ''' <summary>
            ''' The VB type names of the integers the operands of a binary expression are, or hold when they are Nullable.
            ''' </summary>
            Private Function TryGetNullableOperandTypes(node As CSS.BinaryExpressionSyntax, ByRef leftTypeText As String, ByRef rightTypeText As String) As Boolean
                Return Me.TryDescribeOperand(node.Left, leftTypeText) AndAlso Me.TryDescribeOperand(node.Right, rightTypeText)
            End Function

            ''' <summary>
            ''' The VB type of what an operand holds, for the helper: an integer, an enum or a character (a Char that isn't Nullable is a character code already).
            ''' </summary>
            Private Function TryDescribeOperand(operand As CSS.ExpressionSyntax, ByRef typeText As String) As Boolean
                Dim type As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                Dim nullable As Boolean = type IsNot Nothing AndAlso type.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T
                Dim underlying As ITypeSymbol = If(nullable, DirectCast(type, INamedTypeSymbol).TypeArguments(0), type)
                Dim shape As IntegerShape
                If underlying Is Nothing Then
                    Return False
                End If
                If underlying.SpecialType = SpecialType.System_Char Then
                    typeText = If(nullable, "Char", "Integer")
                    Return True
                End If
                If Not GetIntegerShape(underlying, shape) AndAlso Not GetEnumShape(underlying, shape) Then
                    Return False
                End If
                typeText = underlying.ConvertToType.WithoutTrivia.ToString
                Return True
            End Function

            Private Function IsNullableValue(operand As CSS.ExpressionSyntax) As Boolean
                Dim type As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                Return type IsNot Nothing AndAlso type.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T
            End Function

            Private Shared Function ToBigInteger(value As Object) As BigInteger
                If TypeOf value Is Char Then
                    Return New BigInteger(AscW(DirectCast(value, Char)))
                End If
                Return BigInteger.Parse(Convert.ToString(value, Globalization.CultureInfo.InvariantCulture), Globalization.CultureInfo.InvariantCulture)
            End Function

            ''' <summary>
            ''' The value of a constant expression that overflowed (it has wrapped around already), VB would refuse to fold it. Nothing when it didn't overflow.
            ''' </summary>
            ''' <summary>
            ''' Whether the constant a binary expression folds to is not what the math gives, because it wrapped around.
            ''' </summary>
            Private Function OverflowedConstant(node As CSS.BinaryExpressionSyntax, value As Object) As Boolean
                Dim leftValue As [Optional](Of Object) = _semanticModel.GetConstantValue(node.Left)
                Dim rightValue As [Optional](Of Object) = _semanticModel.GetConstantValue(node.Right)
                If Not (leftValue.HasValue AndAlso rightValue.HasValue AndAlso leftValue.Value IsNot Nothing AndAlso rightValue.Value IsNot Nothing) Then
                    Return True
                End If
                Dim l As BigInteger = ToBigInteger(leftValue.Value)
                Dim r As BigInteger = ToBigInteger(rightValue.Value)
                Dim exact As BigInteger = If(node.IsKind(CS.SyntaxKind.AddExpression), l + r, If(node.IsKind(CS.SyntaxKind.SubtractExpression), l - r, l * r))
                Return exact <> ToBigInteger(value)
            End Function

            Private Function WrapOverflowingConstant(node As CSS.BinaryExpressionSyntax, shape As IntegerShape, value As Object) As VBS.ExpressionSyntax
                Dim leftValue As [Optional](Of Object) = _semanticModel.GetConstantValue(node.Left)
                Dim rightValue As [Optional](Of Object) = _semanticModel.GetConstantValue(node.Right)
                If leftValue.HasValue AndAlso rightValue.HasValue AndAlso leftValue.Value IsNot Nothing AndAlso rightValue.Value IsNot Nothing Then
                    Dim l As BigInteger = ToBigInteger(leftValue.Value)
                    Dim r As BigInteger = ToBigInteger(rightValue.Value)
                    Dim exact As BigInteger = If(node.IsKind(CS.SyntaxKind.AddExpression), l + r, If(node.IsKind(CS.SyntaxKind.SubtractExpression), l - r, l * r))
                    If exact = ToBigInteger(value) Then
                        Return Nothing
                    End If
                End If
                Dim text As String
                If shape.Bits = 64 Then
                    text = If(shape.Signed, $"{value}L", $"{value}UL").Replace("-9223372036854775808L", "Long.MinValue")
                Else
                    text = If(shape.Signed, Convert.ToString(value, Globalization.CultureInfo.InvariantCulture), $"{value}UI")
                End If
                _lastUncheckedWrapped = node
                Return Factory.ParseExpression(text)
            End Function

            ''' <summary>
            ''' The VB of an operand of integer math (a Char already is its character code there).
            ''' </summary>
            Private Function IntegerOperandText(operand As CSS.ExpressionSyntax) As String
                Dim text As String = DirectCast(operand.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia.ToString
                Return text
            End Function

            Private Shared Function Operand(text As String) As String
                Return If(System.Text.RegularExpressions.Regex.IsMatch(text, "^[\w.]+(\([\w.]*\))?$"), text, $"({text})")
            End Function

            Private Shared Function WrapArithmeticText(kind As CS.SyntaxKind, shape As IntegerShape, left As String, rightText As String) As String
                Dim right As String = Operand(rightText)
                Dim op As String = If(kind = CS.SyntaxKind.AddExpression OrElse kind = CS.SyntaxKind.AddAssignmentExpression, "+", If(kind = CS.SyntaxKind.SubtractExpression OrElse kind = CS.SyntaxKind.SubtractAssignmentExpression, "-", "*"))
                If shape.Bits < 32 Then
                    Dim wideSmall As String = $"(CInt({left}) {op} {right})"
                    If shape.Signed Then
                        Return $"{shape.Keyword}((({wideSmall} And {MaskText(shape.Bits, False)}) Xor {SignBitText(shape.Bits)}) - {SignBitText(shape.Bits)})"
                    End If
                    Return $"{shape.Keyword}({wideSmall} And {MaskText(shape.Bits, False)})"
                End If
                If shape.Bits = 64 Then
                    ' no wider type is there, BigInteger does the math and only the low 64 bits are kept
                    Dim big As String = $"CULng((New System.Numerics.BigInteger({left}) {op} {right}) And &HFFFFFFFFFFFFFFFFUL)"
                    Return If(shape.Signed, $"System.BitConverter.ToInt64(System.BitConverter.GetBytes({big}), 0)", big)
                End If
                If shape.Signed Then
                    Dim wide As String = $"(CLng({left}) {op} {right})"
                    Return $"CInt((({wide} And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)"
                End If
                If op = "*" Then
                    Return $"CUInt((CULng({left}) * {right}) And &HFFFFFFFFUL)"
                End If
                Return $"CUInt((CLng({left}) {op} {right}) And &HFFFFFFFFL)"
            End Function

            ''' <summary>
            ''' a += b, a -= b and a *= b as a statement, written as an assignment that wraps around.
            ''' </summary>
            Friend Function TryWrapUncheckedCompound(node As CSS.AssignmentExpressionSyntax, left As VBS.ExpressionSyntax, right As VBS.ExpressionSyntax, Optional skipRepeatable As Boolean = False) As VBS.StatementSyntax
                If Not node.IsKind(CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression, CS.SyntaxKind.MultiplyAssignmentExpression) OrElse
                   Not IsInUncheckedContext(node, wrapUnsigned:=IsUnsigned32(_semanticModel.GetTypeInfo(node.Left).Type) AndAlso Not Me.IsSmallConstantAddition(node.Kind, node.Left, node.Right)) OrElse Not (skipRepeatable OrElse IsRepeatableCSharp(node.Left)) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Dim leftType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Left).Type
                If GetEnumShape(leftType, shape) Then
                    If Not (skipRepeatable OrElse IsRepeatableCSharp(node.Left)) OrElse node.IsKind(CS.SyntaxKind.MultiplyAssignmentExpression) Then
                        Return Nothing
                    End If
                    Dim enumValue As VBS.ExpressionSyntax = Factory.ParseExpression($"CType({WrapArithmeticText(node.Kind, shape, left.WithoutTrivia.ToString, right.WithoutTrivia.ToString)}, {leftType.ConvertToType.WithoutTrivia})")
                    Return Factory.SimpleAssignmentStatement(left.WithoutTrivia, enumValue)
                End If
                If Not GetShapeAndNullability(leftType, shape, nullable) Then
                    Return Nothing
                End If
                Dim valueText As String
                If nullable OrElse Me.IsNullableValue(node.Right) Then
                    Dim rightNullable As Boolean = Me.IsNullableValue(node.Right)
                    If Not nullable OrElse Not (skipRepeatable OrElse (IsRepeatableCSharp(node.Left) AndAlso (Not rightNullable OrElse IsRepeatableCSharp(node.Right)))) Then
                        Return Nothing
                    End If
                    valueText = WrapNullableArithmeticText(node.Kind, shape, left.WithoutTrivia.ToString, True, right.WithoutTrivia.ToString, rightNullable, NullableEnumName(leftType), False, Me.IsNullableChar(node.Right))
                Else
                    valueText = WrapArithmeticText(node.Kind, shape, left.WithoutTrivia.ToString, right.WithoutTrivia.ToString)
                End If
                Dim value As VBS.ExpressionSyntax = Factory.ParseExpression(valueText)
                Return Factory.SimpleAssignmentStatement(left.WithoutTrivia, value)
            End Function

            ''' <summary>
            ''' i++, ++i, i-- and --i as a statement on an integer, written as an assignment that wraps around.
            ''' </summary>
            Friend Function TryWrapUncheckedIncrement(node As CSS.ExpressionSyntax, operand As CSS.ExpressionSyntax, vbOperand As VBS.ExpressionSyntax, isIncrement As Boolean, Optional valueUsed As Boolean = False) As VBS.StatementSyntax
                If Not IsInUncheckedContext(node) OrElse (Not valueUsed AndAlso Not node.IsReturnValueDiscarded) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Dim operandType As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                Dim isEnum As Boolean = GetEnumShape(operandType, shape)
                If Not isEnum AndAlso Not GetShapeAndNullability(operandType, shape, nullable) Then
                    Return Nothing
                End If
                Dim stepKind As CS.SyntaxKind = If(isIncrement, CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression)
                If Not IsRepeatableCSharp(operand) Then
                    If valueUsed Then
                        Return Nothing
                    End If
                    Return Factory.ExpressionStatement(Me.BuildUncheckedHelperCall("__InlineCompoundHelper", vbOperand, operandType, shape, stepKind, node))
                End If
                Dim stepText As String
                If isEnum Then
                    stepText = $"CType({WrapArithmeticText(stepKind, shape, vbOperand.WithoutTrivia.ToString, "1")}, {operandType.ConvertToType.WithoutTrivia})"
                ElseIf nullable Then
                    stepText = WrapNullableArithmeticText(stepKind, shape, vbOperand.WithoutTrivia.ToString, True, "1", False, NullableEnumName(operandType))
                Else
                    stepText = WrapArithmeticText(stepKind, shape, vbOperand.WithoutTrivia.ToString, "1")
                End If
                Return Factory.SimpleAssignmentStatement(vbOperand.WithoutTrivia, Factory.ParseExpression(stepText))
            End Function

            ''' <summary>
            ''' target = update(target) done by a helper, so that the target is only worked out once: __InlineCompoundHelper gives the new value, __InlinePostfixHelper the old one.
            ''' </summary>
            Private Function BuildUncheckedHelperCall(helperName As String, target As VBS.ExpressionSyntax, targetType As ITypeSymbol, shape As IntegerShape, kind As CS.SyntaxKind, node As SyntaxNode) As VBS.ExpressionSyntax
                Dim update As String
                If targetType.TypeKind = TypeKind.Enum Then
                    update = $"CType({WrapArithmeticText(kind, shape, "__current", "__operand")}, {targetType.ConvertToType.WithoutTrivia})"
                ElseIf targetType.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                    update = WrapNullableArithmeticText(kind, shape, "__current", True, "__operand", False, NullableEnumName(targetType))
                Else
                    update = WrapArithmeticText(kind, shape, "__current", "__operand")
                End If
                Dim lambda As VBS.ExpressionSyntax = Factory.ParseExpression("Function(__current, __operand)" & vbCrLf & $"Return {update}" & vbCrLf & "End Function")
                Dim declaration As CSS.BaseTypeDeclarationSyntax = node.AncestorsAndSelf().OfType(Of CSS.BaseTypeDeclarationSyntax).FirstOrDefault()
                If helperName = "__InlinePostfixHelper" Then
                    _inlinePostfixHelperMarkers.Add(declaration)
                Else
                    _inlineCompoundHelperMarkers.Add(declaration)
                End If
                _lastUncheckedWrapped = node
                Return Factory.InvocationExpression(Factory.IdentifierName(helperName),
                                                    Factory.ArgumentList(Factory.SeparatedList(New VBS.ArgumentSyntax() {Factory.SimpleArgument(target.WithoutTrivia), Factory.SimpleArgument(Factory.NumericLiteralExpression(Factory.Literal(1))), Factory.SimpleArgument(lambda)})))
            End Function

            ''' <summary>
            ''' x++, ++x, x-- or --x used as a value that couldn't be done first, for an integer.
            ''' </summary>
            Friend Function TryWrapUncheckedIncrementValue(node As CSS.ExpressionSyntax, operand As CSS.ExpressionSyntax, vbOperand As VBS.ExpressionSyntax, isIncrement As Boolean, isPostfix As Boolean) As VBS.ExpressionSyntax
                If Not IsInUncheckedContext(node) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Dim operandType As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                If Not GetEnumShape(operandType, shape) AndAlso Not GetShapeAndNullability(operandType, shape, nullable) Then
                    Return Nothing
                End If
                Return Me.BuildUncheckedHelperCall(If(isPostfix, "__InlinePostfixHelper", "__InlineCompoundHelper"), vbOperand, operandType, shape, If(isIncrement, CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression), node)
            End Function

            ''' <summary>
            ''' a += b, a -= b and a *= b as a statement where a can't be written twice, through a helper.
            ''' </summary>
            Friend Function TryWrapUncheckedCompoundByHelper(node As CSS.AssignmentExpressionSyntax) As VBS.StatementSyntax
                If Not node.IsKind(CS.SyntaxKind.AddAssignmentExpression, CS.SyntaxKind.SubtractAssignmentExpression, CS.SyntaxKind.MultiplyAssignmentExpression) OrElse Not IsInUncheckedContext(node) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                Dim nullable As Boolean
                Dim leftType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Left).Type
                If Not GetEnumShape(leftType, shape) AndAlso Not GetShapeAndNullability(leftType, shape, nullable) Then
                    Return Nothing
                End If
                Dim helperCall As VBS.ExpressionSyntax = Me.TryConvertCompoundAsValue(node)
                Return If(helperCall Is Nothing, Nothing, Factory.ExpressionStatement(helperCall))
            End Function

            ''' <summary>
            ''' -x of an integer, which overflows for the lowest value.
            ''' </summary>
            Friend Function TryWrapUncheckedNegation(node As CSS.PrefixUnaryExpressionSyntax) As VBS.ExpressionSyntax
                If Not node.IsKind(CS.SyntaxKind.UnaryMinusExpression) OrElse Not IsInUncheckedContext(node) OrElse _semanticModel.GetConstantValue(node).HasValue Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                If Not GetIntegerShape(_semanticModel.GetTypeInfo(node).Type, shape) OrElse Not shape.Signed OrElse shape.Bits < 32 Then
                    Return Nothing
                End If
                Dim operandText As String = Operand(Me.IntegerOperandText(node.Operand))
                Dim text As String
                If shape.Bits = 64 Then
                    text = $"System.BitConverter.ToInt64(System.BitConverter.GetBytes(CULng((-New System.Numerics.BigInteger({operandText})) And &HFFFFFFFFFFFFFFFFUL)), 0)"
                Else
                    text = $"CInt(((-CLng({operandText}) And &HFFFFFFFFL) Xor &H80000000L) - &H80000000L)"
                End If
                _lastUncheckedWrapped = node
                Return Factory.ParseExpression(text)
            End Function

            ''' <summary>
            ''' (int)x and similar where the value doesn't fit, which wraps around in C#.
            ''' </summary>
            Friend Function TryWrapUncheckedCast(node As CSS.CastExpressionSyntax) As VBS.ExpressionSyntax
                If Not IsInUncheckedContext(node, wrapUnsigned:=IsUnsignedInteger(_semanticModel.GetTypeInfo(node.Type).Type) AndAlso Not Me.CastValueFits(node, _semanticModel.GetTypeInfo(node.Type).Type)) Then
                    Return Nothing
                End If
                Dim source As IntegerShape
                Dim target As IntegerShape
                Dim sourceType As ITypeSymbol = _semanticModel.GetTypeInfo(node.Expression).Type
                If Not GetIntegerShape(sourceType, source) OrElse Not GetIntegerShape(_semanticModel.GetTypeInfo(node.Type).Type, target) Then
                    Return Nothing
                End If
                ' Every value of the source is a value of the target
                If (source.Signed = target.Signed AndAlso source.Bits <= target.Bits) OrElse (Not source.Signed AndAlso target.Signed AndAlso source.Bits < target.Bits) Then
                    Return Nothing
                End If

                Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(node.Expression)
                If constant.HasValue AndAlso constant.Value IsNot Nothing Then
                    Return Me.WrapConstant(node, constant.Value, target)
                End If

                Dim operand As String = DirectCast(node.Expression.Accept(Me), VBS.ExpressionSyntax).WithoutTrivia.ToString
                Dim text As String
                If target.Bits = 64 Then
                    ' only a change of sign is left, the bytes stay the same
                    Dim bytes As String = If(source.Signed AndAlso source.Bits < 64, $"System.BitConverter.GetBytes(CLng({operand}))", $"System.BitConverter.GetBytes({operand})")
                    text = $"System.BitConverter.{If(target.Signed, "ToInt64", "ToUInt64")}({bytes}, 0)"
                Else
                    Dim wide As String
                    If source.Bits = 64 AndAlso Not source.Signed Then
                        wide = $"CLng(({operand}) And {MaskText(target.Bits, unsigned:=True)})"
                    Else
                        wide = $"CLng({operand})"
                    End If
                    Dim masked As String = $"({wide} And {MaskText(target.Bits, unsigned:=False)})"
                    If target.Signed Then
                        Dim sign As String = SignBitText(target.Bits)
                        text = $"{target.Keyword}(({masked} Xor {sign}) - {sign})"
                    Else
                        text = $"{target.Keyword}({masked})"
                    End If
                End If
                _lastUncheckedWrapped = node
                Return Factory.ParseExpression(text)
            End Function

            Private Function WrapConstant(node As CSS.CastExpressionSyntax, value As Object, target As IntegerShape) As VBS.ExpressionSyntax
                Dim number As BigInteger
                Select Case value.GetType
                    Case GetType(ULong)
                        number = New BigInteger(CULng(value))
                    Case GetType(Long), GetType(Integer), GetType(Short), GetType(SByte), GetType(Byte), GetType(UShort), GetType(UInteger)
                        number = New BigInteger(Convert.ToInt64(value))
                    Case Else
                        Return Nothing
                End Select
                Dim modulus As BigInteger = BigInteger.Pow(2, target.Bits)
                Dim wrapped As BigInteger = ((number Mod modulus) + modulus) Mod modulus
                If target.Signed AndAlso wrapped >= modulus / 2 Then
                    wrapped -= modulus
                End If
                Dim literal As String = wrapped.ToString
                Dim text As String
                Select Case target.Bits
                    Case 32
                        text = If(target.Signed, literal, $"{literal}UI")
                    Case 64
                        text = If(target.Signed, If(literal = "-9223372036854775808", "Long.MinValue", $"{literal}L"), $"{literal}UL")
                    Case Else
                        text = $"{target.Keyword}({literal})"
                End Select
                _lastUncheckedWrapped = node
                Return Factory.ParseExpression(text)
            End Function

        End Class

    End Class

End Namespace
