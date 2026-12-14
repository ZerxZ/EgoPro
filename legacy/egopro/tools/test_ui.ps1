param(
    [string]$Godot = "godot",
    [switch]$Rendered,
    [ValidateSet("native", "edo", "kcg")]
    [string]$DuelCore = "native",
    [ValidateSet("ui_smoke", "starter_art_smoke", "pack_receipt_smoke", "circuit_smoke", "circuit_duel_smoke", "world_ui_smoke", "commission_smoke", "partner_activity_smoke", "opening_smoke", "story_start_smoke", "dialogue_choices_smoke", "rival_invitation_smoke", "story_missions_smoke", "lobby_profile_smoke", "world_duel_smoke", "duel_interaction_smoke", "duel_hand_smoke", "duel_board_2d_smoke", "duel_modal_smoke", "duel_live_smoke", "duel_match_smoke", "deck_interaction_smoke", "deck_banlist_smoke", "deck_scroll_smoke", "deck_layout_smoke", "screen_smoke", "duel_hub_smoke", "card_skin_smoke")]
    [string[]]$Cases = @("ui_smoke", "circuit_smoke", "circuit_duel_smoke", "pack_receipt_smoke", "screen_smoke", "duel_hub_smoke", "card_skin_smoke", "world_ui_smoke", "commission_smoke", "partner_activity_smoke", "world_duel_smoke", "duel_interaction_smoke", "duel_hand_smoke", "duel_board_2d_smoke", "duel_modal_smoke", "duel_live_smoke", "duel_match_smoke", "deck_interaction_smoke", "deck_banlist_smoke", "deck_scroll_smoke", "deck_layout_smoke", "opening_smoke", "story_start_smoke", "dialogue_choices_smoke", "rival_invitation_smoke", "story_missions_smoke", "lobby_profile_smoke", "starter_art_smoke")
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$oldProject = $env:EGOPRO_PROJECT_DIR
# Isolate saves, mod fixtures, settings, and banlists for each case.
function Invoke-EgoProUiCase([string]$test) {
    $workspace = Join-Path ([IO.Path]::GetTempPath()) ("egopro-ui-" + [Guid]::NewGuid().ToString("N"))
    try {
        New-Item -ItemType Directory -Path $workspace | Out-Null
        foreach ($item in @("egopro.project.json", "data", "scripts", "localization")) {
            Copy-Item -LiteralPath (Join-Path $root $item) -Recurse -Destination $workspace
        }
        New-Item -ItemType File -Path (Join-Path $workspace ".ui-test") | Out-Null
        # Synthetic loose Mod art and an extra public venue. Keep all test content in the disposable workspace.
        $mod = Join-Path $workspace 'mods/ui_fixture'
        New-Item -ItemType Directory -Path (Join-Path $mod 'data') -Force | Out-Null
        New-Item -ItemType Directory -Path (Join-Path $mod 'localization/en-US') -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $mod 'localization/en-US/test.json') -Value '{"test.greeting":"Hello {user}"}' -Encoding Ascii
        Set-Content -LiteralPath (Join-Path $mod 'mod.ers') -Value @('mod("ui_fixture")', 'set_name("UI")', 'set_enabled(true)') -Encoding Ascii
        foreach ($id in @('aria', 'guest_fixture')) {
            $folder = Join-Path $mod "portraits/$id"
            New-Item -ItemType Directory -Path $folder -Force | Out-Null
            foreach ($tag in @('body', 'casual')) {
                Copy-Item -LiteralPath (Join-Path $root 'assets/backgrounds/residence_loft.png') -Destination (Join-Path $folder "$tag.png")
            }
        }
        Set-Content -LiteralPath (Join-Path $mod 'data/ui_fixture.erc') -Encoding Ascii -Value @'
duel_defaults("default")
    set_practice_lp(9301)
ui_text("test.greeting")
    set_text("Default {user}")
ui_entry("venue_fixture")
    set_kind("public_venue")
    set_label("Test studio")
    set_action("plaza")
    set_art("dist_workshop")
'@
        $env:EGOPRO_PROJECT_DIR = $workspace
        $displayArgs = @("--headless")
        if ($Rendered) { $displayArgs = @("--max-fps", "60") }
        $timing = @()
        if (!$Rendered -and $test -eq "duel_live_smoke") { $timing = @("--max-fps", "40") }
        $fixtures = @{ partner_activity_smoke = "era_training"; opening_smoke = "harbor_opening" }
        if ($fixtures.ContainsKey($test)) {
            $name = $fixtures[$test]
            $folder = Join-Path $workspace "mods/$name"
            Copy-Item -LiteralPath (Join-Path $root "mods/$name") -Destination $folder -Recurse
            $manifest = Join-Path $folder 'mod.ers'
            $metadata = (Get-Content -LiteralPath $manifest -Encoding UTF8 -Raw).Replace('set_enabled(false)', 'set_enabled(true)')
            Set-Content -LiteralPath $manifest -Value $metadata -Encoding UTF8
        }
        $fixtureList = Join-Path $workspace 'data/lflist.conf'
        if ($test -eq "deck_banlist_smoke") {
            Set-Content -LiteralPath $fixtureList -Encoding Ascii -Value @('!FixtureA', '90078999 0', '90078001 1', '90078002 2', '!FixtureB', '90078003 1')
        }
        if ($test -eq "deck_layout_smoke") {
            Set-Content -LiteralPath $fixtureList -Encoding Ascii -Value @(
                '!Duel Lab 2026', '90000101 0', '90000102 0', '90000201 0', '90000107 0',
                '90000110 1', '90000103 1', '90000104 1', '90000105 1', '90000106 1',
                '90000202 1', '90000209 1', '90000212 2', '90000213 2', '90000108 2', '90000109 2')
        }
        $ErrorActionPreference = 'Continue'
        $frames = if ($test -in @("duel_match_smoke", "world_duel_smoke", "circuit_duel_smoke")) { 4000 } else { 1600 }
        $testArgs = @()
        if ($test -in @("duel_live_smoke", "duel_match_smoke")) {
            $testArgs = @("--", $DuelCore)
        }
        $messages = & $Godot @displayArgs @timing --path $root --audio-driver Dummy --resolution 1280x720 --quit-after $frames -s "res://tools/$test.gd" @testArgs 2>&1
        $exitCode = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        $log = $messages | ForEach-Object { "$_" }
        $log | Write-Output
        if ($exitCode -ne 0 -or ($log -match '^(SCRIPT )?ERROR:') -or !($log -match "UI smoke OK")) { throw "$test failed" }
    }
    finally {
        $env:EGOPRO_PROJECT_DIR = $oldProject
        if ((Test-Path -LiteralPath (Join-Path $workspace ".ui-test")) -and
            (Split-Path -Parent (Resolve-Path -LiteralPath $workspace).Path) -eq ([IO.Path]::GetTempPath().TrimEnd([IO.Path]::DirectorySeparatorChar)) -and
            (Split-Path -Leaf $workspace) -match '^egopro-ui-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $workspace -Recurse -Force
        }
    }
}

foreach ($test in $Cases) {
    Invoke-EgoProUiCase $test
}
