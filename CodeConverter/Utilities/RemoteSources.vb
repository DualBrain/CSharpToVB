' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Text.Json
Imports System.Threading

''' <summary>The services that a link can be to.</summary>
Public Enum RemoteHost
    GitHub
    GitHubRaw
    Gist
    GitLab
End Enum

''' <summary>
''' What a link points at: a file or a folder of a repository, or a gist. The text after blob or tree in the link is the
''' name of the branch (or tag) followed by the path, and a name can have slashes in it, so which part is which is found by asking
''' the service, <see cref="RefAndPath"/> has the parts of the text.
''' </summary>
Public NotInheritable Class RemoteLocation

    Friend Sub New(host As RemoteHost, project As String, refAndPath As IReadOnlyList(Of String), isFile As Boolean, gistId As String, link As String)
        Me.Host = host
        Me.Project = project
        Me.RefAndPath = refAndPath
        Me.IsFile = isFile
        Me.GistId = gistId
        Me.Link = link
    End Sub

    Public ReadOnly Property Host As RemoteHost

    ''' <summary>owner/repository of GitHub, the whole path of the project of GitLab.</summary>
    Public ReadOnly Property Project As String

    Public ReadOnly Property RefAndPath As IReadOnlyList(Of String)

    Public ReadOnly Property IsFile As Boolean

    Public ReadOnly Property GistId As String

    Public ReadOnly Property Link As String

    ''' <summary>What the user is asked about.</summary>
    Public ReadOnly Property DisplayName As String
        Get
            Select Case Me.Host
                Case RemoteHost.Gist
                    Return $"gist {Me.GistId}"
                Case Else
                    Return If(Me.RefAndPath.Count = 0, Me.Project, $"{Me.Project}/{String.Join("/", Me.RefAndPath.Skip(1))}".TrimEnd("/"c))
            End Select
        End Get
    End Property

End Class

''' <summary>The limits of what is downloaded.</summary>
Public NotInheritable Class RemoteLimits

    Public Property MaxFiles As Integer = 500

    Public Property MaxTotalBytes As Long = 25L * 1024 * 1024

    Public Property MaxFileBytes As Long = 2L * 1024 * 1024

End Class

Public NotInheritable Class RemoteDownloadResult

    Friend Sub New(folder As String, fileCount As Integer, byteCount As Long, skipped As IReadOnlyList(Of String))
        Me.Folder = folder
        Me.FileCount = fileCount
        Me.ByteCount = byteCount
        Me.Skipped = skipped
    End Sub

    ''' <summary>The folder the files are in.</summary>
    Public ReadOnly Property Folder As String

    Public ReadOnly Property FileCount As Integer

    Public ReadOnly Property ByteCount As Long

    ''' <summary>The files that were left out, with the reason.</summary>
    Public ReadOnly Property Skipped As IReadOnlyList(Of String)

End Class

''' <summary>A download that can't be done, the message says why in words that are for the user.</summary>
Public Class RemoteSourceException
    Inherits Exception

    Public Sub New(message As String)
        MyBase.New(message)
    End Sub

End Class

