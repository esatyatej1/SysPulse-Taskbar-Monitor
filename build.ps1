# Builds SysPulseSetup.exe with the C# compiler that ships inside Windows. Nothing to download.
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$out = Join-Path $PSScriptRoot 'SysPulseSetup.exe'
$ico = Join-Path $src 'SysPulse.ico'

if (-not (Test-Path $ico)) {
    # Icon: three usage bars in the widget's colours, stored as PNG images inside an .ico file.
    Add-Type -AssemblyName System.Drawing
    $images = foreach ($s in 16, 24, 32, 48, 256) {
        $bmp = New-Object Drawing.Bitmap $s, $s
        $g = [Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = 'AntiAlias'
        $d = [single]($s * 0.36)
        $path = New-Object Drawing.Drawing2D.GraphicsPath
        $path.AddArc(0, 0, $d, $d, 180, 90)
        $path.AddArc($s - $d - 1, 0, $d, $d, 270, 90)
        $path.AddArc($s - $d - 1, $s - $d - 1, $d, $d, 0, 90)
        $path.AddArc(0, $s - $d - 1, $d, $d, 90, 90)
        $path.CloseFigure()
        $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(26, 28, 33))), $path)
        $i = 0
        foreach ($bar in @(@(0.40, 0x5BA8FF), @(0.60, 0x5FD08B), @(0.28, 0xC99AFF))) {
            $c = [Drawing.Color]::FromArgb(255, [Drawing.Color]::FromArgb($bar[1]))
            $h = $s * $bar[0]
            $g.FillRectangle((New-Object Drawing.SolidBrush $c), [single]($s * (0.2 + $i * 0.22)), [single]($s * 0.8 - $h), [single]($s * 0.16), [single]$h)
            $i++
        }
        $g.Dispose()
        $ms = New-Object IO.MemoryStream
        $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
        [pscustomobject]@{ Size = $s; Bytes = $ms.ToArray() }
    }
    $w = New-Object IO.BinaryWriter ([IO.File]::Create($ico))
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
    $offset = 6 + 16 * $images.Count
    foreach ($im in $images) {
        $b = [byte]($im.Size % 256)
        $w.Write($b); $w.Write($b); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$im.Bytes.Length); $w.Write([uint32]$offset)
        $offset += $im.Bytes.Length
    }
    foreach ($im in $images) { $w.Write([byte[]]$im.Bytes) }
    $w.Close()
}

$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /warn:4 "/out:$out" "/win32icon:$ico" "/win32manifest:$src\app.manifest" `
    "/lib:$fw,$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll `
    /r:System.Core.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll "$src\SysPulse.cs" "$src\Ui.cs" "$src\Saver.cs" "$src\Wallpaper.cs" "$src\Silicon.cs" "$src\Look.cs" "$src\Lights.cs" "$src\Tint.cs"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
"Built $out ($([math]::Round((Get-Item $out).Length / 1KB)) KB)"
