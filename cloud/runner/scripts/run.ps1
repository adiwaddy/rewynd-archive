#Requires -Version 5.1
[CmdletBinding()]
param([switch]$Check)

$ErrorActionPreference = "Stop"
$Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Set-Location $Root
$Python = Join-Path $Root ".venv\Scripts\python.exe"
if (-not (Test-Path $Python)) { throw "Run scripts\setup.ps1 first." }
if (-not (Test-Path (Join-Path $Root ".env"))) { throw "Copy .env.example to .env and configure the real Engine and Supabase first." }
if ($Check) {
    & $Python -m rewynd_runner --check
} else {
    & $Python -m rewynd_runner
}
exit $LASTEXITCODE
