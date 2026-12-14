# Measure exact pixel -> world coordinates for Map 3/4 pool backgrounds,
# Map 5 roof backgrounds, and MelonPult_placeholder.png.
# Lives in tools/ (excluded from Unity builds).

Add-Type -AssemblyName System.Drawing

$Repo = Split-Path -Parent $PSScriptRoot
$PPU = 100.0

function PxToWorldX([double]$x, [int]$w) { ($x - $w * 0.5) / $PPU }
function PxToWorldY([double]$y, [int]$h) { ($h * 0.5 - $y) / $PPU }

function Measure-Pool([string]$relPath, [string]$label, [bool]$night) {
    $full = Join-Path $Repo $relPath
    $bmp = [System.Drawing.Bitmap]::FromFile($full)
    $w = $bmp.Width; $h = $bmp.Height
    Write-Host "`n=== $label : $relPath (${w}x${h}) ==="

    $waterRows = New-Object System.Collections.Generic.List[int]
    $grassRows = New-Object System.Collections.Generic.List[int]
    $rowWaterFrac = New-Object double[] $h

    for ($y = 0; $y -lt $h; $y++) {
        $wc = 0; $gc = 0; $n = 0
        for ($x = 320; $x -lt 900; $x += 4) {
            $c = $bmp.GetPixel($x, $y)
            $n++
            if (-not $night) {
                if (($c.B -gt $c.R + 40) -and ($c.B -gt 140)) { $wc++ }
                if (($c.G -gt $c.R + 15) -and ($c.G -gt $c.B + 10)) { $gc++ }
            } else {
                if (($c.B -gt $c.R + 18) -and ($c.B -gt $c.G - 5) -and ($c.B -gt 35) -and ($c.R -lt 70)) { $wc++ }
                if (($c.G -gt $c.R + 10) -and ($c.G -gt $c.B + 2)) { $gc++ }
            }
        }
        $rowWaterFrac[$y] = $wc / [double]$n
        if ($rowWaterFrac[$y] -gt 0.5) { $waterRows.Add($y) }
        if (($gc / [double]$n) -gt 0.4) { $grassRows.Add($y) }
    }

    $yMin = $waterRows[0]; $yMax = $waterRows[$waterRows.Count - 1]
    Write-Host ("Water Y px (>50% cols): {0}..{1} (height={2}px)" -f $yMin, $yMax, ($yMax - $yMin + 1))
    Write-Host ("Water world Y: max={0:F3}, min={1:F3}" -f (PxToWorldY $yMin $h), (PxToWorldY $yMax $h))

    Write-Host "Top border profile (y_px -> wY):"
    for ($y = [Math]::Max(0, $yMin - 24); $y -le [Math]::Min($h - 1, $yMin + 8); $y += 2) {
        $sr = 0; $sg = 0; $sb = 0; $n = 0
        for ($x = 320; $x -lt 900; $x += 8) {
            $c = $bmp.GetPixel($x, $y); $sr += $c.R; $sg += $c.G; $sb += $c.B; $n++
        }
        Write-Host ("  y={0,3} (wY={1,6:F2}): RGB=({2,5:F1},{3,5:F1},{4,5:F1}) water={5:F2}" -f $y, (PxToWorldY $y $h), ($sr/$n), ($sg/$n), ($sb/$n), $rowWaterFrac[$y])
    }

    Write-Host "Bottom border profile (y_px -> wY):"
    for ($y = [Math]::Max(0, $yMax - 4); $y -le [Math]::Min($h - 1, $yMax + 26); $y += 2) {
        $sr = 0; $sg = 0; $sb = 0; $n = 0
        for ($x = 320; $x -lt 900; $x += 8) {
            $c = $bmp.GetPixel($x, $y); $sr += $c.R; $sg += $c.G; $sb += $c.B; $n++
        }
        Write-Host ("  y={0,3} (wY={1,6:F2}): RGB=({2,5:F1},{3,5:F1},{4,5:F1}) water={5:F2}" -f $y, (PxToWorldY $y $h), ($sr/$n), ($sg/$n), ($sb/$n), $rowWaterFrac[$y])
    }

    # Measure water X bbox
    $waterCols = New-Object System.Collections.Generic.List[int]
    for ($x = 0; $x -lt $w; $x += 2) {
        $wc = 0; $n = 0
        for ($y = $yMin + 15; $y -le $yMax - 15; $y += 4) {
            $c = $bmp.GetPixel($x, $y); $n++
            if (-not $night) {
                if (($c.B -gt $c.R + 40) -and ($c.B -gt 140)) { $wc++ }
            } else {
                if (($c.B -gt $c.R + 18) -and ($c.B -gt $c.G - 5) -and ($c.B -gt 35) -and ($c.R -lt 70)) { $wc++ }
            }
        }
        if (($wc / [double]$n) -gt 0.5) { $waterCols.Add($x) }
    }
    $xMin = $waterCols[0]; $xMax = $waterCols[$waterCols.Count - 1]
    Write-Host ("Water X px: {0}..{1} -> world X: [{2:F2}, {3:F2}]" -f $xMin, $xMax, (PxToWorldX $xMin $w), (PxToWorldX $xMax $w))

    $topGrass = $grassRows | Where-Object { $_ -lt $yMin }
    $botGrass = $grassRows | Where-Object { $_ -gt $yMax }
    if ($topGrass.Count -gt 0) {
        Write-Host ("Top grass Y px: {0}..{1} -> world Y: [{2:F2}, {3:F2}]" -f $topGrass[0], $topGrass[-1], (PxToWorldY $topGrass[-1] $h), (PxToWorldY $topGrass[0] $h))
    }
    if ($botGrass.Count -gt 0) {
        Write-Host ("Bottom grass Y px: {0}..{1} -> world Y: [{2:F2}, {3:F2}]" -f $botGrass[0], $botGrass[-1], (PxToWorldY $botGrass[-1] $h), (PxToWorldY $botGrass[0] $h))
    }
    $bmp.Dispose()
}

