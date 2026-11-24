<#
.SYNOPSIS
  Builds the self-contained Windows packages of TreeUsage (x64):
  artifacts\TreeUsage-<version>-win-x64.zip and, if Inno Setup is installed,
  artifacts\TreeUsage-<version>-win-x64-setup.exe.
.PARAMETER SkipInstaller
  Only build the ZIP.
.EXAMPLE
  pwsh packaging/windows/build-windows.ps1
#>
param([switch]$SkipInstaller)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$outDir = if ($env:OUT_DIR) { $env:OUT_DIR } else { Join-Path $root 'artifacts' }
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if (-not $version) { throw '<Version> not found in Directory.Build.props' }

$publish = Join-Path ([IO.Path]::GetTempPath()) "treeusage-win-x64-$version"
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
New-Item -ItemType Directory -Force $outDir | Out-Null

Write-Host "==> TreeUsage $version for win-x64"
dotnet publish (Join-Path $root 'src\TreeUsage.App\TreeUsage.App.csproj') `
  -c Release -r win-x64 --self-contained true `
  -p:DebugType=None -p:DebugSymbols=false -o $publish --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
Copy-Item (Join-Path $root 'LICENSE') (Join-Path $publish 'LICENSE.txt')

$zip = Join-Path $outDir "TreeUsage-$version-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $zip
Write-Host "    $zip"

if ($SkipInstaller) { return }

$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
  $candidates = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe")
  $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) {
  Write-Warning 'Inno Setup 6 (ISCC.exe) not found: installer skipped. Install it with "winget install JRSoftware.InnoSetup".'
  return
}

& $iscc /Q "/DAppVersion=$version" "/DSourceDir=$publish" "/DOutputDir=$outDir" (Join-Path $PSScriptRoot 'treeusage.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed' }
Write-Host "    $(Join-Path $outDir "TreeUsage-$version-win-x64-setup.exe")"
