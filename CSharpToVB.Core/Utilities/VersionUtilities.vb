' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Friend Module VersionUtilities

    ''' <summary>
    ''' A version as major.minor.build, without the revision that is always 0 (6.0.0 and not 6.0.0.0).
    ''' </summary>
    Friend Function DisplayVersion(version As Version) As String
        Return $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}"
    End Function

End Module
