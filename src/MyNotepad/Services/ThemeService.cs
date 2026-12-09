using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MyNotepad.Services;

public sealed record ThemeColorOption(
    string Id,
    string DisplayName,
    Color SwatchColor,
    Color LightAccent,
    Color DarkAccent,
    Color? LightEditorOverride = null,
    Color? DarkEditorOverride = null,
    float LightSurfaceTintStrength = 0.06f,
    float DarkSurfaceTintStrength = 0.09f);

public sealed record ThemePalette(
    bool IsDark,
    string ThemeColorId,
    Color WindowBack,
    Color SurfaceBack,
    Color TabStripBack,
    Color TabActiveBack,
    Color TabHoverBack,
    Color TabInactiveBack,
    Color TabAccent,
    Color BorderColor,
    Color TextPrimary,
    Color TextMuted,
    Color DirtyDotColor,
    Color EditorBack,
    Color EditorFore,
    Color CaretColor,
    Color CaretLineBack,
    Color SelectionBack,
    Color LineNumberBack,
    Color LineNumberFore,
    Color FoldMarginBack,
    Color BraceBack,
    Color BraceFore,
    Color BookmarkColor,
    Color MarkHighlightColor,
    Color SyntaxComment,
    Color SyntaxKeyword,
    Color SyntaxString,
    Color SyntaxNumber,
    Color SyntaxOperator,
    Color SyntaxType,
    Color SyntaxProperty,
    Color SyntaxTag,
    Color SyntaxAttribute);

public static class ThemeService
{
    private const int DwmwaUseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static readonly ThemeColorOption[] ThemeColors =
    [
        new("classic-blue", "經典藍", Color.FromArgb(0, 120, 212),
            LightAccent: Color.FromArgb(0, 102, 184),
            DarkAccent: Color.FromArgb(0, 122, 204)),

        new("eye-care-yellow", "黃色護眼", Color.FromArgb(204, 153, 36),
            LightAccent: Color.FromArgb(166, 118, 16),
            DarkAccent: Color.FromArgb(218, 170, 56),
            LightEditorOverride: Color.FromArgb(250, 244, 224),
            DarkEditorOverride: Color.FromArgb(38, 35, 27),
            LightSurfaceTintStrength: 0.14f,
            DarkSurfaceTintStrength: 0.12f),

        new("forest-green", "森林綠", Color.FromArgb(46, 125, 50),
            LightAccent: Color.FromArgb(37, 110, 44),
            DarkAccent: Color.FromArgb(76, 175, 80)),

        new("twilight-purple", "暮色紫", Color.FromArgb(123, 75, 183),
            LightAccent: Color.FromArgb(106, 58, 168),
            DarkAccent: Color.FromArgb(157, 110, 218)),

        new("neutral-gray", "中性灰", Color.FromArgb(107, 114, 128),
            LightAccent: Color.FromArgb(82, 88, 100),
            DarkAccent: Color.FromArgb(148, 156, 170),
            LightSurfaceTintStrength: 0.03f,
            DarkSurfaceTintStrength: 0.04f),

        new("coral-red", "珊瑚紅", Color.FromArgb(214, 69, 80),
            LightAccent: Color.FromArgb(192, 52, 64),
            DarkAccent: Color.FromArgb(232, 93, 104)),

        new("ocean-teal", "海洋青", Color.FromArgb(0, 137, 123),
            LightAccent: Color.FromArgb(0, 121, 107),
            DarkAccent: Color.FromArgb(38, 166, 154)),

        new("sunset-orange", "日落橘", Color.FromArgb(224, 109, 31),
            LightAccent: Color.FromArgb(198, 92, 20),
            DarkAccent: Color.FromArgb(240, 134, 60)),

        new("sakura-pink", "櫻花粉", Color.FromArgb(212, 91, 140),
            LightAccent: Color.FromArgb(188, 66, 116),
            DarkAccent: Color.FromArgb(232, 122, 166)),

        new("indigo-night", "靛藍夜", Color.FromArgb(63, 81, 181),
            LightAccent: Color.FromArgb(52, 68, 160),
            DarkAccent: Color.FromArgb(102, 120, 224))
    ];

