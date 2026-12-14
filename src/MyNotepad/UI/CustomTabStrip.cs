using System.Drawing.Drawing2D;
using MyNotepad.Models;
using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class CustomTabStrip : Control
{
    private const int TabHeight = 32;
    private const int MinTabWidth = 84;
    private const int MaxTabWidth = 156;
    private const int CloseBtnSize = 16;
    private const int NewTabBtnWidth = 30;
    private const int TabListBtnWidth = 28;

    private readonly List<TabDocument> _tabs = [];
    private readonly List<Rectangle> _tabRects = [];
    private readonly List<Rectangle> _closeRects = [];
    private readonly ToolTip _toolTip = new()
    {
        InitialDelay = 350,
        ReshowDelay = 120,
        AutoPopDelay = 8000,
        ShowAlways = true
    };

    private Rectangle _newTabRect;
    private Rectangle _tabListRect;
    private string _lastToolTipText = string.Empty;

    private ThemePalette _palette = ThemeService.Dark;
    private int _selectedIndex = -1;
    private int _hoverTabIndex = -1;
    private int _hoverCloseIndex = -1;
    private bool _hoverNewTab;
    private bool _hoverTabList;
    private int _scrollOffset;
    private int _dragStartIndex = -1;
    private Point _dragStartPoint;

    public event Action<int>? TabSelected;
    public event Action<int>? TabCloseRequested;
    public event Action? NewTabRequested;
    public event Action<int, int>? TabReordered;
    public event Action<int, Point>? TabContextMenuRequested;
    public event Action<int>? TabRenameRequested;
    public event Action<Point>? TabListMenuRequested;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value == _selectedIndex)
            {
                return;
            }

            _selectedIndex = value;
            EnsureSelectedTabVisible();
            Invalidate();
        }
    }

    public CustomTabStrip()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint,
            true);

        Height = TabHeight;
        Dock = DockStyle.Top;
        Font = new Font("Segoe UI", 9f);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.TabStripBack;
        ForeColor = palette.TextPrimary;
        Invalidate();
    }

    public void SetTabs(IReadOnlyList<TabDocument> tabs, int selectedIndex)
    {
        _tabs.Clear();
        _tabs.AddRange(tabs);
        _selectedIndex = selectedIndex;
        RecalculateLayout();
        EnsureSelectedTabVisible();
        Invalidate();
    }

    public void RefreshTabs()
    {
        RecalculateLayout();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        RecalculateLayout();
        EnsureSelectedTabVisible();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_palette.TabStripBack);

        RecalculateLayout();

        using var borderPen = new Pen(_palette.BorderColor);
        using var accentBrush = new SolidBrush(_palette.TabAccent);
        using var dirtyBrush = new SolidBrush(_palette.DirtyDotColor);

        // Bottom border
        g.DrawLine(borderPen, 0, Height - 1, Width, Height - 1);

        var tabsClipRight = Math.Max(0, _newTabRect.Left);
        var savedClip = g.Save();
        g.SetClip(new Rectangle(0, 0, tabsClipRight, Height));

        for (var i = 0; i < _tabs.Count; i++)
        {
            var rect = _tabRects[i];
            if (rect.Right < 0 || rect.Left > tabsClipRight)
            {
                continue;
            }

            var tab = _tabs[i];
            var isSelected = i == _selectedIndex;
            var isHovered = i == _hoverTabIndex;

            var bg = isSelected
                ? _palette.TabActiveBack
                : isHovered
                    ? _palette.TabHoverBack
                    : _palette.TabInactiveBack;

            using (var bgBrush = new SolidBrush(bg))
            {
                g.FillRectangle(bgBrush, rect);
            }

            // Right separator
            g.DrawLine(borderPen, rect.Right - 1, rect.Top + 4, rect.Right - 1, rect.Bottom - 4);

            // Top accent bar on selected tab
            if (isSelected)
            {
                g.FillRectangle(accentBrush, rect.Left, rect.Top, rect.Width, 2);
            }

            var textLeft = rect.Left + 8;

            // Pin indicator
            if (tab.IsPinned)
            {
                DrawPinGlyph(g, textLeft, rect.Top + (rect.Height - 10) / 2, accentBrush);
                textLeft += 13;
            }

            // Dirty indicator dot
            if (tab.IsDirty)
            {
                var dotY = rect.Top + (rect.Height - 7) / 2;
                g.FillEllipse(dirtyBrush, textLeft, dotY, 7, 7);
                textLeft += 11;
            }

            // Title text
            var closeRect = _closeRects[i];
            var textRight = tab.IsPinned ? rect.Right - 8 : closeRect.Left - 4;
            var textRect = new Rectangle(textLeft, rect.Top, Math.Max(10, textRight - textLeft), rect.Height);
            TextRenderer.DrawText(
                g,
                tab.Title,
                Font,
                textRect,
                isSelected ? _palette.TextPrimary : _palette.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Close button (X) - hidden on pinned tabs
            if (!tab.IsPinned && (isSelected || isHovered))
            {
                if (i == _hoverCloseIndex)
                {
                    using var closeHoverBrush = new SolidBrush(Color.FromArgb(65, 220, 60, 60));
                    g.FillRectangle(closeHoverBrush, closeRect);
                }

                using var xPen = new Pen(i == _hoverCloseIndex ? Color.White : _palette.TextMuted, 1.4f);
                var pad = 4;
                g.DrawLine(xPen, closeRect.Left + pad, closeRect.Top + pad, closeRect.Right - pad, closeRect.Bottom - pad);
                g.DrawLine(xPen, closeRect.Right - pad, closeRect.Top + pad, closeRect.Left + pad, closeRect.Bottom - pad);
            }
        }

        g.Restore(savedClip);

        // "+" New tab button
        if (_hoverNewTab)
        {
            using var hoverBrush = new SolidBrush(_palette.TabHoverBack);
            g.FillRectangle(hoverBrush, _newTabRect);
        }

        using var plusFont = new Font(Font.FontFamily, 11f, FontStyle.Regular);
        TextRenderer.DrawText(
            g,
            "+",
            plusFont,
            _newTabRect,
            _palette.TextPrimary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        // "v" Tab list dropdown button at right edge
        if (_hoverTabList)
        {
            using var hoverBrush = new SolidBrush(_palette.TabHoverBack);
            g.FillRectangle(hoverBrush, _tabListRect);
        }

        g.DrawLine(borderPen, _tabListRect.Left, 5, _tabListRect.Left, Height - 6);
        DrawChevronDown(g, _tabListRect, _palette.TextPrimary);
    }

    private static void DrawPinGlyph(Graphics g, int x, int y, Brush brush)
    {
        var prevMode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(((SolidBrush)brush).Color, 1.4f);
        // Pin head + needle
        g.FillRectangle(brush, x + 2, y + 1, 6, 3);
        g.FillRectangle(brush, x + 1, y + 4, 8, 2);
        g.DrawLine(pen, x + 5, y + 6, x + 5, y + 10);
        g.SmoothingMode = prevMode;
    }

    private static void DrawChevronDown(Graphics g, Rectangle rect, Color color)
    {
        var prevMode = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        var cx = rect.Left + rect.Width / 2f;
        var cy = rect.Top + rect.Height / 2f;
        g.DrawLines(pen, [
            new PointF(cx - 4f, cy - 2f),
            new PointF(cx, cy + 2.5f),
            new PointF(cx + 4f, cy - 2f)
        ]);
        g.SmoothingMode = prevMode;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragStartIndex >= 0 && e.Button == MouseButtons.Left)
        {
            if (Math.Abs(e.X - _dragStartPoint.X) > 10)
            {
                var target = HitTestTab(e.Location);
                if (target >= 0
                    && target != _dragStartIndex
                    && _dragStartIndex < _tabs.Count
                    && target < _tabs.Count
                    && _tabs[_dragStartIndex].IsPinned == _tabs[target].IsPinned)
                {
                    var from = _dragStartIndex;
                    _dragStartIndex = target;
                    _dragStartPoint = e.Location;
                    TabReordered?.Invoke(from, target);
                    return;
                }
            }
        }

        var prevHoverTab = _hoverTabIndex;
        var prevHoverClose = _hoverCloseIndex;
        var prevHoverNew = _hoverNewTab;
        var prevHoverList = _hoverTabList;

        _hoverTabList = _tabListRect.Contains(e.Location);
        _hoverNewTab = !_hoverTabList && _newTabRect.Contains(e.Location);
        _hoverTabIndex = (_hoverTabList || _hoverNewTab) ? -1 : HitTestTab(e.Location);
        _hoverCloseIndex = (_hoverTabIndex >= 0) ? HitTestCloseButton(e.Location) : -1;

        if (prevHoverTab != _hoverTabIndex
            || prevHoverClose != _hoverCloseIndex
            || prevHoverNew != _hoverNewTab
            || prevHoverList != _hoverTabList)
        {
            UpdateHoverToolTip();
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverTabIndex = -1;
        _hoverCloseIndex = -1;
        _hoverNewTab = false;
        _hoverTabList = false;
        SetToolTipText(string.Empty);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Left)
        {
            if (_tabListRect.Contains(e.Location))
            {
                TabListMenuRequested?.Invoke(new Point(_tabListRect.Left, Height));
                return;
            }

            if (_newTabRect.Contains(e.Location))
            {
                NewTabRequested?.Invoke();
                return;
            }

            var closeIdx = HitTestCloseButton(e.Location);
            if (closeIdx >= 0)
            {
                TabCloseRequested?.Invoke(closeIdx);
                return;
            }

            var tabIdx = HitTestTab(e.Location);
            if (tabIdx >= 0)
            {
                _dragStartIndex = tabIdx;
                _dragStartPoint = e.Location;
                if (tabIdx != _selectedIndex)
                {
                    _selectedIndex = tabIdx;
                    Invalidate();
                    TabSelected?.Invoke(tabIdx);
                }
            }
        }
        else if (e.Button == MouseButtons.Middle)
        {
            var tabIdx = HitTestTab(e.Location);
            if (tabIdx >= 0 && tabIdx < _tabs.Count && !_tabs[tabIdx].IsPinned)
            {
                TabCloseRequested?.Invoke(tabIdx);
            }
        }
        else if (e.Button == MouseButtons.Right)
        {
            var tabIdx = HitTestTab(e.Location);
            if (tabIdx >= 0)
            {
                TabContextMenuRequested?.Invoke(tabIdx, e.Location);
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragStartIndex = -1;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left || _newTabRect.Contains(e.Location) || _tabListRect.Contains(e.Location))
        {
            return;
        }

        var tabIdx = HitTestTab(e.Location);
        if (tabIdx < 0)
        {
            NewTabRequested?.Invoke();
        }
        else if (tabIdx < _tabs.Count && _tabs[tabIdx].IsUntitled)
        {
            TabRenameRequested?.Invoke(tabIdx);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var totalWidth = ComputeTotalTabsWidth();
        var available = GetAvailableTabsWidth();
        if (totalWidth <= available)
        {
            _scrollOffset = 0;
            return;
        }

        _scrollOffset = Math.Clamp(_scrollOffset - (e.Delta / 2), 0, totalWidth - available);
        Invalidate();
    }

    private void UpdateHoverToolTip()
    {
        if (_hoverTabList)
        {
            SetToolTipText("所有頁簽清單 (Ctrl+P)");
            return;
        }

        if (_hoverNewTab)
        {
            SetToolTipText("新增頁簽 (Ctrl+N)");
            return;
        }

        if (_hoverTabIndex >= 0 && _hoverTabIndex < _tabs.Count)
        {
            var tab = _tabs[_hoverTabIndex];
            var tags = new List<string>();
            if (tab.IsPinned)
            {
                tags.Add("已釘選");
            }

            if (tab.IsDirty)
            {
                tags.Add("未儲存");
            }

            var mainText = string.IsNullOrEmpty(tab.FilePath)
                ? $"{tab.Title}（暫存頁簽，雙擊可重新命名）"
                : tab.FilePath;

            var tip = tags.Count > 0 ? $"{mainText}\n[{string.Join(" · ", tags)}]" : mainText;
            SetToolTipText(tip);
            return;
        }

        SetToolTipText(string.Empty);
    }

    private void SetToolTipText(string text)
    {
        if (string.Equals(_lastToolTipText, text, StringComparison.Ordinal))
        {
            return;
        }

        _lastToolTipText = text;
        _toolTip.SetToolTip(this, text);
    }

    private int GetAvailableTabsWidth() => Math.Max(100, Width - NewTabBtnWidth - TabListBtnWidth - 4);

    private void RecalculateLayout()
    {
        _tabRects.Clear();
        _closeRects.Clear();

        var available = GetAvailableTabsWidth();
        var tabWidth = _tabs.Count == 0
            ? MaxTabWidth
            : Math.Clamp(available / _tabs.Count, MinTabWidth, MaxTabWidth);

        var totalWidth = _tabs.Count * tabWidth;
        var maxScroll = Math.Max(0, totalWidth - available);
        _scrollOffset = Math.Clamp(_scrollOffset, 0, maxScroll);

        var x = -_scrollOffset;
        for (var i = 0; i < _tabs.Count; i++)
        {
            var rect = new Rectangle(x, 0, tabWidth, Height - 1);
            var closeRect = new Rectangle(
                rect.Right - CloseBtnSize - 6,
                rect.Top + (rect.Height - CloseBtnSize) / 2,
                CloseBtnSize,
                CloseBtnSize);

            _tabRects.Add(rect);
            _closeRects.Add(closeRect);
            x += tabWidth;
        }

        _tabListRect = new Rectangle(Math.Max(0, Width - TabListBtnWidth), 2, TabListBtnWidth, Height - 5);
        var maxNewTabX = Math.Max(0, _tabListRect.Left - NewTabBtnWidth - 2);
        var newTabX = Math.Min(Math.Max(0, x + 2), maxNewTabX);
        _newTabRect = new Rectangle(newTabX, 2, NewTabBtnWidth, Height - 5);
    }

    private int ComputeTotalTabsWidth()
    {
        if (_tabs.Count == 0)
        {
            return 0;
        }

        var available = GetAvailableTabsWidth();
        var tabWidth = Math.Clamp(available / _tabs.Count, MinTabWidth, MaxTabWidth);
        return _tabs.Count * tabWidth;
    }

    private void EnsureSelectedTabVisible()
    {
        RecalculateLayout();
        if (_selectedIndex < 0 || _selectedIndex >= _tabRects.Count)
        {
            return;
        }

        var rect = _tabRects[_selectedIndex];
        var available = GetAvailableTabsWidth();
        if (rect.Left < 0)
        {
            _scrollOffset = Math.Max(0, _scrollOffset + rect.Left);
        }
        else if (rect.Right > available)
        {
            _scrollOffset += rect.Right - available;
        }
    }

    private int HitTestTab(Point pt)
    {
        if (pt.X >= _newTabRect.Left || pt.X >= _tabListRect.Left)
        {
            return -1;
        }

        for (var i = 0; i < _tabRects.Count; i++)
        {
            if (_tabRects[i].Contains(pt))
            {
                return i;
            }
        }

        return -1;
    }

    private int HitTestCloseButton(Point pt)
    {
        if (pt.X >= _newTabRect.Left || pt.X >= _tabListRect.Left)
        {
            return -1;
        }

        for (var i = 0; i < _closeRects.Count; i++)
        {
            if (i < _tabs.Count && !_tabs[i].IsPinned && _closeRects[i].Contains(pt))
            {
                return i;
            }
        }

        return -1;
    }
}
