<#
.SYNOPSIS
  Builds artifacts/installer/Balancer-Setup-<version>.exe with the agent, the interface and .NET inside.
.NOTES
  Requires Inno Setup 6: winget install --id JRSoftware.InnoSetup -e
#>
[CmdletBinding()]
param([string]$Version = '0.1.0')

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$compiler = @("${env:ProgramFiles(x86)}", $env:ProgramFiles, "$env:LOCALAPPDATA\Programs") |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $compiler) { throw 'Inno Setup 6 was not found. Install it: winget install --id JRSoftware.InnoSetup -e' }

# A file that an earlier build left behind must not get into the package.
foreach ($name in 'agent', 'app', 'installer') {
    $folder = Join-Path $root "artifacts\$name"
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
}

& (Join-Path $PSScriptRoot 'publish-agent.ps1') -Version $Version
# Plain files instead of one compressed executable: the first start is faster.
& dotnet publish (Join-Path $root 'src\Balancer.App') -c Release -r win-x64 --self-contained -o (Join-Path $root 'artifacts\app') "-p:Version=$Version" -p:PublishReadyToRun=true -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

& $compiler /Qp "/DAppVersion=$Version" (Join-Path $PSScriptRoot 'installer.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with exit code $LASTEXITCODE" }
Get-ChildItem (Join-Path $root 'artifacts\installer')
