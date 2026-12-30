<#
  Medya Oynatıcı - derleme betiği (Windows 10/11, 64 bit).
  build.bat bu betiği çalıştırır. Sonuç "dist" klasörüne yazılır:
    MedyaOynatici-Setup.exe     kurulum programı (Program Files'a kurar, kısayol + varsayılan uygulama kaydı + kaldırma)
    MedyaOynatici-Portable.exe  tek dosya taşınabilir sürüm (motor exe'nin içinde, ayarlar exe'nin yanında)

  Gerekenler: Windows ile gelen .NET Framework 4.x C# derleyicisi (csc.exe) ve ilk seferde internet
  (oynatıcı motoru libmpv-2.dll indirilir; isterseniz kendiniz "build\libmpv-2.dll" olarak koyabilirsiniz).
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$Root    = Split-Path -Parent $MyInvocation.MyCommand.Path
$Build   = Join-Path $Root 'build'
$Dist    = Join-Path $Root 'dist'
$ExeName = 'MedyaOynatici.exe'

function Step([string]$t) { Write-Host ''; Write-Host "== $t" -ForegroundColor Cyan }

# $subtitle = $true draws the icon of subtitle files: the same frame and screen, with the word SRT instead of the play triangle.
function New-AppIcon([string]$path, [bool]$subtitle = $false) {
    Add-Type -AssemblyName System.Drawing
    $bmp = New-Object System.Drawing.Bitmap 256, 256
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $frame  = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(40, 40, 44))
    $screen = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(22, 24, 32))
    $play   = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(76, 194, 255))
    $track  = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 255, 255, 255))
    $edge   = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(120, 120, 126)), 6
    $g.FillRectangle($frame, 20, 40, 216, 176)
    $g.DrawRectangle($edge, 20, 40, 216, 176)
    $g.FillRectangle($screen, 34, 54, 188, 118)
    if ($subtitle) {
        # the word SRT, as large as the screen allows and centred in it (drawn as an outline path so the centring is exact at every size)
        $text = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
        $fam = 'Segoe UI Black'
        if (-not (New-Object System.Drawing.Text.InstalledFontCollection).Families.Name.Contains($fam)) { $fam = 'Arial Black' }
        if (-not (New-Object System.Drawing.Text.InstalledFontCollection).Families.Name.Contains($fam)) { $fam = 'Arial' }
        $ff = New-Object System.Drawing.FontFamily $fam
        $sf = [System.Drawing.StringFormat]::GenericTypographic
        $probe = New-Object System.Drawing.Drawing2D.GraphicsPath
        $probe.AddString('SRT', $ff, [int][System.Drawing.FontStyle]::Bold, 100, (New-Object System.Drawing.PointF 0, 0), $sf)
        $pb = $probe.GetBounds()
        $scale = [Math]::Min(176 / $pb.Width, 100 / $pb.Height)
        $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $gp.AddString('SRT', $ff, [int][System.Drawing.FontStyle]::Bold, [single](100 * $scale), (New-Object System.Drawing.PointF 0, 0), $sf)
        $b = $gp.GetBounds()
        $m = New-Object System.Drawing.Drawing2D.Matrix
        $m.Translate([single](128 - ($b.X + $b.Width / 2)), [single](113 - ($b.Y + $b.Height / 2)))   # centre of the screen (34..222, 54..172)
        $gp.Transform($m)
        $g.FillPath($text, $gp)
    } else {
        $g.FillPolygon($play, [System.Drawing.Point[]]@((New-Object System.Drawing.Point 108,84), (New-Object System.Drawing.Point 108,142), (New-Object System.Drawing.Point 156,113)))
    }
    $g.FillRectangle($track, 40, 188, 176, 8)
    $g.FillRectangle($play, 40, 188, 84, 8)
    $g.Dispose()
    # In the large views Explorer shows video thumbnails wide, low and resting on the bottom edge. The subtitle icon takes the
    # same shape there (64 px and up); the small sizes keep the fuller drawing, which stays readable.
    $wide = $null
    if ($subtitle) {
        $wide = New-Object System.Drawing.Bitmap 256, 256
        $wg = [System.Drawing.Graphics]::FromImage($wide)
        $wg.SmoothingMode = 'AntiAlias'
        $wg.Clear([System.Drawing.Color]::Transparent)
        $wg.FillRectangle($frame, 8, 114, 240, 134)
        $wg.DrawRectangle($edge, 8, 114, 240, 134)
        $wg.FillRectangle($screen, 20, 126, 216, 94)
        $ws = [Math]::Min(150 / $pb.Width, 62 / $pb.Height)
        $wp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $wp.AddString('SRT', $ff, [int][System.Drawing.FontStyle]::Bold, [single](100 * $ws), (New-Object System.Drawing.PointF 0, 0), $sf)
        $r = $wp.GetBounds()
        $wm = New-Object System.Drawing.Drawing2D.Matrix
        $wm.Translate([single](128 - ($r.X + $r.Width / 2)), [single](173 - ($r.Y + $r.Height / 2)))
        $wp.Transform($wm)
        $wg.FillPath($text, $wp)
        $wg.FillRectangle($track, 24, 230, 208, 8)
        $wg.FillRectangle($play, 24, 230, 96, 8)
        $wg.Dispose()
    }
    # one .ico with several sizes (16 - 256 px): Explorer picks the one that fits (list view, small / large icons), so it never shows a blurry or empty icon
    $sizes = 16, 24, 32, 48, 64, 128, 256
    $pngs = @()
    foreach ($sz in $sizes) {
        $small = New-Object System.Drawing.Bitmap $sz, $sz
        $sg = [System.Drawing.Graphics]::FromImage($small)
        $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $sg.SmoothingMode = 'AntiAlias'
        $sg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $sg.Clear([System.Drawing.Color]::Transparent)
        $from = if ($wide -and $sz -ge 64) { $wide } else { $bmp }
        $sg.DrawImage($from, 0, 0, $sz, $sz)
        $sg.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $small.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngs += , $ms.ToArray()
        $small.Dispose(); $ms.Dispose()
    }
    $fs = [System.IO.File]::Create($path)
    $bw = New-Object System.IO.BinaryWriter $fs
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
        $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
        $bw.Write([uint16]1); $bw.Write([uint16]32)
        $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$offset)
        $offset += $pngs[$i].Length
    }
    foreach ($png in $pngs) { $bw.Write($png) }
    $bw.Close(); $bmp.Dispose()
    if ($wide) { $wide.Dispose() }
}

