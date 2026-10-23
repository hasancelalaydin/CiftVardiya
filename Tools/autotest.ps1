# Derleme kontrolü + test build (Builds/Test) + otomatik test. Ekran görüntüleri ve rapor.txt -Out klasörüne yazılır.
# Kullanım: powershell -File Tools\autotest.ps1 -Out C:\temp\kuryetest
param([Parameter(Mandatory = $true)][string]$Out,
      [string]$Unity = 'C:\Users\hasan\Unity\Editors\6000.3.26f1\Editor\Unity.exe')
$ErrorActionPreference = 'Continue'
$proj = Split-Path -Parent $PSScriptRoot
$log = Join-Path $proj 'Builds\build_test.log'

& (Join-Path $PSScriptRoot 'check.ps1')
if ($LASTEXITCODE -ne 0) { Write-Output 'derleme kontrolu basarisiz'; exit 1 }

New-Item -ItemType Directory -Force (Join-Path $proj 'Builds') | Out-Null
$p = Start-Process -FilePath $Unity -ArgumentList @('-batchmode', '-quit', '-projectPath', "`"$proj`"",
    '-executeMethod', 'Kurye.EditorTools.KuryeSetup.BatchBuildTest', '-logFile', "`"$log`"") -Wait -PassThru
Write-Output "build cikis: $($p.ExitCode)"
Select-String -Path $log -Pattern '\[Kurye\] Build sonucu|error CS' | Select-Object -First 20 | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0) { exit 1 }

New-Item -ItemType Directory -Force $Out | Out-Null
$exe = Join-Path $proj 'Builds\Test\CiftVardiya.exe'
$t = Start-Process -FilePath $exe -ArgumentList @('-kuryeTest', '-kuryeOut', "`"$Out`"",
    '-screen-width', '1600', '-screen-height', '900', '-screen-fullscreen', '0') -Wait -PassThru
Write-Output "test cikis: $($t.ExitCode)"
$rep = Join-Path $Out 'rapor.txt'
if (Test-Path $rep) { Get-Content $rep -Encoding UTF8 }
