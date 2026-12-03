' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Xml

Public Module ConvertProjectFileUtilities

    ' where the converted files of a solution are put is, as a rule, the folder of the source with _vb added; a front end that is told another folder says here
    ' which source it is the result of
    Private ReadOnly s_sourceRootsOfTargets As New System.Collections.Concurrent.ConcurrentDictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>Says that the converted files of the source folder <paramref name="sourceRoot"/> are put in <paramref name="targetRoot"/>, which is not named like it.</summary>
    Public Sub RegisterSourceRoot(targetRoot As String, sourceRoot As String)
        s_sourceRootsOfTargets(Path.GetFullPath(targetRoot).TrimEnd(Path.DirectorySeparatorChar)) = Path.GetFullPath(sourceRoot).TrimEnd(Path.DirectorySeparatorChar)
    End Sub

    ''' <summary>The folder of the source that the converted files of <paramref name="solutionRoot"/> are the result of; Nothing when that is not known.</summary>
    Friend Function SourceRootOf(solutionRoot As String) As String
        If String.IsNullOrWhiteSpace(solutionRoot) Then
            Return Nothing
        End If
        Dim registered As String = Nothing
        If s_sourceRootsOfTargets.TryGetValue(Path.GetFullPath(solutionRoot).TrimEnd(Path.DirectorySeparatorChar), registered) Then
            Return registered
        End If
        Return If(solutionRoot.EndsWith("_vb", StringComparison.OrdinalIgnoreCase), solutionRoot.Substring(0, solutionRoot.Length - 3), Nothing)
    End Function

    Private ReadOnly s_compileChildNodeIgnoreList As New List(Of String)(
                {"AutoGen", "DesignTime", "DesignTimeSharedInput",
             "#whitespace"})

    Private ReadOnly s_cSProjectFile As XElement = <Project Sdk="Microsoft.NET.Sdk">
                                                       <PropertyGroup>
                                                           <TargetFramework>__TargetFramework__</TargetFramework>
                                                       </PropertyGroup>
                                                       <ItemGroup>
                                                           <Protobuf Include="..\Proto\count.proto" GrpcServices="Both" Link="count.proto"/>
                                                       </ItemGroup>
                                                       <ItemGroup>
                                                           <PackageReference Include="Microsoft.Extensions.Hosting" Version="3.1.4"/>
                                                           <PackageReference Include="Google.Protobuf" Version="3.12.2"/>
                                                           <PackageReference Include="Grpc.Net.ClientFactory" Version="2.29.0"/>
                                                           <PackageReference Include="Grpc.Tools" Version="2.29.0" PrivateAssets="All"/>
                                                       </ItemGroup>
                                                   </Project>

    Private ReadOnly s_documentTopLevelIgnoreList As New List(Of String)(
            {"_DependentAssemblyVersionsFile",
             "_DependsOn",
             "_DotNetSdkVersionFile",
             "_NuGetRepackAssembly",
             "_OptimizedDependenciesDir",
             "AppendTargetFrameworkToOutputPath",
             "ApplyNgenOptimization",
             "AssemblyVersion",
             "Authors",
             "AutoGenerateAssemblyVersion",
             "AutoGenerateBindingRedirects",
             "AutomaticBindingRedirects",
             "CLSCompliant",
             "CodeAnalysisRuleSet",
             "Company",
             "CopyLocalLockFileAssemblies",
             "CreateVsixContainer",
             "DebugType",
             "DefaultLanguage",
             "DefineConstants",
             "DeployExtension",
             "Description",
             "Deterministic",
             "DevelopmentDependency",
             "DisableImplicitFrameworkReferences",
             "EnableDefaultItems",
             "ExcludeFromSourceBuild",
             "ExpectedDependency",
             "ExtensionInstallationFolder",
             "ExtensionInstallationRoot",
             "GenerateAssemblyInfo",
             "GenerateDependencyFile",
             "GenerateDocumentationFile",
             "GenerateMicrosoftCodeAnalysisCommitHashAttribute",
             "GeneratePerformanceSensitiveAttribute",
             "GeneratePkgDefFile",
             "ImplicitlyExpandNETStandardFacades",
             "Import",
             "IncludeAssemblyInVSIXContainer",
             "IncludeBuildOutput",
             "IncludeCopyLocalReferencesInVSIXContainer",
             "IncludeDebugSymbolsInLocalVSIXDeployment",
             "IncludeDebugSymbolsInVSIXContainer",
             "IsAnalyzer",
             "IsPackable",
             "IsShipping",
             "IsSourcePackage",
             "IsVisualStudioBuildPackage",
             "LargeAddressAware",
             "MinimumVisualStudioVersion",
             "NoStdLib",
             "Nullable",
             "NuspecPackageId",
             "OutputType",
             "PackageDescription",
             "PackageId",
             "PackageReleaseNotes",
             "Platform",
             "Platforms",
             "PlatformTarget",
             "Prefer32Bit",
             "Product",
             "ProduceReferenceAssembly",
             "ProjectExtensions",
             "ResolveAssemblyWarnOrErrorOnTargetArchitectureMismatch",
             "RoslynProjectType",
             "RuntimeIdentifier",
             "RuntimeIdentifiers",
             "ServerGarbageCollection",
             "ServiceHubAssemblyBasePath",
             "SignAssembly",
             "SkipTests",
             "StartupObject",
             "Target",
             "TargetFrameworks",
             "TargetsForTfmSpecificContentInPackage",
             "TargetVsixContainerName",
             "TieredCompilation",
             "UseAppHost",
             "UseCodebase",
             "UsePublicApiAnalyzers",
             "UserSecretsId",
             "UseVSHostingProcess",
             "UseWindowsForms",
             "MyType",
             "UseWpf",
             "Using",
             "UsingTask",
             "Version",
             "VisualStudioInsertionComponent",
             "Win32Manifest",
             "#whitespace"})

    Private ReadOnly s_embeddedResourceIgnoreList As New List(Of String)(
        {"Generator", "GenerateSource", "LogicalName",
         "ManifestResourceName", "MergeWithCTO", "Namespace",
         "SubType", "#whitespace"})

    Private ReadOnly s_itemGroupIgnoreList As New List(Of String)(
        {"AssemblyAttribute", "DotNetCliToolReference",
        "ExpectedDependency",
         "Folder", "FrameworkReference",
         "Import", "InternalsVisibleTo", "None",
         "NugetPackageToIncludeInVsix", "NukeExternalFiles",
         "NukeSpecificationFiles",
         "PackageReference", "Reference", "RestrictedInternalsVisibleTo",
         "Service", "SuggestedBindingRedirects", "UsingTask",
         "VSCTCompile", "VsdConfigXmlFiles",
         "VSIXSourceItem", "#whitespace"})

    Private _projectsToBeAdded As String = ""
    Private Function ChangeExtension(attributeValue As String, oldExtension As String, newExtension As String) As String
        Return If(attributeValue.EndsWith($".{oldExtension}", StringComparison.OrdinalIgnoreCase),
               Path.ChangeExtension(attributeValue, newExtension),
               attributeValue)
    End Function

    Private Sub ConvertProtoNode(projectSavePath As String, sourceFilePath As String, xmlNode As XmlNode, targetFramework As String)
        Dim basePath As String = New Uri(xmlNode.BaseURI).LocalPath
        If basePath <> sourceFilePath Then
            Stop
        End If

        Dim protoSourcePath As String = Path.Combine(Directory.GetParent(sourceFilePath).Parent.FullName, "Proto")

        If Not Directory.Exists(protoSourcePath) Then
            Exit Sub
        End If
        Dim protoDestinationPath As String = Path.Combine(Directory.GetParent(projectSavePath).FullName, "Proto")
        If Not Directory.Exists(protoDestinationPath) Then
            Directory.CreateDirectory(protoDestinationPath)
            Dim csProtoPath As String = Path.Combine(Directory.GetParent(projectSavePath).FullName, "CSProto")
            Directory.CreateDirectory(csProtoPath)
            File.WriteAllText(Path.Combine(csProtoPath, "CSProto.csproj"), s_cSProjectFile.ToString.Replace("__TargetFramework__", targetFramework, StringComparison.Ordinal))
        End If
        For Each fileName As String In Directory.GetFiles(protoSourcePath)
            CopyFileShared(fileName, Path.Combine(protoDestinationPath, Path.GetFileName(fileName)), overwrite:=True)
        Next
    End Sub

    Private Sub CopyFile(projectSavePath As String, sourceFilePath As String, partialPathWithFileName As String)
        If String.IsNullOrWhiteSpace(projectSavePath) OrElse
                String.IsNullOrWhiteSpace(sourceFilePath) OrElse
                String.IsNullOrWhiteSpace(partialPathWithFileName) Then
            Exit Sub
        End If
        Try
            Dim destFileNameWithPath As String = Path.Combine(projectSavePath, partialPathWithFileName)
            If destFileNameWithPath.IndexOfAny(Path.GetInvalidPathChars()) = -1 Then
                Exit Sub
            End If
            Directory.CreateDirectory(Path.GetDirectoryName(destFileNameWithPath))
            CopyFileShared(Path.Combine(New FileInfo(sourceFilePath).Directory.FullName, partialPathWithFileName), destFileNameWithPath, overwrite:=True)
        Catch ex As ObjectDisposedException
            Throw New OperationCanceledException(ex.Message, ex)
        Catch ex As Exception
            Throw
        End Try
    End Sub

    Friend Function DestinationFilePath(sourceDocumentFileNameWithPath As String, solutionRoot As String) As String
        If String.IsNullOrWhiteSpace(solutionRoot) Then
            Return String.Empty
        End If
        If sourceDocumentFileNameWithPath.Contains($".{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) Then
            Stop
        End If
        Dim basePath As String = If(SourceRootOf(solutionRoot), solutionRoot.Substring(0, solutionRoot.Length - 3))
        Dim subPathFromProject As String = Path.GetDirectoryName(sourceDocumentFileNameWithPath).Replace(basePath, "", StringComparison.OrdinalIgnoreCase).Trim(Path.DirectorySeparatorChar)
        Dim pathToSaveDirectory As String = Path.Combine(solutionRoot, subPathFromProject)
        If Not Directory.Exists(pathToSaveDirectory) Then
            Directory.CreateDirectory(pathToSaveDirectory)
        End If
        Return pathToSaveDirectory
    End Function

    Public Function ConvertProjectFile(sourceFilePath As String, projectSavePath As String, isProjectConversion As Boolean) As String
        If String.IsNullOrWhiteSpace(sourceFilePath) Then
            Throw New ArgumentException($"'{sourceFilePath}' cannot be null or whitespace", NameOf(sourceFilePath))
        End If

        If String.IsNullOrWhiteSpace(projectSavePath) Then
            Throw New ArgumentException($"'{projectSavePath}' cannot be null or whitespace", NameOf(sourceFilePath))
        End If

        Dim xmlDoc As New XmlDocument With {
            .PreserveWhitespace = True
        }
        xmlDoc.Load(sourceFilePath)
        If IsLegacyProject(xmlDoc) Then
            ' an old style project is written as an SDK project for the newest .NET, which is what the rest of this does
            xmlDoc = ConvertLegacyProject(xmlDoc, sourceFilePath, NewestInstalledFramework())
        End If
        Dim root As XmlNode
        Dim isDocument As Boolean
        If xmlDoc.DocumentElement IsNot Nothing AndAlso xmlDoc.DocumentElement.Name.Equals("Project", StringComparison.OrdinalIgnoreCase) Then
            root = xmlDoc.DocumentElement
            isDocument = True
        Else
            root = xmlDoc.FirstChild
            isDocument = False
        End If
        ' any SDK will do: Microsoft.NET.Sdk and its Web, Razor and WindowsDesktop kin, and the ones of MSBuild SDKs such as Microsoft.Build.NoTargets, which have
        ' no code but a project file all the same
        Dim sdk As String = If(root.Attributes("Sdk")?.Value, If(root.Attributes.Count > 0, root.Attributes(0).Value, ""))
        If root.Attributes.Count = 0 OrElse String.IsNullOrWhiteSpace(sdk) Then
            CurrentPrompts.Ask($"Project {sourceFilePath} is not an SDK project, the project file will not be converted!", "Project Conversion Issue", PromptButtons.Ok, PromptIcon.Information)
            Return ""
        End If
        Dim basePath As String = DestinationFilePath(sourceFilePath, projectSavePath)

        Dim nodesToBeRemoved As New List(Of (PropertyIndex As Integer, ChildIndex As Integer))
        Dim assemblyNameIndex As Integer = -1
        Dim rootNamespaceParentNodeIndex As Integer = -1
        If isDocument Then
            Dim targetFramework As String = String.Empty
            If xmlDoc.DocumentElement.HasChildNodes Then
                For index As Integer = 0 To xmlDoc.DocumentElement.ChildNodes.Count - 1
                    If s_documentTopLevelIgnoreList.Contains(xmlDoc.DocumentElement.ChildNodes(index).Name, StringComparer.OrdinalIgnoreCase) Then
                        ' No change necessary
                        Continue For
                    End If
                    Select Case xmlDoc.DocumentElement.ChildNodes(index).Name
                        Case "PropertyGroup"
                            For childIndex As Integer = 0 To xmlDoc.DocumentElement.ChildNodes(index).ChildNodes.Count - 1
                                Dim propertyGroupChildNode As XmlNode = xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex)
                                If propertyGroupChildNode.Name = "DefineConstants" AndAlso Not propertyGroupChildNode.InnerText.Contains("$(", StringComparison.Ordinal) Then
                                    ' C# takes the empty name after a trailing semicolon (DEBUG;), vbc does not
                                    propertyGroupChildNode.InnerText = String.Join(";", propertyGroupChildNode.InnerText.Split(";"c).Select(Function(c As String) c.Trim).Where(Function(c As String) c.Length > 0))
                                End If
                                If s_documentTopLevelIgnoreList.Contains(propertyGroupChildNode.Name, StringComparer.OrdinalIgnoreCase) Then
                                    Continue For
                                    ' No change necessary
                                End If
                                Select Case propertyGroupChildNode.Name
                                    Case "AllowUnsafeBlocks", "NoWarn", "WarningsAsErrors"
                                        If childIndex > 0 AndAlso xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex - 1).Name = "#whitespace" Then
                                            nodesToBeRemoved.Add((index, childIndex - 1))
                                        End If
                                        nodesToBeRemoved.Add((index, childIndex))
                                    Case "LangVersion"
                                        If Not (propertyGroupChildNode.InnerText.Equals("latest", StringComparison.OrdinalIgnoreCase) OrElse
                                                propertyGroupChildNode.InnerText.Equals("default", StringComparison.OrdinalIgnoreCase) OrElse
                                                propertyGroupChildNode.InnerText.StartsWith("$", StringComparison.OrdinalIgnoreCase)) Then
                                            propertyGroupChildNode.InnerText = propertyGroupChildNode.InnerText.Replace(propertyGroupChildNode.InnerText, "latest", StringComparison.OrdinalIgnoreCase)
                                        End If
                                    Case "#comment"
                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).InnerText = propertyGroupChildNode.InnerText.Replace(".cs", ".vb", StringComparison.OrdinalIgnoreCase)
                                    Case "TargetFramework"
                                        targetFramework = xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).InnerText
                                    Case "AssemblyName"
                                        rootNamespaceParentNodeIndex = index
                                        assemblyNameIndex = childIndex
                                    Case "RootNamespace"
                                        ' the namespaces in the files are complete, a root namespace would be put in front of all of them
                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).InnerText = ""
                                    Case Else
                                        ' propertyGroupChildNode.Name
                                        Stop
                                End Select
                            Next childIndex
                        Case "ItemGroup"
                            For childIndex As Integer = 0 To xmlDoc.DocumentElement.ChildNodes(index).ChildNodes.Count - 1
                                Dim xmlNode As XmlNode = xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex)
                                If s_itemGroupIgnoreList.Contains(xmlNode.Name, StringComparer.OrdinalIgnoreCase) Then
                                    ' No change necessary
                                    Continue For
                                End If
                                Select Case xmlNode.Name
                                    Case "#comment"
                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).InnerText = xmlNode.InnerText.Replace(".cs", ".vb", StringComparison.OrdinalIgnoreCase)
                                    Case "Compile"
                                        Dim compileValue As String = ""
                                        For k As Integer = 0 To xmlNode.Attributes.Count - 1
                                            compileValue = xmlNode.Attributes(k).Value
                                            xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).Attributes(k).Value = ChangeExtension(compileValue, "cs", "vb")
                                        Next
                                        For k As Integer = 0 To xmlNode.ChildNodes.Count - 1
                                            If s_compileChildNodeIgnoreList.Contains(xmlNode.ChildNodes(k).Name, StringComparer.OrdinalIgnoreCase) Then
                                                ' No change necessary
                                                Continue For
                                            End If
                                            Select Case xmlNode.ChildNodes(k).Name
                                                Case "DependentUpon"
                                                    Dim dependentUponNodeValue As String = xmlNode.ChildNodes(k).ChildNodes(0).Value
                                                    If dependentUponNodeValue.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).ChildNodes(k).ChildNodes(0).Value = ChangeExtension(dependentUponNodeValue, "cs", "vb")
                                                    Else
                                                        CopyFile(basePath, sourceFilePath, Path.Combine(Path.GetDirectoryName(compileValue), dependentUponNodeValue))
                                                    End If
                                                Case "Link"
                                                    Dim linkFileValue As String = xmlNode.ChildNodes(k).ChildNodes(0).Value
                                                    If linkFileValue.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).ChildNodes(k).ChildNodes(0).Value = ChangeExtension(linkFileValue, "cs", "vb")
                                                    End If
                                                Case Else
                                                    ' xmlNode.ChildNodes(k).Name
                                                    Stop
                                            End Select
                                        Next k
                                    Case "Resource"
                                        For Each a As XmlAttribute In xmlNode.Attributes
                                            CopyFile(basePath, sourceFilePath, a.Value)
                                        Next
                                    Case "PublicAPI"
                                        For Each a As XmlAttribute In xmlNode.Attributes
                                            If a.Name.Equals("Include", StringComparison.OrdinalIgnoreCase) Then
                                                CopyFile(basePath, sourceFilePath, a.Value)
                                            End If
                                        Next
                                    Case "EmbeddedResource"
                                        If xmlNode.Attributes(0).Value.EndsWith(".resx", StringComparison.OrdinalIgnoreCase) Then
                                            CopyFile(basePath, sourceFilePath, xmlNode.Attributes(0).Value)
                                        End If
                                        For k As Integer = 0 To xmlNode.ChildNodes.Count - 1
                                            If s_embeddedResourceIgnoreList.Contains(xmlNode.ChildNodes(k).Name, StringComparer.OrdinalIgnoreCase) Then
                                                ' No change necessary
                                                Continue For
                                            End If
                                            Select Case xmlNode.ChildNodes(k).Name
                                                Case "DependentUpon", "CopyToOutputDirectory"
                                                    For l As Integer = 0 To xmlNode.ChildNodes(k).ChildNodes.Count - 1
                                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).ChildNodes(k).ChildNodes(l).Value = ChangeExtension(xmlNode.ChildNodes(k).ChildNodes(l).Value, "cs", "vb")
                                                    Next l
                                                Case Else
                                                    ' xmlNode.ChildNodes(k).Name
                                                    Stop
                                            End Select
                                        Next k
                                    Case "Content"
                                        CopyFile(basePath, sourceFilePath, xmlNode.Attributes(0).Value)
                                    Case "ProjectReference"
                                        xmlDoc.DocumentElement.ChildNodes(index).ChildNodes(childIndex).Attributes(0).Value = xmlNode.Attributes(0).Value.Replace(".csproj", ".vbproj", StringComparison.OrdinalIgnoreCase)
                                    Case "Protobuf"
                                        ConvertProtoNode(basePath, sourceFilePath, xmlNode, targetFramework)
                                        _projectsToBeAdded = $"Project(""{{9A19103F-16F7-4668-BE54-9A1E7A4F7556}}"") = ""CSProto"", ""CSProto\CSProto.csproj"", ""{{{Guid.NewGuid.ToString.ToUpperInvariant}}}""{vbCrLf}EndProject{vbCrLf}"
                                        Dim elem As XmlElement = xmlDoc.CreateElement("ProjectReference", xmlDoc.DocumentElement.NamespaceURI)
                                        elem.SetAttribute("Include", "..\CSProto\CSProto.csproj")
                                        Dim y As XmlNode = xmlDoc.GetElementsByTagName("Protobuf")(0)
                                        y.ParentNode.ReplaceChild(elem, y)
                                    Case Else
                                        ' xmlNode.Name
                                        Stop
                                End Select
                            Next childIndex
                        Case "#comment"
                            xmlDoc.DocumentElement.ChildNodes(index).Value = xmlDoc.DocumentElement.ChildNodes(index).Value.Replace(".cs", ".vb", StringComparison.OrdinalIgnoreCase)
                        Case Else
                            ' xmlDoc.DocumentElement.ChildNodes(index).Name
                            Stop
                    End Select
                Next index
                If nodesToBeRemoved.Count > 0 Then
                    For index As Integer = nodesToBeRemoved.Count - 1 To 0 Step -1
                        xmlDoc.DocumentElement.ChildNodes(nodesToBeRemoved(index).PropertyIndex).RemoveChild(xmlDoc.DocumentElement.ChildNodes(nodesToBeRemoved(index).PropertyIndex).ChildNodes(nodesToBeRemoved(index).ChildIndex))
                    Next
                End If
            End If
        Else
            If xmlDoc.FirstChild.HasChildNodes Then
                For index As Integer = 0 To xmlDoc.FirstChild.ChildNodes.Count - 1
                    If s_documentTopLevelIgnoreList.Contains(xmlDoc.FirstChild.ChildNodes(index).Name, StringComparer.OrdinalIgnoreCase) Then
                        ' No change necessary
                        Continue For
                    End If
                    Select Case xmlDoc.FirstChild.ChildNodes(index).Name
                        Case "PropertyGroup"
                            For childIndex As Integer = 0 To xmlDoc.FirstChild.ChildNodes(index).ChildNodes.Count - 1
                                Dim propertyGroupChildNode As XmlNode = xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex)
                                If s_documentTopLevelIgnoreList.Contains(propertyGroupChildNode.Name, StringComparer.OrdinalIgnoreCase) Then
                                    Continue For
                                    ' No change necessary
                                End If
                                Select Case propertyGroupChildNode.Name
                                    Case "AllowUnsafeBlocks", "NoWarn"
                                        If childIndex > 0 AndAlso xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex - 1).Name = "#whitespace" Then
                                            nodesToBeRemoved.Add((index, childIndex - 1))
                                        End If
                                        nodesToBeRemoved.Add((index, childIndex))
                                    Case "LangVersion"
                                        If Not (propertyGroupChildNode.InnerText.Equals("latest", StringComparison.OrdinalIgnoreCase) OrElse
                                       propertyGroupChildNode.InnerText.Equals("Default", StringComparison.OrdinalIgnoreCase) OrElse
                                       propertyGroupChildNode.InnerText.StartsWith("$", StringComparison.OrdinalIgnoreCase)) Then
                                            propertyGroupChildNode.InnerText = propertyGroupChildNode.InnerText.Replace(propertyGroupChildNode.InnerText, "latest", StringComparison.OrdinalIgnoreCase)
                                        End If
                                    Case "#comment"
                                        xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).InnerText = propertyGroupChildNode.InnerText.Replace(".cs", ".vb", StringComparison.OrdinalIgnoreCase)
                                    Case Else
                                        Stop
                                End Select
                            Next childIndex
                        Case "ItemGroup"
                            For childIndex As Integer = 0 To xmlDoc.FirstChild.ChildNodes(index).ChildNodes.Count - 1
                                Dim xmlNode As XmlNode = xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex)
                                If s_itemGroupIgnoreList.Contains(xmlDoc.Name, StringComparer.OrdinalIgnoreCase) Then
                                    Continue For
                                    ' No change necessary
                                End If
                                Select Case xmlNode.Name
                                    Case "#comment"
                                        xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).InnerText = xmlNode.InnerText.Replace(".cs", ".vb", StringComparison.OrdinalIgnoreCase)
                                    Case "Compile"
                                        Dim compileValue As String = ""
                                        For k As Integer = 0 To xmlNode.Attributes.Count - 1
                                            compileValue = xmlNode.Attributes(k).Value
                                            xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).Attributes(k).Value = ChangeExtension(compileValue, "cs", "vb")
                                        Next
                                        For k As Integer = 0 To xmlNode.ChildNodes.Count - 1
                                            If s_compileChildNodeIgnoreList.Contains(xmlNode.ChildNodes(k).Name, StringComparer.OrdinalIgnoreCase) Then
                                                ' No change necessary
                                                Continue For
                                            End If
                                            Select Case xmlNode.ChildNodes(k).Name
                                                Case "DependentUpon"
                                                    Dim dependentUponNodeValue As String = xmlNode.ChildNodes(k).ChildNodes(0).Value
                                                    If dependentUponNodeValue.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                                                        xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).ChildNodes(k).ChildNodes(0).Value = ChangeExtension(dependentUponNodeValue, "cs", "vb")
                                                    Else
                                                        CopyFile(basePath, sourceFilePath, Path.Combine(Path.GetDirectoryName(compileValue), dependentUponNodeValue))
                                                    End If
                                                Case "Link"
                                                    Dim linkFileValue As String = xmlNode.ChildNodes(k).ChildNodes(0).Value
                                                    If linkFileValue.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                                                        xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).ChildNodes(k).ChildNodes(0).Value = ChangeExtension(linkFileValue, "cs", "vb")
                                                    End If
                                                Case Else
                                                    Stop
                                            End Select
                                        Next k
                                    Case "Resource"
                                        For Each a As XmlAttribute In xmlNode.Attributes
                                            CopyFile(basePath, sourceFilePath, a.Value)
                                        Next
                                    Case "PublicAPI"
                                        For Each a As XmlAttribute In xmlNode.Attributes
                                            If a.Name.Equals("Include", StringComparison.OrdinalIgnoreCase) Then
                                                CopyFile(basePath, sourceFilePath, a.Value)
                                            End If
                                        Next
                                    Case "EmbeddedResource"
                                        If xmlNode.Attributes(0).Value.EndsWith(".resx", StringComparison.OrdinalIgnoreCase) Then
                                            CopyFile(basePath, sourceFilePath, xmlNode.Attributes(0).Value)
                                        End If
                                        For k As Integer = 0 To xmlNode.ChildNodes.Count - 1
                                            If s_embeddedResourceIgnoreList.Contains(xmlNode.ChildNodes(k).Name, StringComparer.OrdinalIgnoreCase) Then
                                                Continue For
                                            End If
                                            Select Case xmlNode.ChildNodes(k).Name
                                                Case "DependentUpon"
                                                    For l As Integer = 0 To xmlNode.ChildNodes(k).ChildNodes.Count - 1
                                                        xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).ChildNodes(k).ChildNodes(l).Value = ChangeExtension(xmlNode.ChildNodes(k).ChildNodes(l).Value, "cs", "vb")
                                                    Next l
                                                Case Else
                                                    Stop
                                            End Select
                                        Next k
                                    Case "Content"
                                        CopyFile(basePath, sourceFilePath, xmlNode.Attributes(0).Value)
                                    Case "ProjectReference"
                                        xmlDoc.FirstChild.ChildNodes(index).ChildNodes(childIndex).Attributes(0).Value = xmlNode.Attributes(0).Value.Replace(".csproj", ".vbproj", StringComparison.OrdinalIgnoreCase)
                                    Case Else
                                        Stop
                                End Select
                            Next childIndex
                        Case "#comment"
                            xmlDoc.FirstChild.ChildNodes(index).Value = xmlDoc.FirstChild.ChildNodes(index).Value.Replace(".cs", ".vb", StringComparison.OrdinalIgnoreCase)
                        Case Else
                            Stop
                    End Select
                Next index

                If nodesToBeRemoved.Count > 0 Then
                    For index As Integer = nodesToBeRemoved.Count - 1 To 0 Step -1
                        xmlDoc.FirstChild.ChildNodes(nodesToBeRemoved(index).PropertyIndex).RemoveChild(xmlDoc.FirstChild.ChildNodes(nodesToBeRemoved(index).PropertyIndex).ChildNodes(nodesToBeRemoved(index).ChildIndex))
                    Next
                End If
            End If
        End If
        If rootNamespaceParentNodeIndex < 0 AndAlso isDocument Then
            ' no AssemblyName was given, the options go into the first property group, or into one of their own
            For index As Integer = 0 To xmlDoc.DocumentElement.ChildNodes.Count - 1
                ' a group with a condition would only apply the options to some builds
                If xmlDoc.DocumentElement.ChildNodes(index).Name = "PropertyGroup" AndAlso xmlDoc.DocumentElement.ChildNodes(index).Attributes.Count = 0 Then
                    rootNamespaceParentNodeIndex = index
                    Exit For
                End If
            Next
            If rootNamespaceParentNodeIndex < 0 Then
                xmlDoc.DocumentElement.AppendChild(xmlDoc.CreateElement("PropertyGroup", xmlDoc.DocumentElement.NamespaceURI))
                rootNamespaceParentNodeIndex = xmlDoc.DocumentElement.ChildNodes.Count - 1
            End If
        End If
        Dim leadingXmlSpace As XmlNode = xmlDoc.CreateDocumentFragment()
        leadingXmlSpace.InnerXml = $"{vbCrLf}    "
        If rootNamespaceParentNodeIndex >= 0 AndAlso assemblyNameIndex >= 0 Then
            Dim newChild As XmlNode = xmlDoc.CreateElement("RootNamespace", xmlDoc.DocumentElement.NamespaceURI)
            xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex).InsertAfter(newChild, xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex).ChildNodes(assemblyNameIndex))
            xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex).InsertAfter(leadingXmlSpace, xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex).ChildNodes(assemblyNameIndex))
        End If
        If isDocument AndAlso rootNamespaceParentNodeIndex >= 0 AndAlso xmlDoc.SelectSingleNode("//RootNamespace") Is Nothing Then
            ' the namespaces of the C# files are complete, a root namespace (the name of the project, when there is none) would be put in front of them,
            ' and Global.Name, the resource names and the names of the types would no longer be those of the C# project
            AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), xmlDoc.CreateElement("RootNamespace", xmlDoc.DocumentElement.NamespaceURI))
        End If
        If isProjectConversion Then
            Dim newChild As XmlNode
            '<OptionCompare>Binary</OptionCompare>
            newChild = xmlDoc.CreateElement("OptionCompare", xmlDoc.DocumentElement.NamespaceURI)
            newChild.AppendChild(xmlDoc.CreateTextNode("Binary"))
            AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), newChild)
            '<OptionExplicit>Off</OptionExplicit>
            newChild = xmlDoc.CreateElement("OptionExplicit", xmlDoc.DocumentElement.NamespaceURI)
            newChild.AppendChild(xmlDoc.CreateTextNode("Off"))
            AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), newChild)
            '<OptionInfer>On</OptionInfer>
            newChild = xmlDoc.CreateElement("OptionInfer", xmlDoc.DocumentElement.NamespaceURI)
            newChild.AppendChild(xmlDoc.CreateTextNode("On"))
            AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), newChild)
            ' C# does not check integer arithmetic unless the project says so, VB checks it unless it is told not to (an implicit conversion in an expression tree is a checked one too)
            Dim checkedNode As XmlNode = xmlDoc.SelectSingleNode("//CheckForOverflowUnderflow")
            If xmlDoc.SelectSingleNode("//RemoveIntegerChecks") Is Nothing AndAlso (checkedNode Is Nothing OrElse Not checkedNode.InnerText.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)) Then
                newChild = xmlDoc.CreateElement("RemoveIntegerChecks", xmlDoc.DocumentElement.NamespaceURI)
                newChild.AppendChild(xmlDoc.CreateTextNode("true"))
                AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), newChild)
            End If
            '<OptionStrict>Off</OptionStrict>
            newChild = xmlDoc.CreateElement("OptionStrict", xmlDoc.DocumentElement.NamespaceURI)
            newChild.AppendChild(xmlDoc.CreateTextNode("Off"))
            AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), newChild)
        End If
        If isProjectConversion AndAlso rootNamespaceParentNodeIndex >= 0 AndAlso xmlDoc.SelectSingleNode("//UseWindowsForms") IsNot Nothing Then
            ' The designer hooks events up with AddHandler, which works, but the WinForms analyzers (WFO3011, WFO3012, and WFO1000 for a designable property) insist on
            ' WithEvents and Handles; CA1416 asks for the Windows platform attribute that GenerateAssemblyInfo=false does not write.
            Dim noWarn As XmlNode = xmlDoc.CreateElement("NoWarn", xmlDoc.DocumentElement.NamespaceURI)
            noWarn.AppendChild(xmlDoc.CreateTextNode("$(NoWarn);WFO1000;WFO3011;WFO3012;CA1416"))
            AppendIndented(xmlDoc.DocumentElement.ChildNodes(rootNamespaceParentNodeIndex), noWarn)
        End If
        If isProjectConversion AndAlso isDocument AndAlso xmlDoc.DocumentElement.ChildNodes.Cast(Of XmlNode).Any(Function(g As XmlNode) g.Name = "PropertyGroup" AndAlso g.ChildNodes.Cast(Of XmlNode).Any(Function(p As XmlNode) p.Name.Equals("UseWPF", StringComparison.OrdinalIgnoreCase) AndAlso p.InnerText.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))) Then
            ' the SDK makes App.xaml the application definition of a C# project, of a Visual Basic project it is Application.xaml, without it no Main is generated
            Dim sourceFolder As String = Path.GetDirectoryName(sourceFilePath)
            If File.Exists(Path.Combine(sourceFolder, "App.xaml")) AndAlso Not File.Exists(Path.Combine(sourceFolder, "Application.xaml")) Then
                Dim definitionGroup As XmlElement = xmlDoc.CreateElement("ItemGroup", xmlDoc.DocumentElement.NamespaceURI)
                Dim definition As XmlElement = xmlDoc.CreateElement("ApplicationDefinition", xmlDoc.DocumentElement.NamespaceURI)
                definition.SetAttribute("Include", "App.xaml")
                definitionGroup.AppendChild(definition)
                xmlDoc.DocumentElement.AppendChild(definitionGroup)
            End If
        End If
        If CurrentSettings.FrameworkUpgrade.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) OrElse CurrentSettings.NetFrameworkUpgrade.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) Then
            For Each frameworkNode As XmlNode In xmlDoc.SelectNodes("//TargetFramework | //TargetFrameworks")
                If Not frameworkNode.InnerText.Contains("$", StringComparison.Ordinal) Then
                    Dim after As String = UpgradeFrameworksForProject(xmlDoc, frameworkNode.InnerText)
                    frameworkNode.InnerText = after
                End If
            Next
        End If
        If Not String.IsNullOrWhiteSpace(basePath) Then
            xmlDoc.Save(Path.Combine(basePath, Path.GetFileName(sourceFilePath).Replace(".csproj", ".vbproj", StringComparison.OrdinalIgnoreCase)))
        End If
        Return _projectsToBeAdded
    End Function

    ''' <summary>
    ''' Adds an element to the end of a group on a line of its own, indented like the elements that are there (the whitespace at the start of the file is not what the group uses).
    ''' </summary>
    Private Sub AppendIndented(group As XmlNode, element As XmlNode)
        Dim document As XmlDocument = group.OwnerDocument
        Dim childIndent As String = "    "
        Dim firstElement As XmlNode = group.ChildNodes.Cast(Of XmlNode).FirstOrDefault(Function(n As XmlNode) n.NodeType = XmlNodeType.Element)
        Dim before As XmlNode = firstElement?.PreviousSibling
        If before IsNot Nothing AndAlso (before.NodeType = XmlNodeType.Whitespace OrElse before.NodeType = XmlNodeType.SignificantWhitespace) Then
            childIndent = before.Value.Substring(before.Value.LastIndexOf(vbLf, StringComparison.Ordinal) + 1)
        End If
        Dim closing As String = vbCrLf & "  "
        Dim groupBefore As XmlNode = group.PreviousSibling
        If groupBefore IsNot Nothing AndAlso (groupBefore.NodeType = XmlNodeType.Whitespace OrElse groupBefore.NodeType = XmlNodeType.SignificantWhitespace) Then
            closing = vbCrLf & groupBefore.Value.Substring(groupBefore.Value.LastIndexOf(vbLf, StringComparison.Ordinal) + 1)
        End If
        Dim last As XmlNode = group.LastChild
        If last IsNot Nothing AndAlso (last.NodeType = XmlNodeType.Whitespace OrElse last.NodeType = XmlNodeType.SignificantWhitespace) Then
            group.RemoveChild(last)
        End If
        group.AppendChild(document.CreateWhitespace(vbCrLf & childIndent))
        group.AppendChild(element)
        group.AppendChild(document.CreateWhitespace(closing))
    End Sub

End Module