# The player engine is libmpv (the library of the mpv player). It is not part of the source: it is downloaded
# from the public build page of its maintainers (github.com/shinchiro/mpv-winbuild-cmake) and only the DLL is kept.
function Get-Engine([string]$dll) {
    if (Test-Path $dll) { Write-Host 'Oynatıcı motoru (libmpv-2.dll) zaten var.'; return }
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Write-Host 'Oynatıcı motoru indiriliyor (libmpv, yaklaşık 30 MB) ...'

    # "engine-surum.txt" next to this script (one line, a release tag such as 20261201) pins the engine version; without it the newest is taken
    $pin = Join-Path $Root 'engine-surum.txt'
    if (Test-Path $pin) {
        $tag = (Get-Content $pin -Raw).Trim()
        Write-Host "Sabitlenmis motor surumu: $tag"
    } else {
        $req = [System.Net.HttpWebRequest]::Create('https://github.com/shinchiro/mpv-winbuild-cmake/releases/latest')
        $req.AllowAutoRedirect = $false
        $resp = $req.GetResponse()
        $loc = $resp.Headers['Location']
        $resp.Close()
        $tag = $loc.Substring($loc.LastIndexOf('/') + 1)
    }

    $html = (Invoke-WebRequest -UseBasicParsing "https://github.com/shinchiro/mpv-winbuild-cmake/releases/expanded_assets/$tag").Content
    $m = [regex]::Match($html, 'href="(/shinchiro/mpv-winbuild-cmake/releases/download/[^"]+/mpv-dev-x86_64-\d[^"]*\.7z)"')
    if (-not $m.Success) { throw 'libmpv indirme bağlantısı bulunamadı. İnternet bağlantınızı kontrol edin.' }
    $url = 'https://github.com' + $m.Groups[1].Value

    $tmp = Join-Path $env:TEMP 'medyaoynatici-engine'
    New-Item -ItemType Directory -Force $tmp | Out-Null
    $arc = Join-Path $tmp 'mpv-dev.7z'
    Invoke-WebRequest -UseBasicParsing $url -OutFile $arc

    # only the DLL is extracted: Windows' own tar can read 7z; if not, the small official 7-Zip console program is fetched
    try { & tar.exe -xf $arc -C $tmp libmpv-2.dll 2>$null } catch { }
    if (-not (Test-Path (Join-Path $tmp 'libmpv-2.dll'))) {
        Write-Host '7-Zip (7zr.exe) indiriliyor ...'
        $z = Join-Path $tmp '7zr.exe'
        Invoke-WebRequest -UseBasicParsing 'https://www.7-zip.org/a/7zr.exe' -OutFile $z
        & $z e -y "-o$tmp" $arc libmpv-2.dll | Out-Null
    }
    if (-not (Test-Path (Join-Path $tmp 'libmpv-2.dll'))) { throw 'libmpv-2.dll arşivden çıkarılamadı.' }
    Copy-Item (Join-Path $tmp 'libmpv-2.dll') $dll -Force
    [System.IO.File]::WriteAllText(($dll + '.tag'), $tag)   # version of the built-in engine: the weekly update check compares with it
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "Oynatıcı motoru hazır ($tag)." -ForegroundColor Green
}

function Invoke-Csc([string[]]$csArgs) {
    & $script:csc @csArgs
    if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız oldu (yukarıdaki hatalara bakın).' }
}

# ------------------------------------------------------------------ main
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw 'csc.exe (64 bit .NET Framework 4.x) bulunamadı. 64 bit Windows gerekir.' }

