#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)][ValidateSet('Install','Save','Status','Uninstall')][string]$Action,
    [string]$InstallDir = (Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'eM Client'),
    [ValidateRange(1,65535)][int]$Port = 7890,
    [string]$SettingsFile,
    [switch]$Quiet,
    [ValidateSet('en','zh')][string]$Language = 'en',
    [string]$ProxyHost = '127.0.0.1'
)
$ErrorActionPreference = 'Stop'

function LocalText([string]$English, [string]$Chinese) {
    if ($Language -eq 'zh') { return $Chinese }
    return $English
}
$InstallDir = (Resolve-Path -LiteralPath $InstallDir).ProviderPath
$client = Join-Path $InstallDir 'MailClient.exe'
$runtime = Join-Path $InstallDir 'MailClient.runtimeconfig.json'
$config = Join-Path $InstallDir 'MailClient.proxy.json'
$folder = Join-Path $InstallDir 'eMClient-Proxy.Managed'
$hook = Join-Path $folder 'eMClient.Proxy.Managed.dll'
$log = Join-Path $env:LOCALAPPDATA 'eMClient-Proxy\mail-proxy.log'
$marker = 'eMClient-Proxy.Managed.v1'
$ownsFolder = Join-Path $folder $marker
$packageFiles = @('eMClient.Proxy.Managed.dll','0Harmony.dll','Harmony-LICENSE.txt')
$utf8 = [Text.UTF8Encoding]::new($false)

function Normalize-ProxyHost([string]$Value) {
    $address = $Value.Trim()
    $ip = $null
    if ($address.StartsWith('[') -and $address.EndsWith(']') -and
        [Net.IPAddress]::TryParse($address, [ref]$ip) -and $ip.AddressFamily -eq 'InterNetworkV6') {
        $address = $address.Substring(1, $address.Length - 2)
    }
    if ($address -match '[/\\?#@\[\]\s\x00]' -or
        (![Net.IPAddress]::TryParse($address, [ref]$ip) -and ($address.Contains(':') -or [Uri]::CheckHostName($address) -ne 'Dns'))) {
        throw (LocalText 'Enter a valid proxy hostname or IP address. Enter the port separately.' '请输入有效的代理主机名或 IP 地址，端口请单独填写。')
    }
    return $address
}

function Read-Settings([string]$Path) {
    $file = Get-Item -LiteralPath $Path
    if ($file.Length -gt 4096) { throw (LocalText 'Proxy settings exceed 4096 bytes.' '代理配置超过 4096 字节。') }
    $values = [IO.File]::ReadAllText($Path) | ConvertFrom-Json
    if (($values.port -isnot [int] -and $values.port -isnot [long]) -or $values.port -lt 1 -or $values.port -gt 65535) {
        throw (LocalText 'Proxy port must be an integer from 1 to 65535.' '代理端口必须是 1 到 65535 之间的整数。')
    }
    $result = [ordered]@{host='127.0.0.1'; port=[int]$values.port; protocol='socks5'; username=''; passwordProtected=''}
    foreach ($key in 'host','protocol','username','passwordProtected') {
        $property = $values.PSObject.Properties[$key]
        if ($property) {
            if ($property.Value -isnot [string]) { throw (LocalText "Invalid setting: $key" "配置字段无效：$key") }
            $result[$key] = $property.Value
        }
    }
    if ($result.protocol -cnotin 'socks5','http') { throw (LocalText 'Unsupported proxy protocol.' '不支持此代理协议。') }
    if ([string]::IsNullOrEmpty($result.username) -ne [string]::IsNullOrEmpty($result.passwordProtected)) {
        throw (LocalText 'Proxy authentication requires a username and password.' '代理认证需要同时填写账号和密码。')
    }
    $result.host = Normalize-ProxyHost $result.host
    return $result
}

function Format-ProxyEndpoint($Settings) {
    $address = if ($Settings.host.Contains(':')) { '[' + $Settings.host + ']' } else { $Settings.host }
    return ('{0}:{1}' -f $address,$Settings.port)
}

function Write-Atomic([string]$Path, [string]$Content) {
    $pending = Join-Path $InstallDir ('.emclient-proxy-' + [guid]::NewGuid().ToString('N') + '.tmp')
    $previous = $pending + '.previous'
    try {
        [IO.File]::WriteAllText($pending, $Content, $utf8)
        if ([IO.File]::Exists($Path)) { [IO.File]::Replace($pending, $Path, $previous) }
        else { [IO.File]::Move($pending, $Path) }
    } finally {
        foreach ($temporary in @($pending, $previous)) {
            if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -ErrorAction SilentlyContinue }
        }
    }
}

