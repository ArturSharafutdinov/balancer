<#
.SYNOPSIS
  Publishes the Native AOT agent into artifacts/agent.
.NOTES
  The Native AOT targets call vswhere.exe by name. Visual Studio does not add its folder to PATH,
  so the script adds it for the lifetime of this process only.
#>
[CmdletBinding()]
param([string]$Version)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$installer = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
if (-not (Test-Path (Join-Path $installer 'vswhere.exe'))) {
    throw 'vswhere.exe was not found. Install Visual Studio or its Build Tools with the C++ workload.'
}
$env:Path = "$installer;$env:Path"

$publishArgs = @('publish', (Join-Path $root 'src\Balancer.Agent'), '-c', 'Release', '-r', 'win-x64', '-o', (Join-Path $root 'artifacts\agent'))
if ($Version) { $publishArgs += "-p:Version=$Version" }
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
