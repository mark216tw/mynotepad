using MyNotepad.Models;
using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class CustomTabStrip : Control
{
    private const int TabHeight = 32;
    private const int MinTabWidth = 84;
    private const int MaxTabWidth = 148;
    private const int CloseBtnSize = 16;
    private const int NewTabBtnWidth = 30;

    private readonly List<TabDocument> _tabs = [];
    private readonly List<Rectangle> _tabRects = [];
    private readonly List<Rectangle> _closeRects = [];
    private Rectangle _newTabRect;

    private ThemePalette _palette = ThemeService.Dark;
    private int _selectedIndex = -1;
    private int _hoverTabIndex = -1;
    private int _hoverCloseIndex = -1;
    private bool _hoverNewTab;
    private int _scrollOffset;
    private int _dragStartIndex = -1;
    private Point _dragStartPoint;

    public event Action<int>? TabSelected;
    public event Action<int>? TabCloseRequested;
    public event Action? NewTabRequested;
    public event Action<int, int>? TabReordered;
    public event Action<int, Point>? TabContextMenuRequested;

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

        for (var i = 0; i < _tabs.Count; i++)
        {
            var rect = _tabRects[i];
            if (rect.Right < 0 || rect.Left > Width)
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

            // Dirty indicator dot
            var textLeft = rect.Left + 10;
            if (tab.IsDirty)
            {
                var dotY = rect.Top + (rect.Height - 7) / 2;
                g.FillEllipse(dirtyBrush, textLeft, dotY, 7, 7);
                textLeft += 12;
            }

            // Title text
            var closeRect = _closeRects[i];
            var textRect = new Rectangle(textLeft, rect.Top, Math.Max(10, closeRect.Left - textLeft - 4), rect.Height);
            TextRenderer.DrawText(
                g,
                tab.Title,
                Font,
                textRect,
                isSelected ? _palette.TextPrimary : _palette.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Close button (X)
            if (isSelected || isHovered)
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
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragStartIndex >= 0 && e.Button == MouseButtons.Left)
        {
            if (Math.Abs(e.X - _dragStartPoint.X) > 10)
            {
                var target = HitTestTab(e.Location);
                if (target >= 0 && target != _dragStartIndex)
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

        _hoverTabIndex = HitTestTab(e.Location);
        _hoverCloseIndex = HitTestCloseButton(e.Location);
        _hoverNewTab = _newTabRect.Contains(e.Location);

        if (prevHoverTab != _hoverTabIndex || prevHoverClose != _hoverCloseIndex || prevHoverNew != _hoverNewTab)
        {
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverTabIndex = -1;
        _hoverCloseIndex = -1;
        _hoverNewTab = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Left)
        {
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
            if (tabIdx >= 0)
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
        if (e.Button == MouseButtons.Left && HitTestTab(e.Location) < 0 && !_newTabRect.Contains(e.Location))
        {
            NewTabRequested?.Invoke();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var totalWidth = ComputeTotalTabsWidth();
        var available = Math.Max(0, Width - NewTabBtnWidth);
        if (totalWidth <= available)
        {
            _scrollOffset = 0;
            return;
        }

        _scrollOffset = Math.Clamp(_scrollOffset - (e.Delta / 2), 0, totalWidth - available);
        Invalidate();
    }

    private void RecalculateLayout()
    {
        _tabRects.Clear();
        _closeRects.Clear();

        var available = Math.Max(100, Width - NewTabBtnWidth - 4);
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

        var newTabX = Math.Min(x + 2, Width - NewTabBtnWidth);
        _newTabRect = new Rectangle(Math.Max(0, newTabX), 2, NewTabBtnWidth, Height - 5);
    }

    private int ComputeTotalTabsWidth()
    {
        if (_tabs.Count == 0)
        {
            return 0;
        }

        var available = Math.Max(100, Width - NewTabBtnWidth - 4);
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
        var available = Math.Max(100, Width - NewTabBtnWidth - 4);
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
        for (var i = 0; i < _closeRects.Count; i++)
        {
            if (_closeRects[i].Contains(pt))
            {
                return i;
            }
        }

        return -1;
    }
}
