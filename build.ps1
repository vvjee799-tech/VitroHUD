param(
    [string]$Dotnet = '',
    [switch]$Install,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\VitroHUD'),
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Dotnet)) {
    if ($env:DOTNET_ROOT -and (Test-Path -LiteralPath (Join-Path $env:DOTNET_ROOT 'dotnet.exe'))) {
        $Dotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
    } else {
        $Dotnet = (Get-Command dotnet.exe -ErrorAction Stop).Source
    }
}
if (-not (Test-Path -LiteralPath $Dotnet)) { throw "Dotnet executable not found: $Dotnet" }
$artifacts = (New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'artifacts') -Force).FullName
if ((Get-Item -LiteralPath $artifacts -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw "Build output directory is a link: $artifacts"
}
$staging = if ($Package) { Join-Path $artifacts ('package-' + [Guid]::NewGuid().ToString('N')) } else { $artifacts }
$payload = Join-Path $staging 'VitroHUD'
$packagePath = Join-Path $artifacts 'VitroHUD-win-x64.zip'
$temporaryZip = "$staging.zip.tmp"
$desktopFiles = 'VitroHUD.exe','VitroHUD.dll','resources.pri','App.xbf','MainWindow.xbf','Assets/VitroHUD.ico','Assets/VitroHUD.png','Assets/WidgetMark.png','probe/VitroHUD.Probe.exe','probe/VitroHUD.Probe.dll'
$pluginFiles = 'plugin.json','mcp_config.json','server.mjs','app.html','THIRD_PARTY_LICENSES.txt'

function Clear-BuildDirectory([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $directory = Get-Item -LiteralPath (Resolve-Path -LiteralPath $Path).Path -Force
    if ($directory.Parent.FullName -ne $artifacts -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected build directory: $Path"
    }
    Remove-Item -LiteralPath $directory.FullName -Recurse -Force
}

function Assert-Archive([string]$Path, [string[]]$Required) {
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        foreach ($name in $Required) {
            $entry = $zip.GetEntry($name)
            if ($null -eq $entry) { $entry = $zip.GetEntry($name.Replace('/', '\')) }
            if (-not $entry -or $entry.Length -eq 0) { throw "Missing ZIP output: $name" }
            $stream = $entry.Open()
            try { $actual = (Get-FileHash -InputStream $stream).Hash }
            finally { $stream.Dispose() }
            $expected = (Get-FileHash -LiteralPath (Join-Path $staging $name)).Hash
            if ($actual -ne $expected) { throw "ZIP output differs from staging: $name" }
        }
    } finally { $zip.Dispose() }
}

Push-Location -LiteralPath $PSScriptRoot
try {
    if (-not $Package) { Clear-BuildDirectory $payload }
    & $Dotnet publish 'src\VitroHUD.Probe\VitroHUD.Probe.csproj' -c Release -r win-x64 --self-contained true -o (Join-Path $payload 'probe') --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Probe publish failed.' }
    & $Dotnet publish 'src\VitroHUD.Desktop\VitroHUD.Desktop.csproj' -c Release -r win-x64 --self-contained true -o $payload --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed.' }
    foreach ($required in $desktopFiles) {
        if (-not (Test-Path -LiteralPath (Join-Path $payload $required) -PathType Leaf)) { throw "Missing output: $required" }
    }
    & (Join-Path $payload 'probe\VitroHUD.Probe.exe') --self-test
    if ($LASTEXITCODE -ne 0) { throw 'Adapter guard checks failed.' }
    if ($Package) {
        $plugin = New-Item -ItemType Directory -Path (Join-Path $staging 'vitrohud-antigravity') -Force
        Push-Location -LiteralPath 'tools\antigravity-mcp'
        try {
            & npm.cmd ci --ignore-scripts
            if ($LASTEXITCODE -ne 0) { throw 'Antigravity plugin dependency restore failed.' }
            & npm.cmd run build
            if ($LASTEXITCODE -ne 0) { throw 'Antigravity plugin build failed.' }
            & node.exe --check server.mjs
            if ($LASTEXITCODE -ne 0) { throw 'Antigravity plugin server validation failed.' }
            foreach ($file in $pluginFiles) { Copy-Item -LiteralPath $file -Destination $plugin.FullName }
        } finally { Pop-Location }

        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::CreateFromDirectory($staging, $temporaryZip, [IO.Compression.CompressionLevel]::Optimal, $false)
        $required = @($desktopFiles | ForEach-Object { "VitroHUD/$_" })
        $required += @($pluginFiles | ForEach-Object { "vitrohud-antigravity/$_" })
        Assert-Archive $temporaryZip $required
        Move-Item -LiteralPath $temporaryZip -Destination $packagePath -Force
    }
    if ($Install) {
        New-Item -ItemType Directory -Path $InstallDirectory -Force | Out-Null
        Get-ChildItem -LiteralPath $payload -Force | Copy-Item -Destination $InstallDirectory -Recurse -Force
        Write-Output (Join-Path $InstallDirectory 'VitroHUD.exe')
    } elseif (-not $Package) { Write-Output (Join-Path $payload 'VitroHUD.exe') }
    if ($Package) { Write-Output $packagePath }
} finally {
    Pop-Location
    if ($Package) {
        if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
        Clear-BuildDirectory $staging
    }
}
