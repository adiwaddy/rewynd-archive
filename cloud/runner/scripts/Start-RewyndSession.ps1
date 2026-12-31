#Requires -Version 5.1
<#
Start the real Rewynd client through the stock WPF UI, then prove readiness.
This script does not create game footage or treat a launcher process as ready.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$PlanFile,
    [Parameter(Mandatory = $true)][int]$LauncherProcessId
)

$ErrorActionPreference = "Stop"
$Plan = Get-Content -LiteralPath $PlanFile -Raw | ConvertFrom-Json
$ReadyFile = [string]$Plan.ready_file
if ([string]::IsNullOrWhiteSpace($ReadyFile)) { throw "The session plan has no readiness file" }
if (Test-Path -LiteralPath $ReadyFile) { Remove-Item -LiteralPath $ReadyFile -Force }

function Write-Step([string]$Text) {
    Write-Host "[Rewynd session $($Plan.session_id)] $Text"
}

function Invoke-Backend([string]$Method, [string]$Path, $Body = $null) {
    $Uri = ([string]$Plan.backend_url).TrimEnd('/') + $Path
    $Arguments = @{ Uri = $Uri; Method = $Method; TimeoutSec = 8 }
    if ($null -ne $Body) {
        $Arguments.ContentType = 'application/json'
        $Arguments.Body = ($Body | ConvertTo-Json -Depth 12 -Compress)
    }
    return Invoke-RestMethod @Arguments
}

function Find-PlayButton {
    Add-Type -AssemblyName UIAutomationClient -ErrorAction SilentlyContinue
    Add-Type -AssemblyName UIAutomationTypes -ErrorAction SilentlyContinue
    $Condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty,
        $LauncherProcessId
    )
    $ControlCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Window
    )
    $AndCondition = New-Object System.Windows.Automation.AndCondition($Condition, $ControlCondition)
    $Windows = [System.Windows.Automation.AutomationElement]::RootElement.FindAll(
        [System.Windows.Automation.TreeScope]::Children,
        $AndCondition
    )
    foreach ($Window in $Windows) {
        $PlayCondition = New-Object System.Windows.Automation.AndCondition(
            (New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::AutomationIdProperty,
                'PlayButton'
            )),
            (New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::Button
            ))
        )
        $Button = $Window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $PlayCondition)
        if ($null -ne $Button) { return $Button }
    }
    return $null
}

function Client-Processes {
    $Name = [IO.Path]::GetFileName([string]$Plan.client_path)
    return @(Get-CimInstance Win32_Process -Filter "Name = '$Name'" -ErrorAction SilentlyContinue |
        Where-Object { $_.ExecutablePath -and ([IO.Path]::GetFullPath($_.ExecutablePath) -ieq [IO.Path]::GetFullPath([string]$Plan.client_path)) })
}

# Wait for the real local backend and apply the known match settings. No Epic or
# third-party infrastructure is contacted by this script.
$BackendReady = $false
$Deadline = (Get-Date).AddSeconds(120)
while ((Get-Date) -lt $Deadline) {
    try {
        $null = Invoke-Backend 'GET' '/admin/api/overview'
        $BackendReady = $true
        break
    } catch {
        if ($null -ne (Get-Process -Id $LauncherProcessId -ErrorAction SilentlyContinue)) {
            Start-Sleep -Milliseconds 500
        } else {
            throw "Rewynd Engine exited before its local backend became ready"
        }
    }
}
if (-not $BackendReady) { throw "The local Rewynd backend did not become ready" }

$Capabilities = Invoke-Backend 'GET' "/rewynd/api/capabilities/$($Plan.build)"
if ($Capabilities.known -ne $true -or [int]$Capabilities.era.season -ne [int]$Plan.era) {
    throw "The local backend does not register this exact build for the requested era"
}
if ($Capabilities.capabilities.battleRoyale -ne $true -or $Capabilities.capabilities.matchmaking -ne $true -or $Capabilities.capabilities.bots -ne $true) {
    throw "The selected build does not provide the required Battle Royale, matchmaking and bots capabilities"
}
if ($null -ne $Plan.season_package) {
    $SeasonPackage = $Capabilities.seasonPackage
    if ($SeasonPackage.contract -ne $Plan.season_package.contract -or
        $SeasonPackage.id -ne $Plan.season_package.id -or
        $SeasonPackage.liveEvent.id -ne $Plan.season_package.live_event -or
        $SeasonPackage.ltm.id -ne $Plan.season_package.ltm -or
        $SeasonPackage.ltm.event -ne $Plan.season_package.live_event) {
        throw "The backend does not expose the selected season's exact live event package"
    }
    $EventSupport = Invoke-Backend 'GET' "/admin/api/launcher/events?build=$($Plan.build)"
    $EventCards = @($EventSupport.events | Where-Object { $_.id -eq $Plan.season_package.live_event })
    $EventPlaylists = @($EventSupport.ltms.list | Where-Object {
        $_.id -eq $Plan.season_package.ltm -and
        $_.eventOnly -eq $true -and
        $_.playlistName -eq $Plan.season_package.event_playlist
    })
    if ($EventCards.Count -ne 1 -or $EventPlaylists.Count -ne 1) {
        throw "The selected season's live event or event-only playlist is unavailable"
    }
    Write-Step "Verified live event $($Plan.season_package.live_event) and its event playlist"
}
Write-Step "Backend capability manifest accepted for CL-$($Plan.build)"

