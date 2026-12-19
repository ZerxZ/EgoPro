# Isolated test of a Windows export. The unpacked delivery is never modified.
param(
    [Parameter(Mandatory)][string]$Player,
    [string]$Resolution = "1440x810",
    [switch]$WatchAi,
    [switch]$PlayDuel,
    [switch]$CheckTagEnd,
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
    $display = @()
    if ($env:GITHUB_ACTIONS -eq 'true' -and !$Shots) { $display += '--headless' }
    $argsCommon = $display + @('--audio-driver','Dummy','--resolution',$Resolution,'--fixed-fps','30','--disable-vsync')
    # A requested gallery or workshop shot may select a shorter route. Validate day three on a fresh save.
    foreach ($route in 'play','story') {
        if ($route -eq 'story') {
            $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'story'
            $env:EGOPRO_SHOT_NAMES = $null
            $env:EGOPRO_GAME_SHOTS = $null
        }
        $log = Join-Path $out "$route.log"
        $game = Start-Process -FilePath (Join-Path $box.FullName 'EgoPro.Game.exe') -WorkingDirectory $box.FullName -WindowStyle Hidden -PassThru -ArgumentList ($argsCommon + @('--log-file',('"' + $log + '"'),'--quit-after','5200'))
        if (!$game.WaitForExit(90000)) { throw "Player timeout $log" }
        $lines = Get-Content -LiteralPath $log -Encoding utf8
        if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT |SHADER )?ERROR:') -or !($lines -match '^GAME FLOW OK')) {
            throw "Windows story did not complete (exit $($game.ExitCode)). See $log"
        }
        if ($lines -match '^GAME FLOW OK / \(.* / revision ') { break }
        if (!$Shots -or $route -eq 'story') { throw "Missing full story result. See $log" }
    }
    $saves = @(Get-ChildItem -LiteralPath $env:EGOPRO_GAME_SLOTS -Filter '*.json')
    if ($saves.Count -ne 1) { throw 'Expected one new profile' }
    $user = (Get-Content -LiteralPath $saves[0].FullName -Encoding utf8 -Raw | ConvertFrom-Json).Profile
    if ($user.Day -ne 3 -or $user.ReplyId -ne 'sail' -or $user.PendingReplyDay -ne 0 -or $user.Dp -ne 10240 -or $user.DeckId -ne 'lyra_magica') {
        throw 'Unexpected final profile'
    }
    if ($PlayDuel) {
        $env:EGOPRO_TEST_ARENA = 'player'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'duelist'
        $env:EGOPRO_SHOT_NAMES = '24-prep,25-rps,25-menu,26-handoff,26-return'
        $env:EGOPRO_GAME_SHOTS = if ($Shots) { Join-Path $out 'duel' } else { $null }
        $log = Join-Path $out 'duel.log'
        $duelArgs = @('--audio-driver','Dummy','--resolution',$Resolution,'--disable-vsync','--max-fps','60','--quit-after','13000')
        $game = Start-Process -FilePath (Join-Path $box.FullName 'EgoPro.Game.exe') -WorkingDirectory $box.FullName -WindowStyle Hidden -PassThru -ArgumentList ($duelArgs + @('--log-file',('"' + $log + '"')))
        if (!$game.WaitForExit(240000)) { throw "Duel timeout $log" }
        $lines = Get-Content -LiteralPath $log -Encoding utf8
        if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT |SHADER )?ERROR:') -or
            !($lines -match '^HANDOFF OK / A1 > A2 > A1') -or !($lines -match '^PLAYER OK / trial')) {
            throw "Windows duel did not return from partner rotation (exit $($game.ExitCode)). See $log"
        }
        Write-Output 'OK Windows duel'
    }
    if ($PlayDuel -or $CheckTagEnd) {
        # A normal room can return to the lobby and still crash during engine shutdown.
        $env:EGOPRO_TEST_ARENA = 'player'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'settlement'
        $env:EGOPRO_SHOT_NAMES = '26-finale,26-home'
        $env:EGOPRO_GAME_SHOTS = if ($Shots) { Join-Path $out 'settlement' } else { $null }
        $log = Join-Path $out 'settlement.log'
        $endArgs = $display + @('--audio-driver','Dummy','--resolution',$Resolution,'--disable-vsync','--max-fps','60','--quit-after','13000')
        $game = Start-Process -FilePath (Join-Path $box.FullName 'EgoPro.Game.exe') -WorkingDirectory $box.FullName -WindowStyle Hidden -PassThru -ArgumentList ($endArgs + @('--log-file',('"' + $log + '"')))
        if (!$game.WaitForExit(240000)) { throw "Tag settlement timeout $log" }
        $lines = Get-Content -LiteralPath $log -Encoding utf8
        if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT |SHADER )?ERROR:') -or
            !($lines -match '^PLAYER OK / tag settlement / preparation / home / turn ')) {
            throw "Windows tag settlement or exit failed (exit $($game.ExitCode)). See $log"
        }
        Write-Output "OK Windows tag settlement and exit ($($game.ExitCode))"
    }
    if ($WatchAi) {
        $env:EGOPRO_SHOT_NAMES = $Shots -join ','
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
        if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT |SHADER )?ERROR:') -or !($lines -match '^AI WATCH OK')) {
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
