' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports Xunit

Namespace Tests.ConvertDirectories

    <TestClass()>
    Public Class FastTests

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersAddAccessibilityModifiersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "AddAccessibilityModifiers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersAddBracesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "AddBraces")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersAddRequiredParenthesesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "AddRequiredParentheses")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersConvertAnonymousTypeToTupleConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "ConvertAnonymousTypeToTuple")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersConvertSwitchStatementToExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "ConvertSwitchStatementToExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersConvertTypeofToNameofConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "ConvertTypeofToNameof")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersFileHeadersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "FileHeaders")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersInlineDeclarationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "InlineDeclaration")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersInvokeDelegateWithConditionalAccessConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "InvokeDelegateWithConditionalAccess")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersMakeLocalFunctionStaticConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "MakeLocalFunctionStatic")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersMakeStructFieldsWritableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "MakeStructFieldsWritable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersMatchFolderAndNamespaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "MatchFolderAndNamespace")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersMisplacedUsingDirectivesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "MisplacedUsingDirectives")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersNamingStyleConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "NamingStyle")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersOrderModifiersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "OrderModifiers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersPopulateSwitchConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "PopulateSwitch")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersQualifyMemberAccessConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "QualifyMemberAccess")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveConfusingSuppressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveConfusingSuppression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveRedundantEqualityConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveRedundantEquality")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnnecessaryCastConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnnecessaryCast")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnnecessaryDiscardDesignationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnnecessaryDiscardDesignation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnnecessaryImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnnecessaryImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnnecessaryParenthesesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnnecessaryParentheses")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnnecessarySuppressionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnnecessarySuppressions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnreachableCodeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnreachableCode")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnusedMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnusedMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersRemoveUnusedParametersAndValuesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "RemoveUnusedParametersAndValues")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersSimplifyBooleanExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "SimplifyBooleanExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersSimplifyInterpolationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "SimplifyInterpolation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersSimplifyLinqExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "SimplifyLinqExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseAutoPropertyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseAutoProperty")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseCoalesceExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseCoalesceExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseCollectionInitializerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseCollectionInitializer")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseCompoundAssignmentConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseCompoundAssignment")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseConditionalExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseConditionalExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseDeconstructionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseDeconstruction")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseDefaultLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseDefaultLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseExpressionBodyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseExpressionBody")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseImplicitObjectCreationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseImplicitObjectCreation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseImplicitOrExplicitTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseImplicitOrExplicitType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseIndexOrRangeOperatorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseIndexOrRangeOperator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseInferredMemberNameConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseInferredMemberName")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseIsNullCheckConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseIsNullCheck")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseLocalFunctionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseLocalFunction")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseNullPropagationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseNullPropagation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseObjectInitializerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseObjectInitializer")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUsePatternCombinatorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UsePatternCombinators")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUsePatternMatchingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UsePatternMatching")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseSimpleUsingStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseSimpleUsingStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersUseThrowExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "UseThrowExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpAnalyzersValidateFormatStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Analyzers", "ValidateFormatString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesAddAccessibilityModifiersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "AddAccessibilityModifiers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesAddBracesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "AddBraces")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesConvertAnonymousTypeToTupleConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "ConvertAnonymousTypeToTuple")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesConvertSwitchStatementToExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "ConvertSwitchStatementToExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesConvertTypeOfToNameOfConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "ConvertTypeOfToNameOf")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesFileHeadersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "FileHeaders")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesInlineDeclarationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "InlineDeclaration")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesInvokeDelegateWithConditionalAccessConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "InvokeDelegateWithConditionalAccess")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesMakeFieldReadonlyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "MakeFieldReadonly")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesMakeStructFieldsWritableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "MakeStructFieldsWritable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesMatchFolderAndNamespaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "MatchFolderAndNamespace")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesMisplacedUsingDirectivesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "MisplacedUsingDirectives")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesOrderModifiersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "OrderModifiers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesPopulateSwitchConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "PopulateSwitch")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesQualifyMemberAccessConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "QualifyMemberAccess")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveConfusingSuppressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveConfusingSuppression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnnecessaryCastConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnnecessaryCast")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnnecessaryDiscardDesignationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnnecessaryDiscardDesignation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnnecessaryImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnnecessaryImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnnecessaryParenthesesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnnecessaryParentheses")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnreachableCodeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnreachableCode")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnusedMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnusedMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesRemoveUnusedParametersAndValuesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "RemoveUnusedParametersAndValues")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesSimplifyInterpolationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "SimplifyInterpolation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesSimplifyLinqExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "SimplifyLinqExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseCollectionInitializerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseCollectionInitializer")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseCompoundAssignmentConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseCompoundAssignment")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseConditionalExpressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseConditionalExpression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseDeconstructionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseDeconstruction")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseDefaultLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseDefaultLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseExpressionBodyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseExpressionBody")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseImplicitObjectCreationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseImplicitObjectCreation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseImplicitOrExplicitTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseImplicitOrExplicitType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseIndexOrRangeOperatorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseIndexOrRangeOperator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseInferredMemberNameConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseInferredMemberName")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseIsNullCheckConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseIsNullCheck")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseNullPropagationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseNullPropagation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseObjectInitializerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseObjectInitializer")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUsePatternMatchingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UsePatternMatching")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpCodeFixesUseSimpleUsingStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "CodeFixes", "UseSimpleUsingStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function AnalyzersCSharpTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Analyzers", "CSharp", "Tests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CodeStyleCoreAnalyzersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "CodeStyle", "Core", "Analyzers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CodeStyleCoreCodeFixesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "CodeStyle", "Core", "CodeFixes")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CodeStyleCSharpAnalyzersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "CodeStyle", "CSharp", "Analyzers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CodeStyleCSharpCodeFixesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "CodeStyle", "CSharp", "CodeFixes")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CodeStyleCSharpTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "CodeStyle", "CSharp", "Tests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CodeStyleToolsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "CodeStyle", "Tools")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCoreAnalyzerDriverConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "Core", "AnalyzerDriver")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCoreCommandLineConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "Core", "CommandLine")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCoreMsBuildTaskConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "Core", "MSBuildTask")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCoreMsBuildTaskTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "Core", "MSBuildTaskTests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpCscConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "Csc")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpCSharpAnalyzerDriverConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "CSharpAnalyzerDriver")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpTestIOperationIOperationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "Test", "IOperation", "IOperation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpTestSemanticFlowAnalysisConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "Test", "Semantic", "FlowAnalysis")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpTestSemanticSourceGenerationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "Test", "Semantic", "SourceGeneration")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpTestSemanticUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "Test", "Semantic", "Utilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersCSharpTestWinRtConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "CSharp", "Test", "WinRT")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersExtensionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "Extension")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersRealParserTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "RealParserTests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersSharedConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "Shared")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersVisualBasicTestSemanticBindingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "VisualBasic", "Test", "Semantic", "Binding")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function CompilersVisualBasicVbcConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Compilers", "VisualBasic", "vbc")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function DependenciesCodeAnalysisDebuggingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Dependencies", "CodeAnalysis.Debugging")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function DependenciesCollectionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Dependencies", "Collections")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function DependenciesPooledObjectsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Dependencies", "PooledObjects")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpAddImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "AddImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpAutomaticCompletionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "AutomaticCompletion")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpBlockCommentEditingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "BlockCommentEditing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpBraceMatchingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "BraceMatching")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpChangeSignatureConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "ChangeSignature")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpCommentSelectionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "CommentSelection")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpCompleteStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "CompleteStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpContentTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "ContentType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpDecompiledSourceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "DecompiledSource")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpDocumentationCommentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "DocumentationComments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpEmbeddedLanguagesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "EmbeddedLanguages")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpEncapsulateFieldConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "EncapsulateField")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpEndConstructConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "EndConstruct")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpEventHookupConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "EventHookup")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpExtractInterfaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "ExtractInterface")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpExtractMethodConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "ExtractMethod")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpFindUsagesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "FindUsages")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpFixInterpolatedVerbatimStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "FixInterpolatedVerbatimString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpFormattingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "Formatting")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpGoToBaseConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "GoToBase")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpGoToDefinitionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "GoToDefinition")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpHighlightingKeywordHighlightersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "Highlighting", "KeywordHighlighters")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpLanguageServicesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "LanguageServices")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpLineSeparatorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "LineSeparators")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpNavigationBarConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "NavigationBar")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpRenameTrackingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "RenameTracking")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpSplitCommentConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "SplitComment")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpSplitStringLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "SplitStringLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTest2RecommendationsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest2", "Recommendations")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAddAnonymousTypeMemberNameConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AddAnonymousTypeMemberName")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAddDebuggerDisplayConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AddDebuggerDisplay")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAddFileBannerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AddFileBanner")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAddObsoleteAttributeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AddObsoleteAttribute")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAddParameterConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AddParameter")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAddUsingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AddUsing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAliasAmbiguousTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AliasAmbiguousType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAssignOutParametersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AssignOutParameters")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestAutomaticCompletionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "AutomaticCompletion")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestBlockCommentEditingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "BlockCommentEditing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestBraceHighlightingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "BraceHighlighting")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestBraceMatchingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "BraceMatching")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestChangeSignatureConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ChangeSignature")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestClassificationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Classification")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCodeActionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CodeActions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCodeGenerationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CodeGeneration")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCodeLensConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CodeLens")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCodeRefactoringsAddMissingImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CodeRefactorings", "AddMissingImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCodeRefactoringsUseExplicitOrImplicitTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CodeRefactorings", "UseExplicitOrImplicitType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCommentSelectionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CommentSelection")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCompleteStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "CompleteStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestCompletionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Completion")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConflictMarkerResolutionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConflictMarkerResolution")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertAnonymousTypeToClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertAnonymousTypeToClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertAutoPropertyToFullPropertyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertAutoPropertyToFullProperty")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertBetweenRegularAndVerbatimStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertBetweenRegularAndVerbatimString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertCastConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertCast")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertForEachToForConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertForEachToFor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertForToForEachConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertForToForEach")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertToInterpolatedStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertToInterpolatedString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestConvertTupleToStructConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ConvertTupleToStruct")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestDebuggingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Debugging")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestDecompiledSourceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "DecompiledSource")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestDisambiguateSameVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "DisambiguateSameVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestDocumentationCommentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "DocumentationComments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestEditAndContinueConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "EditAndContinue")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestEmbeddedLanguagesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "EmbeddedLanguages")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestEncapsulateFieldConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "EncapsulateField")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestEventHookupConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "EventHookup")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestExtensionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Extensions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestExtractClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ExtractClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestExtractInterfaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ExtractInterface")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestExtractMethodConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ExtractMethod")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestFixInterpolatedVerbatimStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "FixInterpolatedVerbatimString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestFormattingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Formatting")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestFullyQualifyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "FullyQualify")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateComparisonOperatorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateComparisonOperators")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateConstructorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateConstructor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateDefaultConstructorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateDefaultConstructors")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateFromMembersAddConstructorParametersFromMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateFromMembers", "AddConstructorParametersFromMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateFromMembersGenerateConstructorFromMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateFromMembers", "GenerateConstructorFromMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateFromMembersGenerateEqualsAndGetHashCodeFromMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateFromMembers", "GenerateEqualsAndGetHashCodeFromMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateOverridesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateOverrides")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGenerateVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GenerateVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestGoToAdjacentMemberConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "GoToAdjacentMember")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestImplementAbstractClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ImplementAbstractClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestImplementInterfaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ImplementInterface")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestInitializeParameterConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "InitializeParameter")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestInlineMethodConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "InlineMethod")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestInteractiveConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Interactive")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestIntroduceUsingStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "IntroduceUsingStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestIntroduceVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "IntroduceVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestInvertConditionalConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "InvertConditional")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestInvertIfConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "InvertIf")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestInvertLogicalConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "InvertLogical")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestKeywordHighlightingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "KeywordHighlighting")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestLineSeparatorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "LineSeparators")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestMakeLocalFunctionStaticConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "MakeLocalFunctionStatic")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestMakeMemberStaticConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "MakeMemberStatic")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestMakeRefStructConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "MakeRefStruct")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestMakeTypeAbstractConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "MakeTypeAbstract")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestMoveDeclarationNearReferenceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "MoveDeclarationNearReference")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestMoveToNamespaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "MoveToNamespace")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestNameTupleElementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "NameTupleElement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestNavigateToConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "NavigateTo")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestOrganizingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Organizing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestPullMemberUpConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "PullMemberUp")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestQuickInfoConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "QuickInfo")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestRefactoringHelpersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "RefactoringHelpers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestRemoveUnnecessaryCastConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "RemoveUnnecessaryCast")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestRemoveUnusedLocalFunctionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "RemoveUnusedLocalFunction")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestRemoveUnusedVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "RemoveUnusedVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestRenameConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Rename")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestReorderParametersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ReorderParameters")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestReplaceDefaultLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ReplaceDefaultLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestReplaceDocCommentTextWithTagConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ReplaceDocCommentTextWithTag")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestReverseForStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "ReverseForStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSemanticsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Semantics")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSignatureHelpConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SignatureHelp")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSimplifyThisOrMeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SimplifyThisOrMe")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSimplifyTypeNamesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SimplifyTypeNames")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSplitCommentConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SplitComment")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSplitOrMergeIfStatementsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SplitOrMergeIfStatements")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSplitStringLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SplitStringLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSquigglesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Squiggles")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestStructureConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Structure")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSuggestionTagsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SuggestionTags")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestSymbolKeyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "SymbolKey")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestTextStructureNavigationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "TextStructureNavigation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestTodoCommentConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "TodoComment")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestTypeInferrerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "TypeInferrer")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUnsealClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UnsealClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUseExplicitTypeForConstConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UseExplicitTypeForConst")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUseExpressionBodyForLambdaConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UseExpressionBodyForLambda")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUseExpressionBodyRefactoringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UseExpressionBody", "Refactoring")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUseInterpolatedVerbatimStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UseInterpolatedVerbatimString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUseNamedArgumentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UseNamedArguments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUsePatternCombinatorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UsePatternCombinators")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUsePatternMatchingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "UsePatternMatching")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Utilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestWorkspacesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Workspaces")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTestWrappingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharpTest", "Wrapping")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpTextStructureNavigationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp", "TextStructureNavigation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesCSharpWpfConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "CSharp.Wpf")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesChangeSignatureConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "ChangeSignature")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesCodeActionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "CodeActions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesDiagnosticsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "Diagnostics")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesMoveToNamespaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "MoveToNamespace")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesMoveTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "MoveType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesNamingStylesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "NamingStyles")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesDiagnosticsTestUtilitiesSplitCommentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "DiagnosticsTestUtilities", "SplitComments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesTextConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "Text")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function EditorFeaturesXunitHookConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "EditorFeatures", "XunitHook")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ExpressionEvaluatorCoreSourceFunctionResolverConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "ExpressionEvaluator", "Core", "Source", "FunctionResolver")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ExpressionEvaluatorCoreTestExpressionCompilerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "ExpressionEvaluator", "Core", "Test", "ExpressionCompiler")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ExpressionEvaluatorCoreTestFunctionResolverConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "ExpressionEvaluator", "Core", "Test", "FunctionResolver")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ExpressionEvaluatorCSharpSourceResultProviderConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "ExpressionEvaluator", "CSharp", "Source", "ResultProvider")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ExpressionEvaluatorCSharpTestResultProviderConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "ExpressionEvaluator", "CSharp", "Test", "ResultProvider")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddAnonymousTypeMemberNameConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddAnonymousTypeMemberName")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddDebuggerDisplayConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddDebuggerDisplay")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddFileBannerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddFileBanner")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddImportConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddImport")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddMissingReferenceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddMissingReference")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddObsoleteAttributeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddObsoleteAttribute")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddPackageConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddPackage")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAddParameterConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AddParameter")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAliasAmbiguousTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AliasAmbiguousType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableAssignOutParametersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "AssignOutParameters")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableBraceCompletionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "BraceCompletion")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableChangeSignatureConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ChangeSignature")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeCleanupConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeCleanup")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesAddExplicitCastConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "AddExplicitCast")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesConditionalExpressionInStringInterpolationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "ConditionalExpressionInStringInterpolation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesConvertToAsyncConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "ConvertToAsync")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesFixReturnTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "FixReturnType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesGenerateEnumMemberConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "GenerateEnumMember")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesGenerateMethodConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "GenerateMethod")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesGenerateTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "GenerateType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesHideBaseConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "HideBase")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesIteratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "Iterator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesMakeStatementAsynchronousConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "MakeStatementAsynchronous")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesNullableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "Nullable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesRemoveInKeywordConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "RemoveInKeyword")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesRemoveNewModifierConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "RemoveNewModifier")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesSuppressionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "Suppression")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeFixesUseInterpolatedVerbatimStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeFixes", "UseInterpolatedVerbatimString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCodeLensConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CodeLens")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableCommentSelectionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "CommentSelection")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConflictMarkerResolutionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConflictMarkerResolution")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertAnonymousTypeToClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertAnonymousTypeToClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertAutoPropertyToFullPropertyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertAutoPropertyToFullProperty")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertBetweenRegularAndVerbatimStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertBetweenRegularAndVerbatimString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertCastConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertCast")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertForEachToForConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertForEachToFor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertForToForEachConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertForToForEach")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertIfToSwitchConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertIfToSwitch")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertNumericLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertNumericLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertToInterpolatedStringConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertToInterpolatedString")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableConvertTupleToStructConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ConvertTupleToStruct")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableDebuggingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "Debugging")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableDiagnosticsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "Diagnostics")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableDisambiguateSameVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "DisambiguateSameVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableDocumentationCommentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "DocumentationComments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableDocumentHighlightingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "DocumentHighlighting")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableEmbeddedLanguagesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "EmbeddedLanguages")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableEncapsulateFieldConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "EncapsulateField")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableExternalAccessPythiaConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ExternalAccess", "Pythia")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableExtractInterfaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ExtractInterface")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableFullyQualifyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "FullyQualify")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateConstructorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateConstructor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateConstructorFromMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateConstructorFromMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateEqualsAndGetHashCodeFromMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateEqualsAndGetHashCodeFromMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateMemberGenerateDefaultConstructorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateMember", "GenerateDefaultConstructors")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateMemberGenerateEnumMemberConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateMember", "GenerateEnumMember")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateMemberGenerateParameterizedMemberConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateMember", "GenerateParameterizedMember")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateMemberGenerateVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateMember", "GenerateVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateTypeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateType")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGenerateVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GenerateVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableGoToDefinitionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "GoToDefinition")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableImplementAbstractClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ImplementAbstractClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableImplementInterfaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ImplementInterface")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableInitializeParameterConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "InitializeParameter")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableInlineHintsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "InlineHints")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableInternalUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "InternalUtilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableIntroduceUsingStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "IntroduceUsingStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableIntroduceVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "IntroduceVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableInvertConditionalConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "InvertConditional")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableInvertIfConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "InvertIf")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableInvertLogicalConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "InvertLogical")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableLanguageServicesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "LanguageServices")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMakeLocalFunctionStaticConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MakeLocalFunctionStatic")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMakeMemberStaticConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MakeMemberStatic")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMakeMethodAsynchronousConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MakeMethodAsynchronous")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMakeMethodSynchronousConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MakeMethodSynchronous")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMakeRefStructConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MakeRefStruct")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMakeTypeAbstractConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MakeTypeAbstract")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMetadataAsSourceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MetadataAsSource")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMoveDeclarationNearReferenceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MoveDeclarationNearReference")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableMoveToNamespaceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "MoveToNamespace")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableNameTupleElementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "NameTupleElement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableNavigateToConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "NavigateTo")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableNavigationBarConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "NavigationBar")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableOrganizingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "Organizing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableQuickInfoConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "QuickInfo")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableRemoveAsyncModifierConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "RemoveAsyncModifier")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableRemoveUnusedLocalFunctionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "RemoveUnusedLocalFunction")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableRemoveUnusedVariableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "RemoveUnusedVariable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableReplaceDefaultLiteralConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ReplaceDefaultLiteral")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableReplaceDocCommentTextWithTagConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ReplaceDocCommentTextWithTag")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableReplaceMethodWithPropertyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ReplaceMethodWithProperty")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableReplacePropertyWithMethodsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ReplacePropertyWithMethods")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableReverseForStatementConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "ReverseForStatement")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableSignatureHelpConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "SignatureHelp")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableSimplifyThisOrMeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "SimplifyThisOrMe")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableSimplifyTypeNamesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "SimplifyTypeNames")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableSolutionCrawlerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "SolutionCrawler")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableSpellCheckConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "SpellCheck")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableSplitOrMergeIfStatementsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "SplitOrMergeIfStatements")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableStructureConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "Structure")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableTodoCommentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "TodoComments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUnsealClassConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UnsealClass")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUpdateProjectToAllowUnsafeConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UpdateProjectToAllowUnsafe")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUpgradeProjectConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UpgradeProject")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUseAutoPropertyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UseAutoProperty")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUseExplicitTypeForConstConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UseExplicitTypeForConst")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUseExpressionBodyConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UseExpressionBody")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUseExpressionBodyForLambdaConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UseExpressionBodyForLambda")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUseLocalFunctionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UseLocalFunction")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUseNamedArgumentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UseNamedArguments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUsePatternCombinatorsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UsePatternCombinators")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableUsePatternMatchingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "UsePatternMatching")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesCSharpPortableWrappingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "CSharp", "Portable", "Wrapping")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesLanguageServerProtocolUnitTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "LanguageServer", "ProtocolUnitTests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function FeaturesLsifGeneratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Features", "Lsif", "Generator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function InteractiveCsiConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Interactive", "Csi")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function InteractiveHostInteractiveCoreConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Interactive", "Host", "Interactive", "Core")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function InteractiveHostProcessConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Interactive", "HostProcess")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function InteractiveHostTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Interactive", "HostTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ScriptingCoreTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Scripting", "CoreTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ScriptingCoreTestDesktopConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Scripting", "CoreTest.Desktop")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ScriptingCoreTestUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Scripting", "CoreTestUtilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ScriptingCSharpConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Scripting", "CSharp")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ScriptingCSharpTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Scripting", "CSharpTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ScriptingCSharpTestDesktopConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Scripting", "CSharpTest.Desktop")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function TestDiagnosticsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Test", "Diagnostics")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function TestPdbUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Test", "PdbUtilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function TestPerfStackDepthTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Test", "Perf", "StackDepthTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function TestPerfTestsHelloworldConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Test", "Perf", "Tests", "Helloworld")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function TestPerfUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Test", "Perf", "Utilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function TestSharedConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Test", "Shared")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsAnalyzerRunnerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "AnalyzerRunner")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsBuildActionTelemetryTableConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "BuildActionTelemetryTable")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsBuildBossConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "BuildBoss")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsBuildValidatorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "BuildValidator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsExternalAccessApexConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "ExternalAccess", "Apex")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsExternalAccessDebuggerConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "ExternalAccess", "Debugger")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsExternalAccessFSharpTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "ExternalAccess", "FSharpTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsExternalAccessRazorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "ExternalAccess", "Razor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsIdeBenchmarksConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "IdeBenchmarks")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsIdeCoreBenchmarksConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "IdeCoreBenchmarks")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsPrepareTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "PrepareTests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsRoslynPublishConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "RoslynPublish")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsSourceCompilerGeneratorToolsSourceBoundTreeGeneratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "Source", "CompilerGeneratorTools", "Source", "BoundTreeGenerator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsSourceCompilerGeneratorToolsSourceCSharpErrorFactsGeneratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "Source", "CompilerGeneratorTools", "Source", "CSharpErrorFactsGenerator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsSourceCompilerGeneratorToolsSourceCSharpSyntaxGeneratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "Source", "CompilerGeneratorTools", "Source", "CSharpSyntaxGenerator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function ToolsSourceCompilerGeneratorToolsSourceIOperationGeneratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Tools", "Source", "CompilerGeneratorTools", "Source", "IOperationGenerator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioCodeLensConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "CodeLens")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioCSharpTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "CSharp", "Test")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioIntegrationTestIntegrationServiceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "IntegrationTest", "IntegrationService")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioIntegrationTestIntegrationTestsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "IntegrationTest", "IntegrationTests")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioIntegrationTestTestSetupConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "IntegrationTest", "TestSetup")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioLiveShareImplConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "LiveShare", "Impl")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioLiveShareTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "LiveShare", "Test")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioRazorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "Razor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioVisualStudioDiagnosticsToolWindowConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "VisualStudioDiagnosticsToolWindow")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function VisualStudioXamlImplConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "VisualStudio", "Xaml", "Impl")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCoreDesktopConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Core", "Desktop")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCoreMsBuildHostMefConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Core", "MSBuild", "Host", "Mef")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableCaseCorrectionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "CaseCorrection")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableClassificationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Classification")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableCodeCleanupConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "CodeCleanup")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableCodeStyleConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "CodeStyle")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableCompositionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Composition")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableDiagnosticsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Diagnostics")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableEditingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Editing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableEmbeddedLanguagesLanguageServicesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "EmbeddedLanguages", "LanguageServices")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableExtensionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Extensions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableExternalAccessPythiaApiConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "ExternalAccess", "Pythia", "Api")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableFindSymbolsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "FindSymbols")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableFormattingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Formatting")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableIndentationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Indentation")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableLanguageServicesSemanticsFactsServiceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "LanguageServices", "SemanticsFactsService")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableLinkedFilesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "LinkedFiles")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableOrganizeImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "OrganizeImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableRecommendationsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Recommendations")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableRenameConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Rename")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableSemanticModelReuseConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "SemanticModelReuse")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableSerializationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Serialization")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpPortableWorkspaceLanguageServicesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharp", "Portable", "Workspace", "LanguageServices")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesCSharpTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "CSharpTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesDesktopTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "DesktopTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesMsBuildTestConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "MSBuildTest")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesRemoteRazorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Remote", "Razor")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesRemoteServiceHubExternalAccessPythiaApiConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Remote", "ServiceHub", "ExternalAccess", "Pythia", "Api")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesRemoteServiceHubExternalAccessRazorApiConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Remote", "ServiceHub", "ExternalAccess", "Razor", "Api")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesRemoteServiceHubExternalAccessUnitTestingApiConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Remote", "ServiceHub", "ExternalAccess", "UnitTesting", "Api")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesRemoteServiceHubHostConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "Remote", "ServiceHub", "Host")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreCodeStyleConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "CodeStyle")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreCollectionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Collections")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreDiagnosticsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Diagnostics")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreEditingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Editing")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreEmbeddedLanguagesCommonConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "EmbeddedLanguages", "Common")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreEmbeddedLanguagesVirtualCharsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "EmbeddedLanguages", "VirtualChars")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreFadingConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Fading")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreFlowAnalysisConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "FlowAnalysis")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreHelpersRemoveUnnecessaryImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Helpers", "RemoveUnnecessaryImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreLogConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Log")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreNamingStylesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "NamingStyles")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreObjectPoolsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "ObjectPools")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreOptionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Options")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreServicesPrecedenceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Services", "Precedence")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreServicesSelectedMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Services", "SelectedMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreServicesSemanticFactsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Services", "SemanticFacts")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreServicesSyntaxFactsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Services", "SyntaxFacts")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreSimplificationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "Simplification")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreSystemTextConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "System.Text")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCoreTestHooksConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "Core", "TestHooks")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpCodeStyleConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "CodeStyle")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpEmbeddedLanguagesVirtualCharsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "EmbeddedLanguages", "VirtualChars")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpHelpersRemoveUnnecessaryImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "Helpers", "RemoveUnnecessaryImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpServicesPrecedenceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "Services", "Precedence")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpServicesSelectedMembersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "Services", "SelectedMembers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpServicesSemanticFactsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "Services", "SemanticFacts")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpSimplificationConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "Simplification")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsCompilerCSharpUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Compiler", "CSharp", "Utilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreCodeFixesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "CodeFixes")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreEmbeddedLanguagesVirtualCharsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "EmbeddedLanguages", "VirtualChars")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreExtensionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "Extensions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreHelpersConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "Helpers")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesAddImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "AddImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesCommandLineConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "CommandLine")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesGeneratedCodeRecognitionConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "GeneratedCodeRecognition")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesMoveDeclarationNearReferenceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "MoveDeclarationNearReference")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesRemoveUnnecessaryImportsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "RemoveUnnecessaryImports")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesReplaceDiscardDeclarationsWithAssignmentsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "ReplaceDiscardDeclarationsWithAssignments")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesSemanticsFactsServiceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "SemanticsFactsService")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesSymbolDeclarationServiceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "SymbolDeclarationService")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesSyntaxFactsServiceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "SyntaxFactsService")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesSyntaxGeneratorInternalExtensionsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "SyntaxGeneratorInternalExtensions")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLanguageServicesTypeInferenceServiceConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "LanguageServices", "TypeInferenceService")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreLogConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "Log")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreRenameAnnotationsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "Rename", "Annotations")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "Utilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreWorkspaceMefConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "Workspace", "Mef")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCoreWorkspaceServicesSemanticModelReuseConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "Core", "WorkspaceServices", "SemanticModelReuse")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCSharpEmbeddedLanguagesVirtualCharsConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "CSharp", "EmbeddedLanguages", "VirtualChars")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCSharpLightupConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "CSharp", "Lightup")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesSharedUtilitiesAndExtensionsWorkspaceCSharpUtilitiesConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "SharedUtilitiesAndExtensions", "Workspace", "CSharp", "Utilities")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

        <Trait("Category", "SkipWhenLiveUnitTesting")>
        <SkippableFact>
        Public Async Function WorkspacesTestSourceGeneratorConvertAsync() As Task
            Skip.If(String.IsNullOrEmpty(GetRoslynRootDirectory()), "Roslyn checkout not found")
            Assert.True(Await TestProcessDirectoryAsync(Path.Combine(GetRoslynRootDirectory(), "src", "Workspaces", "TestSourceGenerator")).ConfigureAwait(True), $"Failing file {_lastFileProcessed}")
        End Function

    End Class

End Namespace
