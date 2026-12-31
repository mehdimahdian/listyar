# Tests the project and produces every download: installer, portable zip and checksums, in .\dist
param([string]$Version = '0.1.0', [switch]$SkipTests)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Invoke-Step([scriptblock]$Step) { & $Step; if ($LASTEXITCODE -ne 0) { throw "Failed: $Step" } }

if (-not $SkipTests) { Invoke-Step { dotnet test tests/ListYar.Tests -c Release --nologo -v q } }
$dist = Join-Path $PSScriptRoot 'dist'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$app = Join-Path $dist 'app'
Invoke-Step { dotnet publish src/ListYar.App -c Release --nologo -v q -p:PublishSingleFile=true "-p:Version=$Version" -o $app }

# Antivirus programs hold a new file open while scanning it.
for ($i = 0; $i -lt 90; $i++) { try { [IO.File]::OpenRead("$app/ListYar.exe").Close(); break } catch { Start-Sleep 1 } }
if (-not (Test-Path "$app/ListYar.exe")) { throw 'ListYar.exe disappeared after it was built. Check the antivirus quarantine.' }

$portable = Join-Path $dist 'ListYar-Portable'
New-Item -ItemType Directory $portable | Out-Null
Copy-Item "$app/ListYar.exe" $portable
Copy-Item LICENSE "$portable/LICENSE.txt"
Copy-Item src/ListYar.App/Fonts/OFL.txt "$portable/Font-License.txt"
Copy-Item installer/portable.txt $portable
Compress-Archive $portable "$dist/ListYar-Portable.zip"

# Always from scratch: a cached cabinet could hold an older program.
if (Test-Path installer/obj) { Remove-Item installer/obj -Recurse -Force }
Invoke-Step { dotnet build installer/ListYar.Installer.wixproj -c Release --nologo -v q "-p:Version=$Version" "-p:PublishDir=$app" -o "$dist/msi" }
if ((Get-Item "$dist/msi/ListYar-Setup.msi").Length -lt 20MB) { throw 'The installer does not contain the program.' }
Move-Item "$dist/msi/ListYar-Setup.msi" "$dist/ListYar-Setup.msi"
Remove-Item "$dist/msi", $app, $portable -Recurse -Force
Get-ChildItem $dist -File | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower())  $($_.Name)" } | Set-Content "$dist/SHA256SUMS.txt" -Encoding ascii
Get-ChildItem $dist | Format-Table Name, Length
