<#
.SYNOPSIS
    生成 EgoPro 唯一且长期固定的 Android 正式发布签名密钥（egopro-release.jks），并输出 GitHub Actions Secrets 所需配置。
.DESCRIPTION
    解决 Android APK 每次重新构建/CI 打包签名不一致导致「安装包与现有应用签名冲突、必须卸载重装」的问题：
    - 生成 25 年有效期（10000 天）的 RSA 4096 PKCS12 密钥库（已由 .gitignore 保护，绝不入库）；
    - 自动打印证书 SHA-256 指纹（可填入 GitHub Repository Variable ANDROID_CERT_SHA256 做防篡改校验）；
    - 自动生成 Base64 文本文件（可一键粘贴到 GitHub Secret ANDROID_KEYSTORE_BASE64）。
.EXAMPLE
    .\tools\generate_android_keystore.ps1 -Password "YourStrongPassword123!"
#>
[CmdletBinding()]
param(
    [string]$OutputPath = "C:\RiderProject\EgoPro\egopro-release.jks",
    [string]$Alias = "egopro",
    [string]$Password = "",
    [string]$DistinguishedName = "CN=EgoPro, OU=Community, O=EgoPro, L=Shanghai, ST=SH, C=CN",
    [switch]$Force
)

$ErrorActionPreference = "Stop"

# 自动探测 JDK keytool
$keytool = ""
$candidates = @(
    "$env:JAVA_HOME\bin\keytool.exe",
    "C:\Program Files\Android\Android Studio\jbr\bin\keytool.exe"
)
foreach ($c in $candidates) {
    if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) {
        $keytool = $c
        break
    }
}
if ([string]::IsNullOrWhiteSpace($keytool)) {
    $cmd = Get-Command keytool -ErrorAction SilentlyContinue
    if ($null -ne $cmd) { $keytool = $cmd.Source }
}
if ([string]::IsNullOrWhiteSpace($keytool)) {
    throw "未找到 JDK keytool，请安装 JDK 17 或配置 JAVA_HOME。"
}

if ((Test-Path $OutputPath) -and -not $Force) {
    Write-Host "已存在固定签名密钥：$OutputPath（如需覆盖请加 -Force，警告：覆盖后旧版 APK 将无法直接覆盖更新！）" -ForegroundColor Yellow
} else {
    if ([string]::IsNullOrWhiteSpace($Password)) {
        $bytes = New-Object byte[] 24
        [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
        $Password = [Convert]::ToBase64String($bytes).Replace("+", "A").Replace("/", "B").Replace("=", "")
        Write-Host "未指定密码，已随机生成高强度签名密码（请妥善备份！）：$Password" -ForegroundColor Yellow
    }

    if (Test-Path $OutputPath) { Remove-Item $OutputPath -Force }
    & $keytool -genkeypair -v `
        -storetype PKCS12 `
        -keystore $OutputPath `
        -alias $Alias `
        -keyalg RSA `
        -keysize 4096 `
        -validity 10000 `
        -storepass $Password `
        -keypass $Password `
        -dname $DistinguishedName
    if ($LASTEXITCODE -ne 0) { throw "keytool 生成签名证书失败。" }
    Write-Host "`n[OK] 固定签名密钥库已生成：$OutputPath" -ForegroundColor Green
}

# 读取 SHA-256 指纹与 Base64
if (-not [string]::IsNullOrWhiteSpace($Password)) {
    $prev = $ErrorActionPreference; $ErrorActionPreference = "Continue"
    $listOut = & $keytool -list -v -keystore $OutputPath -alias $Alias -storepass $Password 2>&1 | Out-String
    $ErrorActionPreference = $prev
    $shaMatch = [regex]::Match($listOut, 'SHA256:\s*([0-9A-Fa-f:]+)')
    if ($shaMatch.Success) {
        $shaClean = $shaMatch.Groups[1].Value.Replace(":", "").ToLowerInvariant()
        Write-Host "`n证书 SHA-256 指纹 (用于 ANDROID_CERT_SHA256 防篡改校验):" -ForegroundColor Cyan
        Write-Host "  $shaClean" -ForegroundColor White
    }
}

$b64 = [Convert]::ToBase64String([System.IO.File]::ReadAllBytes($OutputPath))
$b64Path = "$OutputPath.base64.txt"
Set-Content -Path $b64Path -Value $b64 -NoNewline -Encoding Ascii

Write-Host "`n=== 请在 GitHub 仓库 Settings -> Secrets and variables -> Actions 中配置以下 4 个 Secrets ===" -ForegroundColor Cyan
Write-Host "  1. ANDROID_KEYSTORE_BASE64   : 复制文件 $b64Path 的全部内容"
Write-Host "  2. ANDROID_KEYSTORE_PASSWORD : $Password"
Write-Host "  3. ANDROID_KEY_ALIAS         : $Alias"
Write-Host "  4. ANDROID_KEY_PASSWORD      : $Password"
Write-Host "`n安全提示：配置完毕后请妥善离线备份 $OutputPath，并删除 $b64Path，切勿提交到 Git！" -ForegroundColor Yellow
