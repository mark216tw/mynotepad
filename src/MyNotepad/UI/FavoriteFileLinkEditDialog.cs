using MyNotepad.Models;
using MyNotepad.Services;

namespace MyNotepad.UI;

public sealed class FavoriteFileLinkEditDialog : Form
{
    private readonly TextBox _nameBox;
    private readonly TextBox _pathBox;

    public string LinkName => _nameBox.Text.Trim();
    public string LinkFilePath => _pathBox.Text.Trim();

    public FavoriteFileLinkEditDialog(FavoriteFileLink? existing, ThemePalette palette)
    {
        Text = existing is null ? "新增常用檔案連結" : "編輯常用檔案連結";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = new Size(480, 184);
        Font = new Font("Segoe UI", 9.5f);

        var nameLabel = new Label
        {
            Text = "顯示名稱（留空將自動使用檔名）：",
            Location = new Point(16, 16),
            AutoSize = true
        };

        _nameBox = new TextBox
        {
            Text = existing?.Name ?? string.Empty,
            Location = new Point(16, 38),
            Width = 448,
            AccessibleName = "顯示名稱"
        };

        var pathLabel = new Label
        {
            Text = "檔案路徑：",
            Location = new Point(16, 74),
            AutoSize = true
        };

        _pathBox = new TextBox
        {
            Text = existing?.FilePath ?? string.Empty,
            Location = new Point(16, 96),
            Width = 356,
            AccessibleName = "檔案路徑"
        };

        var browseButton = new Button
        {
            Text = "瀏覽...",
            Location = new Point(380, 94),
            Width = 84,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            AccessibleName = "瀏覽檔案"
        };
        browseButton.Click += (_, _) => BrowseForFile();

        var okButton = new Button
        {
            Text = "確定",
            DialogResult = DialogResult.OK,
            Location = new Point(288, 140),
            Width = 84,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            AccessibleName = "確定"
        };
        okButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_pathBox.Text))
            {
                MessageBox.Show(
                    this,
                    "請輸入或選擇檔案路徑。",
                    "MyNotepad",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                _pathBox.Focus();
            }
        };

        var cancelButton = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            Location = new Point(380, 140),
            Width = 84,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter,
            AccessibleName = "取消"
        };

        Controls.AddRange([nameLabel, _nameBox, pathLabel, _pathBox, browseButton, okButton, cancelButton]);
        AcceptButton = okButton;
        CancelButton = cancelButton;

        ApplyTheme(palette, [nameLabel, pathLabel], [browseButton, okButton, cancelButton]);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (string.IsNullOrWhiteSpace(_pathBox.Text))
        {
            _pathBox.Focus();
        }
        else
        {
            _nameBox.Focus();
            _nameBox.SelectAll();
        }
    }

    private void BrowseForFile()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "選擇常用檔案",
            Filter = "所有檔案 (*.*)|*.*|文字檔 (*.txt;*.log;*.md)|*.txt;*.log;*.md|程式碼 (*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml)|*.cs;*.js;*.ts;*.py;*.json;*.xml;*.sql;*.yaml",
            CheckFileExists = true
        };

        if (!string.IsNullOrWhiteSpace(_pathBox.Text))
        {
            var dir = Path.GetDirectoryName(_pathBox.Text.Trim());
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                ofd.InitialDirectory = dir;
            }
        }

        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            _pathBox.Text = ofd.FileName;
            if (string.IsNullOrWhiteSpace(_nameBox.Text))
            {
                _nameBox.Text = Path.GetFileName(ofd.FileName);
            }
        }
    }

    private void ApplyTheme(ThemePalette palette, Label[] labels, Button[] buttons)
    {
        BackColor = palette.SurfaceBack;
        ForeColor = palette.TextPrimary;

        foreach (var lbl in labels)
        {
            lbl.ForeColor = palette.TextPrimary;
        }

        foreach (var tb in new[] { _nameBox, _pathBox })
        {
            tb.BackColor = palette.EditorBack;
            tb.ForeColor = palette.TextPrimary;
        }

        foreach (var btn in buttons)
        {
            btn.BackColor = palette.TabInactiveBack;
            btn.ForeColor = palette.TextPrimary;
            btn.FlatAppearance.BorderColor = palette.BorderColor;
        }

        HandleCreated += (_, _) => ThemeService.ApplyTitleBarTheme(Handle, palette.IsDark);
    }
}
