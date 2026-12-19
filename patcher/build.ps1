# Builds Nonand2JP.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# The patch data (..\patch\nonand2_jp.n2jp) is embedded into the exe.
# (This file is kept ASCII-only on purpose: Windows PowerShell 5.1 misreads UTF-8 without a BOM.)
#
#   powershell -ExecutionPolicy Bypass -File build.ps1
param(
  [string]$Patch = (Join-Path $PSScriptRoot '..\patch\nonand2_jp.n2jp'),
  [string]$Out = (Join-Path $PSScriptRoot 'build\Nonand2JP.exe')
)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4.x) was not found.' }
if (-not (Test-Path $Patch)) { throw "patch data not found: $Patch" }
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$patchFull = (Resolve-Path $Patch).Path
& $csc /nologo /target:exe /platform:anycpu /optimize+ /codepage:65001 `
  "/resource:$patchFull,patch.n2jp" "/out:$Out" (Join-Path $PSScriptRoot 'Nonand2JP.cs')
if ($LASTEXITCODE -ne 0) { throw 'build failed.' }
Get-Item $Out | ForEach-Object { "{0}  {1:N0} bytes" -f $_.FullName, $_.Length }
