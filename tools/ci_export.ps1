# Windows hosted runner only. Local exports use verify.ps1 directly.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$IsWindows) {
    throw 'Requires a disposable GitHub-hosted Windows runner.'
}
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

$windows = $env:DESKTOP -eq 'true'
$android = $env:ANDROID -eq 'true'
if (!$windows -and !$android) { throw 'Select Windows or Android.' }
$version = (Select-String '^config/version="([^"]+)"$' -Path apps/game/project.godot).Matches.Groups[1].Value
$presets = Get-Content apps/game/export_presets.cfg
if (!$version -or ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne "v$version") -or
    ('version/name="' + $version + '"') -cnotin $presets) {
    throw 'Check tag, project version and Android versionName before exporting.'
}

# Keep upstream repositories unmodified while matching flat or legacy-subdir YGOProSharp checkouts.
$eraRoot = (Resolve-Path -LiteralPath '../EraScript').Path
$ygoRoot = (Resolve-Path -LiteralPath '../YGOProSharp').Path
$env:EraScriptRepoRoot = $eraRoot
$duelProject = Get-Content -LiteralPath 'modules/duel/EgoPro.Duel.csproj' -Raw
$legacyCore = Join-Path $ygoRoot 'legacy/YGOProSharp.Core/YGOProSharp.Core.csproj'
$flatCore = Join-Path $ygoRoot 'YGOProSharp.Core/YGOProSharp.Core.csproj'
if ($duelProject.Contains('YGOProSharp/legacy/') -and !(Test-Path -LiteralPath $legacyCore)) {
    if (!(Test-Path -LiteralPath $flatCore)) { throw 'Missing YGOProSharp checkout.' }
    $entries = @(Get-ChildItem -LiteralPath $ygoRoot -Force | Where-Object { $_.Name -notin @('.git', 'legacy') })
    $legacyDir = New-Item -ItemType Directory -Force -Path (Join-Path $ygoRoot 'legacy')
    foreach ($entry in $entries) {
        Move-Item -LiteralPath $entry.FullName -Destination $legacyDir.FullName
    }
}

$cacheRoot = if ($env:EGOPRO_GODOT_CACHE) { $env:EGOPRO_GODOT_CACHE } else { Join-Path $env:RUNNER_TEMP 'godot-archives' }
New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null

function Get-GodotArchive([string]$File, [string]$Digest) {
    $archive = Join-Path $cacheRoot $File
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $Digest) {
        if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive -Force }
        $url = "https://github.com/godotengine/godot/releases/download/4.7.2-stable/$File"
        curl.exe --fail --show-error --silent --location --retry 3 --output $archive $url
        if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $Digest) {
            throw "Unverified download: $File"
        }
    }
    return $archive
}

$editor = Get-GodotArchive 'Godot_v4.7.2-stable_mono_win64.zip' 'a2a48473a7414c5f19fab690518caebb738c09ef9601f6bd2388676a7f53b3c0'
$editorHome = Join-Path $env:RUNNER_TEMP godot
if (Test-Path -LiteralPath $editorHome) { Remove-Item -LiteralPath $editorHome -Recurse -Force }
Expand-Archive -LiteralPath $editor -DestinationPath $editorHome
$godot = (Get-ChildItem $editorHome -Recurse -Filter '*_mono_win64_console.exe' -File | Select-Object -First 1).FullName
if (!$godot) { throw 'Missing Godot .NET editor' }
$bundle = Get-GodotArchive 'Godot_v4.7.2-stable_mono_export_templates.tpz' '92f8681e349ef1f90891b792da95e3b2b0bd1ed610b78018c58feb2d87e15a9d'
$homeDir = Join-Path $env:APPDATA Godot
$templateDir = New-Item -ItemType Directory -Force -Path "$homeDir/export_templates/4.7.2.stable.mono"
$files = @('version.txt')
if ($windows) { $files += 'windows_release_x86_64.exe','windows_release_x86_64_console.exe' }
if ($android) { $files += 'android_release.apk','android_debug.apk','android_source.zip' }
$zip = [IO.Compression.ZipFile]::OpenRead($bundle)
try {
    foreach ($file in $files) {
        $entry = $zip.GetEntry("templates/$file")
        if (!$entry) { throw "Missing template: $file" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $templateDir.FullName $file), $true)
    }
} finally {
    $zip.Dispose()
}

