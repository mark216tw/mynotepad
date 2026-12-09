using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class SearchResultsPanel : UserControl
{
    private readonly Panel _headerPanel;
    private readonly Label _titleLabel;
    private readonly Button _closeButton;
    private readonly ListBox _resultsList;
    private readonly List<SearchMatch> _matches = [];
    private ThemePalette _palette = ThemeService.Dark;

    public event Action<SearchMatch>? MatchActivated;
    public event Action? CloseRequested;

    public SearchResultsPanel()
    {
        Height = 180;
        Dock = DockStyle.Bottom;
        Visible = false;

        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 26,
            Padding = new Padding(8, 0, 4, 0)
        };

        _titleLabel = new Label
        {
            Text = "搜尋結果",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };

        _closeButton = new Button
        {
            Text = "×",
            Dock = DockStyle.Right,
            Width = 26,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10f)
        };
        _closeButton.FlatAppearance.BorderSize = 0;
        _closeButton.Click += (_, _) => CloseRequested?.Invoke();

        _headerPanel.Controls.Add(_titleLabel);
        _headerPanel.Controls.Add(_closeButton);

        _resultsList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            Font = new Font("Courier New", 9.5f),
            IntegralHeight = false
        };
        _resultsList.DoubleClick += (_, _) => ActivateSelected();
        _resultsList.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ActivateSelected();
                e.Handled = true;
            }
        };

        Controls.Add(_resultsList);
        Controls.Add(_headerPanel);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = palette.SurfaceBack;
        _headerPanel.BackColor = palette.TabStripBack;
        _titleLabel.ForeColor = palette.TextPrimary;
        _closeButton.BackColor = palette.TabStripBack;
        _closeButton.ForeColor = palette.TextPrimary;
        _resultsList.BackColor = palette.EditorBack;
        _resultsList.ForeColor = palette.EditorFore;
    }

    public void ShowResults(string pattern, IReadOnlyList<SearchMatch> matches)
    {
        _matches.Clear();
        _matches.AddRange(matches);

        _titleLabel.Text = $"搜尋 \"{pattern}\" — 共 {matches.Count} 筆結果";
        _resultsList.BeginUpdate();
        _resultsList.Items.Clear();

        foreach (var m in matches)
        {
            _resultsList.Items.Add($"[{m.TabTitle}] Line {m.LineNumber}, Col {m.Column}: {m.LinePreview.Trim()}");
        }

        _resultsList.EndUpdate();
        Visible = true;
    }

    private void ActivateSelected()
    {
        var idx = _resultsList.SelectedIndex;
        if (idx >= 0 && idx < _matches.Count)
        {
            MatchActivated?.Invoke(_matches[idx]);
        }
    }
}
