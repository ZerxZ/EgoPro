<#
.SYNOPSIS
    EgoPro Android (arm64-v8a) 一键环境体检、原生 libocgcore.so 编译、固定签名与 APK 打包脚本。
.DESCRIPTION
    1. 校验本机 Android 工具链：.NET android workload、JDK 17+、Android SDK/NDK、xmake、Godot 4.7.2 Android 导出模板；
    2. 调用上游 YGOProSharp.Native 的 xmake pack-android 编译 android-arm64/libocgcore.so；
    3. 自动解压安装 Godot 4.7.2 android_source.zip 到 android/build/（已加入 .gitignore，不污染仓库）；
    4. 编译 net10.0-android 桥接程序集并导出不含任何第三方版权素材的纯净 APK；
    5. 支持固定 Release Keystore 签名（确保每次更新签名唯一一致、可覆盖安装），并自动执行 apksigner 与合规校验。
.EXAMPLE
    .\tools\build_android.ps1 -CheckOnly
    .\tools\build_android.ps1
    .\tools\build_android.ps1 -KeystorePath ".\egopro-release.jks" -KeyAlias "egopro" -KeystorePassword "..."
#>
[CmdletBinding()]
param(
    [string]$GodotExe = "C:\RiderProject\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [string]$Abis = "arm64-v8a",
    [string]$NdkPath = "",
    [string]$OutputApk = "C:\RiderProject\EgoPro\dist\EgoPro_android_arm64.apk",
    [string]$KeystorePath = "",
    [string]$KeyAlias = "egopro",
    [string]$KeystorePassword = "",
    [string]$KeyPassword = "",
    [switch]$RebuildNative,
    [switch]$DebugBuild,
    [switch]$CheckOnly
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$NativeRepo = Join-Path (Split-Path -Parent $RepoRoot) "YGOProSharp\YGOProSharp.Native"

Write-Host "=== [1/5] 检查 Android 构建环境 ===" -ForegroundColor Cyan
$missing = @()

# 1. .NET android workload
$wl = dotnet workload list 2>&1 | Out-String
if ($wl -notmatch '(?m)^\s*android\s+') {
    $missing += "缺少 .NET Android Workload -> 请以管理员运行: dotnet workload install android"
} else {
    Write-Host "  [OK] .NET android workload 已安装" -ForegroundColor Green
}

# 2. JDK 17+（自动优先探测 Android Studio 内置 JBR 17，并导出 JAVA_HOME）
$jbrCandidates = @(
    $env:JAVA_HOME,
    "C:\Program Files\Android\Android Studio\jbr",
    "C:\Program Files\Microsoft\jdk-17.0.12.7-hotspot",
    "C:\Program Files\Eclipse Adoptium\jdk-17"
) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }

