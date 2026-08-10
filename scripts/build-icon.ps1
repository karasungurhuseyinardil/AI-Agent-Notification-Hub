<#
.SYNOPSIS
    Uygulama simgesini (atn.ico) üretir.

.DESCRIPTION
    Simge depoya ikili olarak işleniyor; bu script onu yeniden üretmek içindir. Tasarımı
    değiştirmek isteyen çizim kodunu düzenleyip yeniden çalıştırır.

    Tasarım: koyu yuvarlatılmış kare üzerine sıcak turuncu bir çan ve iki sinyal yayı.
    Çan "bildirim", yaylar "telefona gidiyor" demek. Marka işareti taklidi değildir;
    yalnızca palet sıcak tonlardadır.

    16 pikselde okunabilirlik gözetildi: ince detay yok, gövde kalın, kontrast yüksek.

.PARAMETER OutputPath
    Üretilecek .ico dosyası. Varsayılan: backend/src/AiTaskNotifier.Api/atn.ico

.PARAMETER PreviewPath
    Ek olarak 256 piksellik bir PNG önizleme yazar (tasarımı gözle kontrol etmek için).
#>
[CmdletBinding()]
param(
    [string]$OutputPath,
    [string]$PreviewPath
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$repo = Split-Path $PSScriptRoot -Parent
if (-not $OutputPath) { $OutputPath = Join-Path $repo 'backend/src/AiTaskNotifier.Api/atn.ico' }

# Renkler tek yerde: panelin koyu temasıyla aynı aileden.
$backgroundTop = [Drawing.Color]::FromArgb(255, 38, 33, 30)
$backgroundBottom = [Drawing.Color]::FromArgb(255, 24, 21, 19)
$markTop = [Drawing.Color]::FromArgb(255, 245, 166, 95)
$markBottom = [Drawing.Color]::FromArgb(255, 214, 106, 47)

<#
.SYNOPSIS
    Simgeyi verilen kenar uzunluğunda çizer.
.DESCRIPTION
    Tüm ölçüler kenar uzunluğuna oranlı; böylece her boyut ayrı ayrı elden geçirilmeden
    aynı görünür. Küçük boyutlarda ayrı çizim yapmak yerine 256'da çizip yüksek kaliteli
    küçültme yapmıyoruz: doğrudan hedef boyutta çizmek 16-32 pikselde çok daha net sonuç
    veriyor.
#>
function New-IconBitmap([int]$Size) {
    $bitmap = New-Object Drawing.Bitmap($Size, $Size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)

    try {
        $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([Drawing.Color]::Transparent)

        $s = [double]$Size

        # --- Zemin: yuvarlatılmış kare ---
        $radius = $s * 0.22
        $bg = New-Object Drawing.Drawing2D.GraphicsPath
        $bg.AddArc(0, 0, $radius * 2, $radius * 2, 180, 90)
        $bg.AddArc($s - $radius * 2, 0, $radius * 2, $radius * 2, 270, 90)
        $bg.AddArc($s - $radius * 2, $s - $radius * 2, $radius * 2, $radius * 2, 0, 90)
        $bg.AddArc(0, $s - $radius * 2, $radius * 2, $radius * 2, 90, 90)
        $bg.CloseFigure()

        $bgBrush = New-Object Drawing.Drawing2D.LinearGradientBrush(
            (New-Object Drawing.PointF(0, 0)),
            (New-Object Drawing.PointF($s, $s)),
            $backgroundTop, $backgroundBottom)

        $g.FillPath($bgBrush, $bg)
        $bgBrush.Dispose()
        $bg.Dispose()

        $markBrush = New-Object Drawing.Drawing2D.LinearGradientBrush(
            (New-Object Drawing.PointF(0, $s * 0.2)),
            (New-Object Drawing.PointF(0, $s * 0.85)),
            $markTop, $markBottom)

        # --- Çan ---
        # Gövde: üstte kubbe, aşağı doğru hafif genişleyen etek.
        $cx = $s * 0.46
        $domeTop = $s * 0.30
        $domeWidth = $s * 0.30
        $skirtWidth = $s * 0.46
        $skirtBottom = $s * 0.63

        $bell = New-Object Drawing.Drawing2D.GraphicsPath
        $bell.AddArc(
            [single]($cx - $domeWidth / 2), [single]$domeTop,
            [single]$domeWidth, [single]$domeWidth,
            180, 180)
        $bell.AddLine(
            [single]($cx + $domeWidth / 2), [single]($domeTop + $domeWidth / 2),
            [single]($cx + $skirtWidth / 2), [single]$skirtBottom)
        $bell.AddLine(
            [single]($cx + $skirtWidth / 2), [single]$skirtBottom,
            [single]($cx - $skirtWidth / 2), [single]$skirtBottom)
        $bell.CloseFigure()

        $g.FillPath($markBrush, $bell)
        $bell.Dispose()

        # Tepe düğmesi.
        $knob = $s * 0.09
        $g.FillEllipse($markBrush, [single]($cx - $knob / 2), [single]($domeTop - $knob * 0.75), [single]$knob, [single]$knob)

        # Alt çubuk: çanın ağzı. Yuvarlak uçlu kalın çizgi olarak.
        $barPen = New-Object Drawing.Pen($markBrush, [single]($s * 0.075))
        $barPen.StartCap = [Drawing.Drawing2D.LineCap]::Round
        $barPen.EndCap = [Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($barPen,
            [single]($cx - $skirtWidth / 2 - $s * 0.02), [single]($skirtBottom + $s * 0.035),
            [single]($cx + $skirtWidth / 2 + $s * 0.02), [single]($skirtBottom + $s * 0.035))
        $barPen.Dispose()

        # Tokmak.
        $clapper = $s * 0.11
        $g.FillEllipse($markBrush, [single]($cx - $clapper / 2), [single]($skirtBottom + $s * 0.075), [single]$clapper, [single]$clapper)

        # --- Sinyal yayları ---
        # Sağ üstte iki yay: bildirimin telefona gittiğini anlatır. 16 pikselde bunlar
        # lekeye dönüşmesin diye kalınlık orana bağlı ve yalnızca iki yay var.
        $arcPen = New-Object Drawing.Pen($markBrush, [single]($s * 0.055))
        $arcPen.StartCap = [Drawing.Drawing2D.LineCap]::Round
        $arcPen.EndCap = [Drawing.Drawing2D.LineCap]::Round

        # Öğeler ayrı ayrı parantezli: PowerShell'de virgül çarpmadan daha sıkı bağlar,
        # `$s * 0.16, $s * 0.27` ifadesi `(0.16, $s)` dizisini çarpmaya kalkar.
        foreach ($r in @(($s * 0.16), ($s * 0.27))) {
            $g.DrawArc($arcPen,
                [single]($s * 0.70 - $r), [single]($s * 0.42 - $r),
                [single]($r * 2), [single]($r * 2),
                -60, 90)
        }

        $arcPen.Dispose()
        $markBrush.Dispose()
    }
    finally {
        $g.Dispose()
    }

    return $bitmap
}

# Windows Explorer, görev çubuğu ve Alt+Tab farklı boyutlar ister; hepsini gömüyoruz.
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$images = @()

foreach ($size in $sizes) {
    $bitmap = New-IconBitmap $size
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)

    if ($PreviewPath -and $size -eq 256) {
        $bitmap.Save($PreviewPath, [Drawing.Imaging.ImageFormat]::Png)
    }

    $images += [pscustomobject]@{ Size = $size; Bytes = $stream.ToArray() }

    $stream.Dispose()
    $bitmap.Dispose()
}

# --- ICO kabı ---
# Her girdi PNG olarak gömülüyor (Vista ve sonrası destekler); BMP'ye çevirmek gereksiz
# yere dosyayı büyütür ve saydamlık maskesi yönetmeyi gerektirir.
$directory = Split-Path $OutputPath -Parent
if ($directory -and -not (Test-Path $directory)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

$output = [IO.File]::Open($OutputPath, [IO.FileMode]::Create, [IO.FileAccess]::Write)
$writer = New-Object IO.BinaryWriter($output)

try {
    $writer.Write([uint16]0)                 # ayrılmış
    $writer.Write([uint16]1)                 # tip: 1 = simge
    $writer.Write([uint16]$images.Count)

    # Görüntü verisi dizinden hemen sonra başlar: 6 bayt başlık + girdi başına 16 bayt.
    $offset = 6 + (16 * $images.Count)

    foreach ($image in $images) {
        # 256 piksel bu alanda 0 olarak kodlanır (tek bayt 255'e kadar sayabiliyor).
        $dimension = if ($image.Size -ge 256) { 0 } else { $image.Size }

        $writer.Write([byte]$dimension)      # genişlik
        $writer.Write([byte]$dimension)      # yükseklik
        $writer.Write([byte]0)               # palet rengi yok
        $writer.Write([byte]0)               # ayrılmış
        $writer.Write([uint16]1)             # renk düzlemi
        $writer.Write([uint16]32)            # piksel başına bit
        $writer.Write([uint32]$image.Bytes.Length)
        $writer.Write([uint32]$offset)

        $offset += $image.Bytes.Length
    }

    foreach ($image in $images) {
        $writer.Write($image.Bytes)
    }
}
finally {
    $writer.Dispose()
    $output.Dispose()
}

$sizeKb = [math]::Round((Get-Item $OutputPath).Length / 1KB, 1)
Write-Host "Simge yazildi: $OutputPath ($sizeKb KB, $($images.Count) boyut)"
if ($PreviewPath) { Write-Host "Onizleme: $PreviewPath" }
