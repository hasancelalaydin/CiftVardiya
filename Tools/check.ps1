# Unity'nin kendi Roslyn derleyicisiyle proje scriptlerini derler (Unity'yi açmadan hızlı hata kontrolü).
# Kullanım:  powershell -File Tools\check.ps1 -Editor
param(
    [switch]$Editor,
    [string]$UnityData = ""
)
if (-not $UnityData) {
    $candidates = @(
        "$env:USERPROFILE\Unity\Editors\6000.3.26f1\Editor\Data",
        "C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Data"
    )
    $UnityData = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $UnityData -or -not (Test-Path $UnityData)) { Write-Host "Unity 6000.3.26f1 bulunamadı. -UnityData ile Editor\Data yolunu ver."; exit 1 }
$ed = $UnityData
$lc = "$ed\Resources\PackageManager\ProjectTemplates\libcache\com.unity.template.3d-cross-platform-17.0.14\ScriptAssemblies"
$proj = Join-Path $PSScriptRoot "..\Assets\_Kurye\Scripts"
$out = Join-Path $env:TEMP "kurye_check"
New-Item -ItemType Directory -Force $out | Out-Null

$api = "$ed\UnityReferenceAssemblies\unity-4.8-api"
$refs = @("$api\mscorlib.dll", "$api\System.dll", "$api\System.Core.dll", "$api\Facades\netstandard.dll")
$refs += Get-ChildItem "$ed\Managed\UnityEngine" -Filter "UnityEngine*.dll" | ForEach-Object { $_.FullName }
$refs += @("$lc\Unity.InputSystem.dll", "$lc\Unity.RenderPipelines.Core.Runtime.dll", "$lc\Unity.RenderPipelines.Universal.Runtime.dll", "$lc\UnityEngine.UI.dll")
$editorEngineRefs = @("$ed\Managed\UnityEditor.dll") + (Get-ChildItem "$ed\Managed\UnityEngine" -Filter "UnityEditor*.dll" | ForEach-Object { $_.FullName })

$defines = "UNITY_6000_0_OR_NEWER;UNITY_2023_1_OR_NEWER;UNITY_2022_1_OR_NEWER;ENABLE_INPUT_SYSTEM;UNITY_STANDALONE_WIN;UNITY_STANDALONE"

function Compile($name, $files, $refList, $defs) {
    $rsp = "$out\$name.rsp"
    $lines = @("-target:library", "-nostdlib+", "-langversion:9.0", "-nologo", "-warn:4",
        "-nowarn:0169,0649,0414,1701,1702", "-define:$defs", "-out:$out\$name.dll")
    $lines += $refList | ForEach-Object { "-r:`"$_`"" }
    $lines += $files | ForEach-Object { "`"$_`"" }
    Set-Content -Path $rsp -Value $lines -Encoding UTF8
    $o = & "$ed\NetCoreRuntime\dotnet.exe" "$ed\DotNetSdkRoslyn\csc.dll" -noconfig "@$rsp"
    $code = $LASTEXITCODE
    $o | ForEach-Object { Write-Host $_ }
    Write-Host "$name -> exit $code"
    return $code
}

$runtimeFiles = Get-ChildItem $proj -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\Editor\\' -and $_.FullName -notmatch '\\Tests\\' } | ForEach-Object { $_.FullName }
Write-Host "Runtime dosya sayisi: $($runtimeFiles.Count)"
$c1 = Compile "Kurye" $runtimeFiles $refs $defines
if ($Editor -and $c1 -eq 0) {
    $c2 = Compile "KuryeInEditor" $runtimeFiles ($refs + $editorEngineRefs) ($defines + ";UNITY_EDITOR;UNITY_EDITOR_WIN")
    $edRefs = $refs + $editorEngineRefs + @("$out\Kurye.dll", "$lc\Unity.RenderPipelines.Universal.Editor.dll", "$lc\Unity.RenderPipelines.Core.Editor.dll")
    $editorFiles = Get-ChildItem "$proj\Editor" -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
    Write-Host "Editor dosya sayisi: $($editorFiles.Count)"
    $c3 = Compile "Kurye.Editor" $editorFiles $edRefs ($defines + ";UNITY_EDITOR;UNITY_EDITOR_WIN")
}
