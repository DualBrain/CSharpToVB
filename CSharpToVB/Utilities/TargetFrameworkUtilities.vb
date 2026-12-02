' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.CompilerServices
Imports Microsoft.Win32

Friend Module TargetFrameworkUtilities

    ' Checking the version using >= will enable forward compatibility.
    Private Function CheckFor45PlusVersion(releaseKey As Integer) As String
        If releaseKey >= 528040 Then
            Return "NET48"
        ElseIf releaseKey >= 461808 Then
            Return "NET472"
        ElseIf releaseKey >= 461308 Then
            Return "NET471"
        ElseIf releaseKey >= 460798 Then
            Return "NET47"
        ElseIf releaseKey >= 394802 Then
            Return "NET462"
        ElseIf releaseKey >= 394254 Then
            Return "NET461"
        ElseIf releaseKey >= 393295 Then
            Return "NET46"
        ElseIf releaseKey >= 379893 Then
            Return "NET452"
        ElseIf releaseKey >= 378675 Then
            Return "NET451"
        ElseIf releaseKey >= 378389 Then
            Return "NET45"
        End If
        ' This code should never execute. A non-null release key should mean
        ' that 4.5 or later is installed.
        Return "No 4.5 or later version detected"
    End Function

    Private Function MapNameToFramework(base As String, separator As String, name As String) As String
        Dim nameSplit() As String = name.Split(".")
        Dim minor As String = nameSplit(1)
        Return $"{If(CInt(nameSplit(0)) >= 5, "NET", base) }{nameSplit(0)}{separator}{minor}"
    End Function

    <Extension>
    Friend Sub AddDropDownMenuItem(dropDownItems As ToolStripItemCollection, itemName As String)
        dropDownItems.Add(New ToolStripMenuItem With {
            .AutoSize = True,
            .CheckOnClick = True,
            .ImageScaling = ToolStripItemImageScaling.None,
            .Name = $"{itemName}ToolStripMenuItem",
            .Text = itemName
        })
    End Sub

    ''' <summary>
    ''' Converts a framework name from Project File format to Compile time variable
    ''' </summary>
    ''' <param name="framework"></param>
    ''' <returns></returns>
    Friend Function FrameworkNameToConstant(framework As String) As String
        If framework = "netcoreapp5.0" Then
            Return "NET5_0"
        End If
        Return framework.ToUpperInvariant.Replace(".", "_", StringComparison.OrdinalIgnoreCase)
    End Function

    Friend Function GetAllCoreVersions() As List(Of String)
        Dim versions As New List(Of String)
        Dim dotnetVersions As String() = RunCommand("Dotnet", "--list-sdks", showWindow:=False)
        For Each e As String In dotnetVersions
            Dim item As String = MapNameToFramework("NETCOREAPP", separator:="_", e.Split(" ")(0))
            If versions.Contains(item) Then
                Continue For
            End If
            versions.Add(item)
        Next
        Return versions
    End Function

    Friend Function GetAllFrameworkVersions() As List(Of String)
        Dim versions As New List(Of String)
        ' Opens the registry key for the .NET Framework entry.
        Using baseKey As RegistryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32)
            Using ndpKey As RegistryKey = baseKey.OpenSubKey("SOFTWARE\Microsoft\NET Framework Setup\NDP\")
                For Each versionKeyName As String In ndpKey.GetSubKeyNames()
                    ' Skip .NET Framework 4.5 and later.
                    If versionKeyName = "v4" Then
                        Continue For
                    End If

                    If versionKeyName.StartsWith("v", StringComparison.OrdinalIgnoreCase) Then
                        Dim versionKey As RegistryKey = ndpKey.OpenSubKey(versionKeyName)
                        ' Get the .NET Framework version value.
                        Dim name As String = DirectCast(versionKey.GetValue("Version", ""), String)
                        ' Get the service pack (SP) number.
                        Dim sp As String = versionKey.GetValue("SP", "").ToString()

                        If Not String.IsNullOrEmpty(name) Then
                            versions.Add(MapNameToFramework("NET", separator:="", name))
                            Continue For
                        End If
                        For Each subKeyName As String In versionKey.GetSubKeyNames()
                            Dim subKey As RegistryKey = versionKey.OpenSubKey(subKeyName)
                            name = DirectCast(subKey.GetValue("Version", ""), String)
                            If Not String.IsNullOrEmpty(name) Then
                                sp = subKey.GetValue("SP", "").ToString()
                            End If
                            Dim install As String = subKey.GetValue("Install", "").ToString()
                            If String.IsNullOrEmpty(install) Then  ' No install info; it must be later.
                                versions.Add(MapNameToFramework("NET", separator:="", name))
                            Else
                                If Not String.IsNullOrEmpty(sp) AndAlso install = "1" Then
                                    versions.Add(MapNameToFramework("NET", separator:="", name))
                                ElseIf install = "1" Then
                                    versions.Add(MapNameToFramework("NET", separator:="", name))
                                End If
                            End If
                        Next
                    End If
                Next
            End Using
            Using ndpKey As RegistryKey = baseKey.OpenSubKey("SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full\")
                If ndpKey IsNot Nothing AndAlso ndpKey.GetValue("Release") IsNot Nothing Then
                    versions.Add(CheckFor45PlusVersion(CInt(ndpKey.GetValue("Release"))))
                End If
            End Using
        End Using
        Return versions
    End Function

    ''' <summary>
    ''' Run a Windows command and return pipes text result to caller
    ''' </summary>
    ''' <param name="command"></param>
    ''' <param name="args"></param>
    ''' <param name="showWindow"></param>
    ''' <returns>Array of text lines returned by Command</returns>
    Friend Function RunCommand(command As String, args As String, Optional showWindow As Boolean = True) As String()
        Dim oProcess As New Process()
        Dim oStartInfo As New ProcessStartInfo(command, args) With {
            .CreateNoWindow = Not showWindow,
            .RedirectStandardOutput = True,
            .UseShellExecute = False
        }
        oProcess.StartInfo = oStartInfo
        oProcess.Start()

        Dim sOutput As String
        Using oStreamReader As IO.StreamReader = oProcess.StandardOutput
            sOutput = oStreamReader.ReadToEnd()
        End Using
        oProcess.Dispose()
        Return sOutput.SplitLines
    End Function

    ''' <summary>
    ''' The symbols the SDK defines for a target framework, which is what decides the branches of the #if directives
    ''' (NET6_0, NET6_0_OR_GREATER, NETCOREAPP3_1_OR_GREATER, NETSTANDARD2_0 and so on), plus the name as it is written
    ''' in the project file.
    ''' </summary>
    ''' <summary>
    ''' The symbols of FrameworkSymbols for Visual Basic, where a symbol can't have a dot or a dash in it.
    ''' </summary>
    Friend Function FrameworkVbSymbols(framework As String) As List(Of KeyValuePair(Of String, Object))
        Return New List(Of KeyValuePair(Of String, Object))(FrameworkSymbols(framework).Where(Function(symbol As String) symbol.IndexOfAny({"."c, "-"c}) < 0).Distinct(StringComparer.OrdinalIgnoreCase).Select(Function(symbol As String) KeyValuePair.Create(Of String, Object)(symbol, True)))
    End Function

    Friend Function FrameworkSymbols(framework As String) As List(Of String)
        Dim symbols As New List(Of String)
        If String.IsNullOrWhiteSpace(framework) Then
            Return symbols
        End If
        Dim name As String = framework.Trim()
        symbols.Add(name)
        ' a platform such as net6.0-windows adds its own symbols, the framework itself is what the rest is about
        Dim dash As Integer = name.IndexOf("-"c)
        If dash > 0 Then
            Dim platform As String = name.Substring(dash + 1)
            Dim platformName As String = New String(platform.TakeWhile(Function(c As Char) Char.IsLetter(c)).ToArray()).ToUpperInvariant()
            If platformName.Length > 0 Then
                symbols.Add(platformName)
            End If
            name = name.Substring(0, dash)
        End If
        Dim modern As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(name, "^net(?<major>\d+)\.(?<minor>\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        Dim core As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(name, "^netcoreapp(?<major>\d+)\.(?<minor>\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        Dim standard As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(name, "^netstandard(?<major>\d+)\.(?<minor>\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        Dim classic As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(name, "^net(?<digits>\d{2,3})$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        If modern.Success AndAlso CInt(modern.Groups("major").Value) >= 5 Then
            Dim major As Integer = CInt(modern.Groups("major").Value)
            Dim minor As Integer = CInt(modern.Groups("minor").Value)
            symbols.Add("NET")
            symbols.Add("NETCOREAPP")
            For m As Integer = 5 To major
                For n As Integer = 0 To If(m = major, minor, 0)
                    symbols.Add($"NET{m}_{n}_OR_GREATER")
                Next
            Next
            symbols.Add($"NET{major}_{minor}")
            symbols.AddRange({"NETCOREAPP3_1_OR_GREATER", "NETCOREAPP3_0_OR_GREATER", "NETCOREAPP2_2_OR_GREATER", "NETCOREAPP2_1_OR_GREATER", "NETCOREAPP2_0_OR_GREATER", "NETCOREAPP1_1_OR_GREATER", "NETCOREAPP1_0_OR_GREATER"})
        ElseIf core.Success Then
            Dim major As Integer = CInt(core.Groups("major").Value)
            Dim minor As Integer = CInt(core.Groups("minor").Value)
            symbols.Add("NETCOREAPP")
            symbols.Add($"NETCOREAPP{major}_{minor}")
            For m As Integer = 1 To major
                For n As Integer = 0 To If(m = major, minor, 3)
                    symbols.Add($"NETCOREAPP{m}_{n}_OR_GREATER")
                Next
            Next
        ElseIf standard.Success Then
            Dim major As Integer = CInt(standard.Groups("major").Value)
            Dim minor As Integer = CInt(standard.Groups("minor").Value)
            symbols.Add("NETSTANDARD")
            symbols.Add($"NETSTANDARD{major}_{minor}")
            For m As Integer = 1 To major
                For n As Integer = 0 To If(m = major, minor, If(m = 1, 6, 0))
                    symbols.Add($"NETSTANDARD{m}_{n}_OR_GREATER")
                Next
            Next
        ElseIf classic.Success Then
            Dim digits As String = classic.Groups("digits").Value
            Dim version As Integer = CInt(digits.PadRight(3, "0"c))
            symbols.Add("NETFRAMEWORK")
            symbols.Add($"NET{digits}")
            For Each known As String In {"20", "35", "40", "45", "451", "452", "46", "461", "462", "47", "471", "472", "48", "481"}
                If CInt(known.PadRight(3, "0"c)) <= version Then
                    symbols.Add($"NET{known}_OR_GREATER")
                End If
            Next
        Else
            symbols.Add(FrameworkNameToConstant(name))
        End If
        Return symbols.Distinct(StringComparer.Ordinal).ToList()
    End Function

    ''' <summary>
    ''' The newest .NET (5 and later) that is installed, for example net10.0.
    ''' </summary>
    Friend Function NewestInstalledFramework() As String
        Dim best As (Major As Integer, Minor As Integer) = (0, 0)
        Try
            For Each version As String In GetAllCoreVersions()
                Dim match As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(version, "^NET(?<major>\d+)_(?<minor>\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                If match.Success Then
                    Dim candidate As (Major As Integer, Minor As Integer) = (CInt(match.Groups("major").Value), CInt(match.Groups("minor").Value))
                    If candidate.Major > best.Major OrElse (candidate.Major = best.Major AndAlso candidate.Minor > best.Minor) Then
                        best = candidate
                    End If
                End If
            Next
        Catch ex As Exception
            ' no SDK list is available
        End Try
        If best.Major < 5 Then
            Return "net10.0"
        End If
        Return $"net{best.Major}.{best.Minor}"
    End Function

    ''' <summary>
    ''' Moves the .NET Core and .NET 5 and later entries of a target framework list up to <paramref name="newest"/>, for
    ''' example net6.0;netstandard2.1;netstandard2.0 becomes net10.0;netstandard2.1;netstandard2.0, and the .NET Framework
    ''' entries up to <paramref name="netFramework"/> (net472 becomes net48). An entry that is already as new, or newer,
    ''' is left alone, nothing is moved down. A target that is empty leaves its kind of entries as they are. .NET Standard
    ''' is left as it is, the project may be there for something that still needs it.
    ''' </summary>
    Friend Function UpgradeFrameworkList(frameworks As String, newest As String, Optional netFramework As String = Nothing) As String
        Dim result As New List(Of String)
        Dim newestVersion As Version = ModernVersion(newest)
        Dim frameworkVersion As Integer = ClassicVersion(netFramework)
        For Each entry As String In frameworks.Split(";"c)
            Dim trimmed As String = entry.Trim()
            Dim upgraded As String = trimmed
            Dim modern As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(trimmed, "^(?<name>net\d+\.\d+|netcoreapp\d+\.\d+)(?<platform>-.*)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            Dim classic As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(trimmed, "^(?<name>net\d{2,3})(?<platform>-.*)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            If modern.Success AndAlso newestVersion IsNot Nothing Then
                Dim current As Version = ModernVersion(modern.Groups("name").Value)
                ' .NET Core 3.1 and older are older than every .NET 5 and later
                If current IsNot Nothing AndAlso current < newestVersion Then
                    upgraded = newest.Trim() & modern.Groups("platform").Value
                End If
            ElseIf classic.Success AndAlso frameworkVersion > 0 Then
                If ClassicVersion(classic.Groups("name").Value) < frameworkVersion Then
                    upgraded = netFramework.Trim() & classic.Groups("platform").Value
                End If
            End If
            If Not result.Contains(upgraded, StringComparer.OrdinalIgnoreCase) Then
                result.Add(upgraded)
            End If
        Next
        Return String.Join(";", result)
    End Function

    ''' <summary>The version of net6.0 (6.0) or netcoreapp3.1 (3.1, which is older than net5.0), Nothing when it is neither.</summary>
    Private Function ModernVersion(framework As String) As Version
        If String.IsNullOrWhiteSpace(framework) Then
            Return Nothing
        End If
        Dim match As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(framework.Trim(), "^(?<kind>net|netcoreapp)(?<major>\d+)\.(?<minor>\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        If Not match.Success Then
            Return Nothing
        End If
        Dim major As Integer = CInt(match.Groups("major").Value)
        Dim isCore As Boolean = match.Groups("kind").Value.Equals("netcoreapp", StringComparison.OrdinalIgnoreCase)
        ' net5.0 and later are one line of versions, netcoreapp is before it
        If Not isCore AndAlso major < 5 Then
            Return Nothing
        End If
        Return New Version(If(isCore, 0, major), If(isCore, major * 10 + CInt(match.Groups("minor").Value), CInt(match.Groups("minor").Value)))
    End Function

    ''' <summary>net48 is 480, net472 is 472: the number that orders the .NET Framework versions, 0 for anything else.</summary>
    Private Function ClassicVersion(framework As String) As Integer
        If String.IsNullOrWhiteSpace(framework) Then
            Return 0
        End If
        Dim match As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(framework.Trim(), "^net(?<digits>\d{2,3})$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        Return If(match.Success, CInt(match.Groups("digits").Value.PadRight(3, "0"c)), 0)
    End Function

    ''' <summary>
    ''' The frameworks of a project after the upgrade of the preferences. A project that uses WPF or Windows Forms (or a package of them, such as
    ''' Eto.Platform.Wpf) only builds for a framework of Windows, so a framework that was upgraded gets -windows.
    ''' </summary>
    Friend Function UpgradeFrameworksForProject(projectFile As System.Xml.XmlDocument, frameworks As String) As String
        Dim after As String = UpgradeFrameworksPerSettings(frameworks)
        Dim windowsBound As Boolean = projectFile.SelectNodes("//UseWPF | //UseWindowsForms").Cast(Of System.Xml.XmlNode).Any(Function(n As System.Xml.XmlNode) n.InnerText.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)) OrElse
            projectFile.SelectNodes("//PackageReference").Cast(Of System.Xml.XmlNode).Any(Function(n As System.Xml.XmlNode) System.Text.RegularExpressions.Regex.IsMatch(If(n.Attributes("Include")?.Value, ""), "\.(Wpf|WinForms|WindowsForms)(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        If windowsBound Then
            Dim kept As String() = frameworks.Split(";"c).Select(Function(f As String) f.Trim()).ToArray()
            after = String.Join(";", after.Split(";"c).Select(Function(f As String) If(Not kept.Contains(f, StringComparer.OrdinalIgnoreCase) AndAlso System.Text.RegularExpressions.Regex.IsMatch(f, "^net\d+\.\d+$"), f & "-windows", f)))
        End If
        Return after
    End Function

    ''' <summary>
    ''' The framework entries of a project file as the preferences ask: the .NET ones moved up to the chosen version (the newest installed
    ''' when none is chosen) and the .NET Framework ones to the chosen version, each only when its setting says to upgrade.
    ''' </summary>
    Friend Function UpgradeFrameworksPerSettings(frameworks As String) As String
        Dim newest As String = Nothing
        If CurrentSettings.FrameworkUpgrade.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) Then
            newest = If(String.IsNullOrWhiteSpace(CurrentSettings.FrameworkUpgradeTarget), "net10.0", CurrentSettings.FrameworkUpgradeTarget)
        End If
        Dim netFramework As String = Nothing
        If CurrentSettings.NetFrameworkUpgrade.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) Then
            netFramework = If(String.IsNullOrWhiteSpace(CurrentSettings.NetFrameworkUpgradeTarget), "net48", CurrentSettings.NetFrameworkUpgradeTarget)
        End If
        Return UpgradeFrameworkList(frameworks, newest, netFramework)
    End Function

    ''' <summary>
    ''' The framework a project is converted for when nobody is asked: the newest .NET (5 and later) it targets, which
    ''' has the most to offer to the #if directives, otherwise the first one listed.
    ''' </summary>
    Friend Function PreferredFramework(frameworks As IReadOnlyList(Of String)) As String
        Dim best As String = Nothing
        Dim bestVersion As Version = Nothing
        For Each framework As String In frameworks
            Dim match As System.Text.RegularExpressions.Match = System.Text.RegularExpressions.Regex.Match(framework, "^net(?<major>\d+)\.(?<minor>\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            If match.Success AndAlso CInt(match.Groups("major").Value) >= 5 Then
                Dim candidate As New Version(CInt(match.Groups("major").Value), CInt(match.Groups("minor").Value))
                If bestVersion Is Nothing OrElse candidate > bestVersion Then
                    best = framework
                    bestVersion = candidate
                End If
            End If
        Next
        Return If(best, frameworks.FirstOrDefault())
    End Function

End Module
