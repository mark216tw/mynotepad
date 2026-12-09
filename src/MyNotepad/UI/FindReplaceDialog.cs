using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class FindReplaceDialog : Form
{
    private readonly TextBox _findBox;
    private readonly TextBox _replaceBox;
    private readonly CheckBox _matchCaseCheck;
    private readonly CheckBox _wholeWordCheck;
    private readonly CheckBox _wrapAroundCheck;
    private readonly RadioButton _normalModeRadio;
    private readonly RadioButton _extendedModeRadio;
    private readonly RadioButton _regexModeRadio;
    private readonly Label _statusLabel;
    private readonly List<Control> _themedButtons = [];

    public event Action<SearchOptions>? FindNextRequested;
    public event Action<SearchOptions>? FindPreviousRequested;
    public event Action<SearchOptions, string>? ReplaceRequested;
    public event Action<SearchOptions, string, bool>? ReplaceAllRequested;
    public event Action<SearchOptions, bool>? FindAllRequested;
    public event Action<SearchOptions>? MarkAllRequested;
    public event Action? ClearMarksRequested;

    public FindReplaceDialog(ThemePalette palette)
    {
        Text = "尋找與取代";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(534, 304);
        Font = new Font("Segoe UI", 9f);
        KeyPreview = true;

        var lblFind = new Label { Text = "尋找目標:", Location = new Point(14, 17), AutoSize = true };
        _findBox = new TextBox { Location = new Point(92, 14), Width = 294 };

        var lblReplace = new Label { Text = "取代為:", Location = new Point(14, 50), AutoSize = true };
        _replaceBox = new TextBox { Location = new Point(92, 47), Width = 294 };

        var btnFindNext = CreateButton("找下一個 (F3)", new Point(398, 12), 124);
        var btnFindPrev = CreateButton("找上一個", new Point(398, 48), 124);
        var btnReplace = CreateButton("取代", new Point(398, 84), 124);
        var btnReplaceAll = CreateButton("全部取代", new Point(398, 120), 124);
        var btnReplaceAllTabs = CreateButton("全部頁簽取代", new Point(398, 156), 124);
        var btnFindAllDoc = CreateButton("列出本頁結果", new Point(398, 192), 124);
        var btnFindAllTabs = CreateButton("列出全部頁簽", new Point(398, 228), 124);

        var btnMarkAll = CreateButton("標記全部", new Point(14, 228), 104);
        var btnClearMarks = CreateButton("清除標記", new Point(126, 228), 104);

        _matchCaseCheck = new CheckBox { Text = "區分大小寫", AutoSize = true, Margin = new Padding(0, 4, 14, 0) };
        _wholeWordCheck = new CheckBox { Text = "全字拼寫須符合", AutoSize = true, Margin = new Padding(0, 4, 14, 0) };
        _wrapAroundCheck = new CheckBox { Text = "循環搜尋", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };

        var optionsPanel = new FlowLayoutPanel
        {
            Location = new Point(14, 82),
            Size = new Size(376, 30),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        optionsPanel.Controls.AddRange([_matchCaseCheck, _wholeWordCheck, _wrapAroundCheck]);

        var modeGroup = new GroupBox
        {
            Text = "搜尋模式",
            Location = new Point(14, 120),
            Size = new Size(372, 92)
        };

        _normalModeRadio = new RadioButton { Text = "一般 (Normal)", Location = new Point(12, 26), AutoSize = true, Checked = true };
        _extendedModeRadio = new RadioButton { Text = @"延伸 (\n, \r, \t)", Location = new Point(12, 56), AutoSize = true };
        _regexModeRadio = new RadioButton { Text = "正規表示式 (Regex)", Location = new Point(180, 26), AutoSize = true };

        modeGroup.Controls.AddRange([_normalModeRadio, _extendedModeRadio, _regexModeRadio]);

        _statusLabel = new Label
        {
            Text = string.Empty,
            Location = new Point(14, 272),
            Size = new Size(508, 22),
            AutoEllipsis = true
        };

        Controls.AddRange([
            lblFind, _findBox, lblReplace, _replaceBox,
            optionsPanel,
            modeGroup, _statusLabel,
            btnFindNext, btnFindPrev, btnReplace, btnReplaceAll, btnReplaceAllTabs,
            btnFindAllDoc, btnFindAllTabs, btnMarkAll, btnClearMarks
        ]);

        btnFindNext.Click += (_, _) => FindNextRequested?.Invoke(GetOptions());
        btnFindPrev.Click += (_, _) => FindPreviousRequested?.Invoke(GetOptions());
        btnReplace.Click += (_, _) => ReplaceRequested?.Invoke(GetOptions(), _replaceBox.Text);
        btnReplaceAll.Click += (_, _) => ReplaceAllRequested?.Invoke(GetOptions(), _replaceBox.Text, false);
        btnReplaceAllTabs.Click += (_, _) => ReplaceAllRequested?.Invoke(GetOptions(), _replaceBox.Text, true);
        btnFindAllDoc.Click += (_, _) => FindAllRequested?.Invoke(GetOptions(), false);
        btnFindAllTabs.Click += (_, _) => FindAllRequested?.Invoke(GetOptions(), true);
        btnMarkAll.Click += (_, _) => MarkAllRequested?.Invoke(GetOptions());
        btnClearMarks.Click += (_, _) => ClearMarksRequested?.Invoke();

        AcceptButton = btnFindNext;

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Hide();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F3)
            {
                if (e.Shift)
                {
                    FindPreviousRequested?.Invoke(GetOptions());
                }
                else
                {
                    FindNextRequested?.Invoke(GetOptions());
                }

                e.Handled = true;
            }
        };

        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };

        ApplyTheme(palette);
    }

    public SearchOptions GetOptions()
    {
        var mode = _regexModeRadio.Checked
            ? SearchMode.Regex
            : _extendedModeRadio.Checked
                ? SearchMode.Extended
                : SearchMode.Normal;

        return new SearchOptions(
            Pattern: _findBox.Text,
            Mode: mode,
            MatchCase: _matchCaseCheck.Checked,
            WholeWord: _wholeWordCheck.Checked,
            WrapAround: _wrapAroundCheck.Checked);
    }

    public void FocusFind(string? initialText = null, bool focusReplace = false)
    {
        if (!string.IsNullOrEmpty(initialText) && !initialText.Contains('\n') && !initialText.Contains('\r'))
        {
            _findBox.Text = initialText;
        }

        if (focusReplace)
        {
            _replaceBox.Focus();
            _replaceBox.SelectAll();
        }
        else
        {
            _findBox.Focus();
            _findBox.SelectAll();
        }
    }

    public void SetStatus(string message)
    {
        _statusLabel.Text = message;
    }

    public void ApplyTheme(ThemePalette palette)
    {
        BackColor = palette.SurfaceBack;
        ForeColor = palette.TextPrimary;

        foreach (Control c in Controls)
        {
            if (c is TextBox tb)
            {
                tb.BackColor = palette.EditorBack;
                tb.ForeColor = palette.TextPrimary;
            }
            else if (c is GroupBox or Panel)
            {
                c.BackColor = palette.SurfaceBack;
                c.ForeColor = palette.TextPrimary;
                foreach (Control child in c.Controls)
                {
                    child.ForeColor = palette.TextPrimary;
                }
            }
            else if (c is Label or CheckBox)
            {
                c.ForeColor = palette.TextPrimary;
            }
        }

        _statusLabel.ForeColor = palette.TextMuted;

        foreach (var btn in _themedButtons.OfType<Button>())
        {
            btn.BackColor = palette.TabInactiveBack;
            btn.ForeColor = palette.TextPrimary;
            btn.FlatAppearance.BorderColor = palette.BorderColor;
        }

        if (IsHandleCreated)
        {
            ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
        }
        else
        {
            HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
        }
    }

    private Button CreateButton(string text, Point location, int width)
    {
        var btn = new Button
        {
            Text = text,
            Location = location,
            Size = new Size(width, 30),
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            UseCompatibleTextRendering = false,
            Padding = Padding.Empty
        };
        _themedButtons.Add(btn);
        return btn;
    }
}
