Add-Type -AssemblyName System.Drawing
$inputPath = Join-Path $PSScriptRoot 'eye_preview_open.png'
$outputPath = Join-Path $PSScriptRoot 'suiyue_face_eye_preview.png'
$source = [System.Drawing.Bitmap]::FromFile($inputPath)
try {
    $rect = [System.Drawing.Rectangle]::new(1300, 228, 1080, 600)
    $crop = $source.Clone($rect, $source.PixelFormat)
    try { $crop.Save($outputPath, [System.Drawing.Imaging.ImageFormat]::Png) }
    finally { $crop.Dispose() }
} finally { $source.Dispose() }