    public static readonly ThemePalette Dark = Resolve("Dark", "classic-blue");
    public static readonly ThemePalette Light = Resolve("Light", "classic-blue");

    public static ThemeColorOption GetColorOption(string? themeColorId)
    {
        if (string.IsNullOrWhiteSpace(themeColorId))
        {
            return ThemeColors[0];
        }

        return ThemeColors.FirstOrDefault(c => c.Id.Equals(themeColorId, StringComparison.OrdinalIgnoreCase))
            ?? ThemeColors[0];
    }

    public static ThemePalette Resolve(string? displayMode, string? themeColorId = null)
    {
        var isDark = displayMode switch
        {
            "Light" => false,
            "Dark" => true,
            _ => IsSystemDarkMode()
        };

        var option = GetColorOption(themeColorId);
        return isDark ? BuildDarkPalette(option) : BuildLightPalette(option);
    }

    private static ThemePalette BuildDarkPalette(ThemeColorOption opt)
    {
        var accent = opt.DarkAccent;
        var s = opt.DarkSurfaceTintStrength;
        var baseEditor = opt.DarkEditorOverride ?? Color.FromArgb(30, 30, 30);
        var baseSurface = Blend(Color.FromArgb(37, 37, 38), accent, s);
        var baseTabStrip = Blend(Color.FromArgb(34, 34, 36), accent, s * 0.9f);
        var baseTabInactive = Blend(Color.FromArgb(44, 44, 46), accent, s * 0.8f);
        var baseTabHover = Blend(Color.FromArgb(52, 52, 56), accent, s * 1.4f);

        return new ThemePalette(
            IsDark: true,
            ThemeColorId: opt.Id,
            WindowBack: baseEditor,
            SurfaceBack: baseSurface,
            TabStripBack: baseTabStrip,
            TabActiveBack: baseEditor,
            TabHoverBack: baseTabHover,
            TabInactiveBack: baseTabInactive,
            TabAccent: accent,
            BorderColor: Blend(Color.FromArgb(62, 62, 66), accent, s * 1.2f),
            TextPrimary: Color.FromArgb(228, 228, 228),
            TextMuted: Color.FromArgb(156, 156, 156),
            DirtyDotColor: Color.FromArgb(245, 166, 35),
            EditorBack: baseEditor,
            EditorFore: Color.FromArgb(222, 222, 222),
            CaretColor: Color.FromArgb(240, 240, 240),
            CaretLineBack: Blend(baseEditor, accent, 0.12f),
            SelectionBack: Blend(baseEditor, accent, 0.42f),
            LineNumberBack: baseEditor,
            LineNumberFore: Color.FromArgb(138, 138, 138),
            FoldMarginBack: Blend(baseEditor, Color.White, 0.03f),
            BraceBack: Blend(baseEditor, accent, 0.50f),
            BraceFore: Color.White,
            BookmarkColor: accent,
            MarkHighlightColor: Color.FromArgb(230, 160, 40),
            SyntaxComment: Color.FromArgb(106, 153, 85),
            SyntaxKeyword: Color.FromArgb(86, 156, 214),
            SyntaxString: Color.FromArgb(206, 145, 120),
            SyntaxNumber: Color.FromArgb(181, 206, 168),
            SyntaxOperator: Color.FromArgb(212, 212, 212),
            SyntaxType: Color.FromArgb(78, 201, 176),
            SyntaxProperty: Color.FromArgb(156, 220, 254),
            SyntaxTag: Color.FromArgb(86, 156, 214),
            SyntaxAttribute: Color.FromArgb(156, 220, 254));
    }