''' <summary>
''' The files of a link to GitHub (a file, a folder or a gist) or GitLab (a file or a folder), downloaded to a folder, so that they are
''' converted like the extraction of a zip. Only https and only these services, only the files of a project of C#, with limits on the
''' number and the size.
''' </summary>
Public NotInheritable Class RemoteSources

    Private Shared ReadOnly s_allowedHosts As String() = {"github.com", "raw.githubusercontent.com", "gist.github.com", "gist.githubusercontent.com", "api.github.com", "gitlab.com", "api.nuget.org"}

    Private Const s_maxRefSplits As Integer = 8

    Private ReadOnly _client As HttpClient

    Private ReadOnly _limits As RemoteLimits

    ''' <param name="client">The client that does the requests, with nothing but its handler set up (a test gives it one that answers from memory).</param>
    Public Sub New(client As HttpClient, Optional limits As RemoteLimits = Nothing)
        _client = client
        _limits = If(limits, New RemoteLimits)
    End Sub

    ''' <summary>A client for the real services, which is kept for the whole run of the program.</summary>
    Public Shared Function CreateClient() As HttpClient
        Dim client As New HttpClient(New HttpClientHandler With {.AllowAutoRedirect = True, .MaxAutomaticRedirections = 3}) With {.Timeout = TimeSpan.FromSeconds(30)}
        ' no personal details, the services only ask for a name that says what is asking
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CSharpToVBConverter")
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json, application/json, text/plain, */*")
        Return client
    End Function

#Region "The link"

    ''' <summary>
    ''' Whether a text is only a link to something that can be downloaded. Anything else (code with a link in it, a link to a repository
    ''' as a whole, a service that is not known) is not.
    ''' </summary>
    Public Shared Function TryParse(text As String, ByRef location As RemoteLocation) As Boolean
        location = Nothing
        If String.IsNullOrWhiteSpace(text) Then
            Return False
        End If
        Dim trimmed As String = text.Trim()
        If trimmed.Length > 2000 OrElse trimmed.Any(Function(c As Char) Char.IsWhiteSpace(c) OrElse Char.IsControl(c)) Then
            Return False
        End If
        Dim uri As Uri = Nothing
        If Not Uri.TryCreate(trimmed, UriKind.Absolute, uri) OrElse uri.Scheme <> Uri.UriSchemeHttps OrElse Not String.IsNullOrEmpty(uri.UserInfo) OrElse Not uri.IsDefaultPort Then
            Return False
        End If
        Dim segments As List(Of String) = uri.AbsolutePath.Split("/"c, StringSplitOptions.RemoveEmptyEntries).Select(Function(s As String) Uri.UnescapeDataString(s)).ToList()
        If segments.Any(Function(s As String) s = ".." OrElse s = "." OrElse s.Contains("\"c)) Then
            Return False
        End If
        Select Case uri.Host.ToLowerInvariant()
            Case "github.com", "www.github.com"
                ' owner/repo/blob|tree/ref/path
                If segments.Count >= 5 AndAlso (segments(2) = "blob" OrElse segments(2) = "tree") Then
                    location = New RemoteLocation(RemoteHost.GitHub, $"{segments(0)}/{segments(1)}", segments.Skip(3).ToList(), segments(2) = "blob", Nothing, trimmed)
                    Return True
                End If
                If segments.Count = 4 AndAlso segments(2) = "tree" Then
                    location = New RemoteLocation(RemoteHost.GitHub, $"{segments(0)}/{segments(1)}", segments.Skip(3).ToList(), False, Nothing, trimmed)
                    Return True
                End If
            Case "raw.githubusercontent.com"
                ' owner/repo/ref/path
                If segments.Count >= 4 Then
                    location = New RemoteLocation(RemoteHost.GitHubRaw, $"{segments(0)}/{segments(1)}", segments.Skip(2).ToList(), True, Nothing, trimmed)
                    Return True
                End If
            Case "gist.github.com"
                ' user/id or id
                Dim id As String = segments.LastOrDefault()
                If segments.Count >= 1 AndAlso segments.Count <= 2 AndAlso id IsNot Nothing AndAlso id.Length >= 8 AndAlso id.All(Function(c As Char) Uri.IsHexDigit(c)) Then
                    location = New RemoteLocation(RemoteHost.Gist, "", New List(Of String), False, id, trimmed)
                    Return True
                End If
            Case "gitlab.com"
                ' namespace/project/-/blob|tree/ref/path
                Dim marker As Integer = segments.IndexOf("-")
                If marker >= 2 AndAlso segments.Count >= marker + 3 AndAlso (segments(marker + 1) = "blob" OrElse segments(marker + 1) = "tree") Then
                    location = New RemoteLocation(RemoteHost.GitLab, String.Join("/", segments.Take(marker)), segments.Skip(marker + 2).ToList(), segments(marker + 1) = "blob", Nothing, trimmed)
                    Return True
                End If
        End Select
        Return False
    End Function

#End Region

#Region "What is downloaded"

    ''' <summary>A file of the service, with what is needed to get it.</summary>
    Private NotInheritable Class RemoteFile

        Public Property RelativePath As String

        Public Property Size As Long = -1

        Public Property Url As String

        ''' <summary>
        ''' Above 0 for a file of a folder above the one of the link (its Directory.Packages.props, which holds the versions of the packages
        ''' the projects use): the number of folders it is above, and it is not counted with the files of the link.
        ''' </summary>
        Public Property AncestorLevels As Integer

    End Class

    ''' <summary>
    ''' Downloads the C# files of the link into a folder, the folder of a link to a folder is what the files are relative to.
    ''' </summary>
    ''' <exception cref="RemoteSourceException">Something is wrong with the link, the service or the limits.</exception>
    ''' <param name="ancestorLimit">
    ''' When given, the Directory.Packages.props of the folders above the one of a link to a folder of GitHub are put in the folders above
    ''' <paramref name="targetFolder"/>, as far up as this folder, so that the projects find the versions of their packages as they do in the repository.
    ''' </param>
    Public Async Function DownloadAsync(location As RemoteLocation, targetFolder As String, cancelToken As CancellationToken, Optional progress As IProgress(Of String) = Nothing,
                                        Optional ancestorLimit As String = Nothing) As Task(Of RemoteDownloadResult)
        Dim files As List(Of RemoteFile)
        Try
            progress?.Report($"Listing {location.DisplayName}")
            Select Case location.Host
                Case RemoteHost.GitHub
                    files = Await Me.ListGitHubAsync(location, cancelToken).ConfigureAwait(False)
                Case RemoteHost.GitHubRaw
                    files = Await Me.ListGitHubRawAsync(location, cancelToken).ConfigureAwait(False)
                Case RemoteHost.Gist
                    files = Await Me.ListGistAsync(location, cancelToken).ConfigureAwait(False)
                Case RemoteHost.GitLab
                    files = Await Me.ListGitLabAsync(location, cancelToken).ConfigureAwait(False)
                Case Else
                    Throw New RemoteSourceException("That kind of link is not supported.")
            End Select
        Catch ex As HttpRequestException
            Throw New RemoteSourceException($"The service could not be reached: {ex.Message}")
        Catch ex As TaskCanceledException When Not cancelToken.IsCancellationRequested
            Throw New RemoteSourceException("The service did not answer in time.")
        End Try

        Dim ancestors As List(Of RemoteFile) = files.Where(Function(f As RemoteFile) f.AncestorLevels > 0).ToList()
        files = files.Where(Function(f As RemoteFile) f.AncestorLevels <= 0).ToList()
        Dim skipped As New List(Of String)
        Dim wanted As New List(Of RemoteFile)
        For Each listed As RemoteFile In files
            If Not IsWantedPath(listed.RelativePath) Then
                Continue For
            End If
            If listed.Size > _limits.MaxFileBytes Then
                skipped.Add($"{listed.RelativePath} (larger than {_limits.MaxFileBytes \ 1024} KB)")
                Continue For
            End If
            wanted.Add(listed)
        Next
        If Not wanted.Any(Function(f As RemoteFile) f.RelativePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) Then
            Throw New RemoteSourceException("There are no C# files at that link.")
        End If
        If wanted.Count > _limits.MaxFiles Then
            Throw New RemoteSourceException($"There are {wanted.Count} files at that link, more than the {_limits.MaxFiles} that are downloaded. Use a link to a smaller folder.")
        End If
        Dim listedBytes As Long = wanted.Where(Function(f As RemoteFile) f.Size > 0).Sum(Function(f As RemoteFile) f.Size)
        If listedBytes > _limits.MaxTotalBytes Then
            Throw New RemoteSourceException($"The C# files at that link are {listedBytes \ (1024 * 1024)} MB, more than the {_limits.MaxTotalBytes \ (1024 * 1024)} MB that are downloaded. Use a link to a smaller folder.")
        End If

        Dim root As String = Path.GetFullPath(targetFolder)
        Directory.CreateDirectory(root)
        Dim totalBytes As Long = 0
        Dim count As Integer = 0
        Try
            For Each remote As RemoteFile In wanted
                cancelToken.ThrowIfCancellationRequested()
                Dim destination As String = SafeDestination(root, remote.RelativePath)
                If destination Is Nothing Then
                    skipped.Add($"{remote.RelativePath} (the name is not allowed)")
                    Continue For
                End If
                progress?.Report($"Downloading {remote.RelativePath} ({count + 1} of {wanted.Count})")
                Dim content As Byte() = Await Me.GetBytesAsync(remote.Url, _limits.MaxFileBytes, cancelToken).ConfigureAwait(False)
                If content Is Nothing Then
                    skipped.Add($"{remote.RelativePath} (larger than {_limits.MaxFileBytes \ 1024} KB)")
                    Continue For
                End If
                totalBytes += content.Length
                If totalBytes > _limits.MaxTotalBytes Then
                    Throw New RemoteSourceException($"The files are more than the {_limits.MaxTotalBytes \ (1024 * 1024)} MB that are downloaded. Use a link to a smaller folder.")
                End If
                Directory.CreateDirectory(Path.GetDirectoryName(destination))
                Await File.WriteAllBytesAsync(destination, content, cancelToken).ConfigureAwait(False)
                count += 1
            Next
        Catch ex As HttpRequestException
            Throw New RemoteSourceException($"The service could not be reached: {ex.Message}")
        Catch ex As TaskCanceledException When Not cancelToken.IsCancellationRequested
            Throw New RemoteSourceException("The service did not answer in time.")
        End Try
        If count = 0 Then
            Throw New RemoteSourceException("None of the C# files could be downloaded.")
        End If
        If ancestorLimit IsNot Nothing Then
            Await Me.DownloadAncestorsAsync(ancestors, root, Path.GetFullPath(ancestorLimit), cancelToken).ConfigureAwait(False)
            Me.AddEmptyBuildFilesAbove(root, Path.GetFullPath(ancestorLimit))
        End If
        Return New RemoteDownloadResult(root, count, totalBytes, skipped)
    End Function

    ''' <summary>
    ''' Every file is wanted, as an extraction of a zip would have it, except for the ones in a folder whose name starts with a dot (.git, .github, .vs)
    ''' and the ones that a build makes (the folders bin and obj).
    ''' </summary>
    Friend Shared Function IsWantedPath(relativePath As String) As Boolean
        Dim segments As String() = relativePath.Split("/"c)
        Return Not segments.Take(segments.Length - 1).Any(Function(s As String) s.StartsWith("."c) OrElse s.Equals("bin", StringComparison.OrdinalIgnoreCase) OrElse s.Equals("obj", StringComparison.OrdinalIgnoreCase))
    End Function

    ''' <summary>
    ''' Puts the files of the folders above the folder of the link where they are in the repository, relative to it, so long as that is inside the limit.
    ''' A file that cannot be had is left out: the conversion goes on without it.
    ''' </summary>
    Private Async Function DownloadAncestorsAsync(ancestors As List(Of RemoteFile), root As String, limit As String, cancelToken As CancellationToken) As Task
        Dim limitPrefix As String = limit.TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        Dim topmostFile As String = Nothing
        Dim topmostLevels As Integer = 0
        For Each ancestor As RemoteFile In ancestors
            Dim folder As String = root.TrimEnd(Path.DirectorySeparatorChar)
            For level As Integer = 1 To ancestor.AncestorLevels
                folder = Path.GetDirectoryName(folder)
                If folder Is Nothing Then
                    Exit For
                End If
            Next
            If folder Is Nothing OrElse Not (folder & Path.DirectorySeparatorChar).StartsWith(limitPrefix, StringComparison.OrdinalIgnoreCase) Then
                Continue For
            End If
            Try
                Dim content As Byte() = Await Me.GetBytesAsync(ancestor.Url, _limits.MaxFileBytes, cancelToken).ConfigureAwait(False)
                If content IsNot Nothing Then
                    If ancestor.RelativePath = "Directory.Packages.props" Then
                        content = Await Me.WithVersionPropertiesResolvedAsync(content, ancestor.Url, cancelToken).ConfigureAwait(False)
                    End If
                    Directory.CreateDirectory(folder)
                    Await File.WriteAllBytesAsync(Path.Combine(folder, ancestor.RelativePath), content, cancelToken).ConfigureAwait(False)
                    If ancestor.RelativePath = "Directory.Packages.props" AndAlso ancestor.AncestorLevels > topmostLevels Then
                        topmostFile = Path.Combine(folder, ancestor.RelativePath)
                        topmostLevels = ancestor.AncestorLevels
                    End If
                End If
            Catch ex As RemoteSourceException
                ' the versions are a help, not what the link is for
            Catch ex As HttpRequestException
            End Try
        Next
        If topmostFile IsNot Nothing Then
            Await Me.AddMissingPackageVersionsAsync(topmostFile, root, cancelToken).ConfigureAwait(False)
        End If
    End Function

    ''' <summary>
    ''' A package that a project has by name only (the version is one of the repository's build system, that is not downloaded) can not be restored under central package
    ''' management, which takes the project's packages away, and the types of all the others with them. The newest version of the package is the one that is used.
    ''' </summary>
    Private Async Function AddMissingPackageVersionsAsync(packagesFile As String, root As String, cancelToken As CancellationToken) As Task
        Try
            Dim declared As String = File.ReadAllText(packagesFile)
            Dim ownFile As String = Path.Combine(root, "Directory.Packages.props")
            If File.Exists(ownFile) Then
                declared &= File.ReadAllText(ownFile)
            End If
            Dim missing As New SortedSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each projectFile As String In Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(Function(f As String) f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) OrElse f.EndsWith(".props", StringComparison.OrdinalIgnoreCase) OrElse f.EndsWith(".targets", StringComparison.OrdinalIgnoreCase))
                For Each found As Match In Regex.Matches(File.ReadAllText(projectFile), "<PackageReference\s+Include=""(?<name>[^""$]+)""(?<rest>[^>]*)>")
                    If Not Regex.IsMatch(found.Groups("rest").Value, "\bVersion(Override)?\s*=") AndAlso Not Regex.IsMatch(declared, "<PackageVersion\s+Include=""" & Regex.Escape(found.Groups("name").Value) & """", RegexOptions.IgnoreCase) Then
                        missing.Add(found.Groups("name").Value)
                    End If
                Next
            Next
            If missing.Count = 0 OrElse missing.Count > 20 Then
                Exit Function
            End If
            Dim lines As New StringBuilder
            For Each name As String In missing
                Dim version As String = Await Me.NewestVersionOfPackageAsync(name, cancelToken).ConfigureAwait(False)
                If version IsNot Nothing Then
                    lines.AppendLine($"    <PackageVersion Include=""{name}"" Version=""{version}"" />")
                End If
            Next
            If lines.Length > 0 Then
                Dim text As String = File.ReadAllText(packagesFile)
                Dim closing As Integer = text.LastIndexOf("</Project>", StringComparison.Ordinal)
                If closing >= 0 Then
                    File.WriteAllText(packagesFile, text.Substring(0, closing) & "  <ItemGroup>" & Environment.NewLine & lines.ToString() & "  </ItemGroup>" & Environment.NewLine & text.Substring(closing))
                End If
            End If
        Catch ex As IOException
        Catch ex As UnauthorizedAccessException
        End Try
    End Function

    Private Async Function NewestVersionOfPackageAsync(name As String, cancelToken As CancellationToken) As Task(Of String)
        Try
            Dim bytes As Byte() = Await Me.GetBytesAsync($"https://api.nuget.org/v3-flatcontainer/{name.ToLowerInvariant()}/index.json", _limits.MaxFileBytes, cancelToken).ConfigureAwait(False)
            If bytes Is Nothing Then
                Return Nothing
            End If
            Using json As JsonDocument = JsonDocument.Parse(bytes)
                Dim versions As List(Of String) = json.RootElement.GetProperty("versions").EnumerateArray().Select(Function(v As JsonElement) v.GetString()).ToList()
                Return versions.LastOrDefault(Function(v As String) Not v.Contains("-"c, StringComparison.Ordinal))
            End Using
        Catch ex As RemoteSourceException
            Return Nothing
        Catch ex As HttpRequestException
            Return Nothing
        Catch ex As JsonException
            Return Nothing
        Catch ex As KeyNotFoundException
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' The versions of a Directory.Packages.props can be properties, Version="$(MicrosoftExtensionsLoggingVersion)", that the build system of the repository
    ''' defines (in eng\Versions.props and eng\Version.Details.props) and that the folder of the link does not have. Without them the packages can not be restored and
    ''' the types of the packages are not known, so the versions are written in place of the properties.
    ''' </summary>
    Private Async Function WithVersionPropertiesResolvedAsync(content As Byte(), url As String, cancelToken As CancellationToken) As Task(Of Byte())
        Dim text As String = Encoding.UTF8.GetString(content)
        If Not text.Contains("$(", StringComparison.Ordinal) Then
            Return content
        End If
        Dim baseUrl As String = url.Substring(0, url.Length - "Directory.Packages.props".Length)
        Dim sources As New List(Of String)
        For Each name As String In {"eng/Version.Details.props", "eng/Versions.props"}
            Try
                Dim bytes As Byte() = Await Me.GetBytesAsync(baseUrl & name, _limits.MaxFileBytes, cancelToken).ConfigureAwait(False)
                If bytes IsNot Nothing Then
                    sources.Add(Encoding.UTF8.GetString(bytes))
                End If
            Catch ex As RemoteSourceException
                ' the properties are a help
            Catch ex As HttpRequestException
            End Try
        Next
        Return Encoding.UTF8.GetBytes(ResolveVersionProperties(text, sources))
    End Function

    ''' <summary>Replaces $(Name) in the text by the value of the element Name of the property files, as long as the property files have it.</summary>
    Public Shared Function ResolveVersionProperties(text As String, propertyFiles As IEnumerable(Of String)) As String
        Dim values As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
        For Each propertyFile As String In propertyFiles
            For Each found As Match In Regex.Matches(propertyFile, "<(?<name>[A-Za-z_][A-Za-z0-9_.]*)(?:\s[^>]*)?>(?<value>[^<]*)</\k<name>>")
                values(found.Groups("name").Value) = found.Groups("value").Value.Trim()
            Next
        Next
        For pass As Integer = 1 To 5
            Dim changed As Boolean = False
            text = Regex.Replace(text, "\$\((?<name>[A-Za-z_][A-Za-z0-9_.]*)\)",
                                 Function(m As Match) As String
                                     Dim value As String = Nothing
                                     If values.TryGetValue(m.Groups("name").Value, value) AndAlso Not value.Contains("$(" & m.Groups("name").Value & ")", StringComparison.Ordinal) Then
                                         changed = True
                                         Return value
                                     End If
                                     Return m.Value
                                 End Function)
            If Not changed Then
                Exit For
            End If
        Next
        Return text
    End Function

    ''' <summary>
    ''' A Directory.Build.props or Directory.Build.targets of the folder that imports the one above it (GetPathOfFileAbove) cannot be evaluated when there is none,
    ''' and the project cannot be loaded. The ones above the folder of the link belong to the repository and are not downloaded (they can bring a whole build system),
    ''' an empty one in the folder above it lets the project load.
    ''' </summary>
    Private Sub AddEmptyBuildFilesAbove(root As String, limit As String)
        Dim parent As String = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar))
        If parent Is Nothing OrElse Not (parent & Path.DirectorySeparatorChar).StartsWith(limit.TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) Then
            Exit Sub
        End If
        For Each name As String In {"Directory.Build.props", "Directory.Build.targets"}
            Dim own As String = Path.Combine(root, name)
            Dim above As String = Path.Combine(parent, name)
            Try
                If File.Exists(own) AndAlso Not File.Exists(above) AndAlso File.ReadAllText(own).Contains("GetPathOfFileAbove", StringComparison.Ordinal) Then
                    File.WriteAllText(above, "<Project />" & Environment.NewLine)
                End If
            Catch ex As IOException
            Catch ex As UnauthorizedAccessException
            End Try
        Next
    End Sub

    ''' <summary>The path in the folder for a path of the service, Nothing when it would be outside of the folder or is not a name of a file.</summary>
    Friend Shared Function SafeDestination(root As String, relativePath As String) As String
        If String.IsNullOrWhiteSpace(relativePath) OrElse Path.IsPathRooted(relativePath) OrElse relativePath.Contains("\"c) OrElse relativePath.Contains(":"c) Then
            Return Nothing
        End If
        Dim segments As String() = relativePath.Split("/"c)
        Dim invalid As Char() = Path.GetInvalidFileNameChars()
        If segments.Any(Function(s As String) s.Length = 0 OrElse s = "." OrElse s = ".." OrElse s.IndexOfAny(invalid) >= 0 OrElse s.EndsWith("."c) OrElse s.EndsWith(" "c)) Then
            Return Nothing
        End If
        Dim full As String = Path.GetFullPath(Path.Combine(root, String.Join(Path.DirectorySeparatorChar, segments)))
        Dim prefix As String = root.TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
        Return If(full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase), full, Nothing)
    End Function

#End Region

#Region "The services"

    Private Shared Function EscapePath(path As String) As String
        Return String.Join("/", path.Split("/"c).Select(Function(s As String) Uri.EscapeDataString(s)))
    End Function

    ''' <summary>The ways to split the text after blob or tree into the name of the branch and the path, the shortest name first.</summary>
    Private Shared Iterator Function RefSplits(parts As IReadOnlyList(Of String), Optional pathRequired As Boolean = False) As IEnumerable(Of (RefName As String, Path As String))
        For length As Integer = 1 To Math.Min(parts.Count, s_maxRefSplits)
            If pathRequired AndAlso length = parts.Count Then
                Exit For
            End If
            Yield (String.Join("/", parts.Take(length)), String.Join("/", parts.Skip(length)))
        Next
    End Function

    Private Async Function ListGitHubAsync(location As RemoteLocation, cancelToken As CancellationToken) As Task(Of List(Of RemoteFile))
        If location.IsFile Then
            Return Await Me.FileOfRefAndPathAsync(location, Function(r As String, p As String) $"https://raw.githubusercontent.com/{location.Project}/{EscapePath(r)}/{EscapePath(p)}", cancelToken).ConfigureAwait(False)
        End If
        For Each split As (RefName As String, Path As String) In RefSplits(location.RefAndPath)
            Dim json As JsonDocument = Await Me.GetJsonAsync($"https://api.github.com/repos/{location.Project}/git/trees/{Uri.EscapeDataString(split.RefName)}?recursive=1", cancelToken, notFoundIsNull:=True).ConfigureAwait(False)
            If json Is Nothing Then
                Continue For
            End If
            Using json
                Dim root As JsonElement = json.RootElement
                Dim truncated As JsonElement = Nothing
                If root.TryGetProperty("truncated", truncated) AndAlso truncated.ValueKind = JsonValueKind.True Then
                    Throw New RemoteSourceException("That repository is too large to list. Use a link to a folder that is closer to the files.")
                End If
                Dim prefix As String = If(split.Path.Length = 0, "", split.Path.TrimEnd("/"c) & "/")
                Dim files As New List(Of RemoteFile)
                For Each entry As JsonElement In root.GetProperty("tree").EnumerateArray()
                    If entry.GetProperty("type").GetString() <> "blob" Then
                        Continue For
                    End If
                    Dim path As String = entry.GetProperty("path").GetString()
                    If Not path.StartsWith(prefix, StringComparison.Ordinal) Then
                        ' the versions of packages are in a Directory.Packages.props of a folder above, that the projects find by looking up
                        If path.EndsWith("Directory.Packages.props", StringComparison.Ordinal) AndAlso (path.Length = "Directory.Packages.props".Length OrElse path(path.Length - "Directory.Packages.props".Length - 1) = "/"c) Then
                            Dim ancestorFolder As String = If(path.Length = "Directory.Packages.props".Length, "", path.Substring(0, path.Length - "Directory.Packages.props".Length - 1))
                            Dim linkFolder As String = split.Path.Trim("/"c)
                            If ancestorFolder.Length = 0 OrElse linkFolder.StartsWith(ancestorFolder & "/", StringComparison.Ordinal) Then
                                files.Add(New RemoteFile With {
                                    .RelativePath = "Directory.Packages.props",
                                    .AncestorLevels = CountSegments(linkFolder) - CountSegments(ancestorFolder),
                                    .Url = $"https://raw.githubusercontent.com/{location.Project}/{EscapePath(split.RefName)}/{EscapePath(path)}"})
                            End If
                        End If
                        Continue For
                    End If
                    Dim size As JsonElement = Nothing
                    files.Add(New RemoteFile With {
                        .RelativePath = path.Substring(prefix.Length),
                        .Size = If(entry.TryGetProperty("size", size) AndAlso size.ValueKind = JsonValueKind.Number, size.GetInt64(), -1),
                        .Url = $"https://raw.githubusercontent.com/{location.Project}/{EscapePath(split.RefName)}/{EscapePath(path)}"})
                Next
                Return files
            End Using
        Next
        Throw New RemoteSourceException("That folder was not found, check that the repository is public and the link is right.")
    End Function

    Private Shared Function CountSegments(folder As String) As Integer
        Return If(folder.Length = 0, 0, folder.Split("/"c).Length)
    End Function

    Private Async Function ListGitHubRawAsync(location As RemoteLocation, cancelToken As CancellationToken) As Task(Of List(Of RemoteFile))
        Return Await Me.FileOfRefAndPathAsync(location, Function(r As String, p As String) $"https://raw.githubusercontent.com/{location.Project}/{EscapePath(r)}/{EscapePath(p)}", cancelToken).ConfigureAwait(False)
    End Function

    ''' <summary>A link to a file: the way to split the text into branch and path that is a file that exists.</summary>
    Private Async Function FileOfRefAndPathAsync(location As RemoteLocation, urlOf As Func(Of String, String, String), cancelToken As CancellationToken) As Task(Of List(Of RemoteFile))
        For Each split As (RefName As String, Path As String) In RefSplits(location.RefAndPath, pathRequired:=True)
            Dim url As String = urlOf(split.RefName, split.Path)
            If Await Me.ExistsAsync(url, cancelToken).ConfigureAwait(False) Then
                Return New List(Of RemoteFile) From {New RemoteFile With {.RelativePath = split.Path.Substring(split.Path.LastIndexOf("/"c) + 1), .Url = url}}
            End If
        Next
        Throw New RemoteSourceException("That file was not found, check that the repository is public and the link is right.")
    End Function

    Private Async Function ListGistAsync(location As RemoteLocation, cancelToken As CancellationToken) As Task(Of List(Of RemoteFile))
        Dim json As JsonDocument = Await Me.GetJsonAsync($"https://api.github.com/gists/{location.GistId}", cancelToken, notFoundIsNull:=True).ConfigureAwait(False)
        If json Is Nothing Then
            Throw New RemoteSourceException("That gist was not found, check that it is public and the link is right.")
        End If
        Using json
            Dim files As New List(Of RemoteFile)
            For Each file As JsonProperty In json.RootElement.GetProperty("files").EnumerateObject()
                Dim rawUrl As JsonElement = Nothing
                Dim size As JsonElement = Nothing
                If Not file.Value.TryGetProperty("raw_url", rawUrl) Then
                    Continue For
                End If
                files.Add(New RemoteFile With {
                    .RelativePath = file.Value.GetProperty("filename").GetString(),
                    .Size = If(file.Value.TryGetProperty("size", size) AndAlso size.ValueKind = JsonValueKind.Number, size.GetInt64(), -1),
                    .Url = rawUrl.GetString()})
            Next
            Return files
        End Using
    End Function

    Private Async Function ListGitLabAsync(location As RemoteLocation, cancelToken As CancellationToken) As Task(Of List(Of RemoteFile))
        Dim project As String = Uri.EscapeDataString(location.Project)
        If location.IsFile Then
            Return Await Me.FileOfRefAndPathAsync(location, Function(r As String, p As String) $"https://gitlab.com/api/v4/projects/{project}/repository/files/{Uri.EscapeDataString(p)}/raw?ref={Uri.EscapeDataString(r)}", cancelToken).ConfigureAwait(False)
        End If
        For Each split As (RefName As String, Path As String) In RefSplits(location.RefAndPath)
            Dim files As New List(Of RemoteFile)
            Dim prefix As String = If(split.Path.Length = 0, "", split.Path.TrimEnd("/"c) & "/")
            Dim page As Integer = 1
            Dim found As Boolean = False
            Do
                Dim url As String = $"https://gitlab.com/api/v4/projects/{project}/repository/tree?ref={Uri.EscapeDataString(split.RefName)}&path={Uri.EscapeDataString(split.Path)}&recursive=true&per_page=100&page={page}"
                Dim response As (Json As JsonDocument, NextPage As String) = Await Me.GetJsonPageAsync(url, cancelToken).ConfigureAwait(False)
                If response.Json Is Nothing Then
                    Exit Do
                End If
                found = True
                Using response.Json
                    For Each entry As JsonElement In response.Json.RootElement.EnumerateArray()
                        If entry.GetProperty("type").GetString() <> "blob" Then
                            Continue For
                        End If
                        Dim path As String = entry.GetProperty("path").GetString()
                        If path.StartsWith(prefix, StringComparison.Ordinal) Then
                            files.Add(New RemoteFile With {
                                .RelativePath = path.Substring(prefix.Length),
                                .Url = $"https://gitlab.com/api/v4/projects/{project}/repository/files/{Uri.EscapeDataString(path)}/raw?ref={Uri.EscapeDataString(split.RefName)}"})
                        End If
                    Next
                End Using
                If String.IsNullOrEmpty(response.NextPage) OrElse page >= 50 Then
                    Exit Do
                End If
                page += 1
            Loop
            If found Then
                Return files
            End If
        Next
        Throw New RemoteSourceException("That folder was not found, check that the project is public and the link is right.")
    End Function

#End Region

#Region "The requests"

    Private Shared Sub CheckAllowed(url As String)
        Dim uri As Uri = Nothing
        If Not Uri.TryCreate(url, UriKind.Absolute, uri) OrElse uri.Scheme <> Uri.UriSchemeHttps OrElse Not s_allowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase) Then
            Throw New RemoteSourceException($"A download from {If(uri Is Nothing, "that address", uri.Host)} is not allowed.")
        End If
    End Sub

    Private Shared Sub CheckAnswer(response As HttpResponseMessage)
        ' a redirect must not have led somewhere else
        If response.RequestMessage?.RequestUri IsNot Nothing Then
            CheckAllowed(response.RequestMessage.RequestUri.ToString())
        End If
        If response.StatusCode = HttpStatusCode.Forbidden OrElse response.StatusCode = HttpStatusCode.TooManyRequests Then
            Throw New RemoteSourceException("The service refused the request, which is usually the limit of requests without signing in. Try again later.")
        End If
        If Not response.IsSuccessStatusCode AndAlso response.StatusCode <> HttpStatusCode.NotFound Then
            Throw New RemoteSourceException($"The service answered with {CInt(response.StatusCode)} {response.ReasonPhrase}.")
        End If
    End Sub

    Private Async Function ExistsAsync(url As String, cancelToken As CancellationToken) As Task(Of Boolean)
        CheckAllowed(url)
        Using response As HttpResponseMessage = Await _client.SendAsync(New HttpRequestMessage(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancelToken).ConfigureAwait(False)
            CheckAnswer(response)
            Return response.IsSuccessStatusCode
        End Using
    End Function

    Private Async Function GetJsonAsync(url As String, cancelToken As CancellationToken, notFoundIsNull As Boolean) As Task(Of JsonDocument)
        Dim page As (Json As JsonDocument, NextPage As String) = Await Me.GetJsonPageAsync(url, cancelToken).ConfigureAwait(False)
        Return page.Json
    End Function

    Private Async Function GetJsonPageAsync(url As String, cancelToken As CancellationToken) As Task(Of (Json As JsonDocument, NextPage As String))
        CheckAllowed(url)
        Using response As HttpResponseMessage = Await _client.SendAsync(New HttpRequestMessage(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancelToken).ConfigureAwait(False)
            CheckAnswer(response)
            If Not response.IsSuccessStatusCode Then
                Return (Nothing, Nothing)
            End If
            Dim nextPage As String = Nothing
            Dim values As IEnumerable(Of String) = Nothing
            If response.Headers.TryGetValues("X-Next-Page", values) Then
                nextPage = values.FirstOrDefault()
            End If
            Dim bytes As Byte() = Await ReadLimitedAsync(response, 20L * 1024 * 1024, cancelToken).ConfigureAwait(False)
            If bytes Is Nothing Then
                Throw New RemoteSourceException("The answer of the service is too large.")
            End If
            Return (JsonDocument.Parse(bytes), nextPage)
        End Using
    End Function

    ''' <returns>The bytes of the file, Nothing when it is larger than the limit.</returns>
    Private Async Function GetBytesAsync(url As String, maxBytes As Long, cancelToken As CancellationToken) As Task(Of Byte())
        CheckAllowed(url)
        Using response As HttpResponseMessage = Await _client.SendAsync(New HttpRequestMessage(HttpMethod.Get, url), HttpCompletionOption.ResponseHeadersRead, cancelToken).ConfigureAwait(False)
            CheckAnswer(response)
            If Not response.IsSuccessStatusCode Then
                Throw New RemoteSourceException($"A file could not be downloaded: {url}")
            End If
            Return Await ReadLimitedAsync(response, maxBytes, cancelToken).ConfigureAwait(False)
        End Using
    End Function

    Private Shared Async Function ReadLimitedAsync(response As HttpResponseMessage, maxBytes As Long, cancelToken As CancellationToken) As Task(Of Byte())
        Dim declared As Long? = response.Content.Headers.ContentLength
        If declared.HasValue AndAlso declared.Value > maxBytes Then
            Return Nothing
        End If
        Using stream As Stream = Await response.Content.ReadAsStreamAsync(cancelToken).ConfigureAwait(False)
            Using memory As New MemoryStream
                Dim buffer(81919) As Byte
                Do
                    Dim read As Integer = Await stream.ReadAsync(buffer, 0, buffer.Length, cancelToken).ConfigureAwait(False)
                    If read = 0 Then
                        Exit Do
                    End If
                    memory.Write(buffer, 0, read)
                    If memory.Length > maxBytes Then
                        Return Nothing
                    End If
                Loop
                Return memory.ToArray()
            End Using
        End Using
    End Function

#End Region

End Class
