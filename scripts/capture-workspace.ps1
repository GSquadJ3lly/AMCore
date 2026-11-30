param([Parameter(Mandatory)][IntPtr]$Handle, [Parameter(Mandatory)][string]$Output)
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class AMCoreWindowCapture {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
}
'@
$bounds = New-Object AMCoreWindowCapture+Rect
if (-not [AMCoreWindowCapture]::GetWindowRect($Handle, [ref]$bounds)) { throw 'Fensterabmessungen fehlen.' }
$image = New-Object Drawing.Bitmap ($bounds.Right - $bounds.Left), ($bounds.Bottom - $bounds.Top)
try {
    $graphics = [Drawing.Graphics]::FromImage($image)
    try {
        $dc = $graphics.GetHdc()
        try {
            if (-not [AMCoreWindowCapture]::PrintWindow($Handle, $dc, 2)) { throw 'Fensteraufnahme fehlgeschlagen.' }
        } finally { $graphics.ReleaseHdc($dc) }
    } finally { $graphics.Dispose() }
    $image.Save($Output, [Drawing.Imaging.ImageFormat]::Png)
} finally { $image.Dispose() }
