using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class GoToLineDialog : Form
{
    private readonly NumericUpDown _lineInput;

    public int TargetLine => (int)_lineInput.Value;

    public GoToLineDialog(int currentLine, int maxLine, ThemePalette palette)
    {
        Text = "跳至行號 (Ctrl+G)";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = new Size(300, 120);
        Font = new Font("Segoe UI", 9.5f);

        var label = new Label
        {
            Text = $"行號 (1 - {Math.Max(1, maxLine)}):",
            Location = new Point(16, 16),
            AutoSize = true
        };

        _lineInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = Math.Max(1, maxLine),
            Value = Math.Clamp(currentLine, 1, Math.Max(1, maxLine)),
            Location = new Point(16, 40),
            Width = 268
        };

        var okButton = new Button
        {
            Text = "跳轉",
            DialogResult = DialogResult.OK,
            Location = new Point(124, 78),
            Width = 76,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter
        };

        var cancelButton = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Location = new Point(208, 78),
            Width = 76,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter
        };

        Controls.AddRange([label, _lineInput, okButton, cancelButton]);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        ApplyTheme(palette, label, okButton, cancelButton);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _lineInput.Focus();
        _lineInput.Select(0, _lineInput.Text.Length);
    }

    private void ApplyTheme(ThemePalette palette, Label label, Button ok, Button cancel)
    {
        BackColor = palette.SurfaceBack;
        ForeColor = palette.TextPrimary;
        label.ForeColor = palette.TextPrimary;
        _lineInput.BackColor = palette.EditorBack;
        _lineInput.ForeColor = palette.TextPrimary;

        foreach (var btn in new[] { ok, cancel })
        {
            btn.BackColor = palette.TabInactiveBack;
            btn.ForeColor = palette.TextPrimary;
            btn.FlatAppearance.BorderColor = palette.BorderColor;
        }

        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
    }
}
