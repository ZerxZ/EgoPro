param([string]$Godot = "godot", [switch]$Rendered)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$previous = $env:EGOPRO_PROJECT_DIR
$tempRoot = [IO.Path]::GetTempPath()
$workspace = Join-Path $tempRoot ("egopro-regression-" + [Guid]::NewGuid().ToString("N"))

function Invoke-EgoProDotnet {
    param([string[]]$Arguments)
    # Windows PowerShell wraps native stderr as ErrorRecord when output is redirected.
    # Keep the complete assertion and stack trace, then fail on the actual exit code.
    $previousPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        & dotnet @Arguments 2>&1 | ForEach-Object { "$_" }
        $code = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $previousPreference }
    if ($code -ne 0) { throw "dotnet $($Arguments -join ' ') failed ($code)" }
}

Push-Location -LiteralPath $root
try {
    New-Item -ItemType Directory -Path $workspace | Out-Null
    New-Item -ItemType File -Path (Join-Path $workspace ".test-project") | Out-Null
    foreach ($item in @("egopro.project.json", "data", "scripts", "localization")) {
        Copy-Item -LiteralPath (Join-Path $root $item) -Recurse -Destination $workspace
    }
    $env:EGOPRO_PROJECT_DIR = $workspace
    Invoke-EgoProDotnet @("build", "EgoPro.csproj", "-m:1")
    Invoke-EgoProDotnet @("run", "--project", "backend/EgoPro.TextCatalog", "--", ".", (Join-Path $workspace "strings.json"))
    $backend = "backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj"
    # These two tests create their own projects and check command-line and platform discovery.
    $locator = "WorkspaceLocator_SupportsEmueraDragDropAndExeSiblingFolder"
    $mobile = "AndroidPlatformReadiness_NativeRidAndMobileWorkspaceLayout_WorkCleanly"
    Invoke-EgoProDotnet @("test", $backend, "-m:1", "--filter", "FullyQualifiedName!~$locator&FullyQualifiedName!~$mobile")
    $env:EGOPRO_PROJECT_DIR = $null
    Invoke-EgoProDotnet @("test", $backend, "--no-build", "--filter", "FullyQualifiedName~$locator|FullyQualifiedName~$mobile")
    $env:EGOPRO_PROJECT_DIR = $workspace
    Invoke-EgoProDotnet @("test", "egogui/tests/EgoGui.Core.Tests/EgoGui.Core.Tests.csproj", "-m:1")
    & (Join-Path $PSScriptRoot "test_ui.ps1") -Godot $Godot
    if ($Rendered) { & (Join-Path $PSScriptRoot "test_ui.ps1") -Godot $Godot -Rendered }
}
finally {
    $env:EGOPRO_PROJECT_DIR = $previous
    Pop-Location
    if (Test-Path -LiteralPath (Join-Path $workspace ".test-project")) {
        $resolved = (Resolve-Path -LiteralPath $workspace).Path
        if ((Split-Path -Parent $resolved) -eq (Resolve-Path -LiteralPath $tempRoot).Path.TrimEnd([IO.Path]::DirectorySeparatorChar) -and
            (Split-Path -Leaf $resolved) -match '^egopro-regression-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
