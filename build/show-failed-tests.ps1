<#
.SYNOPSIS
  Shows failed tests as annotations of a GitHub Actions run, which can be read without signing in.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Path)

$ErrorActionPreference = 'Stop'
$failed = @(Get-ChildItem $Path -Recurse -Filter *.trx | ForEach-Object {
    $report = New-Object Xml.XmlDocument
    $report.Load($_.FullName)
    $report.SelectNodes("//*[local-name()='UnitTestResult' and @outcome='Failed']")
})
if (-not $failed) {
    Write-Output '::error title=Tests::No report names a failed test. A test program has crashed or did not start.'
}

# GitHub shows ten errors for each step.
foreach ($test in $failed | Select-Object -First 10) {
    $text = ($test.SelectNodes(".//*[local-name()='Message' or local-name()='StackTrace']") | ForEach-Object { $_.InnerText }) -join "`n"
    $text = $text.Substring(0, [Math]::Min($text.Length, 3000)).Replace('%', '%25').Replace("`r", '').Replace("`n", '%0A')
    $name = $test.testName.Replace('%', '%25').Replace(':', '%3A').Replace(',', '%2C')
    Write-Output "::error title=$name::$text"
}
