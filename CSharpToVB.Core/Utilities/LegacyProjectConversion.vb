' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Xml
Imports System.Xml.Linq

''' <summary>
''' An old style project file (the ones with the long list of every file, and no Sdk) is written as an SDK style project
''' for a recent .NET, the files it lists and the packages it uses are kept.
''' </summary>
Friend Module LegacyProjectConversion

    Private ReadOnly s_desktopReferences As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {"System.Windows.Forms"}
    Private ReadOnly s_wpfReferences As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase) From {"PresentationFramework", "PresentationCore", "WindowsBase"}

    ''' <summary>
    ''' Whether the document is the project of an old style project: a Project without an Sdk.
    ''' </summary>
    Friend Function IsLegacyProject(xmlDoc As XmlDocument) As Boolean
        Dim root As XmlElement = xmlDoc.DocumentElement
        Return root IsNot Nothing AndAlso root.Name.Equals("Project", StringComparison.OrdinalIgnoreCase) AndAlso
               root.Attributes("Sdk") Is Nothing AndAlso Not root.GetElementsByTagName("Import").Cast(Of XmlNode).Any(Function(n As XmlNode) n.Attributes?("Sdk") IsNot Nothing)
    End Function

    ''' <summary>
    ''' The target framework an old style project is written for, Nothing when the project is not an old style one.
    ''' </summary>
    Friend Function LegacyProjectTarget(projectFilePath As String) As String
        Try
            Dim xmlDoc As New XmlDocument
            xmlDoc.Load(projectFilePath)
            If Not IsLegacyProject(xmlDoc) Then
                Return Nothing
            End If
            Return XDocument.Parse(ConvertLegacyProject(xmlDoc, projectFilePath, NewestInstalledFramework()).OuterXml).Descendants("TargetFramework").FirstOrDefault()?.Value
        Catch ex As Exception When TypeOf ex Is XmlException OrElse TypeOf ex Is IOException
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' The SDK style project that does what the old style project does.
    ''' </summary>
    ''' <param name="targetFramework">The .NET the project is written for, for example net10.0.</param>
    Friend Function ConvertLegacyProject(legacy As XmlDocument, sourceFilePath As String, targetFramework As String) As XmlDocument
        Dim old As XDocument = XDocument.Parse(legacy.OuterXml)
        Dim groups As List(Of XElement) = old.Root.Elements().ToList()

        Dim projectProperty As Func(Of String, String) =
            Function(name As String) As String
                Dim candidates As IEnumerable(Of XElement) = groups.Where(Function(g As XElement) g.Name.LocalName = "PropertyGroup").
                    SelectMany(Function(g As XElement) g.Elements()).Where(Function(e As XElement) e.Name.LocalName = name)
                Dim plain As XElement = candidates.FirstOrDefault(Function(e As XElement) e.Parent.Attribute("Condition") Is Nothing)
                Return If(plain, candidates.FirstOrDefault())?.Value
            End Function

        Dim referenceNames As List(Of String) = groups.Where(Function(g As XElement) g.Name.LocalName = "ItemGroup").
            SelectMany(Function(g As XElement) g.Elements()).Where(Function(e As XElement) e.Name.LocalName = "Reference").
            Select(Function(e As XElement) ReferenceName(e)).ToList()
        Dim desktop As Boolean = referenceNames.Any(Function(r As String) s_desktopReferences.Contains(r))
        Dim wpf As Boolean = referenceNames.Any(Function(r As String) s_wpfReferences.Contains(r))

        Dim outputType As String = If(projectProperty("OutputType"), "Library")
        Dim assemblyName As String = If(projectProperty("AssemblyName"), Path.GetFileNameWithoutExtension(sourceFilePath))
        Dim startupObject As String = projectProperty("StartupObject")

        Dim propertyGroup As New XElement("PropertyGroup",
            New XElement("OutputType", outputType),
            New XElement("TargetFramework", If(desktop OrElse wpf, targetFramework & "-windows", targetFramework)),
            New XElement("AssemblyName", assemblyName))
        If Not String.IsNullOrWhiteSpace(startupObject) Then
            propertyGroup.Add(New XElement("StartupObject", startupObject))
        End If
        If desktop Then
            propertyGroup.Add(New XElement("UseWindowsForms", "true"))
            ' the C# has its own Main, there is no application framework to start it
            propertyGroup.Add(New XElement("MyType", "WindowsFormsWithCustomSubMain"))
        End If
        If wpf Then
            propertyGroup.Add(New XElement("UseWPF", "true"))
        End If
        ' the AssemblyInfo is a file of the project, and every file is listed
        propertyGroup.Add(New XElement("GenerateAssemblyInfo", "false"))
        propertyGroup.Add(New XElement("EnableDefaultItems", "false"))

        Dim files As New XElement("ItemGroup")
        Dim references As New XElement("ItemGroup")
        Dim packages As New XElement("ItemGroup")
        Dim projects As New XElement("ItemGroup")
        Dim packageNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

        For Each item As XElement In groups.Where(Function(g As XElement) g.Name.LocalName = "ItemGroup").SelectMany(Function(g As XElement) g.Elements())
            Dim include As String = item.Attribute("Include")?.Value
            Select Case item.Name.LocalName
                Case "Compile"
                    files.Add(FileItem("Compile", include, item, "DependentUpon", "Link"))
                Case "EmbeddedResource"
                    files.Add(FileItem("EmbeddedResource", include, item, "DependentUpon"))
                Case "Content"
                    files.Add(FileItem("Content", include, item, "CopyToOutputDirectory", "Link"))
                Case "None"
                    If include IsNot Nothing AndAlso Not Path.GetFileName(include).Equals("packages.config", StringComparison.OrdinalIgnoreCase) Then
                        files.Add(FileItem("None", include, item, "Generator", "LastGenOutput", "DependentUpon", "CopyToOutputDirectory"))
                    End If
                Case "ProjectReference"
                    projects.Add(New XElement("ProjectReference", New XAttribute("Include", include)))
                Case "PackageReference"
                    If packageNames.Add(include) Then
                        packages.Add(New XElement("PackageReference", New XAttribute("Include", include), New XAttribute("Version", If(item.Attribute("Version")?.Value, item.Element(item.Name.Namespace + "Version")?.Value))))
                    End If
                Case "Reference"
                    Dim hint As String = item.Elements().FirstOrDefault(Function(e As XElement) e.Name.LocalName = "HintPath")?.Value
                    ' a reference to the framework comes with the framework, one to a package comes with the package
                    If Not String.IsNullOrWhiteSpace(hint) AndAlso hint.IndexOf("packages", StringComparison.OrdinalIgnoreCase) < 0 Then
                        references.Add(New XElement("Reference", New XAttribute("Include", ReferenceName(item)), New XElement("HintPath", hint)))
                    End If
            End Select
        Next

        Dim packagesConfig As String = Path.Combine(Path.GetDirectoryName(sourceFilePath), "packages.config")
        If File.Exists(packagesConfig) Then
            Try
                For Each package As XElement In XDocument.Load(packagesConfig).Descendants("package")
                    Dim id As String = package.Attribute("id")?.Value
                    If id IsNot Nothing AndAlso Not String.Equals(package.Attribute("developmentDependency")?.Value, "true", StringComparison.OrdinalIgnoreCase) AndAlso packageNames.Add(id) Then
                        packages.Add(New XElement("PackageReference", New XAttribute("Include", id), New XAttribute("Version", package.Attribute("version")?.Value)))
                    End If
                Next
            Catch ex As XmlException
                ' a packages.config that can't be read adds no packages
            End Try
        End If

        Dim project As New XElement("Project", New XAttribute("Sdk", "Microsoft.NET.Sdk"), propertyGroup)
        For Each itemGroup As XElement In {files, references, packages, projects}
            If itemGroup.HasElements Then
                project.Add(itemGroup)
            End If
        Next
        Dim result As New XmlDocument With {.PreserveWhitespace = True}
        result.LoadXml(project.ToString())
        Return result
    End Function

    Private Function ReferenceName(reference As XElement) As String
        Dim include As String = If(reference.Attribute("Include")?.Value, "")
        Dim comma As Integer = include.IndexOf(","c)
        Return If(comma >= 0, include.Substring(0, comma), include).Trim()
    End Function

    Private Function FileItem(kind As String, include As String, source As XElement, ParamArray metadata() As String) As XElement
        Dim result As New XElement(kind, New XAttribute("Include", include))
        For Each name As String In metadata
            Dim value As XElement = source.Elements().FirstOrDefault(Function(e As XElement) e.Name.LocalName = name)
            If value IsNot Nothing Then
                result.Add(New XElement(name, value.Value))
            End If
        Next
        Return result
    End Function

End Module