$Current = Invoke-Backend 'GET' '/admin/api/settings'
$BotLevel = 5
$FillTeams = $false
$BotProfile = $null
if ($null -ne $Current.bots) {
    if ($null -ne $Current.bots.level) { $BotLevel = [int]$Current.bots.level }
    if ($null -ne $Current.bots.fillPlayerTeams) { $FillTeams = [bool]$Current.bots.fillPlayerTeams }
    if ($null -ne $Current.bots.profile) { $BotProfile = [string]$Current.bots.profile }
}
$MatchSettings = @{
    bots = @{
        forcePlayerAIs = $true
        count = [int]$Plan.bot_count
        level = $BotLevel
        fillPlayerTeams = $FillTeams
        profile = $BotProfile
    }
}
$null = Invoke-Backend 'POST' '/admin/api/settings' $MatchSettings
$VerifySettings = Invoke-Backend 'GET' '/admin/api/settings'
if ($VerifySettings.bots.forcePlayerAIs -ne $true -or [int]$VerifySettings.bots.count -ne 50) {
    throw "The backend did not retain the 1-human + 50-bot configuration"
}
Write-Step 'Local backend ready; bots configured for one human + 50 bots'

$Game = $null
$GamePid = 0
if (-not [string]::IsNullOrWhiteSpace([string]$Plan.host_result)) {
    $HostState = $null
    $Deadline = (Get-Date).AddSeconds(180)
    while ($null -eq $HostState -and (Get-Date) -lt $Deadline) {
        if (Test-Path -LiteralPath ([string]$Plan.host_result)) {
            try {
                $HostDocument = Get-Content -LiteralPath ([string]$Plan.host_result) -Raw | ConvertFrom-Json
            } catch {
                $HostDocument = $null
            }
            if ($null -ne $HostDocument) {
                if ($HostDocument.protocol -ne 'rewynd-host-play/v1') { throw "The Engine background host returned an unknown result contract" }
                if ([string]$HostDocument.changelist -ne [string]$Plan.build) { throw "The Engine background host selected a different changelist" }
                if ([string]$HostDocument.root -ine [string]$Plan.host_build) { throw "The Engine background host selected a different build root" }
                if ($HostDocument.state -eq 'failed') { throw "The Engine background host failed: $($HostDocument.error)" }
                if ($HostDocument.state -eq 'exited') { throw "The Engine background host exited before process handoff: $($HostDocument.error)" }
                if ($HostDocument.state -eq 'started') { $HostState = $HostDocument; break }
                if (@('validating', 'starting-backend', 'starting-game') -notcontains [string]$HostDocument.state) {
                    throw "The Engine background host returned an unknown state"
                }
            }
        }
        if ($null -eq (Get-Process -Id $LauncherProcessId -ErrorAction SilentlyContinue)) {
            throw "The Engine background host exited before writing a process handoff"
        }
        Start-Sleep -Milliseconds 400
    }
    if ($null -eq $HostState) { throw "The Engine background host did not start the selected real game client" }
    $GamePid = [int]$HostState.processId
    if ($GamePid -le 0) { throw "The Engine background host returned no real client PID" }
    $Deadline = (Get-Date).AddSeconds(30)
    while ($null -eq $Game -and (Get-Date) -lt $Deadline) {
        $Candidates = @(Client-Processes | Where-Object { [int]$_.ProcessId -eq $GamePid })
        if ($Candidates.Count -gt 1) { throw "The Engine background host client identity is ambiguous" }
        if ($Candidates.Count -eq 1) { $Game = $Candidates[0] }
        if ($null -eq $Game) { Start-Sleep -Milliseconds 400 }
    }
    if ($null -eq $Game) { throw "The Engine background host client is not the selected real executable" }
    Write-Step 'Accepted the exact Engine background host handoff'
} else {
    $Baseline = @{}
    foreach ($Process in (Client-Processes)) { $Baseline[[int]$Process.ProcessId] = $true }
    $Button = $null
    $Deadline = (Get-Date).AddSeconds(90)
    while ($null -eq $Button -and (Get-Date) -lt $Deadline) {
        $Button = Find-PlayButton
        if ($null -eq $Button) { Start-Sleep -Milliseconds 400 }
    }
    if ($null -eq $Button) { throw "Could not find the stock launcher PlayButton; sign in and select a working build first" }
    $WaitEnabled = (Get-Date).AddSeconds(60)
    while (-not $Button.Current.IsEnabled -and (Get-Date) -lt $WaitEnabled) { Start-Sleep -Milliseconds 300 }
    if (-not $Button.Current.IsEnabled) { throw "The real launcher Play button stayed disabled" }
    $InvokePattern = $Button.GetCurrentPattern([System.Windows.Automation.Pattern]::InvokePattern)
    if ($null -eq $InvokePattern) { throw "The real Play button has no UI Automation Invoke pattern" }
    $InvokePattern.Invoke()
    Write-Step 'Invoked the real launcher Play button'

    $Deadline = (Get-Date).AddSeconds(180)
    while ($null -eq $Game -and (Get-Date) -lt $Deadline) {
        $Candidates = @(Client-Processes | Where-Object { -not $Baseline.ContainsKey([int]$_.ProcessId) })
        if ($Candidates.Count -gt 1) { throw "More than one new game client appeared; desktop isolation failed" }
        if ($Candidates.Count -eq 1) { $Game = $Candidates[0] }
        if ($null -eq $Game) { Start-Sleep -Milliseconds 400 }
    }
    if ($null -eq $Game) { throw "Play returned without starting the selected real game client" }
}
$GamePid = [int]$Game.ProcessId
Write-Step "Real game client started (PID $GamePid)"

