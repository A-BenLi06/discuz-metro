# 生成应用图标素材（内嵌 C# GDI+ 矢量几何绘制，抗锯齿且无截断）
$ErrorActionPreference = 'Stop'
$src = @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

public static class TileGen
{
    private static void DrawForumEmblem(Graphics g, float cx, float cy, float size)
    {
        float w = size * 0.56f;
        float h = size * 0.40f;
        float x = cx - w / 2f;
        float y = cy - h / 2f - size * 0.04f;
        float tail = size * 0.14f;

        using (var path = new GraphicsPath())
        {
            // 纯正 Metro 锐利直角对话气泡
            path.AddLines(new PointF[]
            {
                new PointF(x, y),
                new PointF(x + w, y),
                new PointF(x + w, y + h),
                new PointF(x + w * 0.36f, y + h),
                new PointF(x + w * 0.14f, y + h + tail),
                new PointF(x + w * 0.16f, y + h),
                new PointF(x, y + h)
            });
            path.CloseFigure();

            g.FillPath(Brushes.White, path);
        }

        // 气泡内部两条锐利水平话题条（大尺寸下清晰可见）
        if (size >= 40)
        {
            Color blue = Color.FromArgb(255, 0, 114, 198);
            float barH = Math.Max(2.2f, size * 0.055f);
            float lx = x + w * 0.16f;
            using (var b = new SolidBrush(blue))
            {
                g.FillRectangle(b, lx, y + h * 0.28f, w * 0.68f, barH);
                g.FillRectangle(b, lx, y + h * 0.56f, w * 0.44f, barH);
            }
        }
    }

    public static void Make(string path, int w, int h, string layout)
    {
        Color dark = Color.FromArgb(255, 29, 29, 29);
        Color blue = Color.FromArgb(255, 0, 114, 198);
        Color metroTint = Color.FromArgb(255, 77, 166, 255);
        Color muted = Color.FromArgb(255, 153, 153, 153);

        using (var bmp = new Bitmap(w, h))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            if (layout == "square")
            {
                g.Clear(blue);
                DrawForumEmblem(g, w / 2f, h / 2f, Math.Min(w, h));
            }
            else if (layout == "wide")
            {
                g.Clear(dark);
                using (var b = new SolidBrush(blue)) g.FillRectangle(b, 0, 0, h, h);
                DrawForumEmblem(g, h / 2f, h / 2f, h);

                float tx = h + 12f;
                float tw = w - tx - 8f;
                using (var fontTitle = new Font("Microsoft YaHei UI", h * 0.132f, FontStyle.Regular))
                using (var fontSub = new Font("Segoe UI", h * 0.125f, FontStyle.Bold))
                using (var subBrush = new SolidBrush(metroTint))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near })
                {
                    g.DrawString("\u8BBA\u575B\u52A9\u624B", fontTitle, Brushes.White, new RectangleF(tx, h * 0.29f, tw, h * 0.30f), fmt);
                    g.DrawString("METRO", fontSub, subBrush, new RectangleF(tx + 1f, h * 0.54f, tw, h * 0.26f), fmt);
                }
            }
            else // splash
            {
                g.Clear(dark);
                float minDim = Math.Min(w, h);
                float sq = minDim * 0.28f;
                float sqX = (w - sq) / 2f;
                float sqY = h * 0.24f;
                using (var b = new SolidBrush(blue))
                {
                    g.FillRectangle(b, sqX, sqY, sq, sq);
                }
                DrawForumEmblem(g, sqX + sq / 2f, sqY + sq / 2f, sq);

                float fs = Math.Max(20f, minDim * 0.095f);
                float subFs = Math.Max(12f, fs * 0.48f);
                using (var font = new Font("Microsoft YaHei UI", fs, FontStyle.Regular))
                using (var subFont = new Font("Segoe UI", subFs, FontStyle.Regular))
                using (var mutedBrush = new SolidBrush(muted))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
                {
                    float titleY = sqY + sq + fs * 0.75f;
                    g.DrawString("\u8BBA\u575B\u52A9\u624BMetro", font, Brushes.White, new RectangleF(0, titleY, w, fs * 1.6f), fmt);
                    g.DrawString("Discuz! X  \u00B7  Discourse", subFont, mutedBrush, new RectangleF(0, titleY + fs * 1.55f, w, subFs * 1.8f), fmt);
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
    [TileGen]::Make((Join-Path $assets 'WideLogo.png'), 310, 150, 'wide')
}
[TileGen]::Make((Join-Path $root 'src\DiscuzAssistant.Windows\Assets\SplashScreen.png'), 620, 300, 'splash')
[TileGen]::Make((Join-Path $root 'src\DiscuzAssistant.WindowsPhone\Assets\SplashScreen.png'), 620, 300, 'splash')
Write-Host 'Assets done.'
