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
if ($ExportWindows -and ('21-interrupt' -cin $Shots -or '26-interrupt' -cin $Shots)) {
    throw 'Disconnect exercises require the debug editor. Omit -ExportWindows.'
}
$fixtureCatalog = [bool]($Shots -cmatch '^01e-cdb(-art|-grid|-card|-sources|-pool|-order)?$')
if ($fixtureCatalog -and '01e-cdb-live' -cin $Shots) {
    throw 'Run 01e-cdb-live separately from the isolated catalog shots.'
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
    if ($lines -match '^(SCRIPT |SHADER )?ERROR:') { throw "Editor reported errors. See $log" }
    if ($Label.StartsWith('flow') -and !($lines -match '^GAME FLOW OK')) { throw "Incomplete run. See $log" }
    if ($Label -eq 'flow-1440x810' -and '01e-scale' -cin $Shots) {
        if (!($lines -match '^POOL OK')) { throw "Missing pool check. See $log" }
        $lines -match '^POOL OK'
    }
    if ($Label.StartsWith('flow') -and ($fixtureCatalog -or '01e-cdb-live' -cin $Shots)) {
        $marker = if ('01e-cdb-live' -cin $Shots) { '^CDB LIVE OK' } else { '^CDB OK' }
        if (!($lines -match $marker)) { throw "Missing local catalog check. See $log" }
        $lines -match $marker
    }
    if ($Label -eq 'flow-1440x810' -and '01e-cdb-art' -cin $Shots) {
        if (!($lines -match '^ART OK')) { throw "Missing independent image check. See $log" }
        $lines -match '^ART OK'
    }
    if ($Label.StartsWith('flow') -and '01e-cdb-order' -cin $Shots) {
        if (!($lines -match '^SOURCES OK')) { throw "Missing source priority check. See $log" }
        $lines -match '^SOURCES OK'
    }
    if ($Label -eq 'arena') { $lines -match '^ARENA |^AI WATCH OK' }
    if ($Label -eq 'player') { $lines -match '^(PLAYER OK|CANDIDATES OK|POSITION |TIMING OK|MARK OK|REVIEW OK|GUARD OK|OPPOSITION OK|VOICE OK|CUE /)' }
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
    if ($fixtureCatalog) {
        $options = @()
        if ('01e-cdb-art' -cin $Shots) { $options += '--art' }
        if ('01e-cdb-order' -cin $Shots) { $options += '--order' }
        python -X utf8 (Join-Path $PSScriptRoot 'check_card_database.py') $scratch @options
        if ($LASTEXITCODE) { throw 'Local catalog fixture failed' }
    }
    Invoke-GameEditor 'import' @('--headless','--import')
    $flowFrames = if ('01e-cdb-order' -cin $Shots) { '2700' } elseif ($fixtureCatalog) { '2300' } else { '1800' }
    if ($Rendered) {
        foreach ($size in '1440x810','620x1070','1760x780') {
            $env:EGOPRO_GAME_SLOTS = Join-Path $scratch "profiles-$size"
            if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run "shots-$size" }
            Invoke-GameEditor "flow-$size" @('--resolution',$size,'--fixed-fps','30','--disable-vsync','--quit-after',$flowFrames,'res://checks/prologue.tscn')
        }
    } else {
        $env:EGOPRO_GAME_SHOTS = $null
        Invoke-GameEditor 'flow' @('--headless','--fixed-fps','30','--quit-after',$flowFrames,'res://checks/prologue.tscn')
    }
    if ($PlayDuel) {
        $env:EGOPRO_TEST_ARENA = 'player'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'player'
        if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run 'matches' }
        $timing = @('--max-fps','60')
        $reaction = '25-reaction' -cin $Shots
        $clips = @('25-motion','25-reaction','25-dialog' | Where-Object { $_ -cin $Shots })
        if ($clips.Count -gt 1) { throw 'Choose one of 25-motion, 25-reaction or 25-dialog per run' }
        $record = $clips.Count -eq 1
        if ($record) {
            $encoder = (Get-Command ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
            $timing = @('--fixed-fps','30','--max-fps','40')
        }
        $frameLimit = if ('26-handoff' -cin $Shots -or '26-cost' -cin $Shots) { '7800' } elseif ('25-step' -cin $Shots) { '6600' } else { '4200' }
        Invoke-GameEditor 'player' (@('--resolution','1440x810','--disable-vsync') + $timing + @('--quit-after',$frameLimit,'res://checks/prologue.tscn'))
        $env:EGOPRO_TEST_ARENA = $null
        if (!(Select-String -LiteralPath (Join-Path $run 'player.log') -Pattern '^PLAYER OK')) { throw 'Player check incomplete' }
        if ($record) {
            $inputClip = Join-Path $scratch 'player/live.mjpeg'
            if ($reaction -and !(Test-Path -LiteralPath $inputClip)) {
                Write-Output 'No targeted removal spell activated in this match. No reaction clip.'
            } else {
                $clip = Join-Path $run ("matches/" + $clips[0] + ".mp4")
                New-Item -ItemType Directory -Force -Path (Split-Path -Parent $clip) | Out-Null
                & $encoder -nostdin -loglevel error -f mjpeg -framerate 30 -i $inputClip -pix_fmt yuv420p -c:v libx264 -movflags +faststart -crf 17 $clip
                if ($LASTEXITCODE) { throw 'Duel clip encoding failed' }
            }
        }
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
