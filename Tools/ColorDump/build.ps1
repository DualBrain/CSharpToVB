# Builds ColorDump.vsix, the Visual Studio extension that writes the editor colours of the current theme to a CSV.
#
# The standard VSSDK packaging step does not work with the Visual Studio 18 targets (they pass an argument that
# the 17.8 packaging tool doesn't know), so the build runs as far as the intermediate files and the package
# is made by calling VsixUtil.exe directly.
#
#   powershell -File build.ps1        ->  bin\ColorDump.vsix

$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -prerelease -products '*' -requires Microsoft.VisualStudio.Workload.VisualStudioExtension -property installationPath
if (-not $vs) { throw 'Visual Studio with the "Visual Studio extension development" workload was not found.' }
$msbuild = Join-Path $vs 'MSBuild\Current\Bin\MSBuild.exe'

$obj = Join-Path $here 'obj\Debug\net472'
$out = Join-Path $here 'bin\Debug\net472'
$tpl = Join-Path $here 'obj\tpl'
New-Item -ItemType Directory -Force $tpl, $out | Out-Null
$props = @("-p:FileManifest=$(Join-Path $here 'obj\files.json')", "-p:OutDir=$out\", "-p:TemplateOutputDirectory=$tpl",
           "-p:IntermediateOutputPath=$obj\")

Write-Host 'The MSBuild error about VsixUtil.exe below is expected, the package is made after it.'
# the last target fails when it runs VsixUtil with the argument it doesn't know, the files it needs exist by then
& $msbuild (Join-Path $here 'ColorDump.csproj') -restore -t:Build`;GeneratePkgDef`;CopyPkgDef`;CreateVsixContainer -v:m @props | Out-Host
foreach ($needed in 'extension.vsixmanifest', 'ColorDump.pkgdef', 'ColorDump.dll') {
    if (-not (Test-Path (Join-Path $obj $needed))) { throw "The build did not make $needed." }
}

$vsixUtil = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.vssdk.buildtools\*\tools\VSSDK\bin\VsixUtil.exe" |
    Sort-Object FullName | Select-Object -Last 1
if (-not $vsixUtil) { throw 'VsixUtil.exe was not found, restore the Microsoft.VSSDK.BuildTools package.' }
$schemas = Join-Path (Split-Path $vsixUtil.DirectoryName) 'schemas'
$vsix = Join-Path $here 'bin\ColorDump.vsix'
Remove-Item $vsix -ErrorAction SilentlyContinue
& $vsixUtil.FullName package -sourceManifest (Join-Path $obj 'extension.vsixmanifest') -outputPath $vsix `
    -files (Join-Path $here 'obj\files.json') -compressionLevel NotCompressed -is64BitBuild -vsixSchemaPath $schemas | Out-Host
if (-not (Test-Path $vsix)) { throw 'The package was not made.' }
"Built $vsix"
