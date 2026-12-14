namespace MyNotepad.Models;

public sealed class FavoriteFileLink
{
    public string Name { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;

    public string GetDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(Name))
        {
            return Name.Trim();
        }

        if (!string.IsNullOrWhiteSpace(FilePath))
        {
            var fileName = Path.GetFileName(FilePath.Trim());
            if (!string.IsNullOrEmpty(fileName))
            {
                return fileName;
            }

            return FilePath.Trim();
        }

        return "(未命名)";
    }

    public FavoriteFileLink Clone() => new()
    {
        Name = Name,
        FilePath = FilePath
    };
}
