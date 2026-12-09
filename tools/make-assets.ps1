# 生成应用图标素材（内嵌 C# 绘制，规避 PowerShell GDI+ 类型转换问题）
$ErrorActionPreference = 'Stop'
$src = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

public static class TileGen
{
    public static void Make(string path, int w, int h, string layout)
    {
        Color dark = Color.FromArgb(255, 29, 29, 29);
        Color blue = Color.FromArgb(255, 38, 114, 236);

        using (var bmp = new Bitmap(w, h))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            if (layout == "square")
            {
                g.Clear(blue);
                string t = "\u575B"; // 坛
                using (var font = new Font("Microsoft YaHei UI", h * 0.50f, FontStyle.Bold))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(t, font, Brushes.White, new RectangleF(0, 0, w, h), fmt);
                }
            }
            else if (layout == "wide")
            {
                g.Clear(dark);
                using (var b = new SolidBrush(blue)) g.FillRectangle(b, 0, 0, h, h);
                string t = "Discuz\n\u8BBA\u575B\u52A9"; // Discuz\n论坛助手
                using (var font = new Font("Microsoft YaHei UI", h * 0.155f))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(t, font, Brushes.White, new RectangleF(h * 1.12f, 0, w - h * 1.12f, h), fmt);
                }
            }
            else // splash
            {
                g.Clear(dark);
                float sq = Math.Min(w, h) * 0.26f;
                using (var b = new SolidBrush(blue))
                {
                    g.FillRectangle(b, (w - sq) / 2f, h * 0.30f, sq, sq);
                }
                string t = "Discuz \u8BBA\u575B\u52A9\u624B"; // Discuz 论坛助手
                float fs = Math.Min(w, h) * 0.11f;
                using (var font = new Font("Microsoft YaHei UI", fs))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(t, font, Brushes.White, new RectangleF(0, h * 0.30f + sq + fs, w, fs * 2.2f), fmt);
                }
            }

            bmp.Save(path, ImageFormat.Png);
        }
        Console.WriteLine("OK " + path);
    }
}
'@
Add-Type -TypeDefinition $src -ReferencedAssemblies System.Drawing

$root = Split-Path -Parent $PSScriptRoot
foreach ($head in @('DiscuzAssistant.Windows', 'DiscuzAssistant.WindowsPhone')) {
    $assets = Join-Path $root ("src\" + $head + "\Assets")
    [TileGen]::Make((Join-Path $assets 'Logo.png'), 150, 150, 'square')
    [TileGen]::Make((Join-Path $assets 'StoreLogo.png'), 50, 50, 'square')
    [TileGen]::Make((Join-Path $assets 'SmallLogo.png'), 30, 30, 'square')
}
[TileGen]::Make((Join-Path $root 'src\DiscuzAssistant.Windows\Assets\WideLogo.png'), 310, 150, 'wide')
[TileGen]::Make((Join-Path $root 'src\DiscuzAssistant.Windows\Assets\SplashScreen.png'), 620, 300, 'splash')
[TileGen]::Make((Join-Path $root 'src\DiscuzAssistant.WindowsPhone\Assets\SplashScreen.png'), 480, 800, 'splash')
Write-Host 'Assets done.'
