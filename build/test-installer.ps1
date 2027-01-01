<#
.SYNOPSIS
  Installs the built package silently, checks the result and removes it. Meant for CI:
  on a computer where Balancer is in use it would replace that copy and its autostart.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if ($env:CI -ne 'true') { throw 'This script runs only on CI.' }

$setup = Get-ChildItem (Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts\installer\*.exe') | Select-Object -First 1
$app = "$env:LOCALAPPDATA\Programs\Balancer"
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Assert([bool]$condition, [string]$what) {
    if (-not $condition) { throw "Failed: $what" }
    Write-Output "OK: $what"
}

function Invoke-Setup([string]$path, [string[]]$arguments) {
    # Not -Wait: it also waits for the agent that the installer starts, and the agent never ends.
    $process = Start-Process $path -ArgumentList $arguments -PassThru
    $null = $process.Handle # Without this the exit code is not available later.
    Assert ($process.WaitForExit(180000)) "$(Split-Path $path -Leaf) did not hang"
    Assert ($process.ExitCode -eq 0) "$(Split-Path $path -Leaf) finished"
}

# The agent reads the key that Steam creates. There is no Steam on CI, so this one is made up.
New-Item 'HKCU:\Software\Valve\Steam' -Force | New-ItemProperty -Name SteamPath -Value 'C:\Steam' | Out-Null

# Twice: the second run is an update over a running agent.
foreach ($step in 'install', 'update') {
    Write-Output "--- $step"
    Invoke-Setup $setup.FullName '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/LANG=ru'
    Assert (Test-Path "$app\Balancer.exe") 'the interface is installed'
    Assert ((Get-ItemPropertyValue $runKey Balancer) -eq "`"$app\agent\Balancer.Agent.exe`"") 'the agent starts with Windows'
    Start-Sleep 3
    Assert (@(Get-Process Balancer.Agent).Count -eq 1) 'one agent is running'
    Assert (Test-Path "$env:LOCALAPPDATA\Balancer\balancer.db") 'the agent created the database'
    Assert ((Get-Content "$env:LOCALAPPDATA\Balancer\app.json" -Raw) -match '"ru"') 'the language is saved'
}

Write-Output '--- interface without the installed .NET'
$env:DOTNET_ROOT = 'C:\missing'
$window = Start-Process "$app\Balancer.exe" -PassThru
Start-Sleep 15
Assert (-not $window.HasExited) 'the interface runs'
Stop-Process $window

Write-Output '--- uninstall'
Invoke-Setup "$app\unins000.exe" '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'
# The uninstaller removes itself a moment after it exits.
for ($i = 0; $i -lt 20 -and (Test-Path $app); $i++) { Start-Sleep -Milliseconds 500 }
Assert (-not (Test-Path $app)) 'the program folder is gone'
Assert (-not (Get-Process Balancer.Agent -ErrorAction SilentlyContinue)) 'the agent is stopped'
Assert (-not (Get-ItemProperty $runKey).PSObject.Properties['Balancer']) 'autostart is removed'
Assert (Test-Path "$env:LOCALAPPDATA\Balancer\balancer.db") 'statistics are kept'
