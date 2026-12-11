# Baut die Installationsdatei Blockx-Setup.exe mit Inno Setup 6.
# Aufruf (GitHub-Workflows): ./installer/build-installer.ps1 -Version 1.2.3 -SourceExe publish/Blockx.exe -OutputDir publish
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$SourceExe,
    [Parameter(Mandatory = $true)][string]$OutputDir
)
$ErrorActionPreference = 'Stop'

function Find-Iscc {
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    )
    foreach ($path in $candidates) {
        if ($path -and (Test-Path $path)) { return $path }
    }
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    return $null
}

$iscc = Find-Iscc
if (-not $iscc) {
    Write-Host 'Inno Setup fehlt – wird installiert'
    choco install innosetup -y --no-progress | Out-Host
    $iscc = Find-Iscc
}
if (-not $iscc) { throw 'Inno Setup (ISCC.exe) nicht gefunden.' }

$source = (Resolve-Path $SourceExe).Path
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$output = (Resolve-Path $OutputDir).Path
$script = Join-Path $PSScriptRoot 'Blockx.iss'

& $iscc "/DAppVersion=$Version" "/DSourceExe=$source" "/O$output" $script
if ($LASTEXITCODE -ne 0) { throw "ISCC ist mit Code $LASTEXITCODE fehlgeschlagen." }

$setup = Join-Path $output 'Blockx-Setup.exe'
if (-not (Test-Path $setup)) { throw 'Blockx-Setup.exe wurde nicht erstellt.' }
'Blockx-Setup.exe: {0:N1} MB' -f ((Get-Item $setup).Length / 1MB)
