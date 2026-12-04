# Builds dist\Curfew-Setup.exe (the installer) — the same single exe also runs as the app once installed.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

dotnet publish Curfew.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true -p:DebugType=none -o publish -nologo
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

New-Item -ItemType Directory -Force dist | Out-Null
Copy-Item publish\Curfew.exe dist\Curfew-Setup.exe -Force
Get-Item dist\Curfew-Setup.exe | Select-Object Name, @{n = "KB"; e = { [int]($_.Length / 1KB) } }
