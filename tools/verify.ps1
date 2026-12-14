# Run from any folder. Godot must be a .NET editor.
param(
    [Parameter(Mandatory)][string]$Godot,
    [switch]$Rendered,
    [switch]$ExportWindows,
    [switch]$WatchAi,
    [switch]$PlayDuel,
    [string[]]$Shots = @(),
    [switch]$KeepLogs
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$game = Join-Path $root 'apps/game'
$solution = Join-Path $root 'EgoPro.slnx'
. (Join-Path $PSScriptRoot 'verification_output.ps1')
if ($Shots -and !($Rendered -or $ExportWindows -or $WatchAi -or $PlayDuel)) {
    throw 'Shots require -Rendered, -WatchAi, -PlayDuel or -ExportWindows'
}
$run = New-VerificationOutput 'run'
$scratch = Join-Path $run 'scratch'
$passed = $false

function Invoke-GameEditor {
    param([string]$Label, [string[]]$Arguments)
    $log = Join-Path $run "$Label.log"
    # The Windows console wrapper can wait for inherited MSBuild pipes after the editor exits.
    $editor = (Get-Command $Godot -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    if ($Label -eq 'export' -and $env:OS -eq 'Windows_NT') {
        $direct = $editor -replace '_console\.exe$', '.exe'
        if (Test-Path -LiteralPath $direct) { $editor = $direct }
        $items = @('--path', $game, '--log-file', $log) + $Arguments
        $quoted = foreach ($item in $items) { '"' + $item + '"' }
        $process = Start-Process -FilePath $editor -ArgumentList $quoted -PassThru -WindowStyle Hidden
        if (!$process.WaitForExit(300000)) { throw "Editor timeout. See $log" }
        $code = $process.ExitCode
    } else {
        & $editor --path $game --log-file $log @Arguments | Out-Null
        $code = $LASTEXITCODE
    }
    if ($code -ne 0 -or !(Test-Path -LiteralPath $log)) { throw "$Label failed" }
    $lines = Get-Content -LiteralPath $log -Encoding utf8
    if ($lines -match '^(SCRIPT )?ERROR:') { throw "Editor reported errors. See $log" }
    if ($Label.StartsWith('flow') -and !($lines -match '^GAME FLOW OK')) { throw "Incomplete run. See $log" }
    if ($Label -eq 'arena') { $lines -match '^ARENA |^AI WATCH OK' }
    if ($Label -eq 'player') { $lines -match '^PLAYER OK' }
    Write-Output "OK $Label"
}

$priorArena = $env:EGOPRO_TEST_ARENA
$priorSlots = $env:EGOPRO_GAME_SLOTS
$priorShots = $env:EGOPRO_GAME_SHOTS
$priorNames = $env:EGOPRO_SHOT_NAMES
try {
    $env:EGOPRO_TEST_ARENA = $null
    $env:EGOPRO_GAME_SHOTS = $null
    $env:EGOPRO_SHOT_NAMES = $Shots -join ','
    python -X utf8 (Join-Path $PSScriptRoot 'check_structure.py')
    if ($LASTEXITCODE) { throw 'Structure check failed' }
    dotnet build $solution -m:1 -v:q
    if ($LASTEXITCODE) { throw 'Build failed' }
    dotnet test $solution --no-build -m:1 -v:q
    if ($LASTEXITCODE) { throw 'Tests failed' }
    $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'profiles'
    Invoke-GameEditor 'import' @('--headless','--import')
    if ($Rendered) {
        foreach ($size in '1440x810','620x1070','1760x780') {
            $env:EGOPRO_GAME_SLOTS = Join-Path $scratch "profiles-$size"
            if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run "shots-$size" }
            Invoke-GameEditor "flow-$size" @('--resolution',$size,'--fixed-fps','30','--disable-vsync','--quit-after','1800','res://checks/prologue.tscn')
        }
    } else {
        $env:EGOPRO_GAME_SHOTS = $null
        Invoke-GameEditor 'flow' @('--headless','--fixed-fps','30','--quit-after','1800','res://checks/prologue.tscn')
    }
    if ($PlayDuel) {
        $env:EGOPRO_TEST_ARENA = 'player'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'player'
        if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run 'matches' }
        Invoke-GameEditor 'player' @('--resolution','1440x810','--disable-vsync','--max-fps','60','--quit-after','4200','res://checks/prologue.tscn')
        $env:EGOPRO_TEST_ARENA = $null
        if (!(Select-String -LiteralPath (Join-Path $run 'player.log') -Pattern '^PLAYER OK')) { throw 'Player check incomplete' }
    }
    if ($WatchAi -and !$ExportWindows) {
        $env:EGOPRO_TEST_ARENA = '1'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'spectator'
        if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run 'matches' }
        Invoke-GameEditor 'arena' @('--resolution','1440x810','--disable-vsync','--max-fps','60','--quit-after','14000','res://checks/prologue.tscn')
        if (!(Select-String -LiteralPath (Join-Path $run 'arena.log') -Pattern '^AI WATCH OK')) { throw 'AI check incomplete' }
    }
    if ($ExportWindows) {
        $target = Join-Path $run 'windows'
        New-Item -ItemType Directory -Path $target | Out-Null
        Invoke-GameEditor 'export' @('--headless','--export-release','EgoPro Windows',(Join-Path $target 'EgoPro.Game.exe'))
        foreach ($notice in 'LICENSE','COPYING','THIRD_PARTY_NOTICES.md','notices') {
            Copy-Item -LiteralPath (Join-Path $root $notice) -Destination $target -Recurse
        }
        & (Join-Path $PSScriptRoot 'check_player.ps1') -Player $target -WatchAi:$WatchAi -Shots $Shots -KeepLogs:$KeepLogs
        Write-Output "Windows player $target"
    }
    $passed = $true
} finally {
    $env:EGOPRO_TEST_ARENA = $priorArena
    $env:EGOPRO_GAME_SLOTS = $priorSlots
    $env:EGOPRO_GAME_SHOTS = $priorShots
    $env:EGOPRO_SHOT_NAMES = $priorNames
    Close-VerificationOutput -Folder $run -Passed $passed -KeepLogs ([bool]$KeepLogs)
}
