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
            Friend Function IsInUncheckedContext(node As SyntaxNode, Optional explicitOnly As Boolean = False) As Boolean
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
                Return Not explicitOnly AndAlso _defaultVbOptions IsNot Nothing AndAlso _defaultVbOptions.WrapOverflow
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
                        Dim type As ITypeSymbol = _semanticModel.GetTypeInfo(node).Type
                        Return Not GetIntegerShape(type, shape) OrElse shape.Bits >= 32 OrElse _semanticModel.GetConstantValue(node).HasValue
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
                If Not node.IsKind(CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression, CS.SyntaxKind.MultiplyExpression) OrElse Not IsInUncheckedContext(node) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                If Not GetIntegerShape(_semanticModel.GetTypeInfo(node).Type, shape) OrElse shape.Bits < 32 Then
                    Return Nothing
                End If
                Dim constant As [Optional](Of Object) = _semanticModel.GetConstantValue(node)
                If constant.HasValue Then
                    If shape.Bits = 64 AndAlso constant.Value IsNot Nothing AndAlso IsInUncheckedContext(node, explicitOnly:=True) Then
                        ' the value that is already wrapped around, VB would refuse to fold an overflowing constant
                        _lastUncheckedWrapped = node
                        Return Factory.ParseExpression(If(shape.Signed, $"{constant.Value}L", $"{constant.Value}UL").Replace("-9223372036854775808L", "Long.MinValue"))
                    End If
                    Return Nothing
                End If
                Dim left As String = Me.IntegerOperandText(node.Left)
                Dim right As String = Me.IntegerOperandText(node.Right)
                Dim result As VBS.ExpressionSyntax = Factory.ParseExpression(WrapArithmeticText(node.Kind, shape, left, right))
                _lastUncheckedWrapped = node
                Return result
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
                   Not IsInUncheckedContext(node) OrElse Not (skipRepeatable OrElse IsRepeatableCSharp(node.Left)) Then
                    Return Nothing
                End If
                Dim shape As IntegerShape
                If Not GetIntegerShape(_semanticModel.GetTypeInfo(node.Left).Type, shape) Then
                    Return Nothing
                End If
                Dim value As VBS.ExpressionSyntax = Factory.ParseExpression(WrapArithmeticText(node.Kind, shape, left.WithoutTrivia.ToString, right.WithoutTrivia.ToString))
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
                If Not GetIntegerShape(_semanticModel.GetTypeInfo(operand).Type, shape) Then
                    Return Nothing
                End If
                If Not IsRepeatableCSharp(operand) Then
                    If valueUsed Then
                        Return Nothing
                    End If
                    Return Factory.ExpressionStatement(Me.BuildUncheckedHelperCall("__InlineCompoundHelper", vbOperand, _semanticModel.GetTypeInfo(operand).Type, shape, If(isIncrement, CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression), node))
                End If
                Dim value As VBS.ExpressionSyntax = Factory.ParseExpression(WrapArithmeticText(If(isIncrement, CS.SyntaxKind.AddExpression, CS.SyntaxKind.SubtractExpression), shape, vbOperand.WithoutTrivia.ToString, "1"))
                Return Factory.SimpleAssignmentStatement(vbOperand.WithoutTrivia, value)
            End Function

            ''' <summary>
            ''' target = update(target) done by a helper, so that the target is only worked out once: __InlineCompoundHelper gives the new value, __InlinePostfixHelper the old one.
            ''' </summary>
            Private Function BuildUncheckedHelperCall(helperName As String, target As VBS.ExpressionSyntax, targetType As ITypeSymbol, shape As IntegerShape, kind As CS.SyntaxKind, node As SyntaxNode) As VBS.ExpressionSyntax
                Dim update As String = WrapArithmeticText(kind, shape, "__current", "__operand")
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
                Dim operandType As ITypeSymbol = _semanticModel.GetTypeInfo(operand).Type
                If Not GetIntegerShape(operandType, shape) Then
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
                If Not GetIntegerShape(_semanticModel.GetTypeInfo(node.Left).Type, shape) Then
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
                If Not IsInUncheckedContext(node) Then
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
                        text = If(target.Signed, $"{literal}L", $"{literal}UL")
                    Case Else
                        text = $"{target.Keyword}({literal})"
                End Select
                _lastUncheckedWrapped = node
                Return Factory.ParseExpression(text)
            End Function

        End Class

    End Class

End Namespace