$Online = $false
$MatchFound = $false
$WindowReady = $false
$Deadline = (Get-Date).AddSeconds(180)
while ((Get-Date) -lt $Deadline) {
    $GameProcess = Get-Process -Id $GamePid -ErrorAction SilentlyContinue
    if ($null -eq $GameProcess) { throw "The real game client exited before becoming ready" }
    $WindowReady = $GameProcess.MainWindowHandle -ne 0 -and $GameProcess.Responding
    try {
        $Overview = Invoke-Backend 'GET' '/admin/api/overview'
        $OnlinePlayers = @($Overview.online)
        $Online = $OnlinePlayers.Count -eq 1 -and @($OnlinePlayers | Where-Object { $_.displayName -ieq [string]$Plan.player_name }).Count -eq 1
        $Sessions = @(Invoke-Backend 'GET' '/admin/api/sessions')
        $MatchingSessions = @($Sessions | Where-Object {
            [string]$_.build -eq [string]$Plan.build -and
            [string]$_.playlistName -eq [string]$Plan.playlist -and
            @($_.players | Where-Object { $_.displayName -ieq [string]$Plan.player_name }).Count -eq 1
        })
        $MatchFound = $MatchingSessions.Count -eq 1 -and @($MatchingSessions[0].players).Count -eq 1
    } catch {
        $Online = $false
        $MatchFound = $false
    }
    if ($WindowReady -and $Online -and $MatchFound) { break }
    Start-Sleep -Milliseconds 500
}
if (-not $WindowReady) { throw "The real game client never opened a responsive window" }
if (-not $Online) { throw "The backend must show exactly one online human with this session's player name" }
if (-not $MatchFound) { throw "The named player did not appear alone in exactly one backend match with the requested build and playlist" }

$ReadySeasonPackage = $null
$ReadyLiveEvent = $null
$ReadyLiveEventPlaylist = $null
if ($null -ne $Plan.season_package) {
    $ReadySeasonPackage = $Plan.season_package
    $ReadyLiveEvent = [string]$Plan.season_package.live_event
    $ReadyLiveEventPlaylist = [string]$Plan.season_package.event_playlist
}
$Ready = [ordered]@{
    version = 1
    ready = $true
    session_id = [string]$Plan.session_id
    ready_nonce = [string]$Plan.ready_nonce
    player_name = [string]$Plan.player_name
    era = [int]$Plan.era
    mode = [string]$Plan.mode
    build = [int]$Plan.build
    playlist = [string]$Plan.playlist
    season_package = $ReadySeasonPackage
    live_event = $ReadyLiveEvent
    live_event_playlist = $ReadyLiveEventPlaylist
    game_pid = $GamePid
    game_path = [string]$Plan.client_path
    backend_online = $true
    match_online = $true
    human_count = 1
    bot_count = 50
    ready_at = (Get-Date).ToUniversalTime().ToString('o')
}
$Temporary = $ReadyFile + '.tmp'
$Ready | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $Temporary -Encoding UTF8
Move-Item -LiteralPath $Temporary -Destination $ReadyFile -Force
Write-Step 'READY: responsive real client + one-human backend match + 50-bot configuration verified'
