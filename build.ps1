# Builds the mod into build\AutoCurrentConverter\ (manifest.xml + AutoCurrentConverter.dll).
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 [-Install]
param([switch]$Install)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$game = 'E:\SteamLibrary\steamapps\common\Probably Stolen'
$managed = Join-Path $game 'Probably Stolen_Data\Managed'
$out = Join-Path $root 'build\AutoCurrentConverter'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

New-Item -ItemType Directory -Force $out | Out-Null

$refs = @(
  'mscorlib.dll', 'netstandard.dll', 'System.dll', 'System.Core.dll',
  'Assembly-CSharp.dll', '0Harmony.dll',
  'UnityEngine.dll', 'UnityEngine.CoreModule.dll', 'UnityEngine.InputLegacyModule.dll',
  'UnityEngine.UI.dll', 'Unity.TextMeshPro.dll', 'Unity.Localization.dll', 'Unity.ResourceManager.dll'
) | ForEach-Object { '/reference:' + (Join-Path $managed $_) }

& $csc /nologo /noconfig /nostdlib+ /target:library /optimize+ /warn:4 `
  "/out:$(Join-Path $out 'AutoCurrentConverter.dll')" @refs (Join-Path $root 'src\AutoCurrentConverter.cs')
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

Copy-Item (Join-Path $root 'src\manifest.xml') $out -Force
$preview = Join-Path $root 'src\preview.png'
if (Test-Path $preview) { Copy-Item $preview $out -Force }
Write-Host "Built: $out"

if ($Install) {
  $dest = Join-Path $game 'Mods\AutoCurrentConverter'
  New-Item -ItemType Directory -Force $dest | Out-Null
  Copy-Item (Join-Path $out '*') $dest -Force
  Write-Host "Installed: $dest"
}
