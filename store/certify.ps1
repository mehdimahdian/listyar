# Runs the Windows App Certification Kit on a disposable machine and prints every test that did not pass.
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Run this only on a disposable test machine.' }
$root = Split-Path $PSScriptRoot
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
if (-not (Test-Path $kit)) { Write-Warning 'The certification kit is not on this machine.'; exit 0 }
New-Item -ItemType Directory "$root/dist-store/check" -Force | Out-Null
$report = "$root\dist-store\check\wack.xml"
& $kit reset | Out-Null
& $kit test -appxpackagepath "$env:TEMP\signed.msix" -reportoutputpath $report | Select-Object -Last 5
if (-not (Test-Path $report)) { Write-Warning 'No report was written.'; exit 0 }
[xml]$x = Get-Content $report -Raw
"overall: $($x.REPORT.OVERALL_RESULT)"
$x.SelectNodes('//TEST') | ForEach-Object { "$($_.RESULT.InnerText.Trim())  $($_.NAME)$(if ($_.OPTIONAL -eq 'TRUE') { ' (optional)' })"; if ($_.RESULT.InnerText.Trim() -ne 'PASS') { $_.MESSAGES.MESSAGE | ForEach-Object { "      $($_.TEXT)" } } }
exit 0