New-Item -ItemType Directory -Force $Build, $Dist | Out-Null
$ico    = Join-Path $Build 'medya-oynatici.ico'
$engine = Join-Path $Build 'libmpv-2.dll'
$refs   = '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
          '/r:System.Web.Extensions.dll', '/r:System.Security.dll'
$common = '/nologo', '/codepage:65001', '/optimize+', '/debug-', '/unsafe', '/platform:x64', '/target:winexe', "/win32icon:$ico"
$src    = @(Get-ChildItem (Join-Path $Root 'src') -Filter *.cs | ForEach-Object { $_.FullName })

Step 'Simge'
New-AppIcon $ico
$subIco = Join-Path $Build 'altyazi.ico'
New-AppIcon $subIco $true

Step 'Oynatıcı motoru'
Get-Engine $engine
if (-not (Test-Path (Join-Path $env:WINDIR 'System32\vulkan-1.dll'))) {
    Write-Host 'UYARI: vulkan-1.dll bulunamadı (ekran kartı sürücüsüyle gelir). Sürücü güncel değilse oynatıcı açılmaz.' -ForegroundColor Yellow
}

# 7zr.exe (official 7-Zip console program) goes into the program: it unpacks the engine downloads of the weekly update check
$sevenZr = Join-Path $Build '7zr.exe'
if (-not (Test-Path $sevenZr)) {
    Write-Host '7-Zip (7zr.exe) indiriliyor ...'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing 'https://www.7-zip.org/a/7zr.exe' -OutFile $sevenZr
}
$engineRes = @("/resource:$sevenZr,7zr.exe")
if (Test-Path ($engine + '.tag')) { $engineRes += ('/resource:' + $engine + '.tag,engine.tag') }

Step 'OpenSubtitles anahtarı'
# The program's own OpenSubtitles.com API key goes into the exe (like MPC-HC / K-Lite do); users then only log in.
# Put the key into "opensubtitles-anahtar.txt" next to build.bat (one line). Lines starting with # are ignored.
$keyFile = Join-Path $Root 'opensubtitles-anahtar.txt'
$keyRes  = @()
$key = ''
if (Test-Path $keyFile) { $key = (Get-Content $keyFile -Encoding UTF8 | Where-Object { $_.Trim() -ne '' -and -not $_.Trim().StartsWith('#') } | Select-Object -First 1) }
if ($key) {
    $keyOut = Join-Path $Build 'os.key'
    [System.IO.File]::WriteAllText($keyOut, $key.Trim(), (New-Object System.Text.UTF8Encoding $false))
    $keyRes = @("/resource:$keyOut,os.key")
    Write-Host 'Anahtar exe içine eklenecek.' -ForegroundColor Green
} else {
    Write-Host 'Bilgi: opensubtitles-anahtar.txt boş. API anahtarı programın giriş penceresinden girilecek.' -ForegroundColor Yellow
}

Step 'Oynatıcı derleniyor'
Invoke-Csc ($common + $refs + $keyRes + $engineRes + @("/out:$Build\$ExeName", "/win32manifest:$Root\src\app.manifest") + $src)

Step 'Kaldırma programı derleniyor'
$setupSrc = Join-Path $Root 'setup\Setup.cs'
$setupRefs = '/r:System.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.IO.Compression.dll'
Invoke-Csc ($common + $setupRefs + @("/out:$Build\uninstall.exe", "/win32manifest:$Root\setup\setup.manifest", $setupSrc))

Step 'Kurulum paketi hazırlanıyor'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$stage = Join-Path $Build 'payload'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "$Build\$ExeName", $engine, "$Build\uninstall.exe", $subIco $stage
# Icaros (Explorer thumbnails for mkv): its files are part of the program, the setup copies and registers them
if (Test-Path (Join-Path $Root 'redist\Icaros')) { Copy-Item (Join-Path $Root 'redist\Icaros') (Join-Path $stage 'Icaros') -Recurse }
$zip = Join-Path $Build 'payload.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Step 'Kurulum programı derleniyor'
Invoke-Csc ($common + $setupRefs + @("/out:$Dist\MedyaOynatici-Setup.exe", "/win32manifest:$Root\setup\setup.manifest",
                                     "/resource:$zip,payload.zip", $setupSrc))

Step 'Taşınabilir sürüm derleniyor'
$gz = Join-Path $Build 'libmpv.gz'
$in = [System.IO.File]::OpenRead($engine)
$out = [System.IO.File]::Create($gz)
$gzs = New-Object System.IO.Compression.GZipStream($out, [System.IO.Compression.CompressionLevel]::Optimal)
$in.CopyTo($gzs)
$gzs.Close(); $out.Close(); $in.Close()
Invoke-Csc ($common + $refs + $keyRes + $engineRes + @('/define:PORTABLE', "/out:$Dist\MedyaOynatici-Portable.exe", "/win32manifest:$Root\src\app.manifest",
                                "/resource:$gz,libmpv.gz") + $src)

Step 'Bitti'
Get-ChildItem $Dist -Filter *.exe | ForEach-Object { Write-Host ('  {0}  ({1:N1} MB)' -f $_.FullName, ($_.Length / 1MB)) -ForegroundColor Green }
