<#
.SYNOPSIS
    一键构建 EgoPro（Emuera 绿色直跑玩家包）。
.DESCRIPTION
    1. 仅将引擎壳子（UI / Shader / 3D 棋盘 / 桥接程序集）打入薄 .pck；
    2. EraScript 和本体数据随开放目录分发。清单启用 bundle 的项目 Mod 内嵌到包中，首次启动释放；
    3. 严格遵循 AGENTS.md 第 3 节零科乐美版权合规红线，严禁打入 cards.cdb / *.ypk / pics/。
#>
[CmdletBinding()]
param(
    [string]$GodotExe = "C:\RiderProject\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [string]$OutputRoot = "C:\RiderProject\EgoPro\dist",
    [switch]$SkipGodotExport
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot

Write-Host "=== [1/3] 编译 .NET 10 后端与 Godot C# 桥接 ===" -ForegroundColor Cyan
dotnet build "$RepoRoot\EgoPro.sln" -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

$TemplateDir = Join-Path $OutputRoot "templates\windows_x64"
$PlayerOut   = Join-Path $OutputRoot "EgoPro_Player_win64"

New-Item -ItemType Directory -Force -Path $TemplateDir, $PlayerOut | Out-Null

if (-not $SkipGodotExport) {
    if (-not (Test-Path $GodotExe)) {
        throw "未找到 Godot 4.7.2 可执行文件：$GodotExe，请通过 -GodotExe 指定路径。"
    }

    Write-Host "=== [2/3] 导出极薄引擎运行时模板 (Emuera Mode) ===" -ForegroundColor Cyan
    # Windows PowerShell 在重定向时把 Godot 的 stderr 诊断也包装成 ErrorRecord。
    # 保留诊断，按导出程序的退出码和实际产物判定成败。
    $previousPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        & $GodotExe --headless --path $RepoRoot --export-release "EgoPro Player (Windows x64 - Emuera Mode)" "$TemplateDir\EgoPro.exe"
        $exportCode = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previousPreference }
    if ($exportCode -ne 0 -or -not (Test-Path "$TemplateDir\EgoPro.exe") -or -not (Test-Path "$TemplateDir\EgoPro.pck")) {
        Write-Warning "Godot 导出模板未安装或导出失败。请在 Godot 编辑器顶部点击：编辑器 -> 管理导出模板 -> 下载并安装 4.7.2.stable.mono 后重试。"
        exit 1
    }

    # 拷贝 ocgcore.dll（若存在）至运行时目录
    $ocgDll = Get-ChildItem -Path "$RepoRoot\backend\EgoPro.Backend\bin\Release" -Filter "ocgcore.dll" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $ocgDll) {
        Copy-Item $ocgDll.FullName -Destination $TemplateDir -Force
    }
}

Write-Host "=== [3/3] 组装 Emuera 开放绿包 ===" -ForegroundColor Cyan

function Copy-OpenContent {
    param([string]$TargetDir)
    New-Item -ItemType Directory -Force -Path "$TargetDir\content", "$TargetDir\mods", "$TargetDir\saves", "$TargetDir\external_data" | Out-Null
    Copy-Item "$RepoRoot\egopro.project.json" -Destination "$TargetDir\egopro.project.json" -Force
    foreach ($directory in @("data", "scripts", "localization")) {
        Copy-Item -LiteralPath (Join-Path $RepoRoot $directory) -Destination $TargetDir -Recurse -Force -Exclude "*.import","*.uid",".gdignore","cards.cdb","*.ypk"
    }
    if (Test-Path "$RepoRoot\content") {
        Copy-Item "$RepoRoot\content\*" -Destination "$TargetDir\content" -Recurse -Force -Exclude "*.import","*.uid",".gdignore","cards.cdb","*.ypk"
    }
    Set-Content -Path "$TargetDir\external_data\README_BYOD.txt" -Encoding UTF8 -Value @(
        "=== BYOD（Bring Your Own Data）外部卡库挂载说明 ==="
        "本发行包 100% 仅包含原创演示卡组与开源引擎框架，不含任何第三方受版权保护卡库、卡图或脚本。"
        "如需挂载本地外部卡库（如 MDPro3 / YGOPro 数据目录），可放入本目录或设置环境变量 EGOPRO_EXTERNAL_DATA。"
    )
    Set-Content -Path "$TargetDir\mods\README_MODS.txt" -Encoding UTF8 -Value @(
        "=== EgoPro 开放 Mod 目录（内置 Mod 首次运行自动释放）==="
        "将任意 Mod 文件夹放入此目录（如 mods/my_story/），无需打包 .pck 即可直接热加载。"
    )
}

if (Test-Path "$TemplateDir\EgoPro.exe") {
    Copy-Item "$TemplateDir\*" -Destination $PlayerOut -Recurse -Force
}
Copy-OpenContent -TargetDir $PlayerOut

Write-Host ""
Write-Host "打包完成！" -ForegroundColor Green
Write-Host "  • Emuera 风格玩家绿包：$PlayerOut"