function Measure-Roof([string]$relPath, [string]$label) {
    $full = Join-Path $Repo $relPath
    $bmp = [System.Drawing.Bitmap]::FromFile($full)
    $w = $bmp.Width; $h = $bmp.Height
    Write-Host "`n=== $label : $relPath (${w}x${h}) ==="

    $cols = @(
        @{ Name = "col0 (x=-4.05)"; X = 295 },
        @{ Name = "mid  (x=+0.35)"; X = 735 },
        @{ Name = "ridge(x=+1.50)"; X = 850 },
        @{ Name = "spawn(x=+3.95)"; X = 1095 }
    )
    foreach ($col in $cols) {
        $lum = New-Object double[] $h
        for ($y = 0; $y -lt $h; $y++) {
            $s = 0.0; $n = 0
            for ($dx = -12; $dx -le 12; $dx += 2) {
                $px = [Math]::Max(0, [Math]::Min($w - 1, $col.X + $dx))
                $c = $bmp.GetPixel($px, $y)
                $s += ($c.R + $c.G + $c.B) / 3.0; $n++
            }
            $lum[$y] = $s / $n
        }
        $valleys = New-Object System.Collections.Generic.List[string]
        $lastY = -100
        for ($y = 70; $y -lt $h - 10; $y++) {
            $isMin = $true
            for ($dy = -16; $dy -le 16; $dy++) {
                $yy = [Math]::Max(0, [Math]::Min($h - 1, $y + $dy))
                if ($lum[$yy] -lt $lum[$y]) { $isMin = $false; break }
            }
            if ($isMin -and ($y - $lastY -gt 55) -and ($lum[$y] -lt 135)) {
                $valleys.Add(("{0}px({1:+0.00;-0.00})" -f $y, (PxToWorldY $y $h)))
                $lastY = $y
            }
        }
        Write-Host ("  {0} x_px={1}: seams = {2}" -f $col.Name, $col.X, ($valleys -join ", "))
    }
    $bmp.Dispose()
}

function Measure-Melon {
    $full = Join-Path $Repo "unity\Assets\Art\Plants\MelonPult\PvZPlaceholder\MelonPult_placeholder.png"
    $bmp = [System.Drawing.Bitmap]::FromFile($full)
    $w = $bmp.Width; $h = $bmp.Height
    $bodySumX = 0.0; $bodyN = 0
    $baskSumX = 0.0; $baskSumY = 0.0; $baskN = 0
    for ($y = 0; $y -lt $h; $y++) {
        for ($x = 0; $x -lt $w; $x++) {
            $c = $bmp.GetPixel($x, $y)
            if ($c.A -gt 20) {
                if ($y -gt $h * 0.55) { $bodySumX += $x; $bodyN++ }
                else { $baskSumX += $x; $baskSumY += $y; $baskN++ }
            }
        }
    }
    $scale = 1.28 * 0.78
    $bodyCx = $bodySumX / $bodyN
    $baskCx = $baskSumX / $baskN
    $baskCy = $baskSumY / $baskN
    $dxBody = ($bodyCx - $w * 0.5) / 185.0 * $scale
    $dxBask = ($baskCx - $w * 0.5) / 185.0 * $scale
    $dyBask = ($h * 0.92 - $baskCy) / 185.0 * $scale
    Write-Host "`n=== MelonPult_placeholder.png (${w}x${h}, PPU=185, pivot=(0.5, 0.08), poolScale=0.9984) ==="
    Write-Host ("  Body centroid x={0:F1}px -> world dx from pivot = {1:+0.000;-0.000} wu" -f $bodyCx, $dxBody)
    Write-Host ("  Basket+Melon centroid=({0:F1},{1:F1})px -> world (dx={2:+0.000;-0.000}, dy={3:+0.000;-0.000}) wu" -f $baskCx, $baskCy, $dxBask, $dyBask)
    $bmp.Dispose()
}

Measure-Pool "unity\Assets\Art\Backgrounds\map3_pool_day.jpg" "Map 3 Pool Day" $false
Measure-Pool "unity\Assets\Art\Backgrounds\map4_pool_night.jpg" "Map 4 Pool Night" $true
Measure-Roof "unity\Assets\PvZSymbolZombies\Art\Maps\03_Roof_Day.jpg" "Map 5 Roof Day"
Measure-Roof "unity\Assets\PvZSymbolZombies\Art\Maps\04_Roof_Night.jpg" "Map 5 Roof Night"
Measure-Melon
