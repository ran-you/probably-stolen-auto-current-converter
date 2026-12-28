# Publishes / updates the Workshop item with Valve's steamcmd (the method in the official
# Probably Stolen ModdingGuide, "Publishing with steamcmd").
#
# Run it YOURSELF in a terminal: steamcmd asks for your Steam password and Steam Guard code.
#   powershell -ExecutionPolicy Bypass -File publish.ps1 -Account <steam_login> [-Visibility 2] [-ChangeNote "..."]
#
# Visibility: 0 public, 1 friends only, 2 hidden (use 2 for the first upload, check the page, then 0).
# The first run creates the item; steamcmd writes the new id into workshop\item.vdf, and later runs
# with the same file update that item.
param(
  [Parameter(Mandatory = $true)][string]$Account,
  [ValidateSet('0', '1', '2')][string]$Visibility = '2',
  [string]$ChangeNote = '首个版本 / First release',
  [switch]$NoDescription, # keep the description edited on the Workshop page instead of overwriting it
  [switch]$DryRun         # only write workshop\item.vdf, do not download steamcmd or upload
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$content = Join-Path $root 'build\AutoCurrentConverter'
$preview = Join-Path $content 'preview.png'
$vdf = Join-Path $root 'workshop\item.vdf'
$steamDir = Join-Path $root 'tools\steamcmd'
$steamcmd = Join-Path $steamDir 'steamcmd.exe'

# 1. Content folder must hold exactly what players get: manifest.xml, the DLL, preview.png.
foreach ($f in 'manifest.xml', 'AutoCurrentConverter.dll', 'preview.png') {
  if (-not (Test-Path (Join-Path $content $f))) { throw "Missing $f in $content - run build.ps1 first." }
}
$extra = Get-ChildItem $content -Recurse -File | Where-Object { $_.Name -notin 'manifest.xml', 'AutoCurrentConverter.dll', 'preview.png' }
if ($extra) { throw "Unexpected files in the upload folder: $($extra.FullName -join ', ')" }
if ((Get-Item $preview).Length -ge 1MB) { throw 'preview.png must be under 1 MB.' }

# 2. Keep the item id once it exists.
$id = '0'
if (Test-Path $vdf) {
  $m = Select-String -Path $vdf -Pattern '"publishedfileid"\s+"(\d+)"'
  if ($m) { $id = $m.Matches[0].Groups[1].Value }
}

function Esc([string]$s) { return $s.Replace('\', '\\').Replace('"', '\"') }

$lines = @(
  '"workshopitem"', '{',
  "    `"appid`"            `"4348910`"",
  "    `"publishedfileid`"  `"$id`"",
  "    `"contentfolder`"    `"$(Esc $content)`"",
  "    `"previewfile`"      `"$(Esc $preview)`"",
  "    `"visibility`"       `"$Visibility`"",
  "    `"title`"            `"$(Esc '自动电流转换器 | Auto Current Converter')`"",
  "    `"changenote`"       `"$(Esc $ChangeNote)`""
)
if (-not $NoDescription) {
  $desc = [IO.File]::ReadAllText((Join-Path $root 'workshop\description.txt'), [Text.Encoding]::UTF8)
  $lines += "    `"description`"      `"$(Esc $desc)`""
}
$lines += '}'
[IO.File]::WriteAllLines($vdf, $lines, (New-Object Text.UTF8Encoding $false))
Write-Host "Item file: $vdf (publishedfileid $id)"
if ($DryRun) { return }

# 3. steamcmd from Valve, kept inside the project.
if (-not (Test-Path $steamcmd)) {
  New-Item -ItemType Directory -Force $steamDir | Out-Null
  $zip = Join-Path $steamDir 'steamcmd.zip'
  Invoke-WebRequest 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile $zip -UseBasicParsing
  Expand-Archive $zip $steamDir -Force
  Remove-Item $zip
}

# 4. Upload. steamcmd prompts for the password / Steam Guard code itself.
& $steamcmd +login $Account +workshop_build_item $vdf +quit
if ($LASTEXITCODE -ne 0) { throw "steamcmd exited with $LASTEXITCODE" }

$m = Select-String -Path $vdf -Pattern '"publishedfileid"\s+"(\d+)"'
if ($m) { Write-Host "Workshop item: https://steamcommunity.com/sharedfiles/filedetails/?id=$($m.Matches[0].Groups[1].Value)" }