$resolvedJavaHome = ""
foreach ($cand in $jbrCandidates) {
    $jExe = Join-Path $cand "bin\java.exe"
    if (Test-Path $jExe) {
        $prevEap = $ErrorActionPreference; $ErrorActionPreference = "Continue"
        $vOut = (cmd /c "`"$jExe`" -version 2>&1" | Out-String)
        $ErrorActionPreference = $prevEap
        if ($vOut -match 'version "(1[7-9]|2[0-9])\.') {
            $resolvedJavaHome = $cand
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($resolvedJavaHome) -and (Get-Command java -ErrorAction SilentlyContinue)) {
    $prevEap = $ErrorActionPreference; $ErrorActionPreference = "Continue"
    $javaVerOut = (cmd /c "java -version 2>&1" | Out-String)
    $ErrorActionPreference = $prevEap
    if ($javaVerOut -match 'version "(1[7-9]|2[0-9])\.') {
        $resolvedJavaHome = Split-Path -Parent (Split-Path -Parent (Get-Command java).Source)
    }
}
if (-not [string]::IsNullOrWhiteSpace($resolvedJavaHome)) {
    $env:JAVA_HOME = $resolvedJavaHome
    $env:PATH = "$resolvedJavaHome\bin;$env:PATH"
    Write-Host "  [OK] JDK 17+ 已就绪: $resolvedJavaHome" -ForegroundColor Green
} else {
    $missing += "需要 JDK 17 (Godot 4.7 Gradle 要求 JDK 17) -> 可执行: winget install Microsoft.OpenJDK.17"
}

# 3. Android SDK & NDK
$sdkDir = $env:ANDROID_HOME
if ([string]::IsNullOrWhiteSpace($sdkDir)) { $sdkDir = $env:ANDROID_SDK_ROOT }
if ([string]::IsNullOrWhiteSpace($sdkDir) -and (Test-Path "$env:LOCALAPPDATA\Android\Sdk")) {
    $sdkDir = "$env:LOCALAPPDATA\Android\Sdk"
}
if ([string]::IsNullOrWhiteSpace($sdkDir) -or -not (Test-Path $sdkDir)) {
    $missing += "未检测到 Android SDK (ANDROID_HOME / %LOCALAPPDATA%\Android\Sdk)"
} else {
    $env:ANDROID_HOME = $sdkDir
    $env:ANDROID_SDK_ROOT = $sdkDir
    Write-Host "  [OK] Android SDK: $sdkDir" -ForegroundColor Green
}

$resolvedNdk = $NdkPath
if ([string]::IsNullOrWhiteSpace($resolvedNdk)) { $resolvedNdk = $env:ANDROID_NDK_HOME }
if ([string]::IsNullOrWhiteSpace($resolvedNdk)) { $resolvedNdk = $env:ANDROID_NDK_ROOT }
if ([string]::IsNullOrWhiteSpace($resolvedNdk) -and -not [string]::IsNullOrWhiteSpace($sdkDir) -and (Test-Path "$sdkDir\ndk")) {
    $latestNdk = Get-ChildItem "$sdkDir\ndk" -Directory | Sort-Object Name | Select-Object -Last 1
    if ($null -ne $latestNdk) { $resolvedNdk = $latestNdk.FullName }
}
if ([string]::IsNullOrWhiteSpace($resolvedNdk) -or -not (Test-Path $resolvedNdk)) {
    $missing += "缺少 Android NDK (建议 r27)"
} else {
    Write-Host "  [OK] Android NDK: $resolvedNdk" -ForegroundColor Green
}

# 4. xmake
if (-not (Get-Command xmake -ErrorAction SilentlyContinue)) {
    $missing += "缺少 xmake (用于编译 libocgcore.so) -> winget install xmake-io.xmake"
} else {
    Write-Host "  [OK] xmake 已安装" -ForegroundColor Green
}

# 5. Godot 4.7.2 Mono Android Export Templates
$tplDir = Join-Path $env:APPDATA "Godot\export_templates\4.7.2.stable.mono"
$androidSourceZip = Join-Path $tplDir "android_source.zip"
if (-not (Test-Path $androidSourceZip) -and -not (Test-Path (Join-Path $tplDir "android_release.apk"))) {
    $missing += "缺少 Godot 4.7.2 Mono Android 导出模板 ($tplDir)"
} else {
    Write-Host "  [OK] Godot 4.7.2 Android 导出模板已安装" -ForegroundColor Green
}

if ($missing.Count -gt 0) {
    Write-Host ""
    Write-Warning "检测到以下 Android 工具链缺失项："
    foreach ($m in $missing) {
        Write-Host "  • $m" -ForegroundColor Yellow
    }
    if ($CheckOnly) { exit 0 }
    exit 1
}

if ($CheckOnly) {
    Write-Host "`n所有 Android 构建依赖已全部就绪！" -ForegroundColor Green
    exit 0
}

Write-Host "`n=== [2/5] 编译 Android 原生 libocgcore.so ($Abis) ===" -ForegroundColor Cyan
$arm64So = Join-Path $NativeRepo "lib\android-arm64\libocgcore.so"
if ($RebuildNative -or -not (Test-Path $arm64So)) {
    Push-Location $NativeRepo
    try {
        xmake pack-android "--ndk=$resolvedNdk" "--abis=$Abis" "--sdkver=24" -m release
        if ($LASTEXITCODE -ne 0) { throw "xmake pack-android 编译失败。" }
    }
    finally {
        Pop-Location
    }
} else {
    Write-Host "  已存在 $arm64So，跳过重复编译（加 -RebuildNative 可强制重编）。" -ForegroundColor DarkCyan
}

Write-Host "`n=== [3/5] 准备 Godot Android Gradle 构建模板 (android/build) ===" -ForegroundColor Cyan
$androidDir = Join-Path $RepoRoot "android"
$androidBuildDir = Join-Path $androidDir "build"
$buildVersionFile = Join-Path $androidDir ".build_version"
$needInstallTemplate = -not (Test-Path $buildVersionFile) -or ((Get-Content $buildVersionFile -Raw -ErrorAction SilentlyContinue).Trim() -ne "4.7.2.stable.mono")
if ($needInstallTemplate) {
    if (-not (Test-Path $androidSourceZip)) {
        throw "未找到 $androidSourceZip，请先安装 Godot 4.7.2 Mono 导出模板。"
    }
    Write-Host "  正在解压 android_source.zip 到 $androidBuildDir ..." -ForegroundColor DarkCyan
    if (Test-Path $androidBuildDir) { Remove-Item $androidBuildDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $androidBuildDir | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($androidSourceZip, $androidBuildDir)
    Set-Content -Path (Join-Path $androidDir ".gdignore") -Value "" -NoNewline -Encoding Ascii
    Set-Content -Path $buildVersionFile -Value "4.7.2.stable.mono" -NoNewline -Encoding Ascii
    Set-Content -Path (Join-Path $androidBuildDir ".build_version") -Value "4.7.2.stable.mono" -NoNewline -Encoding Ascii
    Write-Host "  [OK] Android 构建模板已安装（4.7.2.stable.mono）" -ForegroundColor Green
} else {
    Write-Host "  [OK] android/build (4.7.2.stable.mono) 已就绪" -ForegroundColor Green
}

# 将编译好的 libocgcore.so 同步放入 Gradle sourceSets.jniLibs 目录 (libs/debug & libs/release)
foreach ($bt in @("debug", "release")) {
    $armDest = Join-Path $androidBuildDir "libs\$bt\arm64-v8a"
    New-Item -ItemType Directory -Force -Path $armDest | Out-Null
    if (Test-Path $arm64So) {
        Copy-Item -Path $arm64So -Destination (Join-Path $armDest "libocgcore.so") -Force
    }
    $x64So = Join-Path $NativeRepo "lib\android-x64\libocgcore.so"
    if (Test-Path $x64So) {
        $x64Dest = Join-Path $androidBuildDir "libs\$bt\x86_64"
        New-Item -ItemType Directory -Force -Path $x64Dest | Out-Null
        Copy-Item -Path $x64So -Destination (Join-Path $x64Dest "libocgcore.so") -Force
    }
}

Write-Host "`n=== [4/5] 编译 Godot .NET 10 Android 程序集 ===" -ForegroundColor Cyan
$dotnetCfg = if ($DebugBuild) { "ExportDebug" } else { "ExportRelease" }
dotnet build "$RepoRoot\EgoPro.csproj" -c $dotnetCfg -r android-arm64 -p:GodotTargetPlatform=android --nologo
if ($LASTEXITCODE -ne 0) { throw "Android C# 编译失败。" }

Write-Host "`n=== [5/5] 导出并校验 EgoPro Android APK ===" -ForegroundColor Cyan
$outDir = Split-Path -Parent $OutputApk
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# 解析固定正式签名密钥（优先参数 -> 环境变量 -> 本地 egopro-release.jks）
if ([string]::IsNullOrWhiteSpace($KeystorePath)) { $KeystorePath = $env:EGOPRO_ANDROID_KEYSTORE }
if ([string]::IsNullOrWhiteSpace($KeystorePassword)) { $KeystorePassword = $env:EGOPRO_ANDROID_KEYSTORE_PASSWORD }
if ([string]::IsNullOrWhiteSpace($KeyPassword)) { $KeyPassword = $env:EGOPRO_ANDROID_KEY_PASSWORD }
if ([string]::IsNullOrWhiteSpace($KeyPassword)) { $KeyPassword = $KeystorePassword }

$useReleaseKey = (-not $DebugBuild) -and (-not [string]::IsNullOrWhiteSpace($KeystorePath)) -and (Test-Path $KeystorePath) -and (-not [string]::IsNullOrWhiteSpace($KeystorePassword))

$presetsPath = Join-Path $RepoRoot "export_presets.cfg"
$presetsBackup = Get-Content $presetsPath -Raw -Encoding UTF8
try {
    if ($useReleaseKey) {
        $ksFull = (Resolve-Path $KeystorePath).Path.Replace("\", "/")
        Write-Host "  使用固定 Release 签名密钥：$ksFull (Alias=$KeyAlias)" -ForegroundColor Green
        $patched = $presetsBackup `
            -replace 'keystore/release="[^"]*"', "keystore/release=`"$ksFull`"" `
            -replace 'keystore/release_user="[^"]*"', "keystore/release_user=`"$KeyAlias`"" `
            -replace 'keystore/release_password="[^"]*"', "keystore/release_password=`"$KeystorePassword`""
        Set-Content -Path $presetsPath -Value $patched -NoNewline -Encoding UTF8
        & $GodotExe --headless --path $RepoRoot --export-release "EgoPro Android (arm64-v8a)" $OutputApk
    } else {
        Write-Host "  未提供固定 Release Keystore，本次使用 --export-debug（本机 debug.keystore 签名，仅用于本地测试；正式发版请先运行 tools\generate_android_keystore.ps1）" -ForegroundColor Yellow
        & $GodotExe --headless --path $RepoRoot --export-debug "EgoPro Android (arm64-v8a)" $OutputApk
    }
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $OutputApk)) {
        throw "Godot Android APK 导出失败。"
    }
}
finally {
    # 始终还原 export_presets.cfg，绝不把明文密码留在配置文件中
    Set-Content -Path $presetsPath -Value $presetsBackup -NoNewline -Encoding UTF8
}

# 合规与原生库校验
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($OutputApk)
try {
    $hasOcgCore = $zip.Entries | Where-Object { $_.FullName -eq "lib/arm64-v8a/libocgcore.so" }
    $hasGodotSo = $zip.Entries | Where-Object { $_.FullName -eq "lib/arm64-v8a/libgodot_android.so" }
    $forbidden = $zip.Entries | Where-Object { $_.FullName -match '(?i)(cards\.cdb|\.ypk$|/pics/)' }
    Write-Host ("  APK 大小          : {0:N2} MB" -f ((Get-Item $OutputApk).Length / 1MB)) -ForegroundColor Cyan
    Write-Host ("  libocgcore.so     : {0}" -f $(if ($hasOcgCore) { "已内嵌 ($($hasOcgCore.Length) bytes)" } else { "未找到!" })) -ForegroundColor $(if ($hasOcgCore) { "Green" } else { "Red" })
    Write-Host ("  libgodot_android  : {0}" -f $(if ($hasGodotSo) { "已内嵌" } else { "未找到!" })) -ForegroundColor $(if ($hasGodotSo) { "Green" } else { "Red" })
    if ($forbidden) {
        throw "合规校验失败：APK 中检测到禁止包含的第三方资产：$($forbidden.FullName -join ', ')"
    }
    Write-Host "  零科乐美合规审计  : 通过 (0 违规文件)" -ForegroundColor Green
}
finally {
    $zip.Dispose()
}

# 签名指纹校验
$apksigner = Get-ChildItem "$sdkDir\build-tools\*\apksigner.bat" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
if ($null -ne $apksigner) {
    $prev = $ErrorActionPreference; $ErrorActionPreference = "Continue"
    $sigInfo = & $apksigner.FullName verify --print-certs $OutputApk 2>&1 | Out-String
    $ErrorActionPreference = $prev
    Write-Host "`n  APK 签名证书校验：" -ForegroundColor Cyan
    $sigInfo.Trim().Split("`n") | ForEach-Object { Write-Host "    $_" -ForegroundColor Gray }
}

Write-Host "`nAndroid APK 构建完成：$OutputApk" -ForegroundColor Green
Write-Host "提示：安装到手机后，可在 Android/data/org.egopro.launcher/files/ 中放入 external_data/ 与 avatars/。" -ForegroundColor Cyan
