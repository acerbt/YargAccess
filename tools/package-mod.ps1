
param(
    [string] $Version = "dev",
    [string] $ModDll = "$PSScriptRoot\..\bin\Release\YargAccess.dll",
    [string] $SpeechDir = "$env:LOCALAPPDATA\YARC\YARG Installs\yarg-access-stable\installation",
    [string] $OutDir = "$PSScriptRoot\..\dist"
)

$ErrorActionPreference = "Stop"
if (-not (Test-Path $ModDll)) { throw "Mod DLL not found: $ModDll (build the mod first)" }

$stage = Join-Path $env:TEMP "yarg-access-package"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory "$stage\Mods" | Out-Null
Copy-Item $ModDll "$stage\Mods\YargAccess.dll"
New-Item -ItemType Directory "$stage\Mods\YargAccess" | Out-Null
Copy-Item "$PSScriptRoot\..\LICENSE" "$stage\Mods\YargAccess\LICENSE.txt"
Copy-Item "$PSScriptRoot\..\THIRD-PARTY-LICENSES.md" "$stage\Mods\YargAccess\THIRD-PARTY-LICENSES.md"
foreach ($dll in @("UniversalSpeech.dll", "nvdaControllerClient.dll", "ZDSRAPI.dll")) {
    $src = Join-Path $SpeechDir $dll
    if (-not (Test-Path $src)) { throw "Speech DLL not found: $src" }
    Copy-Item $src "$stage\$dll"
}
Copy-Item "$PSScriptRoot\..\lib\nvdaControllerClient64.dll" "$stage\nvdaControllerClient64.dll"

# Prism (MPL-2.0), unmodified, with its LICENSE and NOTICE (kept in lib\prism). The DLL is looked for in this order: the installation the
# other speech DLLs come from ($SpeechDir), then lib\prism\prism.dll, then fetched into lib\prism (tools\fetch-prism.ps1). Optional: with no
# DLL the package has no Prism.
$prism = "$PSScriptRoot\..\lib\prism"
$prismDll = $null
if (Test-Path (Join-Path $SpeechDir "prism.dll")) {
    $prismDll = Join-Path $SpeechDir "prism.dll"
    Write-Host "Prism: using the installation's prism.dll ($prismDll)"
} elseif (Test-Path "$prism\prism.dll") {
    $prismDll = "$prism\prism.dll"
    Write-Host "Prism: using lib\prism\prism.dll"
} else {
    try { & "$PSScriptRoot\fetch-prism.ps1" } catch { Write-Warning "Could not get prism.dll: $($_.Exception.Message)" }
    if (Test-Path "$prism\prism.dll") { $prismDll = "$prism\prism.dll" }
}
if ($prismDll) {
    Copy-Item $prismDll "$stage\prism.dll"
    Write-Host ("Prism: SHA-256 " + (Get-FileHash $prismDll -Algorithm SHA256).Hash)
    New-Item -ItemType Directory "$stage\Mods\YargAccess\licenses\prism" | Out-Null
    foreach ($f in @("LICENSE", "NOTICE")) {
        if (-not (Test-Path "$prism\$f")) { throw "Prism file missing: $prism\$f (the licence and notice must ship with prism.dll)" }
        Copy-Item "$prism\$f" "$stage\Mods\YargAccess\licenses\prism\$f"
    }
} else {
    Write-Warning "prism.dll not found; this package has no Prism."
}

New-Item -ItemType Directory -Force $OutDir | Out-Null
$zip = Join-Path $OutDir "YargAccess-$Version.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$stage\*" -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host "Wrote $zip"
