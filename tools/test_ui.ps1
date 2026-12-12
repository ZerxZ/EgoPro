param([string]$Godot = "godot", [switch]$Rendered)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$oldProject = $env:EGOPRO_PROJECT_DIR
$workspace = Join-Path ([IO.Path]::GetTempPath()) ("egopro-ui-" + [Guid]::NewGuid().ToString("N"))
try {
    New-Item -ItemType Directory -Path $workspace | Out-Null
    foreach ($item in @("egopro.project.json", "data", "scripts")) {
        Copy-Item -LiteralPath (Join-Path $root $item) -Recurse -Destination $workspace
    }
    New-Item -ItemType File -Path (Join-Path $workspace ".ui-test") | Out-Null
    # Synthetic loose Mod art and an extra public venue. Keep all test content in the disposable workspace.
    $mod = Join-Path $workspace 'mods/ui_fixture'
    New-Item -ItemType Directory -Path (Join-Path $mod 'data') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $mod 'mod.json') -Value '{"id":"ui_fixture","name":"UI","enabled":true}' -Encoding Ascii
    foreach ($id in @('aria', 'guest_fixture')) {
        $folder = Join-Path $mod "portraits/$id"
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        foreach ($tag in @('body', 'casual')) {
            Copy-Item -LiteralPath (Join-Path $root 'assets/backgrounds/residence_loft.png') -Destination (Join-Path $folder "$tag.png")
        }
    }
    Set-Content -LiteralPath (Join-Path $mod 'data/ui_fixture.erc') -Encoding Ascii -Value @'
ui_entry("venue_fixture")
    set_kind("public_venue")
    set_label("Test studio")
    set_action("plaza")
    set_art("dist_workshop")
'@
    $env:EGOPRO_PROJECT_DIR = $workspace
    $displayArgs = @("--headless")
    if ($Rendered) { $displayArgs = @("--max-fps", "60") }
    foreach ($test in @("ui_smoke", "world_ui_smoke")) {
        $messages = & $Godot @displayArgs --path $root --audio-driver Dummy --resolution 1280x720 --quit-after 600 -s "res://tools/$test.gd" 2>&1
        $messages | Write-Output
        if ($LASTEXITCODE -ne 0 -or !($messages -match "UI smoke OK")) { throw "$test failed" }
    }
}
finally {
    $env:EGOPRO_PROJECT_DIR = $oldProject
    if ((Test-Path -LiteralPath (Join-Path $workspace ".ui-test")) -and
        (Split-Path -Parent (Resolve-Path -LiteralPath $workspace).Path) -eq ([IO.Path]::GetTempPath().TrimEnd([IO.Path]::DirectorySeparatorChar)) -and
        (Split-Path -Leaf $workspace) -match '^egopro-ui-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $workspace -Recurse -Force
    }
}
