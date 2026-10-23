# Derleme kontrolü + test build (Builds/Test) + otomatik test. Ekran görüntüleri ve rapor.txt -Out klasörüne yazılır.
# Kullanım: powershell -File Tools\autotest.ps1 -Out C:\temp\kuryetest [-Uncapped] [-NoBuild] [-Width 1920 -Height 1080]
#   -Uncapped: kare sınırı (144) kalkar; FPS satırları gerçek yükü ve CPU/GPU sürelerini gösterir.
param([Parameter(Mandatory = $true)][string]$Out,
      [string]$Unity = '',
      [switch]$Uncapped,
      [switch]$NoBuild,
      [int]$Width = 1600,
      [int]$Height = 900,
      [int]$Quality = -1)   # 0 Düşük, 1 Orta, 2 Yüksek; -1 = ekran kartına göre otomatik
$ErrorActionPreference = 'Continue'
$proj = Split-Path -Parent $PSScriptRoot
if (-not $Unity) {
    $Unity = @("$env:USERPROFILE\Unity\Editors\6000.3.26f1\Editor\Unity.exe",
               "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Unity.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
}
$log = Join-Path $proj 'Builds\build_test.log'

if (-not $NoBuild) {
    & (Join-Path $PSScriptRoot 'check.ps1')
    if ($LASTEXITCODE -ne 0) { Write-Output 'derleme kontrolu basarisiz'; exit 1 }

    New-Item -ItemType Directory -Force (Join-Path $proj 'Builds') | Out-Null
    $p = Start-Process -FilePath $Unity -ArgumentList @('-batchmode', '-quit', '-projectPath', "`"$proj`"",
        '-executeMethod', 'Kurye.EditorTools.KuryeSetup.BatchBuildTest', '-logFile', "`"$log`"") -Wait -PassThru
    Write-Output "build cikis: $($p.ExitCode)"
    Select-String -Path $log -Pattern '\[Kurye\] Build sonucu|error CS|No valid Unity' | Select-Object -First 20 | ForEach-Object { $_.Line }
    if ($p.ExitCode -ne 0) { exit 1 }
}

New-Item -ItemType Directory -Force $Out | Out-Null
$exe = Join-Path $proj 'Builds\Test\CiftVardiya.exe'
$testArgs = @('-kuryeTest', '-kuryeOut', "`"$Out`"", '-screen-width', "$Width", '-screen-height', "$Height", '-screen-fullscreen', '0')
if ($Uncapped) { $testArgs += '-kuryeUncapped' }
if ($Quality -ge 0) { $testArgs += @('-kuryeQuality', "$Quality") }
$t = Start-Process -FilePath $exe -ArgumentList $testArgs -Wait -PassThru
Write-Output "test cikis: $($t.ExitCode)"
$rep = Join-Path $Out 'rapor.txt'
if (Test-Path $rep) { Get-Content $rep -Encoding UTF8 }
