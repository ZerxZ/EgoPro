# Run from any folder. Godot must be a .NET editor.
param(
    [Parameter(Mandatory)][string]$Godot,
    [switch]$Rendered,
    [switch]$ExportWindows,
    [switch]$ExportAndroid,
    [switch]$WatchAi,
    [switch]$PlayDuel,
    [string[]]$Shots = @(),
    [switch]$KeepLogs,
    [switch]$NoRestore,
    [switch]$FullTests,
    [switch]$AllLayouts
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$game = Join-Path $root 'apps/game'
$solution = Join-Path $root 'EgoPro.slnx'
. (Join-Path $PSScriptRoot 'verification_output.ps1')
if ($AllLayouts -and !$Rendered) { throw 'AllLayouts requires -Rendered.' }
if ($Shots -and !($Rendered -or $ExportWindows -or $WatchAi -or $PlayDuel)) {
    throw 'Shots require -Rendered, -WatchAi, -PlayDuel or -ExportWindows'
}
if ($ExportWindows -and ('21-interrupt' -cin $Shots -or '26-interrupt' -cin $Shots)) {
    throw 'Disconnect exercises require the debug editor. Omit -ExportWindows.'
}
$fixtureCatalog = [bool]($Shots -cmatch '^01e-(merged|cdb(-art|-grid|-card|-window|-sources|-pool|-order)?)$')
if ('36-mixed' -cin $Shots -and (!$WatchAi -or $ExportWindows -or $Shots.Count -ne 1 -or $env:EGOPRO_CDB_SAMPLE -cne 'all' -or $env:EGOPRO_TEST_MIXED_WATCH -cnotin @('mdpro','ygopro','ygopro2'))) {
    throw '36-mixed needs -WatchAi, EGOPRO_CDB_SAMPLE=all and EGOPRO_TEST_MIXED_WATCH set to one trusted installation.'
}
if ('35-free' -cin $Shots -and (!$PlayDuel -or $ExportWindows -or $Shots.Count -ne 1 -or $env:EGOPRO_CDB_SAMPLE -cne 'all' -or $env:EGOPRO_TEST_FREE_PLAY -cnotin @('mdpro','ygopro','ygopro2'))) {
    throw '35-free needs -PlayDuel, EGOPRO_CDB_SAMPLE=all and one explicitly trusted EGOPRO_TEST_FREE_PLAY client. Run separately.'
}
if ('30-local' -cin $Shots -and (!$PlayDuel -or $ExportWindows -or $env:EGOPRO_TEST_LOCAL_TRIAL -cnotin @('mdpro','ygopro','ygopro2'))) {
    throw '30-local needs -PlayDuel and EGOPRO_TEST_LOCAL_TRIAL set to a trusted desktop client. Omit -ExportWindows.'
}
if ('30-story' -cin $Shots -and (!$PlayDuel -or $ExportWindows -or '30-local' -cin $Shots)) {
    throw '30-story needs -PlayDuel without -ExportWindows or 30-local.'
}
if ($fixtureCatalog -and '01e-cdb-live' -cin $Shots) {
    throw 'Run 01e-cdb-live separately from the isolated catalog shots.'
}
if ('01e-library-live' -cin $Shots -and (!$Rendered -or $Shots.Count -ne 1 -or $env:EGOPRO_CDB_SAMPLE -cne 'all')) {
    throw '01e-library-live requires -Rendered with only this check and EGOPRO_CDB_SAMPLE=all.'
}
$run = New-VerificationOutput 'run'
$scratch = Join-Path $run 'scratch'
$passed = $false

function Invoke-GameEditor {
    param([string]$Label, [string[]]$Arguments)
    $log = Join-Path $run "$Label.log"
    # The Windows console wrapper can wait for inherited MSBuild pipes after the editor exits.
    $editor = (Get-Command $Godot -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    if ($Label.StartsWith('export') -and $env:OS -eq 'Windows_NT') {
        $direct = $editor -replace '_console\.exe$', '.exe'
        if (Test-Path -LiteralPath $direct) { $editor = $direct }
        $items = @('--path', $game, '--log-file', $log) + $Arguments
        $quoted = foreach ($item in $items) { '"' + $item + '"' }
        $process = Start-Process -FilePath $editor -ArgumentList $quoted -PassThru -WindowStyle Hidden
        $timeout = if ($Label -eq 'export-android') { 600000 } else { 300000 }
        if (!$process.WaitForExit($timeout)) { throw "Editor timeout. See $log" }
        $code = $process.ExitCode
    } else {
        & $editor --path $game --log-file $log @Arguments | Out-Null
        $code = $LASTEXITCODE
    }
    if ($code -ne 0 -or !(Test-Path -LiteralPath $log)) { throw "$Label failed (exit $code). See $log" }
    $lines = Get-Content -LiteralPath $log -Encoding utf8
    if ($lines -match '^(SCRIPT |SHADER )?ERROR:') { throw "Editor reported errors. See $log" }
    if ($Label -eq 'locale' -and !($lines -match '^LOCALE OK')) { throw "Incomplete locale check. See $log" }
    if ($Label -eq 'partner-cost' -or ($Label -eq 'player' -and '26-cost' -cin $Shots)) {
        if (!($lines -match '^GUARD OK / .* / LP 4000-0$') -or !($lines -match '^PLAYER OK / native partner guard /')) {
            throw "Incomplete partner payment or return to preparation. See $log"
        }
    }
    if ($Label.StartsWith('flow') -and !($lines -match '^GAME FLOW OK')) { throw "Incomplete run. See $log" }
    if ($Label -eq 'flow-release') {
        if (!($lines -match '^GAME FLOW OK / \(.* / revision ')) { throw "Incomplete release story. See $log" }
        Write-Output "OK $Label"
        return
    }
    if ($Label.StartsWith('flow') -and '35-lineup' -cin $Shots -and !(Select-String -LiteralPath $log -Pattern '^LINEUP OK')) {
        throw "Free duel lineup check incomplete. See $log"
    }
    if ($Label.StartsWith('flow') -and '01e-library-live' -cin $Shots) {
        $lines -match '^(LIBRARY LIVE|GAME FLOW OK)'
    }
    if ($Label.StartsWith('flow') -and '01e-pad' -cin $Shots) {
        if (!($lines -match '^PAD OK')) { throw "Missing controller check. See $log" }
        $lines -match '^PAD OK'
    }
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
        if ('01e-cdb-window' -cin $Shots) {
            if (!($lines -match '^WINDOW OK')) { throw "Missing crop editor check. See $log" }
            $lines -match '^WINDOW OK'
        }
        if (!($lines -match '^ART OK')) { throw "Missing independent image check. See $log" }
        $lines -match '^ART OK'
    }
    if ($Label.StartsWith('flow') -and '01e-cdb-order' -cin $Shots) {
        if (!($lines -match '^SOURCES OK')) { throw "Missing source priority check. See $log" }
        $lines -match '^SOURCES OK'
    }
    if ($Label.StartsWith('flow') -and ('03-expression' -cin $Shots -or '03-smile' -cin $Shots)) {
        if (!($lines -match '^EXPRESSION OK')) { throw "Missing dialogue expression check. See $log" }
        $lines -match '^EXPRESSION OK'
    }
    if ($Label.StartsWith('flow') -and ('03-cast' -cin $Shots -or '03-ryugu' -cin $Shots -or '03-hayate' -cin $Shots)) {
        if (!($lines -match '^CAST OK')) { throw "Missing dialogue cast check. See $log" }
        $lines -match '^CAST OK'
    }
    if ($Label.StartsWith('flow') -and '28-shop' -cin $Shots) {
        if (!($lines -match '^PACK OK')) { throw "Missing pack check. See $log" }
        $lines -match '^PACK OK'
    }
    if ($Label.StartsWith('flow') -and '28-boxes' -cin $Shots) {
        if (!($lines -match '^COLLECTION OK')) { throw "Missing personal collection check. See $log" }
        $lines -match '^COLLECTION OK'
    }
    if ($Label.StartsWith('flow') -and '30-staff' -cin $Shots) {
        if (!($lines -match '^GAME FLOW OK / shop staff ')) { throw "Missing shop staff check. See $log" }
    }
    if ($Label.StartsWith('flow') -and '30-auto' -cin $Shots) {
        if (!($lines -match '^GAME FLOW OK / shop automation ')) { throw "Missing shop automation check. See $log" }
    }
    if ($Label.StartsWith('flow') -and ('30-housing' -cin $Shots -or '30-accounts' -cin $Shots)) {
        if (!($lines -match '^GAME FLOW OK / housing ')) { throw "Missing housing check. See $log" }
    }
    if ($Label.StartsWith('flow') -and '30-goods' -cin $Shots) {
        if (!($lines -match '^GAME FLOW OK / shop goods ')) { throw "Missing shop goods check. See $log" }
    }
    if ($Label.StartsWith('flow') -and '30-business' -cin $Shots) {
        if (!($lines -match '^GAME FLOW OK / shop hours ')) { throw "Missing shop hours check. See $log" }
    }
    if ($Label.StartsWith('flow') -and '30-district' -cin $Shots) {
        if (!($lines -match '^GAME FLOW OK / district ')) { throw "Missing street visit check. See $log" }
    }
    if ($Label.StartsWith('flow') -and ($Shots -cmatch '^28-(singles|display|buy|haggle|sale|list|rack|full)$')) {
        if (!($lines -match '^SINGLES OK')) { throw "Missing single-card shop check. See $log" }
        $lines -match '^SINGLES OK'
    }
    if ($Label.StartsWith('flow') -and '28-batch' -cin $Shots) {
        if (!($lines -match '^PACK BATCH OK')) { throw "Missing batch check. See $log" }
        $lines -match '^PACK BATCH OK'
    }
    if ($Label.StartsWith('flow') -and '28-retail' -cin $Shots) {
        if (!($lines -match '^RETAIL OK')) { throw "Missing retail check. See $log" }
        $lines -match '^RETAIL OK'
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
    # Run focused .NET cases separately with dotnet test <project> --filter <case>.
    $buildTarget = if ($FullTests) { $solution } else { Join-Path $game 'EgoPro.Game.csproj' }
    $buildOptions = @()
    if ($NoRestore) { $buildOptions += '--no-restore' }
    dotnet build $buildTarget -m:1 -v:q @buildOptions
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($FullTests) {
        dotnet test $solution --no-build -m:1 -v:q
        if ($LASTEXITCODE) { throw 'Tests failed' }
    }
    $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'profiles'
    $libraryFixture = '01e-library' -cin $Shots -and '01e-clients' -cin $Shots
    if ($fixtureCatalog -or $libraryFixture -or '30-story' -cin $Shots) {
        $options = @()
        if ('01e-cdb-art' -cin $Shots) { $options += '--art' }
        if ('01e-cdb-order' -cin $Shots -or $libraryFixture -or '30-story' -cin $Shots) { $options += '--order' }
        if ($libraryFixture) { $options += '--library' }
        python -X utf8 (Join-Path $PSScriptRoot 'check_card_database.py') $scratch @options
        if ($LASTEXITCODE) { throw 'Local catalog fixture failed' }
    }
    Invoke-GameEditor 'import' @('--headless','--import')
    if ($FullTests -and $ExportWindows) {
        # The exercise deck only exists in the editor. Keep the two checks independent of export shots.
        $env:EGOPRO_SHOT_NAMES = $null
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'release-story'
        Invoke-GameEditor 'flow-release' @('--headless','--fixed-fps','30','--quit-after','2400','res://checks/prologue.tscn')
        $env:EGOPRO_TEST_ARENA = 'player'
        $env:EGOPRO_SHOT_NAMES = '26-cost,26-number,26-cost-low'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'release-partner'
        Invoke-GameEditor 'partner-cost' @('--headless','--max-fps','60','--quit-after','7800','res://checks/prologue.tscn')
        $env:EGOPRO_TEST_ARENA = $null
        $env:EGOPRO_SHOT_NAMES = $Shots -join ','
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'profiles'
    }
    $flowFrames = if ('01e-cdb-order' -cin $Shots) { '2700' } else { '2400' }
    if ('01e-library-live' -cin $Shots) { $flowFrames = '3000' }
    if ('30-full-house' -cin $Shots) { $flowFrames = '7200' }
    if ($Shots -like '44-*') { $flowFrames = '5400' }
    if ('43-finish' -cin $Shots -or '43-rematch' -cin $Shots) { $flowFrames = '16000' }
    if ('28-shop' -cin $Shots) { $flowFrames = [string]([int]$flowFrames + 520) }
    if ('01e-pad' -cin $Shots) { $flowFrames = [string]([int]$flowFrames + 120) }
    if ($Rendered) {
        $sizes = @('1440x810')
        if ($AllLayouts) { $sizes += '620x1070','1760x780' }
        foreach ($size in $sizes) {
            $env:EGOPRO_GAME_SLOTS = Join-Path $scratch "profiles-$size"
            if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run "shots-$size" }
            Invoke-GameEditor "flow-$size" @('--resolution',$size,'--fixed-fps','30','--disable-vsync','--quit-after',$flowFrames,'res://checks/prologue.tscn')
        }
    } elseif (!$PlayDuel -and !$WatchAi -and !$ExportWindows -and !$ExportAndroid) {
        $env:EGOPRO_GAME_SHOTS = $null
        Invoke-GameEditor 'locale' @('--headless','--quit-after','600','--script','res://checks/locale_check.gd')
        Invoke-GameEditor 'flow' @('--headless','--fixed-fps','30','--quit-after',$flowFrames,'res://checks/prologue.tscn')
    }
    $duelSize = if ('32-safe' -cin $Shots) { '2000x900' } else { '1440x810' }
    if ($PlayDuel) {
        $env:EGOPRO_TEST_ARENA = 'player'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'player'
        if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run 'matches' }
        $timing = @('--max-fps','60')
        $reaction = '25-reaction' -cin $Shots
        $clips = @('25-motion','25-reaction','25-dialog','37-motion' | Where-Object { $_ -cin $Shots })
        if ($clips.Count -gt 1) { throw 'Choose one of 25-motion, 25-reaction, 25-dialog or 37-motion per run' }
        $record = $clips.Count -eq 1
        if ($record) {
            # A native exercise can reach its first frame without ever saving a deck.
            New-Item -ItemType Directory -Force -Path $env:EGOPRO_GAME_SLOTS | Out-Null
            $encoder = (Get-Command ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
            $timing = @('--fixed-fps','30','--max-fps','40')
        }
        $frameLimit = if ('26-handoff' -cin $Shots -or '26-cost' -cin $Shots) { '7800' } elseif ('25-step' -cin $Shots) { '6600' } else { '4200' }
        if ('26-finale' -cin $Shots) { $frameLimit = '13000' }
        if ('29-personal' -cin $Shots) { $frameLimit = if ('27-challenge' -cin $Shots) { '8500' } else { '4700' } }
        if ('30-local' -cin $Shots) { $frameLimit = '7100' }
        if ('30-story' -cin $Shots) { $frameLimit = '2600' }
        Invoke-GameEditor 'player' (@('--resolution',$duelSize,'--disable-vsync') + $timing + @('--quit-after',$frameLimit,'res://checks/prologue.tscn'))
        $env:EGOPRO_TEST_ARENA = $null
        if (!(Select-String -LiteralPath (Join-Path $run 'player.log') -Pattern '^PLAYER OK')) { throw 'Player check incomplete' }
        foreach ($shot in '37-charge','37-alert','37-break','37-finish') {
            if ($shot -cin $Shots -and !(Test-Path -LiteralPath (Join-Path $run "matches/$shot.png") -PathType Leaf)) {
                throw "Missing battle screenshot $shot"
            }
        }
        if ('35-free' -cin $Shots) { Get-Content -Encoding utf8 -LiteralPath (Join-Path $run 'player.log') | Where-Object { $_ -match '^PLAYER OK' } }
        if ('30-story' -cin $Shots -and !(Select-String -LiteralPath (Join-Path $run 'player.log') -Pattern '^PLAYER OK / story catalog')) { throw 'Story catalog check incomplete' }
        if ('30-local' -cin $Shots -and !(Select-String -LiteralPath (Join-Path $run 'player.log') -Pattern '^PLAYER OK / local')) { throw 'Local trial check incomplete' }
        if ('29-personal' -cin $Shots -and !(Select-String -LiteralPath (Join-Path $run 'player.log') -Pattern '^PLAYER OK / personal')) { throw 'Personal deck check incomplete' }
        if ($record) {
            $inputClip = Join-Path $scratch 'player/live.mjpeg'
            if ($reaction -and !(Test-Path -LiteralPath $inputClip)) {
                Write-Output 'No targeted removal spell activated in this match. No reaction clip.'
            } else {
                $clip = Join-Path $run ("matches/" + $clips[0] + ".mp4")
                New-Item -ItemType Directory -Force -Path (Split-Path -Parent $clip) | Out-Null
                $soundtrack = @()
                if ($clips[0] -ceq '37-motion') {
                    python -X utf8 (Join-Path $PSScriptRoot 'mix_battle.py') $encoder $env:EGOPRO_GAME_SLOTS
                    if ($LASTEXITCODE) { throw 'Battle audio mix failed' }
                    $soundtrack = @('-i',(Join-Path $env:EGOPRO_GAME_SLOTS 'mix.wav'),'-c:a','aac','-b:a','160k')
                    Get-Content -Encoding utf8 -LiteralPath (Join-Path $run 'player.log') | Where-Object { $_ -match '^BATTLE AUDIO /' }
                }
                & $encoder -nostdin -loglevel error -f mjpeg -framerate 30 -i $inputClip @soundtrack -pix_fmt yuv420p -c:v libx264 -movflags +faststart -crf 17 $clip
                if ($LASTEXITCODE) { throw 'Duel clip encoding failed' }
            }
        }
    }
    if ($WatchAi -and !$ExportWindows) {
        $env:EGOPRO_TEST_ARENA = '1'
        $env:EGOPRO_GAME_SLOTS = Join-Path $scratch 'spectator'
        if ($Shots) { $env:EGOPRO_GAME_SHOTS = Join-Path $run 'matches' }
        Invoke-GameEditor 'arena' @('--resolution',$duelSize,'--disable-vsync','--max-fps','60','--quit-after','14000','res://checks/prologue.tscn')
        if (!(Select-String -LiteralPath (Join-Path $run 'arena.log') -Pattern '^AI WATCH OK')) { throw 'AI check incomplete' }
        if ('36-mixed' -cin $Shots) { Get-Content -Encoding utf8 -LiteralPath (Join-Path $run 'arena.log') | Where-Object { $_ -match '^MIXED WATCH' } }
    }
    if ($ExportAndroid) {
        $target = Join-Path $run 'android'
        New-Item -ItemType Directory -Path $target | Out-Null
        $apk = Join-Path $target 'EgoPro-Android-arm64.unsigned.apk'
        $options = @('--headless')
        if (!(Test-Path -LiteralPath (Join-Path $game 'android/build/build.gradle'))) {
            $options += '--install-android-build-template'
        }
        # Godot's Gradle template tests for the presence of doNotStrip. An installed NDK
        # can otherwise rewrite even an already stripped OCGCore during packaging.
        $previousStrip = $env:ORG_GRADLE_PROJECT_doNotStrip
        try {
            $env:ORG_GRADLE_PROJECT_doNotStrip = 'true'
            Invoke-GameEditor 'export-android' ($options + @('--export-release', 'EgoPro Android', $apk))
        } finally {
            $env:ORG_GRADLE_PROJECT_doNotStrip = $previousStrip
        }
        python -X utf8 (Join-Path $PSScriptRoot 'check_release.py') --android $apk
        if ($LASTEXITCODE) { throw 'Android package check failed' }
        Write-Output "Unsigned Android package $apk"
    }
    if ($ExportWindows) {
        $target = Join-Path $run 'windows'
        New-Item -ItemType Directory -Path $target | Out-Null
        Invoke-GameEditor 'export' @('--headless','--export-release','EgoPro Windows',(Join-Path $target 'EgoPro.Game.exe'))
        foreach ($notice in 'LICENSE','COPYING','THIRD_PARTY_NOTICES.md','notices') {
            Copy-Item -LiteralPath (Join-Path $root $notice) -Destination $target -Recurse
        }
        python -X utf8 (Join-Path $PSScriptRoot 'check_release.py') --windows $target
        if ($LASTEXITCODE) { throw 'Windows package check failed' }
        & (Join-Path $PSScriptRoot 'check_player.ps1') -Player $target -WatchAi:$WatchAi -PlayDuel:$PlayDuel -CheckTagEnd:$FullTests -Shots $Shots -KeepLogs:$KeepLogs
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
