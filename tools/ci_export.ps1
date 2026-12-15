# Windows hosted runner only. Local exports use verify.ps1 directly.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or !$IsWindows) {
    throw 'Requires a disposable GitHub-hosted Windows runner.'
}
$windows = $env:DESKTOP -eq 'true'
$android = $env:ANDROID -eq 'true'
if (!$windows -and !$android) { throw 'Select Windows or Android.' }
$version = (Select-String '^config/version="([^"]+)"$' -Path apps/game/project.godot).Matches.Groups[1].Value
$presets = Get-Content apps/game/export_presets.cfg
if (!$version -or ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne "v$version") -or
    ('version/name="' + $version + '"') -cnotin $presets) {
    throw 'Check tag, project version and Android versionName before exporting.'
}

function Get-GodotArchive([string]$File, [string]$Digest) {
    $archive = Join-Path $env:RUNNER_TEMP $File
    $url = "https://github.com/godotengine/godot/releases/download/4.7.2-stable/$File"
    curl.exe --fail --show-error --silent --location --retry 3 --output $archive $url
    if ($LASTEXITCODE -or (Get-FileHash $archive).Hash -ne $Digest) { throw "Unverified download: $File" }
    return $archive
}

$editor = Get-GodotArchive 'Godot_v4.7.2-stable_mono_win64.zip' 'a2a48473a7414c5f19fab690518caebb738c09ef9601f6bd2388676a7f53b3c0'
$editorHome = Join-Path $env:RUNNER_TEMP godot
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
    $sdk = $env:ANDROID_HOME.Replace('\','/')
    $jdk = $env:JAVA_HOME.Replace('\','/')
    & "$sdk/cmdline-tools/latest/bin/sdkmanager.bat" 'platforms;android-36' 'build-tools;36.1.0' 'platform-tools'
    if ($LASTEXITCODE) { throw 'Android SDK setup failed' }
    @"
[gd_resource type="EditorSettings" format=3]

[resource]
export/android/android_sdk_path = "$sdk"
export/android/java_sdk_path = "$jdk"
"@ | Set-Content "$homeDir/editor_settings-4.7.tres" -Encoding utf8NoBOM
}

& "$PSScriptRoot/verify.ps1" -Godot $godot -ExportWindows:$windows -WatchAi:$windows -ExportAndroid:$android
$run = @(Get-ChildItem -LiteralPath build -Directory -Filter 'run-*')
if ($run.Count -ne 1) { throw 'Expected a single, fresh verification output.' }
$out = New-Item -ItemType Directory -Path dist/ci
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
