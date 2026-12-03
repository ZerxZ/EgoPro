<#
.SYNOPSIS
    一键构建 EgoPro（Emuera 绿色直跑玩家包）与 EgoProMaker（RPG Maker 风格独立编辑器包）。
.DESCRIPTION
    1. 仅将引擎壳子（UI / Shader / 3D 棋盘 / 桥接程序集）打入薄 .pck；
    2. 所有 EraScript (.erc/.erk/.ers)、DIY 卡脚本 (.lua)、立绘与 Mod 保留为外部明文开放目录；
    3. 为 EgoProMaker 内置 templates/windows_x64/ 运行时模板，创作者无需安装 Godot 即可 3 秒一键导出独立游戏包；
    4. 严格遵循 AGENTS.md 第 3 节零科乐美版权合规红线，严禁打入 cards.cdb / *.ypk / pics/。
#>
[CmdletBinding()]
param(
    [string]$GodotExe = "C:\RiderProject\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe",
    [string]$OutputRoot = "C:\RiderProject\EgoPro\dist",
    [switch]$SkipGodotExport
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot

Write-Host "=== [1/4] 编译 .NET 10 后端与 Godot C# 桥接 ===" -ForegroundColor Cyan
dotnet build "$RepoRoot\EgoPro.sln" -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }

$TemplateDir = Join-Path $OutputRoot "templates\windows_x64"
$PlayerOut   = Join-Path $OutputRoot "EgoPro_Player_win64"
$MakerOut    = Join-Path $OutputRoot "EgoProMaker_win64"

New-Item -ItemType Directory -Force -Path $TemplateDir, $PlayerOut, $MakerOut | Out-Null

if (-not $SkipGodotExport) {
    if (-not (Test-Path $GodotExe)) {
        throw "未找到 Godot 4.7.2 可执行文件：$GodotExe，请通过 -GodotExe 指定路径。"
    }

    Write-Host "=== [2/4] 导出极薄引擎运行时模板 (Emuera Mode) ===" -ForegroundColor Cyan
    & $GodotExe --headless --path $RepoRoot --export-release "EgoPro Player (Windows x64 - Emuera Mode)" "$TemplateDir\EgoPro.exe"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$TemplateDir\EgoPro.exe")) {
        Write-Warning "Godot 导出模板未安装或导出失败。请在 Godot 编辑器顶部点击：编辑器 -> 管理导出模板 -> 下载并安装 4.7.2.stable.mono 后重试。"
        exit 1
    }

    Write-Host "=== [3/4] 导出独立 EgoProMaker 编辑器 (RPG Maker Mode) ===" -ForegroundColor Cyan
    & $GodotExe --headless --path $RepoRoot --export-release "EgoProMaker (Windows x64 - Standalone Editor)" "$MakerOut\EgoProMaker.exe"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$MakerOut\EgoProMaker.exe")) {
        throw "EgoProMaker 导出失败。"
    }

    # 拷贝 ocgcore.dll（若存在）至运行时目录
    $ocgDll = Get-ChildItem -Path "$RepoRoot\backend\EgoPro.Backend\bin\Release" -Filter "ocgcore.dll" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $ocgDll) {
        Copy-Item $ocgDll.FullName -Destination $TemplateDir -Force
        Copy-Item $ocgDll.FullName -Destination $MakerOut -Force
    }
}

Write-Host "=== [4/4] 组装 Emuera 开放绿包与 EgoProMaker 内置模板 ===" -ForegroundColor Cyan

function Copy-OpenContent {
    param([string]$TargetDir)
    New-Item -ItemType Directory -Force -Path "$TargetDir\content", "$TargetDir\mods", "$TargetDir\saves", "$TargetDir\external_data" | Out-Null
    Copy-Item "$RepoRoot\egopro.project.json" -Destination "$TargetDir\egopro.project.json" -Force
    if (Test-Path "$RepoRoot\content") {
        Copy-Item "$RepoRoot\content\*" -Destination "$TargetDir\content" -Recurse -Force -Exclude "*.import","*.uid",".gdignore","cards.cdb","*.ypk"
    }
    Set-Content -Path "$TargetDir\external_data\README_BYOD.txt" -Encoding UTF8 -Value @(
        "=== BYOD（Bring Your Own Data）外部卡库挂载说明 ==="
        "本发行包 100% 仅包含原创演示卡组与开源引擎框架，不含任何第三方受版权保护卡库、卡图或脚本。"
        "如需挂载本地外部卡库（如 MDPro3 / YGOPro 数据目录），可放入本目录或设置环境变量 EGOPRO_EXTERNAL_DATA。"
    )
    Set-Content -Path "$TargetDir\mods\README_MODS.txt" -Encoding UTF8 -Value @(
        "=== EgoPro 开放 Mod 目录（零 .pck）==="
        "将任意 Mod 文件夹放入此目录（如 mods/my_story/），无需打包 .pck 即可直接热加载。"
    )
}

# 1. 组装玩家绿包 (EgoPro_Player_win64)
if (Test-Path "$TemplateDir\EgoPro.exe") {
    Copy-Item "$TemplateDir\*" -Destination $PlayerOut -Recurse -Force
}
Copy-OpenContent -TargetDir $PlayerOut

# 2. 为独立 EgoProMaker 内置运行时模板 + 起步示范工程，让创作者免 Godot 一键打包！
if (Test-Path "$TemplateDir\EgoPro.exe") {
    $MakerTplDst = Join-Path $MakerOut "templates\windows_x64"
    New-Item -ItemType Directory -Force -Path $MakerTplDst | Out-Null
    Copy-Item "$TemplateDir\*" -Destination $MakerTplDst -Recurse -Force
}
Copy-OpenContent -TargetDir $MakerOut

Write-Host ""
Write-Host "打包完成！" -ForegroundColor Green
Write-Host "  • Emuera 风格玩家绿包：$PlayerOut"
Write-Host "  • RPG Maker 风格独立制作器：$MakerOut"
