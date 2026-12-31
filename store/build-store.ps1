# Builds the Microsoft Store package in .\dist-store from the identity in store\identity.json.
param([Parameter(Mandatory)][version]$Version)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Set-Location $root
function Invoke-Step([scriptblock]$Step) { & $Step; if ($LASTEXITCODE -ne 0) { throw "Failed: $Step" } }

$out = Join-Path $root 'dist-store'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
$app = Join-Path $out 'app'
Invoke-Step { dotnet publish src/ListYar.App -c Release --nologo -v q "-p:Version=$Version" -p:DebugType=none -o $app }
if (-not (Test-Path "$app/ListYar.exe")) { throw 'ListYar.exe disappeared after it was built. Check the antivirus quarantine.' }
Copy-Item LICENSE "$app/LICENSE.txt"
Copy-Item src/ListYar.App/Fonts/OFL.txt "$app/Font-License.txt"
Copy-Item store/assets "$app/Assets" -Recurse

# The Store refuses versions starting with 0 and keeps the last number for itself, so 0.3.0 becomes 1.3.0.0.
$id = Get-Content store/identity.json -Raw -Encoding UTF8 | ConvertFrom-Json
$values = @{ Name = $id.Name; Publisher = $id.Publisher; PublisherDisplayName = $id.PublisherDisplayName; Version = "$($Version.Major + 1).$($Version.Minor).$($Version.Build).0" }
$manifest = [IO.File]::ReadAllText("$root/store/AppxManifest.xml")
foreach ($k in $values.Keys) { $manifest = $manifest.Replace("@$k@", [Security.SecurityElement]::Escape($values[$k])) }
[IO.File]::WriteAllText("$app/AppxManifest.xml", $manifest)

Invoke-Step { dotnet restore store/tools.csproj -v q }
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE/.nuget/packages" }
$tools = Get-ChildItem "$packages/microsoft.windows.sdk.buildtools/10.0.26100.4654/bin/*/x64" -Directory | Select-Object -Last 1 -ExpandProperty FullName
Invoke-Step { & "$tools/makepri.exe" createconfig /cf "$out/priconfig.xml" /dq fa-IR /pv 10.0.0 /o | Out-Null }
Invoke-Step { & "$tools/makepri.exe" new /pr $app /cf "$out/priconfig.xml" /mn "$app/AppxManifest.xml" /of "$app/resources.pri" /o | Out-Null }
$test = if ($id.Name -like 'TEST.*') { '-TEST' } else { '' }
$msix = "$out/ListYar-Store-$($values.Version)$test.msix"
Invoke-Step { & "$tools/makeappx.exe" pack /d $app /p $msix /o | Out-Null }
Remove-Item "$out/priconfig.xml"
if ((Get-Item $msix).Length -lt 20MB) { throw 'The package does not contain the program.' }
if ($test) { Write-Warning 'This is a TEST package. Put the values from Partner Center in store/identity.json before submitting.' }
Get-Item $msix | Format-Table Name, Length