    private static ThemePalette BuildLightPalette(ThemeColorOption opt)
    {
        var accent = opt.LightAccent;
        var s = opt.LightSurfaceTintStrength;
        var baseEditor = opt.LightEditorOverride ?? Color.FromArgb(255, 255, 255);
        var baseSurface = Blend(Color.FromArgb(244, 244, 244), accent, s);
        var baseTabStrip = Blend(Color.FromArgb(236, 236, 236), accent, s * 1.1f);
        var baseTabInactive = Blend(Color.FromArgb(234, 234, 234), accent, s);
        var baseTabHover = Blend(Color.FromArgb(224, 224, 224), accent, s * 1.6f);

        return new ThemePalette(
            IsDark: false,
            ThemeColorId: opt.Id,
            WindowBack: baseEditor,
            SurfaceBack: baseSurface,
            TabStripBack: baseTabStrip,
            TabActiveBack: baseEditor,
            TabHoverBack: baseTabHover,
            TabInactiveBack: baseTabInactive,
            TabAccent: accent,
            BorderColor: Blend(Color.FromArgb(206, 206, 206), accent, s * 1.5f),
            TextPrimary: Color.FromArgb(30, 30, 30),
            TextMuted: Color.FromArgb(106, 106, 106),
            DirtyDotColor: Color.FromArgb(217, 119, 6),
            EditorBack: baseEditor,
            EditorFore: Color.FromArgb(30, 30, 30),
            CaretColor: Color.FromArgb(0, 0, 0),
            CaretLineBack: Blend(baseEditor, accent, 0.08f),
            SelectionBack: Blend(baseEditor, accent, 0.28f),
            LineNumberBack: Blend(baseEditor, Color.Black, 0.03f),
            LineNumberFore: Color.FromArgb(124, 124, 124),
            FoldMarginBack: Blend(baseEditor, Color.Black, 0.045f),
            BraceBack: Blend(baseEditor, accent, 0.24f),
            BraceFore: Color.Black,
            BookmarkColor: accent,
            MarkHighlightColor: Color.FromArgb(255, 196, 0),
            SyntaxComment: Color.FromArgb(0, 128, 0),
            SyntaxKeyword: Color.FromArgb(0, 0, 255),
            SyntaxString: Color.FromArgb(163, 21, 21),
            SyntaxNumber: Color.FromArgb(9, 134, 88),
            SyntaxOperator: Color.FromArgb(60, 60, 60),
            SyntaxType: Color.FromArgb(43, 145, 175),
            SyntaxProperty: Color.FromArgb(4, 81, 165),
            SyntaxTag: Color.FromArgb(128, 0, 0),
            SyntaxAttribute: Color.FromArgb(205, 0, 0));
    }

