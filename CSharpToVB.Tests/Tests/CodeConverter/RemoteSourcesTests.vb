' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Net
Imports System.Net.Http
Imports System.Threading
Imports Xunit

Namespace Tests.CodeConverter

    ''' <summary>
    ''' Links to GitHub and GitLab: what is recognized as one, and what is downloaded, with the services answering from memory.
    ''' </summary>
    Public Class RemoteSourcesTests

        ''' <summary>A service that answers from a table of addresses, anything else is not found.</summary>
        Private NotInheritable Class FakeService
            Inherits HttpMessageHandler

            Public ReadOnly Answers As New Dictionary(Of String, (Status As HttpStatusCode, Body As String, Headers As Dictionary(Of String, String)))(StringComparer.Ordinal)
            Public ReadOnly Requests As New List(Of String)

            Public Sub Add(url As String, body As String, Optional status As HttpStatusCode = HttpStatusCode.OK, Optional headers As Dictionary(Of String, String) = Nothing)
                Me.Answers(url) = (status, body, headers)
            End Sub

            Protected Overrides Function SendAsync(request As HttpRequestMessage, cancellationToken As CancellationToken) As Task(Of HttpResponseMessage)
                Dim url As String = request.RequestUri.AbsoluteUri
                Me.Requests.Add(url)
                Dim answer As (Status As HttpStatusCode, Body As String, Headers As Dictionary(Of String, String))
                Dim response As HttpResponseMessage
                If Me.Answers.TryGetValue(url, answer) Then
                    response = New HttpResponseMessage(answer.Status) With {.Content = New StringContent(answer.Body), .RequestMessage = request}
                    If answer.Headers IsNot Nothing Then
                        For Each header As KeyValuePair(Of String, String) In answer.Headers
                            response.Headers.Add(header.Key, header.Value)
                        Next
                    End If
                Else
                    response = New HttpResponseMessage(HttpStatusCode.NotFound) With {.Content = New StringContent(""), .RequestMessage = request}
                End If
                Return Task.FromResult(response)
            End Function

        End Class

        Private Shared Function Download(service As FakeService, link As String, folder As String, Optional limits As RemoteLimits = Nothing) As RemoteDownloadResult
            Dim location As RemoteLocation = Nothing
            Assert.True(RemoteSources.TryParse(link, location), link)
            Dim sources As New RemoteSources(New HttpClient(service), limits)
            Return sources.DownloadAsync(location, folder, CancellationToken.None).GetAwaiter().GetResult()
        End Function

        Private Shared Function NewFolder() As String
            Return IO.Path.Combine(IO.Path.GetTempPath(), "rem" & Guid.NewGuid().ToString("N"))
        End Function

        Private Shared Sub Cleanup(folder As String)
            If IO.Directory.Exists(folder) Then
                IO.Directory.Delete(folder, True)
            End If
        End Sub

        <Theory>
        <InlineData("https://github.com/owner/repo/blob/main/src/File.cs")>
        <InlineData("https://github.com/owner/repo/blob/main/src/File.cs#L10-L20")>
        <InlineData("  https://github.com/owner/repo/blob/main/src/File.cs  ")>
        <InlineData("https://github.com/owner/repo/tree/main/src")>
        <InlineData("https://github.com/owner/repo/tree/main")>
        <InlineData("https://github.com/owner/repo/tree/feature/x/src/Folder")>
        <InlineData("https://raw.githubusercontent.com/owner/repo/main/src/File.cs")>
        <InlineData("https://gist.github.com/user/0123456789abcdef0123456789abcdef")>
        <InlineData("https://gist.github.com/0123456789abcdef0123456789abcdef")>
        <InlineData("https://gitlab.com/group/project/-/blob/main/src/File.cs")>
        <InlineData("https://gitlab.com/group/sub/project/-/tree/main/src")>
        Public Shared Sub LinksToFilesFoldersAndGistsAreRecognized(text As String)
            Dim location As RemoteLocation = Nothing
            Assert.True(RemoteSources.TryParse(text, location), text)
            Assert.NotNull(location)
        End Sub

        <Theory>
        <InlineData("")>
        <InlineData("class C { }")>
        <InlineData("http://github.com/owner/repo/blob/main/File.cs")>
        <InlineData("https://github.com/owner")>
        <InlineData("https://example.com/owner/repo/blob/main/File.cs")>
        <InlineData("https://github.com.evil.example/owner/repo/blob/main/File.cs")>
        <InlineData("https://user:pass@github.com/owner/repo/blob/main/File.cs")>
        <InlineData("https://github.com:8443/owner/repo/blob/main/File.cs")>
        <InlineData("https://github.com/owner/repo/blob/main/../../etc/File.cs")>
        <InlineData("https://github.com/owner/repo/issues/12")>
        <InlineData("https://gist.github.com/user")>
        <InlineData("https://gitlab.com/group/project")>
        <InlineData("see https://github.com/owner/repo/blob/main/File.cs for it")>
        <InlineData("https://github.com/owner/repo/blob/main/File.cs" & vbLf & "https://github.com/owner/repo/blob/main/Other.cs")>
        Public Shared Sub OtherTextIsNotALink(text As String)
            Dim location As RemoteLocation = Nothing
            Assert.False(RemoteSources.TryParse(text, location), text)
            Assert.Null(location)
        End Sub

        <Theory>
        <InlineData("https://sourceforge.net/projects/famistudio.mirror/files/4.5.4/FamiStudio454-WinPortableExe.zip/download", "FamiStudio454-WinPortableExe.zip")>
        <InlineData("https://github.com/owner/repo/archive/refs/heads/main.zip", "main.zip")>
        <InlineData("https://github.com/owner/repo/releases/download/v1/Source.zip", "Source.zip")>
        <InlineData("https://example.com/files/Code.zip", "Code.zip")>
        Public Shared Sub ALinkToAZipFileIsRecognized(link As String, name As String)
            Dim location As RemoteLocation = Nothing
            Assert.True(RemoteSources.TryParse(link, location), link)
            Assert.Equal(RemoteHost.Zip, location.Host)
            Assert.Equal(name, location.DisplayName)
        End Sub

        <Theory>
        <InlineData("https://github.com/gerardog/gsudo")>
        <InlineData("https://github.com/gerardog/gsudo/")>
        <InlineData("https://github.com/gerardog/gsudo.git")>
        Public Shared Sub ALinkToAWholeGitHubRepositoryIsItsDefaultBranchAsAZip(link As String)
            Dim location As RemoteLocation = Nothing
            Assert.True(RemoteSources.TryParse(link, location), link)
            Assert.Equal(RemoteHost.Zip, location.Host)
            Assert.Equal("gerardog/gsudo", location.DisplayName)
            Assert.Equal("https://github.com/gerardog/gsudo/archive/HEAD.zip", location.Link)
        End Sub

        <Theory>
        <InlineData("https://github.com/features")>
        <InlineData("https://github.com/gerardog")>
        <InlineData("https://github.com/gerardog/gsudo?tab=readme")>
        Public Shared Sub OtherAddressesOfGitHubAreNotARepository(link As String)
            Dim location As RemoteLocation = Nothing
            Assert.False(RemoteSources.TryParse(link, location), link)
        End Sub

        <Theory>
        <InlineData("https://sourceforge.net/projects/famistudio.mirror/files/4.5.4/FamiStudio454.exe/download")>
        <InlineData("http://sourceforge.net/projects/x/files/a.zip/download")>
        Public Shared Sub ALinkToSomethingElseIsNotAZipLink(link As String)
            Dim location As RemoteLocation = Nothing
            Assert.False(RemoteSources.TryParse(link, location), link)
        End Sub

        <Fact>
        Public Shared Sub ThePageThatSaysTheDownloadStartsInAMomentIsFollowedToTheFile()
            Dim page As New Uri("https://sourceforge.net/projects/p/files/a.zip/download")
            Assert.Equal("https://downloads.example.org/p/a.zip?x=1&y=2",
                         RemoteSources.LinkToZipInPage("<html><head><meta http-equiv=""refresh"" content=""5; url=https://downloads.example.org/p/a.zip?x=1&amp;y=2""></head></html>", page))
            Assert.Equal("https://downloads.example.org/p/a.zip?use_mirror=m",
                         RemoteSources.LinkToZipInPage("<a class=""direct"" href=""/other"">x</a><a href='https://downloads.example.org/p/a.zip?use_mirror=m'>direct link</a>", page))
            Assert.Null(RemoteSources.LinkToZipInPage("<a href=""http://downloads.example.org/a.zip"">insecure</a>", page))
            Assert.Null(RemoteSources.LinkToZipInPage("<html>nothing</html>", page))
        End Sub

        <Fact>
        Public Shared Sub AZipFileIsDownloadedAndTooBigOneIsNot()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://sourceforge.net/projects/p/files/a.zip/download", "PKzipbytes")
                Dim location As RemoteLocation = Nothing
                Assert.True(RemoteSources.TryParse("https://sourceforge.net/projects/p/files/a.zip/download", location))
                Dim zipPath As String = IO.Path.Combine(folder, "a.zip")
                Dim sources As New RemoteSources(New HttpClient(service))
                sources.DownloadZipAsync(location, zipPath, 1024, CancellationToken.None).GetAwaiter().GetResult()
                Assert.Equal("PKzipbytes", IO.File.ReadAllText(zipPath))
                Assert.Throws(Of RemoteSourceException)(Sub() sources.DownloadZipAsync(location, zipPath, 4, CancellationToken.None).GetAwaiter().GetResult())
                service.Add("https://sourceforge.net/projects/p/files/b.zip/download", "<html>not a zip</html>")
                Dim other As RemoteLocation = Nothing
                Assert.True(RemoteSources.TryParse("https://sourceforge.net/projects/p/files/b.zip/download", other))
                Assert.Throws(Of RemoteSourceException)(Sub() sources.DownloadZipAsync(other, IO.Path.Combine(folder, "b.zip"), 1024, CancellationToken.None).GetAwaiter().GetResult())
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub AFileOfGitHubIsDownloaded()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/File.cs", "class C { }")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/blob/main/src/File.cs", folder)
                Assert.Equal(1, result.FileCount)
                Assert.Equal("class C { }", IO.File.ReadAllText(IO.Path.Combine(folder, "File.cs")))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub AFolderOfGitHubIsDownloadedRelativeToIt()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                            "{""truncated"":false,""tree"":[" &
                            "{""path"":""src/A.cs"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/sub/B.cs"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/App.csproj"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/logo.png"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/obj/Generated.cs"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/.vs/state.json"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/sub"",""type"":""tree""}," &
                            "{""path"":""other/C.cs"",""type"":""blob"",""size"":10}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/A.cs", "class A { }")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/sub/B.cs", "class B { }")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/App.csproj", "<Project />")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/logo.png", "png")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/tree/main/src", folder)
                Assert.Equal(4, result.FileCount)
                Assert.False(IO.Directory.Exists(IO.Path.Combine(folder, ".vs")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "A.cs")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "sub", "B.cs")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "App.csproj")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "logo.png")))
                Assert.False(IO.Directory.Exists(IO.Path.Combine(folder, "obj")))
                Assert.DoesNotContain(service.Requests, Function(r As String) r.Contains("other/C.cs", StringComparison.Ordinal))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ABranchWithASlashIsFoundByTrying()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/feature%2Fx?recursive=1",
                            "{""truncated"":false,""tree"":[{""path"":""src/A.cs"",""type"":""blob"",""size"":10}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/feature/x/src/A.cs", "class A { }")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/tree/feature/x/src", folder)
                Assert.Equal(1, result.FileCount)
                Assert.Equal("class A { }", IO.File.ReadAllText(IO.Path.Combine(folder, "A.cs")))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub ARepositoryTooLargeToListIsRefused()
            Dim service As New FakeService
            service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1", "{""truncated"":true,""tree"":[]}")
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://github.com/owner/repo/tree/main", NewFolder()))
            Assert.Contains("too large", ex.Message, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub TooManyFilesAreRefusedBeforeAnythingIsDownloaded()
            Dim service As New FakeService
            service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                        "{""truncated"":false,""tree"":[{""path"":""A.cs"",""type"":""blob"",""size"":1},{""path"":""B.cs"",""type"":""blob"",""size"":1},{""path"":""C.cs"",""type"":""blob"",""size"":1}]}")
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://github.com/owner/repo/tree/main", NewFolder(), New RemoteLimits With {.MaxFiles = 2}))
            Assert.Contains("smaller folder", ex.Message, StringComparison.Ordinal)
            Assert.DoesNotContain(service.Requests, Function(r As String) r.StartsWith("https://raw.", StringComparison.Ordinal))
        End Sub

        <Fact>
        Public Shared Sub TooMuchDataIsRefused()
            Dim service As New FakeService
            service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                        "{""truncated"":false,""tree"":[{""path"":""A.cs"",""type"":""blob"",""size"":900000},{""path"":""B.cs"",""type"":""blob"",""size"":900000}]}")
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://github.com/owner/repo/tree/main", NewFolder(), New RemoteLimits With {.MaxTotalBytes = 1000000}))
            Assert.Contains("MB", ex.Message, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AFileThatIsTooLargeIsLeftOutAndTold()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                            "{""truncated"":false,""tree"":[{""path"":""A.cs"",""type"":""blob"",""size"":5},{""path"":""Big.cs"",""type"":""blob"",""size"":5000}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/A.cs", "class A { }")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/tree/main", folder, New RemoteLimits With {.MaxFileBytes = 100})
                Assert.Equal(1, result.FileCount)
                Assert.Contains(result.Skipped, Function(s As String) s.StartsWith("Big.cs", StringComparison.Ordinal))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub NamesThatLeaveTheFolderAreLeftOut()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                            "{""truncated"":false,""tree"":[" &
                            "{""path"":""A.cs"",""type"":""blob"",""size"":5}," &
                            "{""path"":""../evil.cs"",""type"":""blob"",""size"":5}," &
                            "{""path"":""sub/../../evil2.cs"",""type"":""blob"",""size"":5}," &
                            "{""path"":""C:/evil3.cs"",""type"":""blob"",""size"":5}," &
                            "{""path"":""sub\\evil4.cs"",""type"":""blob"",""size"":5}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/A.cs", "class A { }")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/tree/main", folder)
                Assert.Equal(1, result.FileCount)
                ' the two with .. are left out as folders that start with a dot, the other two for their names
                Assert.Equal(2, result.Skipped.Count)
                Assert.False(IO.File.Exists(IO.Path.Combine(IO.Path.GetDirectoryName(folder), "evil.cs")))
                Assert.DoesNotContain(service.Requests, Function(r As String) r.Contains("evil", StringComparison.Ordinal))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub AFolderWithoutCSharpIsRefused()
            Dim service As New FakeService
            service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1", "{""truncated"":false,""tree"":[{""path"":""readme.txt"",""type"":""blob"",""size"":5}]}")
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://github.com/owner/repo/tree/main", NewFolder()))
            Assert.Contains("no C# files", ex.Message, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AMissingFolderIsExplained()
            Dim service As New FakeService
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://github.com/owner/repo/tree/main/src", NewFolder()))
            Assert.Contains("not found", ex.Message, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub TheLimitOfRequestsIsExplained()
            Dim service As New FakeService
            service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1", "{}", HttpStatusCode.Forbidden)
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://github.com/owner/repo/tree/main", NewFolder()))
            Assert.Contains("Try again later", ex.Message, StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Shared Sub AGistIsDownloaded()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/gists/0123456789abcdef0123456789abcdef",
                            "{""files"":{""A.cs"":{""filename"":""A.cs"",""size"":5,""raw_url"":""https://gist.githubusercontent.com/user/0123/raw/A.cs""}," &
                            """notes.txt"":{""filename"":""notes.txt"",""size"":5,""raw_url"":""https://gist.githubusercontent.com/user/0123/raw/notes.txt""}}}")
                service.Add("https://gist.githubusercontent.com/user/0123/raw/A.cs", "class A { }")
                service.Add("https://gist.githubusercontent.com/user/0123/raw/notes.txt", "notes")
                Dim result As RemoteDownloadResult = Download(service, "https://gist.github.com/user/0123456789abcdef0123456789abcdef", folder)
                Assert.Equal(2, result.FileCount)
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "A.cs")))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub AGistFileOfAnotherHostIsNotFetched()
            Dim service As New FakeService
            service.Add("https://api.github.com/gists/0123456789abcdef0123456789abcdef",
                        "{""files"":{""A.cs"":{""filename"":""A.cs"",""size"":5,""raw_url"":""https://example.com/raw/A.cs""}}}")
            Dim ex As RemoteSourceException = Assert.Throws(Of RemoteSourceException)(Sub() Download(service, "https://gist.github.com/0123456789abcdef0123456789abcdef", NewFolder()))
            Assert.Contains("not allowed", ex.Message, StringComparison.Ordinal)
            Assert.DoesNotContain(service.Requests, Function(r As String) r.Contains("example.com", StringComparison.Ordinal))
        End Sub

        <Fact>
        Public Shared Sub AFolderOfGitLabIsDownloadedPageByPage()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://gitlab.com/api/v4/projects/group%2Fproject/repository/tree?ref=main&path=src&recursive=true&per_page=100&page=1",
                            "[{""path"":""src/A.cs"",""type"":""blob""},{""path"":""src/sub"",""type"":""tree""}]", headers:=New Dictionary(Of String, String) From {{"X-Next-Page", "2"}})
                service.Add("https://gitlab.com/api/v4/projects/group%2Fproject/repository/tree?ref=main&path=src&recursive=true&per_page=100&page=2",
                            "[{""path"":""src/sub/B.cs"",""type"":""blob""}]")
                service.Add("https://gitlab.com/api/v4/projects/group%2Fproject/repository/files/src%2FA.cs/raw?ref=main", "class A { }")
                service.Add("https://gitlab.com/api/v4/projects/group%2Fproject/repository/files/src%2Fsub%2FB.cs/raw?ref=main", "class B { }")
                Dim result As RemoteDownloadResult = Download(service, "https://gitlab.com/group/project/-/tree/main/src", folder)
                Assert.Equal(2, result.FileCount)
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "A.cs")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "sub", "B.cs")))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub AFileOfGitLabIsDownloaded()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://gitlab.com/api/v4/projects/group%2Fproject/repository/files/src%2FFile.cs/raw?ref=main", "class C { }")
                Dim result As RemoteDownloadResult = Download(service, "https://gitlab.com/group/project/-/blob/main/src/File.cs", folder)
                Assert.Equal(1, result.FileCount)
                Assert.Equal("class C { }", IO.File.ReadAllText(IO.Path.Combine(folder, "File.cs")))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub TheVisualBasicProjectsOfASolutionAreDownloadedToo()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                            "{""truncated"":false,""tree"":[" &
                            "{""path"":""s/App.sln"",""type"":""blob"",""size"":10}," &
                            "{""path"":""s/A.cs"",""type"":""blob"",""size"":10}," &
                            "{""path"":""s/VisualBasic/App.vbproj"",""type"":""blob"",""size"":10}," &
                            "{""path"":""s/VisualBasic/M.vb"",""type"":""blob"",""size"":10}," &
                            "{""path"":""s/build.ps1"",""type"":""blob"",""size"":10}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/s/App.sln", "sln")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/s/A.cs", "class A { }")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/s/VisualBasic/App.vbproj", "<Project />")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/s/build.ps1", "x")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/s/VisualBasic/M.vb", "Module M" & vbLf & "End Module")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/tree/main/s", folder)
                Assert.Equal(5, result.FileCount)
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "VisualBasic", "App.vbproj")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "VisualBasic", "M.vb")))
                Assert.True(IO.File.Exists(IO.Path.Combine(folder, "build.ps1")))
            Finally
                Cleanup(folder)
            End Try
        End Sub

        <Fact>
        Public Shared Sub VersionPropertiesOfThePackageVersionsAreWrittenInPlace()
            Dim resolved As String = RemoteSources.ResolveVersionProperties(
                "<PackageVersion Include=""A"" Version=""$(AVersion)"" /><PackageVersion Include=""B"" Version=""$(BVersion)"" />",
                {"<Project><PropertyGroup><APackageVersion>1.2.3</APackageVersion></PropertyGroup></Project>",
                 "<Project><PropertyGroup><AVersion>$(APackageVersion)</AVersion></PropertyGroup></Project>"})
            Assert.Equal("<PackageVersion Include=""A"" Version=""1.2.3"" /><PackageVersion Include=""B"" Version=""$(BVersion)"" />", resolved)
        End Sub

        <Fact>
        Public Shared Sub ThePackageVersionsAboveAFolderAreDownloadedAboveIt()
            Dim stage As String = NewFolder()
            Try
                Dim folder As String = IO.Path.Combine(stage, "repo", "src", "Samples")
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                            "{""truncated"":false,""tree"":[" &
                            "{""path"":""Directory.Packages.props"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/Directory.Packages.props"",""type"":""blob"",""size"":10}," &
                            "{""path"":""other/Directory.Packages.props"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/Samples/Directory.Packages.props"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/Samples/Directory.Build.props"",""type"":""blob"",""size"":10}," &
                            "{""path"":""src/Samples/A.cs"",""type"":""blob"",""size"":10}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/Directory.Packages.props", "root")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/Directory.Packages.props", "src")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/Samples/Directory.Packages.props", "own")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/Samples/A.cs", "class A { }")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/src/Samples/Directory.Build.props", "<Project><Import Project=""$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))"" /></Project>")
                Dim location As RemoteLocation = Nothing
                Assert.True(RemoteSources.TryParse("https://github.com/owner/repo/tree/main/src/Samples", location))
                Dim result As RemoteDownloadResult = New RemoteSources(New HttpClient(service)).DownloadAsync(location, folder, CancellationToken.None, Nothing, stage).GetAwaiter().GetResult()
                Assert.Equal(3, result.FileCount)
                Assert.Equal("own", IO.File.ReadAllText(IO.Path.Combine(folder, "Directory.Packages.props")))
                Assert.Equal("src", IO.File.ReadAllText(IO.Path.Combine(stage, "repo", "src", "Directory.Packages.props")))
                Assert.Equal("root", IO.File.ReadAllText(IO.Path.Combine(stage, "repo", "Directory.Packages.props")))
                Assert.True(IO.File.Exists(IO.Path.Combine(stage, "repo", "src", "Directory.Build.props")))
                Assert.DoesNotContain(service.Requests, Function(r As String) r.Contains("other/", StringComparison.Ordinal))
            Finally
                Cleanup(stage)
            End Try
        End Sub

        <Fact>
        Public Shared Sub PackageVersionsAboveAreNotDownloadedWithoutALimit()
            Dim folder As String = NewFolder()
            Try
                Dim service As New FakeService
                service.Add("https://api.github.com/repos/owner/repo/git/trees/main?recursive=1",
                            "{""truncated"":false,""tree"":[{""path"":""Directory.Packages.props"",""type"":""blob"",""size"":10},{""path"":""s/A.cs"",""type"":""blob"",""size"":10}]}")
                service.Add("https://raw.githubusercontent.com/owner/repo/main/s/A.cs", "class A { }")
                Dim result As RemoteDownloadResult = Download(service, "https://github.com/owner/repo/tree/main/s", folder)
                Assert.Equal(1, result.FileCount)
                Assert.DoesNotContain(service.Requests, Function(r As String) r.EndsWith("Directory.Packages.props", StringComparison.Ordinal))
            Finally
                Cleanup(folder)
            End Try
        End Sub

    End Class
End Namespace
