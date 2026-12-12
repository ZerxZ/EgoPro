<#
.SYNOPSIS
    EgoPro Android (arm64-v8a) 一键环境体检、原生核心编译、固定签名与 APK 打包脚本。
.DESCRIPTION
    1. 校验本机 Android 工具链：.NET android workload、JDK 17+、Android SDK/NDK、xmake、Godot 4.7.2 Android 导出模板；
    2. 调用上游 xmake pack-android 补编 Classic、EDO、KCG 缺失的 Android 原生库；
    3. 自动解压安装 Godot 4.7.2 android_source.zip 到 android/build/（已加入 .gitignore，不污染仓库）；
    4. 编译 Android 桥接程序集，导出 APK 并检查常见外部数据路径。
    5. 可指定固定发布密钥。另附许可和第三方声明，分发前核实签名与资源授权。
.EXAMPLE
    .\tools\build_android.ps1 -CheckOnly
    .\tools\build_android.ps1
    .\tools\build_android.ps1 -KeystorePath $env:EGOPRO_ANDROID_KEYSTORE -KeyAlias "egopro"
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
$nativeRoot = Join-Path (Split-Path -Parent $RepoRoot) "YGOProSharp"
$cores = [ordered]@{
    "YGOProSharp.Native"     = "ocgcore"
    "YGOProSharp.Native.Edo" = "ocgcore_edo"
    "YGOProSharp.Native.Kcg" = "ocgcore_kcg"
}
# 导出预设固定为 arm64-v8a。-Abis 还可指定为模拟器准备 x86_64 原生库。
$nativeRids = [ordered]@{ "arm64-v8a" = "android-arm64" }
foreach ($abi in ($Abis -split ",")) {
    switch -CaseSensitive ($abi.Trim()) {
        "arm64-v8a" { }
        "x86_64"    { $nativeRids["x86_64"] = "android-x64" }
        default     { throw "不支持的 Android ABI：$abi（可选 arm64-v8a,x86_64）" }
    }
}
$Abis = $nativeRids.Keys -join ","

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
    $missing += "缺少 xmake (用于编译 Android 原生核心) -> winget install xmake-io.xmake"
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

Write-Host "`n=== [2/5] 编译 Android 原生核心 ($Abis) ===" -ForegroundColor Cyan
foreach ($core in $cores.GetEnumerator()) {
    $project = Join-Path $nativeRoot $core.Key
    $needBuild = $RebuildNative
    foreach ($rid in $nativeRids.Values) {
        $so = Join-Path $project "lib\$rid\lib$($core.Value).so"
        if (-not (Test-Path -LiteralPath $so -PathType Leaf) -or (Get-Item -LiteralPath $so).Length -eq 0) {
            $needBuild = $true
        }
    }
    if ($needBuild) {
        Push-Location -LiteralPath $project
        try {
            xmake pack-android "--ndk=$resolvedNdk" "--abis=$Abis" "--sdkver=24" -m release
            if ($LASTEXITCODE -ne 0) { throw "$project 的 xmake pack-android 编译失败。" }
        }
        finally {
            Pop-Location
        }
    } else {
        Write-Host "  复用 $($core.Value) ($Abis)，可用 -RebuildNative 强制重编。" -ForegroundColor DarkCyan
    }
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

# 将每个 ABI 对应的三个核心放入 Gradle 的 jniLibs 目录。
foreach ($bt in @("debug", "release")) {
    foreach ($abi in $nativeRids.Keys) {
        $dest = Join-Path $androidBuildDir "libs\$bt\$abi"
        New-Item -ItemType Directory -Force -Path $dest | Out-Null
        foreach ($core in $cores.GetEnumerator()) {
            $so = Join-Path $nativeRoot "$($core.Key)\lib\$($nativeRids[$abi])\lib$($core.Value).so"
            Copy-Item -LiteralPath $so -Destination $dest -Force
        }
    }
}

Write-Host "`n=== [4/5] 编译 Godot .NET 10 Android 程序集 ===" -ForegroundColor Cyan
$dotnetCfg = if ($DebugBuild) { "ExportDebug" } else { "ExportRelease" }
dotnet build "$RepoRoot\EgoPro.csproj" -c $dotnetCfg -r android-arm64 -p:GodotTargetPlatform=android --nologo
if ($LASTEXITCODE -ne 0) { throw "Android C# 编译失败。" }

Write-Host "`n=== [5/5] 导出并校验 EgoPro Android APK ===" -ForegroundColor Cyan
$outDir = Split-Path -Parent $OutputApk
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

# 优先使用显式参数，其次读取环境变量。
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

# 列出原生库，检查常见外部数据路径。
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($OutputApk)
try {
    foreach ($name in (@($cores.Values) + "godot_android")) {
        $path = "lib/arm64-v8a/lib$name.so"
        $entry = $zip.GetEntry($path)
        if ($null -eq $entry) { throw "APK 缺少必需库：$path" }
        $reader = [System.IO.BinaryReader]::new($entry.Open())
        try {
            # ELF64、小端、AArch64 (EM_AARCH64 = 183)。
            $header = $reader.ReadBytes(20)
            if ($header.Length -lt 20 -or [BitConverter]::ToUInt32($header, 0) -ne 0x464C457F -or
                $header[4] -ne 2 -or $header[5] -ne 1 -or [BitConverter]::ToUInt16($header, 18) -ne 183) {
                throw "APK 内的库并非 arm64-v8a ELF：$path"
            }
        } finally { $reader.Dispose() }
        Write-Host "  [OK] $path ($($entry.Length) bytes)" -ForegroundColor Green
    }
    $foreign = $zip.Entries | Where-Object { $_.FullName -match '(^lib/(?!arm64-v8a/).+\.so$|/runtimes/(?:win|linux|osx)-|/runtimes/android-(?:x64|x86|arm)/)' }
    if ($foreign) { throw "APK 含有其他平台的原生库：$($foreign.FullName -join ', ')" }
    $forbidden = $zip.Entries | Where-Object { $_.FullName -match '(?i)(cards\.cdb|\.ypk$|/pics/)' }
    Write-Host ("  APK 大小          : {0:N2} MB" -f ((Get-Item $OutputApk).Length / 1MB)) -ForegroundColor Cyan
    if ($forbidden) {
        throw "APK 中检测到意外的外部数据路径 $($forbidden.FullName -join ', ')"
    }
    Write-Host "  未发现 cards.cdb、.ypk 或 pics/ 条目。资源授权需另行核实。" -ForegroundColor Green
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

# 许可文件独立放在 APK 旁，避免改写已签名的安装包。
$noticeDir = "$OutputApk.licenses"
New-Item -ItemType Directory -Force -Path $noticeDir | Out-Null
foreach ($item in @("LICENSE", "COPYING", "THIRD_PARTY_NOTICES.md", "notices")) {
    Copy-Item -LiteralPath (Join-Path $RepoRoot $item) -Destination $noticeDir -Recurse -Force
}
Write-Host "`nAndroid APK 构建完成：$OutputApk" -ForegroundColor Green
Write-Host "分发时请一并提供 $noticeDir 中的许可文件。" -ForegroundColor Cyan
Write-Host "提示：安装到手机后，可在 Android/data/org.egopro.launcher/files/ 中放入 external_data/ 与 avatars/。" -ForegroundColor Cyan
