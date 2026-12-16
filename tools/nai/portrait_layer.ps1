# Mix only the inner eyes and mouth from a NovelAI facial inpaint.
# The perimeter of the provider's mask is intentionally excluded.
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Candidate,
    [Parameter(Mandatory)][string]$Target,
    [Parameter(Mandatory)][string]$Regions,
    [ValidateRange(-30,30)][int]$Light = 0,
    [switch]$FaceOnly,
    [hashtable[]]$Accents = @()
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Add-PortraitRegion([Drawing.Bitmap]$base,[Drawing.Bitmap]$layer,[Drawing.Bitmap]$fill,
                           [string]$Regions,[int]$Light) {
    if ($base.Size -ne $fill.Size) { throw 'Size mismatch' }
    foreach ($region in $Regions.Split(';')) {
        if ($region -notmatch '^\d+,\d+,\d+,\d+(,([1-9]\d?|100))?$') { throw 'Expected cx,cy,rx,ry[,percent]' }
        $x,$y,$a,$b,$percent = [int[]]$region.Split(',')
        $opacity=if ($percent) { $percent/100.0 } else { 1.0 }
        if ($a -lt 1 -or $b -lt 1 -or $x -lt $a -or $y -lt $b -or
            $x+$a -gt $base.Width -or $y+$b -gt $base.Height) { throw 'Region out of bounds' }
        for ($i=$x-$a; $i -le $x+$a; $i++) {
            for ($j=$y-$b; $j -le $y+$b; $j++) {
                $d=[Math]::Pow(($i-$x)/$a,2)+[Math]::Pow(($j-$y)/$b,2)
                if ($d -ge 1) { continue }
                $weight=[Math]::Min(1.0,(1.0-$d)*2.1)*$opacity
                $orig=$base.GetPixel($i,$j)
                $next=$fill.GetPixel($i,$j)
                # The inpainting boundary can include a translucent grey matte.
                if ($next.A -lt 200) { continue }
                $weight *= [Math]::Min(1.0,($next.A-200)/32)
                $lift=$Light * $next.R/255
                $r=[math]::Min(255.0,$next.R+$lift)
                $g=[math]::Min(255.0,$next.G+$lift)
                $blue=[math]::Min(255.0,$next.B+$lift)
                $rgb = [Drawing.Color]::FromArgb($orig.A,
                    [int]($orig.R+($r-$orig.R)*$weight),
                    [int]($orig.G+([math]::Max(0.0,$g)-$orig.G)*$weight),
                    [int]($orig.B+([math]::Max(0.0,$blue)-$orig.B)*$weight))
                $base.SetPixel($i,$j,$rgb)
                # The body already supplies its own alpha, even on fine translucent lashes.
                if ($layer -and $orig.A -ge 96) {
                    $layer.SetPixel($i,$j,[Drawing.Color]::FromArgb(255,$rgb))
                }
            }
        }
    }
}

$base=[Drawing.Bitmap]::FromFile((Resolve-Path -LiteralPath $Source).Path)
$layer=$null
try {
    if (Test-Path -LiteralPath $Target) { throw 'Output already exists' }
    if ($FaceOnly) { $layer=New-Object Drawing.Bitmap($base.Width,$base.Height) }
    $sources=@(@{Candidate=$Candidate;Regions=$Regions;Light=$Light})+$Accents
    foreach ($part in $sources) {
        if (!$part.Regions -or $part.Light -lt -30 -or $part.Light -gt 30) { throw 'Check regions and light' }
        $fill=[Drawing.Bitmap]::FromFile((Resolve-Path -LiteralPath $part.Candidate).Path)
        try { Add-PortraitRegion $base $layer $fill $part.Regions $part.Light }
        finally { $fill.Dispose() }
    }
    $dest=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Target)
    $output=[IO.File]::Open($dest,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
    $result=if ($FaceOnly) { $layer } else { $base }
    try { $result.Save($output,[Drawing.Imaging.ImageFormat]::Png) }
    finally { $output.Dispose() }
} finally {
    $base.Dispose()
    if ($layer) { $layer.Dispose() }
}