if (!(Test-Path -LiteralPath $client -PathType Leaf)) { throw (LocalText "MailClient.exe was not found at $client" "找不到 MailClient.exe：$client") }
if ($InstallDir.Contains(';')) { throw (LocalText 'The installation path cannot contain a semicolon.' '安装路径不能包含分号。') }
if ($Action -in 'Install','Save') {
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($client)
    if ($version.FileMajorPart -ne 10) {
        $detected = $version.FileVersion
        if (!$detected) { $detected = LocalText 'unknown' '未知' }
        throw (LocalText "Only eM Client 10.x is supported. Detected: $detected." "仅支持 eM Client 10.x。检测到的版本：$detected。")
    }
}
if ($Action -ne 'Status') {
    $lockName = Join-Path $InstallDir '.eMClient-Proxy.install.lock'
    # An exclusive handle serializes edits across panel and command-line invocations.
    $lock = [IO.FileStream]::new($lockName, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
}
try {
    $data = [IO.File]::ReadAllText($runtime) | ConvertFrom-Json
    $properties = $data.runtimeOptions.configProperties
    if (!$properties) { throw (LocalText 'Unexpected MailClient.runtimeconfig.json structure.' '无法识别 MailClient.runtimeconfig.json 的结构。') }
    $startup = $properties.PSObject.Properties['STARTUP_HOOKS']
    if ($startup -and $startup.Value -isnot [string]) { throw (LocalText 'Unexpected STARTUP_HOOKS value.' '无法识别 STARTUP_HOOKS 的值。') }
    $entries = if ($startup -and $startup.Value) { @($startup.Value -split ';') } else { @() }
    if ($Action -eq 'Status') {
        Write-Output ('Startup hook registered: ' + (@($entries) -contains $hook))
        Write-Output ('Plugin DLL present: ' + (Test-Path -LiteralPath $hook -PathType Leaf))
        if (Test-Path -LiteralPath $config -PathType Leaf) {
            $settings = Read-Settings $config
            Write-Output ('Proxy: {0} {1}, authentication: {2}' -f $settings.protocol,(Format-ProxyEndpoint $settings),[bool]$settings.username)
        }
        Write-Output "Log: $log"
        if (Test-Path -LiteralPath $log -PathType Leaf) { Get-Content -LiteralPath $log -Tail 20 }
        return
    }
    if ($Action -ne 'Save' -and @(Get-Process -Name MailClient -ErrorAction SilentlyContinue).Count) {
        throw (LocalText 'Exit eM Client completely, then repeat this command.' '请完全退出 eM Client 后重试。')
    }
    if ((Test-Path -LiteralPath $folder) -and ((Get-Item -LiteralPath $folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw (LocalText 'The plugin directory is a junction or symlink.' '插件目录是目录联接或符号链接。')
    }
    if ($Action -eq 'Uninstall') {
        if (@($entries) -contains $hook) {
            $keep = @($entries | Where-Object { $_ -ine $hook })
            if ($keep.Count) { $properties.STARTUP_HOOKS = $keep -join ';' }
            else { $properties.PSObject.Properties.Remove('STARTUP_HOOKS') }
            Write-Atomic $runtime ($data | ConvertTo-Json -Depth 40)
        }
        if (Test-Path -LiteralPath $ownsFolder -PathType Leaf) {
            foreach ($name in $packageFiles + $marker) {
                $owned = Join-Path $folder $name
                if (Test-Path -LiteralPath $owned -PathType Leaf) { Remove-Item -LiteralPath $owned }
            }
            if (!(Get-ChildItem -LiteralPath $folder -Force | Select-Object -First 1)) { Remove-Item -LiteralPath $folder }
        }
        if (!$Quiet) { Write-Output 'Managed hook removed. MailClient.proxy.json was kept.' }
        return
    }
    if ($data.runtimeOptions.tfm -cne 'net8.0') {
        throw (LocalText 'A .NET 8 build of eM Client 10.x is required.' '需要使用 .NET 8 的 eM Client 10.x 客户端。')
    }
    $oldConfig = if ([IO.File]::Exists($config)) { [IO.File]::ReadAllText($config) } else { $null }
    $settings = if ($SettingsFile) { Read-Settings $SettingsFile }
        elseif ($null -ne $oldConfig) { Read-Settings $config }
        else { [ordered]@{host=(Normalize-ProxyHost $ProxyHost);port=$Port;protocol='socks5';username='';passwordProtected=''} }
    if (!$SettingsFile -and $null -ne $oldConfig -and $PSBoundParameters.ContainsKey('ProxyHost')) { $settings.host = Normalize-ProxyHost $ProxyHost }
    if (!$SettingsFile -and $null -ne $oldConfig -and $PSBoundParameters.ContainsKey('Port')) { $settings.port = $Port }
    $serialized = $settings | ConvertTo-Json -Compress
    if ($utf8.GetByteCount($serialized) -gt 4096) { throw (LocalText 'Proxy settings exceed 4096 bytes.' '代理配置超过 4096 字节。') }
    if ($Action -eq 'Save') {
        Write-Atomic $config $serialized
        if (!$Quiet) { Write-Output 'Proxy settings saved. New connections will use these settings.' }
        return
    }
    $existing = Test-Path -LiteralPath $folder
    if ($existing -and !(Test-Path -LiteralPath $ownsFolder -PathType Leaf)) { throw (LocalText 'The plugin directory already exists and is not owned by this installer.' '插件目录已存在，且由其他安装程序管理。') }
    foreach ($name in $packageFiles) {
        if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $name) -PathType Leaf)) { throw (LocalText "Package file missing: $name" "安装包缺少文件：$name") }
    }
    $backup = Join-Path $InstallDir 'MailClient.runtimeconfig.json.emclient-proxy.bak'
    if (!(Test-Path -LiteralPath $backup)) { [IO.File]::Copy($runtime, $backup) }
    $stage = Join-Path $InstallDir ('.eMClient-Proxy-stage-' + [guid]::NewGuid().ToString('N'))
    $changes = @()
    $configWritten = $false
    $preserveStage = $false
    try {
        [IO.Directory]::CreateDirectory($stage) | Out-Null
        foreach ($name in $packageFiles) { [IO.File]::Copy((Join-Path $PSScriptRoot $name), (Join-Path $stage $name)) }
        [IO.Directory]::CreateDirectory($folder) | Out-Null
        if (!$existing) { [IO.File]::WriteAllText($ownsFolder, 'eMClient-Proxy.Managed', $utf8) }
        foreach ($name in $packageFiles) {
            $dest = Join-Path $folder $name
            $staged = Join-Path $stage $name
            $prior = $staged + '.previous'
            if ([IO.File]::Exists($dest)) { [IO.File]::Replace($staged, $dest, $prior) }
            else { [IO.File]::Move($staged, $dest) }
            $changes += @{ Path=$dest; Backup=$prior }
        }
        Write-Atomic $config $serialized
        $configWritten = $true
        if (@($entries) -notcontains $hook) {
            $newValue = (@($entries | Where-Object { $_ }) + $hook) -join ';'
            $properties | Add-Member -NotePropertyName STARTUP_HOOKS -NotePropertyValue $newValue -Force
            Write-Atomic $runtime ($data | ConvertTo-Json -Depth 40)
        }
    } catch {
        $original = $_
        try {
            foreach ($change in $changes) {
                if ([IO.File]::Exists($change.Backup)) { [IO.File]::Replace($change.Backup, $change.Path, (Join-Path $stage ([guid]::NewGuid().ToString('N')))) }
                else { [IO.File]::Delete($change.Path) }
            }
            if ($configWritten) {
                if ($null -ne $oldConfig) { Write-Atomic $config $oldConfig }
                else { [IO.File]::Delete($config) }
            }
            if (!$existing -and [IO.Directory]::Exists($folder)) { [IO.File]::Delete($ownsFolder); [IO.Directory]::Delete($folder) }
        } catch {
            $preserveStage = $true
            throw (LocalText "Installation failed: $original. Rollback also failed. Backup files: $stage. $_" "安装失败：$original。回滚也失败了，备份文件位于 $stage。$_")
        }
        throw $original
    } finally {
        if (!$preserveStage -and [IO.Directory]::Exists($stage)) {
            Get-ChildItem -LiteralPath $stage -File -Force | Remove-Item -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath $stage -ErrorAction SilentlyContinue
        }
    }
    if (!$Quiet) { Write-Output ('Installed IMAP, SMTP and POP3 proxy. {0} {1}. Start eM Client normally.' -f $settings.protocol,(Format-ProxyEndpoint $settings)) }
} finally { if ($lock) { $lock.Dispose() } }
