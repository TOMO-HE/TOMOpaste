param([string]$Destination = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist'))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
$Destination = (Resolve-Path -LiteralPath $Destination).Path
$icon = Join-Path (Split-Path -Parent $PSScriptRoot) 'assets/tomo.ico'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ "/win32icon:$icon" "/out:$destination\TOMOpaste.exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$PSScriptRoot\TOMOpaste.cs"
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed' }
& $compiler /nologo /target:winexe /platform:x64 /optimize+ "/win32icon:$icon" "/out:$destination\TOMOpaste-2.0.0-Setup-x64.exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/resource:$destination\TOMOpaste.exe,TOMOpaste.exe" "$PSScriptRoot\Setup.cs"
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
Write-Host "Build complete: $destination"
