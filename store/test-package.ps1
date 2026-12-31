# For a disposable machine only: trusts a throwaway certificate, installs the package and removes it again.
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'Run this only on a disposable test machine.' }
$root = Split-Path $PSScriptRoot
$msix = (Get-ChildItem "$root/dist-store/*.msix")[0].FullName
New-Item -ItemType Directory "$root/dist-store/check" -Force | Out-Null
$id = Get-Content "$root/store/identity.json" -Raw | ConvertFrom-Json
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $id.Publisher -CertStoreLocation Cert:\CurrentUser\My
Export-Certificate -Cert $cert -FilePath "$env:TEMP\t.cer" | Out-Null
Import-Certificate -FilePath "$env:TEMP\t.cer" -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
$sign = (Get-ChildItem "$env:USERPROFILE/.nuget/packages/microsoft.windows.sdk.buildtools/10.0.26100.4654/bin/*/x64/signtool.exe" | Select-Object -Last 1).FullName
$signed = "$env:TEMP\signed.msix"; Copy-Item $msix $signed
& $sign sign /fd SHA256 /sha1 $cert.Thumbprint $signed; if ($LASTEXITCODE) { throw 'Signing failed' }
Add-AppxPackage $signed
$p = Get-AppxPackage $id.Name
"installed: $($p.PackageFullName)"
$data = "$env:USERPROFILE\ListYar\listyar.db"
if (Test-Path $data) { throw 'Data exists before the first start' }
Start-Process explorer.exe "shell:AppsFolder\$($p.PackageFamilyName)!ListYar"
for ($i = 0; $i -lt 60; $i++) { Start-Sleep 1; $run = Get-Process ListYar -ErrorAction SilentlyContinue; if ($run -and $run.MainWindowTitle) { break } }
if (-not $run) { throw 'The program did not start' }
"window: $($run.MainWindowTitle.Length -gt 0) after $i s, from $($run.Path)"
Start-Sleep 3
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $bmp = New-Object Drawing.Bitmap $b.Width, $b.Height
[Drawing.Graphics]::FromImage($bmp).CopyFromScreen(0, 0, 0, 0, $bmp.Size); $bmp.Save("$root\dist-store\check\started.png")
if (-not $run.MainWindowTitle) { throw 'No window appeared' }
$null = $run.CloseMainWindow()
if (-not $run.WaitForExit(20000)) { throw 'The program did not close' }
if (-not (Test-Path $data)) { throw "Data is not in $data" }
Get-AppxPackage $id.Name | Remove-AppxPackage
Start-Sleep 3
if (Get-AppxPackage $id.Name) { throw 'The package was not removed' }
if (-not (Test-Path $data)) { throw 'Removing the package deleted the data' }
'removed: the data is still there'
