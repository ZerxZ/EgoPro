# Isolated test of a Windows export. The unpacked delivery is never modified.
param(
    [Parameter(Mandatory)][string]$Player,
    [string]$Resolution = "1440x810",
    [switch]$WatchAi,
    [string[]]$Shots = @(),
    [switch]$KeepLogs
)
$ErrorActionPreference = 'Stop'
if ($Resolution -notmatch '^\d+x\d+$') { throw 'Expected widthxheight' }
$workspace = Split-Path -Parent $PSScriptRoot
$probe = (Resolve-Path (Join-Path $workspace 'apps/game/checks/prologue.gd')).Path.Replace('\','/')
$build = (Resolve-Path -LiteralPath $Player).Path
. (Join-Path $PSScriptRoot 'verification_output.ps1')
$out = New-VerificationOutput 'check'
$scratch = Join-Path $out 'scratch'
$passed = $false
$game = $null
$settings = @"
[autoload]
Check="*$probe"
[application]
run/disable_stdout=false
run/disable_stderr=false
"@
$keys = @('EGOPRO_GAME_SLOTS','EGOPRO_GAME_SHOTS','EGOPRO_SHOT_NAMES','APPDATA','LOCALAPPDATA','EGOPRO_TEST_ARENA')
$previous = @{}
foreach ($key in $keys) { $previous[$key] = [Environment]::GetEnvironmentVariable($key) }
try {
    $box = New-Item -ItemType Directory -Path (Join-Path $scratch 'game')
    foreach ($item in 'EgoPro.Game.exe','EgoPro.Game.pck','data_EgoPro.Game_windows_x86_64') {
        Copy-Item -LiteralPath (Join-Path $build $item) -Recurse -Destination $box.FullName
    }
    [IO.File]::WriteAllText((Join-Path $box.FullName 'override.cfg'), $settings, [Text.UTF8Encoding]::new($false))
    $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'profiles'
    $env:EGOPRO_SHOT_NAMES = $Shots -join ','
    $env:EGOPRO_GAME_SHOTS = if ($Shots) { Join-Path $out 'screens' } else { $null }
    $env:APPDATA = $scratch
    $env:LOCALAPPDATA = $scratch
    $env:EGOPRO_TEST_ARENA = $null
    $log = Join-Path $out 'play.log'
    $display = @()
    if ($env:GITHUB_ACTIONS -eq 'true' -and !$Shots) { $display += '--headless' }
    $argsCommon = $display + @('--audio-driver','Dummy','--resolution',$Resolution,'--fixed-fps','30','--disable-vsync')
    $game = Start-Process -FilePath (Join-Path $box.FullName 'EgoPro.Game.exe') -WorkingDirectory $box.FullName -WindowStyle Hidden -PassThru -ArgumentList ($argsCommon + @('--log-file',('"' + $log + '"'),'--quit-after','1800'))
    if (!$game.WaitForExit(90000)) { throw "Player timeout $log" }
    $lines = Get-Content -LiteralPath $log -Encoding utf8
    if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT )?ERROR:') -or !($lines -match '^GAME FLOW OK')) {
        throw "Windows player failed $log"
    }
    $saves = @(Get-ChildItem -LiteralPath $env:EGOPRO_GAME_SLOTS -Filter '*.json')
    if ($saves.Count -ne 1) { throw 'Expected one new profile' }
    $user = (Get-Content -LiteralPath $saves[0].FullName -Encoding utf8 -Raw | ConvertFrom-Json).Profile
    if ($user.Day -ne 3 -or $user.ReplyId -ne 'sail' -or $user.PendingReplyDay -ne 0 -or $user.Dp -ne 840 -or $user.DeckId -ne 'lyra_magica') {
        throw 'Unexpected final profile'
    }
    if ($WatchAi) {
        $env:EGOPRO_TEST_ARENA = '1'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'spectator'
        if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $out 'matches' }
        $log = Join-Path $out 'arena.log'
        # Three consecutive matches have separate room deadlines. Advance presentation at a fixed step.
        # A headless fixed-step loop can exhaust the rendered frame limit before WindBot replies.
        $pacing = if ($display) { @('--frame-delay','4') } else { @('--max-fps','60','--quit-after','20000') }
        $game = Start-Process -FilePath (Join-Path $box.FullName 'EgoPro.Game.exe') -WorkingDirectory $box.FullName -WindowStyle Hidden -PassThru -ArgumentList ($argsCommon + $pacing + @('--log-file',('"' + $log + '"')))
        if (!$game.WaitForExit(390000)) { throw "Spectator timeout $log" }
        $lines = Get-Content -LiteralPath $log -Encoding utf8
        if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT )?ERROR:') -or !($lines -match '^AI WATCH OK')) {
            throw "Spectator check failed $log"
        }
        if ((Test-Path -LiteralPath $env:EGOPRO_GAME_SLOTS) -and
            (Get-ChildItem -LiteralPath $env:EGOPRO_GAME_SLOTS -File -Recurse -Force |
                Where-Object FullName -ne (Join-Path $env:EGOPRO_GAME_SLOTS 'display.prefs'))) {
            throw 'AI match wrote a user profile'
        }
    }
    $passed = $true
    Write-Output "OK Windows player"
} finally {
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key,$previous[$key]) }
    if ($null -eq $game -or $game.HasExited) {
        Close-VerificationOutput -Folder $out -Passed $passed -KeepLogs ([bool]$KeepLogs)
    } else {
        Write-Warning "Player still running. Retained $out"
    }
}
