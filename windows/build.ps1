$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
if (-not $Root) { $Root = Resolve-Path "$PSScriptRoot\.." }
$Core = Join-Path $Root "core"
$Win = Join-Path $Root "windows\AutoSwitch"
$Dist = Join-Path $Root "dist\windows"

New-Item -ItemType Directory -Force -Path $Dist | Out-Null

Push-Location $Core
cargo build --release --target x86_64-pc-windows-msvc
Pop-Location

$Dll = Join-Path $Core "target\x86_64-pc-windows-msvc\release\autoswitch_core.dll"
if (-not (Test-Path $Dll)) {
  $Dll = Join-Path $Core "target\release\autoswitch_core.dll"
}
Copy-Item $Dll (Join-Path $Win "autoswitch_core.dll") -Force

dotnet publish (Join-Path $Win "AutoSwitch.csproj") -c Release -r win-x64 --self-contained true -o (Join-Path $Dist "publish")

Copy-Item $Dll (Join-Path $Dist "publish\autoswitch_core.dll") -Force

$Zip = Join-Path $Dist "AutoSwitch-Windows.zip"
if (Test-Path $Zip) { Remove-Item $Zip -Force }
Compress-Archive -Path (Join-Path $Dist "publish\*") -DestinationPath $Zip
Write-Host "Built $Zip"
