namespace MyNotepad.Models;

public sealed class AppSettings
{
    public string DisplayMode { get; set; } = "System";
    public string ThemeColor { get; set; } = "classic-blue";
    public string FontFamily { get; set; } = "Courier New";
    public float FontSize { get; set; } = 11f;
    public int EditorZoom { get; set; }
    public bool WordWrap { get; set; }
    public bool ShowLineNumbers { get; set; } = true;
    public bool ShowWhitespace { get; set; }
    public bool ShowEndOfLine { get; set; }
    public bool ShowToolbar { get; set; } = true;
    public int TabWidth { get; set; } = 4;
    public bool UseSpacesForTabs { get; set; } = true;
    public int LargeFileThresholdMb { get; set; } = 20;
    public bool HasSavedWindowBounds { get; set; }
    public int WindowX { get; set; }
    public int WindowY { get; set; }
    public int WindowWidth { get; set; } = 1100;
    public int WindowHeight { get; set; } = 720;
    public bool WindowMaximized { get; set; }
}