    private static Color Blend(Color baseColor, Color tint, float amount)
    {
        var t = Math.Clamp(amount, 0f, 1f);
        var r = (int)Math.Round(baseColor.R + ((tint.R - baseColor.R) * t));
        var g = (int)Math.Round(baseColor.G + ((tint.G - baseColor.G) * t));
        var b = (int)Math.Round(baseColor.B + ((tint.B - baseColor.B) * t));
        return Color.FromArgb(Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
    }

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("AppsUseLightTheme");
            return val is int intVal && intVal == 0;
        }
        catch
        {
            return false;
        }
    }

    public static void ApplyTitleBarTheme(IntPtr handle, bool isDark)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var useDark = isDark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
    }

    public static ToolStripRenderer CreateToolStripRenderer(ThemePalette palette) =>
        new ThemedToolStripRenderer(palette);

    private sealed class ThemedToolStripRenderer(ThemePalette palette)
        : ToolStripProfessionalRenderer(new ThemedColorTable(palette))
    {
        private readonly ThemePalette _palette = palette;

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item is not ToolStripButton btn)
            {
                base.OnRenderButtonBackground(e);
                return;
            }

            if (!btn.Selected && !btn.Pressed && !btn.Checked)
            {
                return;
            }

            Color fillColor;
            Color borderColor;

            if (btn.Pressed)
            {
                fillColor = Blend(_palette.SurfaceBack, _palette.TabAccent, _palette.IsDark ? 0.42f : 0.30f);
                borderColor = _palette.TabAccent;
            }
            else if (btn.Checked && btn.Selected)
            {
                fillColor = Blend(_palette.SurfaceBack, _palette.TabAccent, _palette.IsDark ? 0.36f : 0.24f);
                borderColor = _palette.TabAccent;
            }
            else if (btn.Checked)
            {
                fillColor = Blend(_palette.SurfaceBack, _palette.TabAccent, _palette.IsDark ? 0.24f : 0.16f);
                borderColor = _palette.TabAccent;
            }
            else
            {
                fillColor = _palette.TabHoverBack;
                borderColor = _palette.BorderColor;
            }

            var rect = new Rectangle(1, 1, Math.Max(1, btn.Width - 3), Math.Max(1, btn.Height - 3));
            var prevMode = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                using var path = CreateRoundedRect(rect, 4);
                using var fill = new SolidBrush(fillColor);
                using var border = new Pen(borderColor, 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
            finally
            {
                e.Graphics.SmoothingMode = prevMode;
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            var d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _palette.TextPrimary : _palette.TextMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is MenuStrip or ToolStrip or StatusStrip)
            {
                using var pen = new Pen(_palette.BorderColor);
                e.Graphics.DrawLine(pen, 0, e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip.Height - 1);
                return;
            }

            base.OnRenderToolStripBorder(e);
        }
    }

    private sealed class ThemedColorTable(ThemePalette palette) : ProfessionalColorTable
    {
        private readonly ThemePalette _p = palette;

        public override Color MenuStripGradientBegin => _p.SurfaceBack;
        public override Color MenuStripGradientEnd => _p.SurfaceBack;
        public override Color ToolStripDropDownBackground => _p.SurfaceBack;
        public override Color ImageMarginGradientBegin => _p.SurfaceBack;
        public override Color ImageMarginGradientMiddle => _p.SurfaceBack;
        public override Color ImageMarginGradientEnd => _p.SurfaceBack;
        public override Color MenuItemSelected => _p.TabHoverBack;
        public override Color MenuItemBorder => _p.TabAccent;
        public override Color MenuItemSelectedGradientBegin => _p.TabHoverBack;
        public override Color MenuItemSelectedGradientEnd => _p.TabHoverBack;
        public override Color MenuItemPressedGradientBegin => _p.TabHoverBack;
        public override Color MenuItemPressedGradientEnd => _p.TabHoverBack;
        public override Color MenuBorder => _p.BorderColor;
        public override Color SeparatorDark => _p.BorderColor;
        public override Color SeparatorLight => _p.SurfaceBack;
        public override Color ToolStripGradientBegin => _p.SurfaceBack;
        public override Color ToolStripGradientMiddle => _p.SurfaceBack;
        public override Color ToolStripGradientEnd => _p.SurfaceBack;
        public override Color ButtonSelectedHighlight => _p.TabHoverBack;
        public override Color ButtonSelectedHighlightBorder => _p.BorderColor;
        public override Color ButtonSelectedGradientBegin => _p.TabHoverBack;
        public override Color ButtonSelectedGradientMiddle => _p.TabHoverBack;
        public override Color ButtonSelectedGradientEnd => _p.TabHoverBack;
        public override Color ButtonSelectedBorder => _p.BorderColor;
        public override Color ButtonPressedHighlight => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.42f : 0.30f);
        public override Color ButtonPressedHighlightBorder => _p.TabAccent;
        public override Color ButtonPressedGradientBegin => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.42f : 0.30f);
        public override Color ButtonPressedGradientMiddle => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.42f : 0.30f);
        public override Color ButtonPressedGradientEnd => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.42f : 0.30f);
        public override Color ButtonPressedBorder => _p.TabAccent;
        public override Color ButtonCheckedHighlight => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.36f : 0.24f);
        public override Color ButtonCheckedHighlightBorder => _p.TabAccent;
        public override Color ButtonCheckedGradientBegin => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.24f : 0.16f);
        public override Color ButtonCheckedGradientMiddle => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.24f : 0.16f);
        public override Color ButtonCheckedGradientEnd => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.24f : 0.16f);
        public override Color CheckBackground => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.24f : 0.16f);
        public override Color CheckSelectedBackground => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.36f : 0.24f);
        public override Color CheckPressedBackground => Blend(_p.SurfaceBack, _p.TabAccent, _p.IsDark ? 0.42f : 0.30f);
    }
}
