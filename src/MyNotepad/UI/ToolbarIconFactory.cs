using System.Drawing.Drawing2D;
using MyNotepad.Services;

namespace MyNotepad.UI;

public enum ToolbarIconKind
{
    NewFile,
    OpenFile,
    Save,
    SaveAll,
    Undo,
    Redo,
    Find,
    Replace,
    WordWrap,
    Favorites,
    DisplayModeDark,
    DisplayModeLight
}

public static class ToolbarIconFactory
{
    public static Bitmap Create(ToolbarIconKind kind, ThemePalette palette, int size = 18)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        var scale = size / 18f;
        g.ScaleTransform(scale, scale);

        var fg = palette.TextPrimary;
        var accent = palette.TabAccent;

        using var pen = new Pen(fg, 1.5f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var accentPen = new Pen(accent, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var brush = new SolidBrush(fg);
        using var accentBrush = new SolidBrush(accent);

        switch (kind)
        {
            case ToolbarIconKind.NewFile:
                // Page outline with folded corner
                g.DrawPolygon(pen, [new PointF(3.5f, 2f), new PointF(10.5f, 2f), new PointF(14.5f, 6f), new PointF(14.5f, 16f), new PointF(3.5f, 16f)]);
                g.DrawLines(pen, [new PointF(10.5f, 2f), new PointF(10.5f, 6f), new PointF(14.5f, 6f)]);
                // Accent plus sign
                g.DrawLine(accentPen, 9f, 9f, 9f, 13.5f);
                g.DrawLine(accentPen, 6.75f, 11.25f, 11.25f, 11.25f);
                break;

            case ToolbarIconKind.OpenFile:
                // Classic folder shape
                g.DrawPolygon(pen, [
                    new PointF(2f, 4.5f), new PointF(7f, 4.5f), new PointF(8.5f, 6.5f),
                    new PointF(15.5f, 6.5f), new PointF(15.5f, 14.5f), new PointF(2f, 14.5f)
                ]);
                g.DrawLine(accentPen, 2.5f, 9f, 15f, 9f);
                break;

            case ToolbarIconKind.Save:
                // Floppy disk
                g.DrawPolygon(pen, [new PointF(2.5f, 2.5f), new PointF(13f, 2.5f), new PointF(15.5f, 5f), new PointF(15.5f, 15.5f), new PointF(2.5f, 15.5f)]);
                g.DrawRectangle(accentPen, 5.5f, 2.5f, 6f, 4.5f);
                g.DrawRectangle(pen, 5f, 10.5f, 8f, 5f);
                break;

            case ToolbarIconKind.SaveAll:
                // Back disk offset
                g.DrawLines(pen, [new PointF(5.5f, 2f), new PointF(14f, 2f), new PointF(16f, 4f), new PointF(16f, 13f)]);
                // Front disk
                g.DrawPolygon(pen, [new PointF(2f, 4.5f), new PointF(11.5f, 4.5f), new PointF(13.5f, 6.5f), new PointF(13.5f, 16f), new PointF(2f, 16f)]);
                g.DrawRectangle(accentPen, 4.5f, 4.5f, 5f, 3.8f);
                g.DrawRectangle(pen, 4.5f, 11.5f, 6.5f, 4.5f);
                break;

            case ToolbarIconKind.Undo:
                // Curved arrow pointing left
                g.DrawArc(pen, 4.5f, 6.5f, 10f, 8f, 270, 180);
                g.DrawLine(pen, 9.5f, 6.5f, 3.5f, 6.5f);
                g.DrawLines(accentPen, [new PointF(6.5f, 3.5f), new PointF(3f, 6.5f), new PointF(6.5f, 9.5f)]);
                break;

            case ToolbarIconKind.Redo:
                // Curved arrow pointing right
                g.DrawArc(pen, 3.5f, 6.5f, 10f, 8f, 90, 180);
                g.DrawLine(pen, 8.5f, 6.5f, 14.5f, 6.5f);
                g.DrawLines(accentPen, [new PointF(11.5f, 3.5f), new PointF(15f, 6.5f), new PointF(11.5f, 9.5f)]);
                break;

            case ToolbarIconKind.Find:
                // Magnifying glass
                g.DrawEllipse(pen, 3f, 3f, 8.5f, 8.5f);
                g.DrawLine(accentPen, 10.5f, 10.5f, 15.2f, 15.2f);
                break;

            case ToolbarIconKind.Replace:
                // Swap / replace bidirectional arrows
                g.DrawLine(pen, 3f, 6f, 14.5f, 6f);
                g.DrawLines(accentPen, [new PointF(11.5f, 3.2f), new PointF(14.8f, 6f), new PointF(11.5f, 8.8f)]);
                g.DrawLine(pen, 15f, 12f, 3.5f, 12f);
                g.DrawLines(accentPen, [new PointF(6.5f, 9.2f), new PointF(3.2f, 12f), new PointF(6.5f, 14.8f)]);
                break;

            case ToolbarIconKind.WordWrap:
                // Text lines + wrap return arrow
                g.DrawLine(pen, 2.5f, 4f, 15.5f, 4f);
                g.DrawLine(pen, 2.5f, 8.5f, 12.5f, 8.5f);
                g.DrawArc(accentPen, 10.5f, 8.5f, 4.5f, 5f, 270, 180);
                g.DrawLine(accentPen, 12.5f, 13.5f, 8f, 13.5f);
                g.DrawLines(accentPen, [new PointF(10f, 11.5f), new PointF(7.5f, 13.5f), new PointF(10f, 15.5f)]);
                g.DrawLine(pen, 2.5f, 13.5f, 5.5f, 13.5f);
                break;

            case ToolbarIconKind.Favorites:
                // 5-point star for favorite file links
                var starPts = new PointF[10];
                for (var i = 0; i < 10; i++)
                {
                    var r = i % 2 == 0 ? 6.8f : 3.0f;
                    var angle = -Math.PI / 2.0 + i * Math.PI / 5.0;
                    starPts[i] = new PointF(9f + (float)(Math.Cos(angle) * r), 9.4f + (float)(Math.Sin(angle) * r));
                }
                g.FillPolygon(accentBrush, starPts);
                g.DrawPolygon(pen, starPts);
                break;

            case ToolbarIconKind.DisplayModeDark:
                // Sun icon (click to switch to Light mode)
                g.DrawEllipse(accentPen, 6f, 6f, 6f, 6f);
                for (var i = 0; i < 8; i++)
                {
                    var angle = i * Math.PI / 4.0;
                    var x1 = 9f + (float)(Math.Cos(angle) * 4.8);
                    var y1 = 9f + (float)(Math.Sin(angle) * 4.8);
                    var x2 = 9f + (float)(Math.Cos(angle) * 6.8);
                    var y2 = 9f + (float)(Math.Sin(angle) * 6.8);
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
                break;

            case ToolbarIconKind.DisplayModeLight:
                // Crescent moon icon (click to switch to Dark mode)
                using (var path = new GraphicsPath())
                {
                    path.AddArc(3.2f, 3.2f, 11.6f, 11.6f, 40, 260);
                    path.AddArc(6.4f, 2.8f, 9.2f, 9.2f, 240, -170);
                    path.CloseFigure();
                    g.FillPath(accentBrush, path);
                    g.DrawPath(pen, path);
                }
                break;
        }

        return bmp;
    }

    public static Bitmap CreateColorSwatch(Color swatchColor, Color borderColor, int size = 14)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var fill = new SolidBrush(swatchColor);
        using var border = new Pen(borderColor, 1f);
        g.FillEllipse(fill, 1.5f, 1.5f, size - 3f, size - 3f);
        g.DrawEllipse(border, 1.5f, 1.5f, size - 3f, size - 3f);
        return bmp;
    }
}
