# Gets prism.dll (Prism, MPL-2.0, https://github.com/ethindp/prism) into lib\prism\ for the release package, the first time it is needed.
# The DLL comes from the Prismatoid NuGet package (nuget.org), which is a zip. The first download writes its SHA-256 to
# lib\prism\prism.dll.sha256 and commits nothing by itself: check the hash, and commit the DLL and the hash file together. Every later run
# checks the DLL against the hash and stops if it differs.
param(
    [string] $Version = "0.4.0",
    [string] $Dest = "$PSScriptRoot\..\lib\prism"
)

$ErrorActionPreference = "Stop"
$dll = Join-Path $Dest "prism.dll"
$hashFile = Join-Path $Dest "prism.dll.sha256"
New-Item -ItemType Directory -Force $Dest | Out-Null

if (Test-Path $dll) {
    if (Test-Path $hashFile) {
        $want = (Get-Content $hashFile -Raw).Trim().Split(" ")[0]
        $have = (Get-FileHash $dll -Algorithm SHA256).Hash
        if ($have -ne $want) { throw "prism.dll does not match $hashFile (have $have, want $want). Delete both to fetch it again." }
    }
    Write-Host "prism.dll present: $dll"
    return
}

$id = "prismatoid"
$url = "https://api.nuget.org/v3-flatcontainer/$id/$Version/$id.$Version.nupkg"
$tmp = Join-Path $env:TEMP "prism-fetch"
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory $tmp | Out-Null
$pkg = Join-Path $tmp "prismatoid.zip"
Write-Host "Downloading $url"
Invoke-WebRequest -Uri $url -OutFile $pkg -UseBasicParsing
Expand-Archive -Path $pkg -DestinationPath (Join-Path $tmp "pkg") -Force

# The native library: a .dll under runtimes\win-x64 that is not the .NET binding itself.
$found = Get-ChildItem (Join-Path $tmp "pkg") -Recurse -Filter *.dll |
    Where-Object { $_.FullName -match "win-x64" -and $_.Name -notlike "Prismatoid*" } |
    Select-Object -First 1
if (-not $found) {
    $all = (Get-ChildItem (Join-Path $tmp "pkg") -Recurse -File | ForEach-Object { $_.FullName.Substring($tmp.Length) }) -join "`n  "
    throw "No native x64 DLL in the Prismatoid $Version package. Its files:`n  $all`nGet prism.dll another way and put it in $Dest."
}
Write-Host "Using $($found.Name) from the package"
Copy-Item $found.FullName $dll
$hash = (Get-FileHash $dll -Algorithm SHA256).Hash
"$hash  prism.dll  (Prismatoid $Version, $($found.Name))" | Set-Content $hashFile
Write-Host "prism.dll written to $dll"
Write-Host "SHA-256 $hash"
Write-Host "Commit lib\prism\prism.dll and prism.dll.sha256 together once you have checked it."
Remove-Item $tmp -Recurse -Force
