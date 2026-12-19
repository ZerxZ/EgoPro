# Per-run storage shared by the editor and exported player checks.
function New-VerificationOutput {
    param([ValidateSet('run', 'check')][string]$Kind)
    $workspace = Split-Path -Parent $PSScriptRoot
    $buildRoot = Join-Path $workspace 'build'
    if (!(Test-Path -LiteralPath $buildRoot)) {
        New-Item -ItemType Directory -Path $buildRoot | Out-Null
    }
    if ((Get-Item -Force -LiteralPath $buildRoot).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'Verification requires a local build directory'
    }
    $folder = Join-Path $buildRoot ($Kind + '-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $folder | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $folder 'scratch') | Out-Null
    return $folder
}

function Close-VerificationOutput {
    param([string]$Folder, [bool]$Passed, [bool]$KeepLogs)
    # Never accept a cleanup root from an environment variable or delete older runs.
    $parent = Join-Path (Split-Path -Parent $PSScriptRoot) 'build'
    $resolved = (Resolve-Path -LiteralPath $Folder).Path
    if ((Split-Path -Parent $resolved) -ne $parent -or
        (Split-Path -Leaf $resolved) -cnotmatch '^(run|check)-[0-9a-f]{32}$') {
        throw "Unexpected verification directory $resolved"
    }
    $scratch = Join-Path $resolved 'scratch'
    foreach ($path in $parent, $resolved, $scratch) {
        if ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing to clean linked directory $path"
        }
    }
    # Walk top down without following links, including links inside an export.
    $stack = [Collections.Generic.Stack[string]]::new()
    $stack.Push($scratch)
    while ($stack.Count) {
        foreach ($child in (Get-ChildItem -LiteralPath ($stack.Pop()) -Force)) {
            if ($child.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Refusing to clean linked entry $($child.FullName)"
            }
            if ($child.PSIsContainer) { $stack.Push($child.FullName) }
        }
    }
    Remove-Item -LiteralPath $scratch -Recurse -Force
    if ($Passed -and !$KeepLogs) {
        Get-ChildItem -LiteralPath $resolved -File -Filter '*.log' |
            Where-Object Name -Match '^(import|export(-android)?|locale|flow(-release|-\d+x\d+)?|partner-cost|play|story|duel|settlement|player|arena)\.log$' |
            ForEach-Object { Remove-Item -LiteralPath $_.FullName }
    }
    if (!(Get-ChildItem -LiteralPath $resolved -Force)) {
        [IO.Directory]::Delete($resolved, $false)
    } else {
        Write-Output "Retained $resolved"
    }
}