# Select the same SDK for MSBuild, Godot and both sibling repositories.
'{"sdk":{"version":"10.0.203","rollForward":"disable"}}' | Set-Content ../global.json -Encoding ascii
if ($android) {
    dotnet workload install android --skip-manifest-update
    if ($LASTEXITCODE) { throw 'Missing .NET Android workload' }
    if (!$env:ANDROID_HOME -and $env:ANDROID_SDK_ROOT) { $env:ANDROID_HOME = $env:ANDROID_SDK_ROOT }
    if (!$env:ANDROID_HOME) { throw 'Missing ANDROID_HOME' }
    $sdk = $env:ANDROID_HOME.Replace('\','/')
    $jdk = $env:JAVA_HOME.Replace('\','/')
    $sdkMgr = Join-Path $env:ANDROID_HOME 'cmdline-tools/latest/bin/sdkmanager.bat'
    if (!(Test-Path -LiteralPath $sdkMgr)) {
        $sdkMgr = (Get-ChildItem -Path (Join-Path $env:ANDROID_HOME 'cmdline-tools') -Filter 'sdkmanager.bat' -Recurse -File -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1).FullName
    }
    if (!$sdkMgr) { throw 'Missing Android sdkmanager.bat' }
    1..20 | ForEach-Object { 'y' } | & $sdkMgr --licenses | Out-Null
    1..20 | ForEach-Object { 'y' } | & $sdkMgr 'platforms;android-36' 'build-tools;36.1.0' 'platform-tools'
    if ($LASTEXITCODE) { throw 'Android SDK setup failed' }
    @"
[gd_resource type="EditorSettings" format=3]

[resource]
export/android/android_sdk_path = "$sdk"
export/android/java_sdk_path = "$jdk"
"@ | Set-Content "$homeDir/editor_settings-4.7.tres" -Encoding utf8NoBOM
}

$allowedCheckLogs = '^(import|export(-android)?|locale|flow(-release|-\d+x\d+)?|partner-cost|play|story|duel|settlement|player|arena)\.log$'

function Publish-FailureCheckLogs {
    if (!(Test-Path -LiteralPath 'build')) { return }
    $buildRoot = (Resolve-Path -LiteralPath 'build').Path
    $logOut = Join-Path $buildRoot 'ci-logs'
    if (Test-Path -LiteralPath $logOut) { Remove-Item -LiteralPath $logOut -Recurse -Force }
    $dirs = @(Get-ChildItem -LiteralPath $buildRoot -Directory |
        Where-Object { $_.Name -cmatch '^(run|check)-[0-9a-f]{32}$' -and !($_.Attributes -band [IO.FileAttributes]::ReparsePoint) } |
        Sort-Object LastWriteTime)
    $collected = 0
    foreach ($dir in $dirs) {
        # Collect top-level plain check logs only; never traverse scratch/, windows/, android/ or user profiles.
        $logs = @(Get-ChildItem -LiteralPath $dir.FullName -File -Filter '*.log' |
            Where-Object { $_.Name -cmatch $allowedCheckLogs -and !($_.Attributes -band [IO.FileAttributes]::ReparsePoint) } |
            Sort-Object LastWriteTime)
        foreach ($file in $logs) {
            if (!$collected) { New-Item -ItemType Directory -Force -Path $logOut | Out-Null }
            $collected++
            Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $logOut "$($dir.Name)-$($file.Name)")
            $lines = @(Get-Content -LiteralPath $file.FullName -Encoding utf8 -ErrorAction SilentlyContinue)
            Write-Host "::group::Check log $($dir.Name)/$($file.Name) ($($lines.Count) lines)"
            if ($lines.Count -le 200) {
                foreach ($line in $lines) { Write-Host $line }
            } else {
                $highlights = @($lines | Where-Object { $_ -match '(ERROR:|WARNING:|FAILED|OK\b|Exception)' } | Select-Object -First 60)
                if ($highlights.Count) {
                    Write-Host '--- Diagnostic matches ---'
                    foreach ($line in $highlights) { Write-Host $line }
                }
                Write-Host '--- Tail (last 140 lines) ---'
                foreach ($line in ($lines | Select-Object -Last 140)) { Write-Host $line }
            }
            Write-Host '::endgroup::'
        }
    }
}

if (Test-Path -LiteralPath 'build/ci-logs') { Remove-Item -LiteralPath 'build/ci-logs' -Recurse -Force }
try {
    & "$PSScriptRoot/verify.ps1" -Godot $godot -FullTests:$windows -ExportWindows:$windows -WatchAi:$windows -ExportAndroid:$android
} catch {
    Publish-FailureCheckLogs
    throw
}

$run = @(Get-ChildItem -LiteralPath build -Directory -Filter 'run-*')
if ($run.Count -ne 1) { throw 'Expected a single, fresh verification output.' }
$out = New-Item -ItemType Directory -Force -Path dist/ci
if ($windows) {
    $player = Join-Path $run[0].FullName windows
    $stage = Join-Path $run[0].FullName EgoPro
    Rename-Item -LiteralPath $player -NewName EgoPro
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, (Join-Path $out.FullName 'EgoPro-Windows-x64.zip'),
        [IO.Compression.CompressionLevel]::Optimal, $true)
}
if ($android) {
    Copy-Item -LiteralPath (Join-Path $run[0].FullName 'android/EgoPro-Android-arm64.unsigned.apk') -Destination $out.FullName
}
