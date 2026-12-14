[CmdletBinding()]
param(
    [string]$Player = (Join-Path $PSScriptRoot '..\dist\EgoPro_Player_win64'),
    [switch]$Rendered,
    [switch]$AiSpectator,
    [switch]$EmbeddedArt
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = (Resolve-Path -LiteralPath $Player).Path
$scratch = Join-Path $root ('.external\player-checks\' + [guid]::NewGuid().ToString('N'))
$box = Join-Path $scratch 'Player'
$log = Join-Path $scratch 'game.log'
$probeName = if ($AiSpectator) { 'ai_spectator_playthrough.gd' } else { 'circuit_playthrough.gd' }
$probe = (Join-Path $PSScriptRoot $probeName).Replace('\','/')
Write-Output "Test workspace $scratch"

# Copy only release components. Save slots, external databases and loose Mods stay outside.
$files = @('EgoPro.exe', 'EgoPro.pck', 'egopro.project.json', 'data_EgoPro_windows_x86_64',
           'data', 'scripts', 'localization', 'content', 'ocgcore.dll', 'ocgcore_edo.dll', 'ocgcore_kcg.dll')
New-Item -ItemType Directory -Path $box | Out-Null
foreach ($file in $files) {
    if ($EmbeddedArt -and $file -eq 'data') {
        # Verify PCK first-run extraction without copying the loose card images.
        $exclude = if ($AiSpectator) { @('*.png', '*.lua') } else { @('*.png') }
        Copy-Item -Recurse -LiteralPath (Join-Path $source $file) -Destination $box -Exclude $exclude
        if ($AiSpectator -and (Get-ChildItem -LiteralPath (Join-Path $box 'data/cards/scripts') -Recurse -File -Filter '*.lua')) {
            throw 'Test copy unexpectedly includes loose scripts'
        }
        if (Get-ChildItem -LiteralPath (Join-Path $box 'data/cards/art') -File -Filter '*.png') {
            throw 'Test copy unexpectedly includes loose artwork'
        }
    } else {
        Copy-Item -Recurse -LiteralPath (Join-Path $source $file) -Destination $box
    }
}
New-Item -ItemType File -Path (Join-Path $box '.ui-test') | Out-Null
$settings = @"
[autoload]
Playtest="*$probe"
[application]
run/disable_stdout=false
run/disable_stderr=false
"@
[IO.File]::WriteAllText((Join-Path $box 'override.cfg'), $settings, [Text.UTF8Encoding]::new($false))

$info = [Diagnostics.ProcessStartInfo]::new()
$info.WorkingDirectory = $box
$info.FileName = Join-Path $box 'EgoPro.exe'
$info.UseShellExecute = $false
$info.CreateNoWindow = $true
$frames = if ($AiSpectator) { 22500 } else { 4400 }
$timeout = if ($AiSpectator) { 385000 } else { 180000 }
$success = if ($AiSpectator) { '^All AI watch OK' } else { '^Circuit duel UI smoke OK' }
$info.Arguments = "--log-file ""$log"" --audio-driver Dummy --quit-after $frames"
if ($Rendered) { $info.Arguments += ' --resolution 1440x810 --max-fps 60' }
else { $info.Arguments += ' --headless' }
foreach ($key in @('APPDATA','LOCALAPPDATA','TMP','TEMP')) { $info.EnvironmentVariables[$key] = $scratch }
$info.EnvironmentVariables['EGOPRO_PORTABLE_TEST'] = $box
$info.EnvironmentVariables.Remove('EGOPRO_PROJECT_DIR')
$info.EnvironmentVariables.Remove('EGOPRO_EXTERNAL_DATA')

$game = [Diagnostics.Process]::Start($info)
try {
    if (!$game.WaitForExit($timeout)) {
        $game.Kill()
        throw "Windows player timed out. Check $log"
    }
    $lines = Get-Content -LiteralPath $log -Encoding UTF8
    $lines | Write-Output
    if ($game.ExitCode -ne 0 -or ($lines -match '^(SCRIPT )?ERROR:') -or !($lines -match $success)) {
        throw "Windows player check failed. Check $log"
    }
    if ($EmbeddedArt) {
        $artDir = Join-Path $box 'data/cards/art'
        $originals = @(Get-ChildItem -LiteralPath (Join-Path $source 'data/cards/art') -File -Filter '*.png')
        if (!$originals.Count) { throw 'No loose reference artwork in the input build' }
        foreach ($card in $originals) {
            $restored = Get-FileHash -LiteralPath (Join-Path $artDir $card.Name) -Algorithm SHA256
            if ($restored.Hash -ne (Get-FileHash -LiteralPath $card.FullName -Algorithm SHA256).Hash) {
                throw "Embedded artwork differs from the original $($card.Name)"
            }
        }
        Write-Output "Verified $($originals.Count) embedded card images (SHA256)"
        if ($AiSpectator) {
            $scripts = @(Get-ChildItem -LiteralPath (Join-Path $source 'data/cards/scripts') -Recurse -File -Filter '*.lua')
            if (!$scripts.Count) { throw 'No loose reference scripts in the input build' }
            foreach ($script in $scripts) {
                $relative = $script.FullName.Substring($source.Length + 1)
                $restored = Get-FileHash -LiteralPath (Join-Path $box $relative) -Algorithm SHA256
                if ($restored.Hash -ne (Get-FileHash -LiteralPath $script.FullName -Algorithm SHA256).Hash) {
                    throw "Embedded Lua differs from the original $relative"
                }
            }
            Write-Output "Verified $($scripts.Count) embedded scripts (SHA256)"
        }
    }
    if ($Rendered) {
        # An opening turn can finish without a battle, so that capture is optional.
        $captures = if ($AiSpectator) { 'single_1v1-result', 'tag_2v2-result' }
                    else { '24-export-ready', '25-export-duel', '26-export-score', '27-export-report' }
        foreach ($shot in $captures) {
            if (!(Test-Path -LiteralPath (Join-Path $scratch "$shot.png") -PathType Leaf)) {
                throw "Missing capture $shot in $scratch"
            }
        }
    }
} finally {
    $game.Dispose()
}
