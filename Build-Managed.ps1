[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$version = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'VERSION')).Trim()
if ($version -cnotmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw 'VERSION must be in MAJOR.MINOR.PATCH format, for example 0.1.1.'
}
if (@($version.Split('.') | Where-Object { $_.Length -gt 5 -or [int]$_ -gt 65534 }).Count) {
    throw 'Windows file version components must be between 0 and 65534.'
}
$cache = Join-Path $env:LOCALAPPDATA 'eMClient-Proxy\managed-dev'

function Get-Package([string]$Name, [string]$Version, [string]$Hash, [string]$RequiredFile) {
    $archive = Join-Path $cache ($Name + '.zip')
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive).Hash -ne $Hash) {
        $url = "https://api.nuget.org/v3-flatcontainer/$Name/$Version/$Name.$Version.nupkg"
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $archive
    }
    if ((Get-FileHash -LiteralPath $archive).Hash -ne $Hash) { throw "Package hash mismatch: $Name" }
    $destination = Join-Path $cache $Name
    if (!(Test-Path -LiteralPath (Join-Path $destination $RequiredFile))) {
        Expand-Archive -LiteralPath $archive -DestinationPath $destination -Force
    }
    return $destination
}

[IO.Directory]::CreateDirectory($cache) | Out-Null
$compilerFiles = Get-Package 'microsoft.net.compilers.toolset' '4.11.0' 'DB165C75F0D0386D078D01448F96C93F8222320633E4FE828F5D1BF8C99B7D6F' 'tasks\net472\csc.exe'
$harmonyFiles = Get-Package 'lib.harmony' '2.4.2' 'D64592E53090464559FCE48612C9CA7C8DC73113841376B7AA3455F46FC5D579' 'lib\net8.0\0Harmony.dll'
$compiler = Join-Path $compilerFiles 'tasks\net472\csc.exe'
$harmony = Join-Path $harmonyFiles 'lib\net8.0\0Harmony.dll'
$releaseDirectory = Join-Path $PSScriptRoot 'dist'
[IO.Directory]::CreateDirectory($releaseDirectory) | Out-Null
$destination = Join-Path $releaseDirectory ('.build-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($destination) | Out-Null
try {
    $versionSource = Join-Path $destination 'BuildVersion.cs'
    $versionText = @"
    [assembly: System.Reflection.AssemblyFileVersion("$version.0")]
    [assembly: System.Reflection.AssemblyInformationalVersion("v$version")]
    internal static class BuildVersion { internal const string FileVersion = "$version.0"; }
"@
    [IO.File]::WriteAllText($versionSource, $versionText, [Text.UTF8Encoding]::new($false))
    $net8Files = Get-Package 'microsoft.netcore.app.ref' '8.0.30' '02FBCE7941477E456D31000CA8056B2449AF904CB1E06E8591E6592E3DBA7012' 'ref\net8.0\System.Runtime.dll'
    $protectedDataFiles = Get-Package 'system.security.cryptography.protecteddata' '8.0.0' '7DBD296BDB10C4DFA6AF4BE75E0D4881BC78F4268EA92F860E44DF58D6E852FB' 'lib\net8.0\System.Security.Cryptography.ProtectedData.dll'
    $references = @(Get-ChildItem -LiteralPath (Join-Path $net8Files 'ref\net8.0') -Filter '*.dll' -File | ForEach-Object { '/reference:' + $_.FullName })
    $references += '/reference:' + (Join-Path $protectedDataFiles 'lib\net8.0\System.Security.Cryptography.ProtectedData.dll')
    $references += '/reference:' + $harmony
    $sources = @((Join-Path $PSScriptRoot 'managed\StartupHook.cs'),(Join-Path $PSScriptRoot 'managed\MailProxy.cs'),(Join-Path $PSScriptRoot 'managed\ProxyOptions.cs'),(Join-Path $PSScriptRoot 'managed\HttpTunnel.cs'))
    & $compiler /nologo /nostdlib+ /noconfig /target:library /optimize+ /deterministic+ /warnaserror+ ('/out:' + (Join-Path $destination 'eMClient.Proxy.Managed.dll')) @references @sources $versionSource
    if ($LASTEXITCODE) { throw 'Managed plugin compile failed.' }
    $net48Files = Get-Package 'microsoft.netframework.referenceassemblies.net48' '1.0.3' '8A7E348538E7EB91351696911689F49E3D4F63F8BAB517432BBE159B8B1104A2' 'build\.NETFramework\v4.8\mscorlib.dll'
    $framework = Join-Path $net48Files 'build\.NETFramework\v4.8'
    $panelRefs = @('mscorlib.dll','System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Net.Http.dll','System.Web.Extensions.dll','System.Security.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
    $panelSources = @((Join-Path $PSScriptRoot 'managed\ProxyPanel.cs'), (Join-Path $PSScriptRoot 'managed\ProxyOptions.cs'), (Join-Path $PSScriptRoot 'managed\PanelLanguage.cs'), (Join-Path $PSScriptRoot 'managed\LogWindow.cs'), (Join-Path $PSScriptRoot 'managed\PanelTheme.cs'), (Join-Path $PSScriptRoot 'managed\ReleaseCheck.cs'))
    $panelManifest = '/win32manifest:' + (Join-Path $PSScriptRoot 'managed\app.manifest')
    $panelIcon = '/win32icon:' + (Join-Path $PSScriptRoot 'managed\app.ico')
    & $compiler /nologo /nostdlib+ /noconfig /target:winexe /optimize+ /deterministic+ /warnaserror+ $panelManifest $panelIcon ('/out:' + (Join-Path $destination 'eMClient-Proxy.exe')) @panelRefs @panelSources $versionSource
    if ($LASTEXITCODE) { throw 'Control panel compile failed.' }
    Copy-Item -LiteralPath $harmony -Destination $destination -Force
    Copy-Item -LiteralPath (Join-Path $harmonyFiles 'LICENSE') -Destination (Join-Path $destination 'Harmony-LICENSE.txt') -Force
    Copy-Item -LiteralPath @((Join-Path $PSScriptRoot 'managed\Manage-MailProxy.ps1'), (Join-Path $PSScriptRoot 'README.md')) -Destination $destination -Force
    $archiveName = "eMClient-Proxy-v$version.zip"
    $pendingArchive = Join-Path $destination $archiveName
    $archive = Join-Path $releaseDirectory $archiveName
    $names = 'eMClient.Proxy.Managed.dll','0Harmony.dll','Harmony-LICENSE.txt','Manage-MailProxy.ps1','README.md','eMClient-Proxy.exe'
    Compress-Archive -LiteralPath @($names | ForEach-Object { Join-Path $destination $_ }) -DestinationPath $pendingArchive
    Move-Item -LiteralPath $pendingArchive -Destination $archive -Force
    Get-FileHash -LiteralPath $archive
} finally {
    Get-ChildItem -LiteralPath $destination -File -Force | Remove-Item -ErrorAction Continue
    [IO.Directory]::Delete($destination)
}