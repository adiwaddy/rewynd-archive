#Requires -Version 5.1
[CmdletBinding()]
param(
    # Windows support landed after Selkies 2.3.2. This immutable pre-release has
    # Windows.Graphics.Capture, WASAPI, SendInput, secure tokens and WebRTC.
    [string]$SelkiesVersion = "5747784",
    [switch]$SkipDownload
)

$ErrorActionPreference = "Stop"
$Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Set-Location $Root

if (-not (Get-Command py -ErrorAction SilentlyContinue)) {
    throw "Python 3 is required. Install the 64-bit Python launcher from https://www.python.org/downloads/windows/ first."
}
if (-not (Test-Path ".venv\Scripts\python.exe")) {
    & py -3 -m venv .venv
    if ($LASTEXITCODE -ne 0) { throw "Could not create .venv" }
}
& .venv\Scripts\python.exe -m pip install --upgrade pip
if ($LASTEXITCODE -ne 0) { throw "pip upgrade failed" }
& .venv\Scripts\python.exe -m pip install -e $Root
if ($LASTEXITCODE -ne 0) { throw "Runner installation failed" }

$InstallDir = Join-Path $Root ".selkies"
$Exe = Join-Path $InstallDir "selkies.exe"
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
if (-not $SkipDownload) {
    $Release = Invoke-RestMethod -Headers @{ "User-Agent" = "rewynd-runner-setup" } `
        -Uri "https://api.github.com/repos/selkies-project/selkies/releases/tags/$SelkiesVersion"
    $Asset = @($Release.assets | Where-Object { $_.name -match '^selkies-[^-]+-x86_64\.exe$' })
    if ($Asset.Count -ne 1) {
        throw "Release $SelkiesVersion has no Windows server executable. Choose a Windows-capable Selkies release."
    }
    $Expected = ($Asset[0].digest -replace '^sha256:', '').ToLowerInvariant()
    $Download = Join-Path $InstallDir $Asset[0].name
    Invoke-WebRequest -UseBasicParsing -Uri $Asset[0].browser_download_url -OutFile $Download
    $Actual = (Get-FileHash -Algorithm SHA256 $Download).Hash.ToLowerInvariant()
    if ($Expected -and $Actual -ne $Expected) {
        Remove-Item -Force $Download
        throw "SHA-256 mismatch for $($Asset[0].name)"
    }
    # Verify the release's SHA256SUMS too when its asset digest is unavailable.
    if (-not $Expected) {
        $Sums = Invoke-RestMethod -Uri ($Release.assets | Where-Object name -eq "SHA256SUMS").browser_download_url
        $Line = @($Sums -split "`n" | Where-Object { $_ -match [regex]::Escape($Asset[0].name) + '$' })
        if ($Line.Count -ne 1 -or ($Line[0].Split()[0].ToLowerInvariant()) -ne $Actual) {
            throw "Could not verify $($Asset[0].name) against SHA256SUMS"
        }
    }
    if (Test-Path $Exe) { Remove-Item -Force $Exe }
    Move-Item -Force $Download $Exe
    Write-Host "Installed verified Selkies $($Asset[0].name)" -ForegroundColor Green
}

if (-not (Test-Path ".env")) {
    Copy-Item ".env.example" ".env"
    Write-Host "Created .env; edit it before running the node." -ForegroundColor Yellow
}
Write-Host "Runner installed. Do not run it from Task Scheduler, RDP session 0, or an SSH service: Windows capture needs an unlocked signed-in desktop." -ForegroundColor Green
