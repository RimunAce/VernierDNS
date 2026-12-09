param(
    [switch]$SkipTests,
    [string]$Version = "2.0.0"
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'

if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$cleanNumeric = ($Version -split '[-+]')[0]
$verParts = @($cleanNumeric -split '\.')
while ($verParts.Count -lt 4) {
    $verParts += '0'
}
$assemblyVersion = ($verParts[0..3] -join '.')
if ($assemblyVersion -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw "Invalid Version '$Version'. Expected semantic version such as '1.0.0' or '1.0.0.0'."
}

$assetsDir = Join-Path $root 'assets'
$distDir = Join-Path $root 'dist'
$objDir = Join-Path $root 'obj'
$testsDir = Join-Path $root 'tests'
New-Item -ItemType Directory -Force -Path $assetsDir | Out-Null
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
New-Item -ItemType Directory -Force -Path $objDir | Out-Null

# 1. Generate multi-size PNG-embedded ICO (16, 32, 48, 64, 256) from assets\icon.png (or programmatic fallback)
Add-Type -AssemblyName System.Drawing
$iconPngPath = Join-Path $assetsDir 'icon.png'
$icoPath = Join-Path $assetsDir 'app.ico'
$sizes = @(16, 32, 48, 64, 256)
$pngBlobs = @()

$sourceImage = $null
if (Test-Path $iconPngPath) {
    $sourceImage = [System.Drawing.Image]::FromFile($iconPngPath)
}

try {
    foreach ($sz in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($sz, $sz)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        if ($null -ne $sourceImage) {
            $g.DrawImage($sourceImage, 0, 0, $sz, $sz)
        } else {
            $pad = [float]($sz * 0.06)
            $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($sz - $pad * 2), ($sz - $pad * 2))
            $radius = [float]($sz * 0.22)
            $d = $radius * 2

            $path = New-Object System.Drawing.Drawing2D.GraphicsPath
            $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
            $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
            $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
            $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
            $path.CloseFigure()

            $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(28, 26, 23))
            $g.FillPath($bgBrush, $path)

            $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(245, 158, 11), [Math]::Max(1.0, $sz * 0.05))
            $g.DrawPath($borderPen, $path)

            $cx = [float]($sz * 0.5)
            $cy = [float]($sz * 0.5)
            $arcPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(245, 242, 235), [Math]::Max(1.5, $sz * 0.08))
            $r1 = [float]($sz * 0.30)
            $g.DrawArc($arcPen, ($cx - $r1), ($cy - $r1), ($r1 * 2), ($r1 * 2), 180, 265)
            $r2 = [float]($sz * 0.19)
            $g.DrawArc($arcPen, ($cx - $r2), ($cy - $r2), ($r2 * 2), ($r2 * 2), 180, 220)

            $dotR = [float]($sz * 0.08)
            $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 158, 11))
            $g.FillEllipse($dotBrush, ($cx - $dotR), ($cy - $dotR), ($dotR * 2), ($dotR * 2))

            $dotBrush.Dispose()
            $arcPen.Dispose()
            $borderPen.Dispose()
            $bgBrush.Dispose()
            $path.Dispose()
        }

        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngBlobs += ,($ms.ToArray())

        $ms.Dispose()
        $g.Dispose()
        $bmp.Dispose()
    }
}
finally {
    if ($null -ne $sourceImage) {
        $sourceImage.Dispose()
    }
}

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0) # Reserved
$bw.Write([UInt16]1) # Type: Icon
$bw.Write([UInt16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $blob = $pngBlobs[$i]
    $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($dimByte)
    $bw.Write($dimByte)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$blob.Length)
    $bw.Write([UInt32]$offset)
    $offset += $blob.Length
}
for ($i = 0; $i -lt $pngBlobs.Count; $i++) {
    $bw.Write($pngBlobs[$i])
}
$bw.Flush()
$bw.Dispose()
$fs.Dispose()

Write-Host "Generated icon: $icoPath"

