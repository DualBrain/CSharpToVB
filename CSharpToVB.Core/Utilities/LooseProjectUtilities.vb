Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions

''' <summary>
''' C# files that no project lists are often built by a script that gives the files to csc. A project file for the converted files
''' (and the script, written for the Visual Basic compiler) makes the result something that builds.
''' </summary>
Friend Module LooseProjectUtilities

    Friend NotInheritable Class CscBuild
        Friend ScriptPath As String
        Friend Files As New List(Of String)
        Friend References As New List(Of String)
        Friend Defines As New List(Of String)
        Friend Target As String = "exe"
        Friend OutputFile As String
        Friend AllowUnsafe As Boolean
        Friend OnFramework As Boolean
    End Class

    Private ReadOnly ScriptExtensions As String() = {".cmd", ".bat", ".ps1", ".sh"}

    ''' <summary>Splits a command line into its words, a word in quotes is one word.</summary>
    Friend Function SplitCommandLine(line As String) As List(Of String)
        Dim words As New List(Of String)
        Dim current As New StringBuilder
        Dim quoted As Boolean = False
        Dim started As Boolean = False
        For Each c As Char In line
            If c = """"c Then
                quoted = Not quoted
                started = True
            ElseIf Char.IsWhiteSpace(c) AndAlso Not quoted Then
                If started Then
                    words.Add(current.ToString())
                    current.Clear()
                    started = False
                End If
            Else
                current.Append(c)
                started = True
            End If
        Next
        If started Then
            words.Add(current.ToString())
        End If
        Return words
    End Function

    ''' <summary>The csc command lines of a script (a line that ends with ^ or ` continues on the next one).</summary>
    Friend Function ReadCscBuild(scriptPath As String) As CscBuild
        Dim lines As String() = File.ReadAllLines(scriptPath)
        Dim frameworkCompiler As Boolean = False
        Dim text As String = String.Join(vbLf, lines)
        frameworkCompiler = Regex.IsMatch(text, "Microsoft\.NET\\Framework", RegexOptions.IgnoreCase)
        Dim joined As New List(Of String)
        Dim pending As String = ""
        For Each line As String In lines
            Dim trimmed As String = line.TrimEnd()
            If trimmed.EndsWith("^", StringComparison.Ordinal) OrElse trimmed.EndsWith("`", StringComparison.Ordinal) OrElse trimmed.EndsWith("\", StringComparison.Ordinal) Then
                pending &= trimmed.Substring(0, trimmed.Length - 1) & " "
            Else
                joined.Add(pending & trimmed)
                pending = ""
            End If
        Next
        For Each line As String In joined
            Dim words As List(Of String) = SplitCommandLine(line)
            Dim compilerIndex As Integer = words.FindIndex(Function(w As String) Regex.IsMatch(w, "(^|[\\/%])(csc(\.exe)?|%CSC%)$", RegexOptions.IgnoreCase) OrElse w.Equals("%CSC%", StringComparison.OrdinalIgnoreCase) OrElse w.Equals("$CSC", StringComparison.OrdinalIgnoreCase))
            If compilerIndex < 0 OrElse compilerIndex > 2 Then
                Continue For
            End If
            Dim build As New CscBuild With {.ScriptPath = scriptPath, .OnFramework = frameworkCompiler}
            For Each word As String In words.Skip(compilerIndex + 1)
                If word.StartsWith("/", StringComparison.Ordinal) OrElse word.StartsWith("-", StringComparison.Ordinal) Then
                    Dim name As String = word.Substring(1)
                    Dim value As String = Nothing
                    Dim colon As Integer = name.IndexOf(":"c)
                    If colon >= 0 Then
                        value = name.Substring(colon + 1).Trim(""""c)
                        name = name.Substring(0, colon)
                    End If
                    Select Case name.ToLowerInvariant()
                        Case "target", "t"
                            build.Target = value
                        Case "out"
                            build.OutputFile = value
                        Case "r", "reference"
                            build.References.AddRange(value.Split(","c, ";"c).Where(Function(r As String) r.Length > 0))
                        Case "define", "d"
                            build.Defines.AddRange(value.Split(","c, ";"c).Where(Function(r As String) r.Length > 0))
                        Case "unsafe", "unsafe+"
                            build.AllowUnsafe = True
                    End Select
                ElseIf word.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) Then
                    build.Files.Add(word)
                End If
            Next
            If build.Files.Count > 0 Then
                Return build
            End If
        Next
        Return Nothing
    End Function

    ''' <summary>The text of a project file for the converted files of a csc build.</summary>
    Friend Function ProjectText(build As CscBuild, framework As String) As String
        Dim assemblyName As String = If(String.IsNullOrEmpty(build.OutputFile), Path.GetFileNameWithoutExtension(build.Files(0)), Path.GetFileNameWithoutExtension(build.OutputFile))
        Dim outputType As String = If(String.Equals(build.Target, "winexe", StringComparison.OrdinalIgnoreCase), "WinExe", If(String.Equals(build.Target, "library", StringComparison.OrdinalIgnoreCase), "Library", "Exe"))
        Dim targetFramework As String = If(build.OnFramework, "net48", If(String.IsNullOrEmpty(framework), "net8.0", framework))
        Dim usesWindowsForms As Boolean = build.References.Any(Function(r As String) r.StartsWith("System.Windows.Forms", StringComparison.OrdinalIgnoreCase)) OrElse String.Equals(build.Target, "winexe", StringComparison.OrdinalIgnoreCase)
        If usesWindowsForms AndAlso Not build.OnFramework AndAlso Not targetFramework.Contains("-windows", StringComparison.OrdinalIgnoreCase) Then
            targetFramework &= "-windows"
        End If
        Dim builder As New StringBuilder
        builder.AppendLine("<Project Sdk=""Microsoft.NET.Sdk"">")
        builder.AppendLine("  <PropertyGroup>")
        builder.AppendLine($"    <OutputType>{outputType}</OutputType>")
        builder.AppendLine($"    <TargetFramework>{targetFramework}</TargetFramework>")
        builder.AppendLine($"    <AssemblyName>{assemblyName}</AssemblyName>")
        builder.AppendLine("    <RootNamespace></RootNamespace>")
        builder.AppendLine("    <MyType>Empty</MyType>")
        builder.AppendLine("    <OptionCompare>Binary</OptionCompare>")
        If usesWindowsForms Then
            builder.AppendLine("    <UseWindowsForms>true</UseWindowsForms>")
            builder.AppendLine("    <NoWarn>$(NoWarn);WFO1000</NoWarn>")
        End If
        If build.Defines.Count > 0 Then
            builder.AppendLine($"    <DefineConstants>$(DefineConstants);{String.Join(";", build.Defines)}</DefineConstants>")
        End If
        builder.AppendLine("  </PropertyGroup>")
        ' the files are the ones the script gives to the compiler, nothing else in the folder
        builder.AppendLine("  <PropertyGroup>")
        builder.AppendLine("    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>")
        builder.AppendLine("  </PropertyGroup>")
        builder.AppendLine("  <ItemGroup>")
        For Each file As String In build.Files
            builder.AppendLine($"    <Compile Include=""{Path.ChangeExtension(file, ".vb").Replace("/", "\")}"" />")
        Next
        builder.AppendLine("  </ItemGroup>")
        Dim assemblies As List(Of String) = build.References.Where(Function(r As String) Not r.StartsWith("System.Windows.Forms", StringComparison.OrdinalIgnoreCase) AndAlso Not r.StartsWith("System.Drawing", StringComparison.OrdinalIgnoreCase) AndAlso Not r.Equals("System.dll", StringComparison.OrdinalIgnoreCase) AndAlso Not r.Equals("System.Core.dll", StringComparison.OrdinalIgnoreCase) AndAlso Not r.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase)).ToList()
        If assemblies.Count > 0 AndAlso build.OnFramework Then
            builder.AppendLine("  <ItemGroup>")
            For Each reference As String In assemblies
                builder.AppendLine($"    <Reference Include=""{Path.GetFileNameWithoutExtension(reference)}"" />")
            Next
            builder.AppendLine("  </ItemGroup>")
        End If
        builder.AppendLine("</Project>")
        Return builder.ToString()
    End Function

    ''' <summary>
    ''' The script for the Visual Basic compiler: the compiler is vbc, the files are the .vb files. The default references of vbc
    ''' (System, System.Drawing, System.Windows.Forms, Microsoft.VisualBasic) are the ones csc is given in its response file.
    ''' </summary>
    Friend Function ConvertedScript(scriptText As String) As String
        Dim result As String = Regex.Replace(scriptText, "\bcsc\.exe\b", "vbc.exe", RegexOptions.IgnoreCase)
        result = Regex.Replace(result, "(?<=[\s""])([\w\.\\/-]+)\.cs(?=[\s""]|$)", "$1.vb", RegexOptions.Multiline)
        result = Regex.Replace(result, "/(?:platform):anycpu", "/platform:anycpu /optioncompare:binary", RegexOptions.IgnoreCase)
        Return result
    End Function

    ''' <summary>
    ''' Writes the project file for each folder that has a script with a csc command line whose files were converted, and the script
    ''' for the Visual Basic compiler next to it. Returns the project files that were written.
    ''' </summary>
    Friend Function WriteProjectsForCscBuilds(sourceRoot As String, convertedRoot As String, framework As String) As List(Of String)
        Dim written As New List(Of String)
        For Each script As String In Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories)
            If Not ScriptExtensions.Contains(Path.GetExtension(script), StringComparer.OrdinalIgnoreCase) Then
                Continue For
            End If
            Dim build As CscBuild
            Try
                build = ReadCscBuild(script)
            Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
                Continue For
            End Try
            If build Is Nothing Then
                Continue For
            End If
            Dim sourceFolder As String = Path.GetDirectoryName(script)
            Dim targetFolder As String = Path.Combine(convertedRoot, Path.GetRelativePath(sourceRoot, sourceFolder))
            ' only when every file the script lists was converted
            If build.Files.Any(Function(f As String) Not File.Exists(Path.ChangeExtension(Path.Combine(targetFolder, f), ".vb"))) Then
                Continue For
            End If
            If Directory.EnumerateFiles(targetFolder, "*.vbproj").Any() Then
                Continue For
            End If
            Dim projectName As String = If(String.IsNullOrEmpty(build.OutputFile), Path.GetFileName(sourceFolder), Path.GetFileNameWithoutExtension(build.OutputFile))
            Dim projectPath As String = Path.Combine(targetFolder, projectName & ".vbproj")
            File.WriteAllText(projectPath, ProjectText(build, framework), New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
            Dim copiedScript As String = Path.Combine(targetFolder, Path.GetFileName(script))
            If File.Exists(copiedScript) Then
                File.WriteAllText(copiedScript, ConvertedScript(File.ReadAllText(script)))
            End If
            written.Add(projectPath)
        Next
        Return written
    End Function

End Module