# 2. Generate AssemblyInfo.cs in obj/ for PE version metadata
$safeInfoVersion = $Version.Replace('\', '\\').Replace('"', '\"')
$assemblyInfoPath = Join-Path $objDir 'AssemblyInfo.cs'
$assemblyInfoContent = @"
using System.Reflection;

[assembly: AssemblyTitle("VernierDNS - Windows DNS Control Plane, Benchmark & Inspector")]
[assembly: AssemblyDescription("Windows DNS control plane, policy-based auto-switcher, benchmark, leak test, and inspector")]
[assembly: AssemblyCompany("VernierDNS Contributors")]
[assembly: AssemblyProduct("VernierDNS")]
[assembly: AssemblyCopyright("Copyright (c) 2026 VernierDNS Contributors")]
[assembly: AssemblyVersion("$assemblyVersion")]
[assembly: AssemblyFileVersion("$assemblyVersion")]
[assembly: AssemblyInformationalVersion("$safeInfoVersion")]
"@
[System.IO.File]::WriteAllText($assemblyInfoPath, $assemblyInfoContent, [System.Text.Encoding]::UTF8)

# 3. Compile VernierDNS.exe
$exePath = Join-Path $distDir 'VernierDNS.exe'
$manifestPath = Join-Path $root 'app.manifest'
$srcFiles = @(
    $assemblyInfoPath,
    (Join-Path $root 'src\Models.cs'),
    (Join-Path $root 'src\SettingsStore.cs'),
    (Join-Path $root 'src\DnsWireBenchmark.cs'),
    (Join-Path $root 'src\DnsInspectorService.cs'),
    (Join-Path $root 'src\DnsLeakTestService.cs'),
    (Join-Path $root 'src\NetworkContextService.cs'),
    (Join-Path $root 'src\NetworkDnsManager.cs'),
    (Join-Path $root 'src\ProviderIconRenderer.cs'),
    (Join-Path $root 'src\DarkTheme.cs'),
    (Join-Path $root 'src\AppIconGenerator.cs'),
    (Join-Path $root 'src\SettingsDialog.cs'),
    (Join-Path $root 'src\MainForm.cs'),
    (Join-Path $root 'src\Program.cs')
)

$appArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/warnaserror+',
    "/out:$exePath",
    "/win32manifest:$manifestPath",
    "/win32icon:$icoPath",
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll'
) + $srcFiles

Write-Host "Compiling VernierDNS.exe (version $Version)..."
& $csc @appArgs
if ($LASTEXITCODE -ne 0) {
    throw "VernierDNS.exe compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Built: $exePath"

# 4. Compile & optionally run VernierDNSTests.exe
$testExe = Join-Path $testsDir 'VernierDNSTests.exe'
$testSrc = @(
    (Join-Path $root 'src\Models.cs'),
    (Join-Path $root 'src\SettingsStore.cs'),
    (Join-Path $root 'src\DnsWireBenchmark.cs'),
    (Join-Path $root 'src\DnsInspectorService.cs'),
    (Join-Path $root 'src\DnsLeakTestService.cs'),
    (Join-Path $root 'src\NetworkContextService.cs'),
    (Join-Path $root 'src\NetworkDnsManager.cs'),
    (Join-Path $root 'src\ProviderIconRenderer.cs'),
    (Join-Path $testsDir 'VernierDNSTests.cs')
)

$testArgs = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/optimize+',
    '/warnaserror+',
    "/out:$testExe",
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll'
) + $testSrc

Write-Host "Compiling VernierDNSTests.exe..."
& $csc @testArgs
if ($LASTEXITCODE -ne 0) {
    throw "VernierDNSTests.exe compilation failed with exit code $LASTEXITCODE"
}
Write-Host "Built: $testExe"

if (-not $SkipTests) {
    Write-Host "Running unit and mock-UDP tests..."
    & $testExe
    if ($LASTEXITCODE -ne 0) {
        throw "Tests failed with exit code $LASTEXITCODE"
    }
    Write-Host "Build and all tests succeeded!"
} else {
    Write-Host "Build succeeded (tests skipped via -SkipTests)."
}
