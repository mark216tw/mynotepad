using ScintillaNET;

namespace MyNotepad.Services;

public sealed record LanguageInfo(
    string Id,
    string DisplayName,
    string LexerName,
    string[] Extensions);

public static class LanguageService
{
    public static readonly LanguageInfo[] Languages =
    [
        new("text", "Plain Text", "null", [".txt", ".log", ".csv", ".tsv"]),
        new("json", "JSON", "json", [".json", ".jsonc", ".jsonl", ".arb"]),
        new("xml", "XML / HTML", "xml", [".xml", ".html", ".htm", ".xhtml", ".xaml", ".csproj", ".vbproj", ".fsproj", ".props", ".targets", ".svg", ".config", ".resx", ".resw", ".manifest", ".plist"]),
        new("yaml", "YAML", "yaml", [".yaml", ".yml"]),
        new("sql", "SQL", "sql", [".sql", ".ddl", ".dml"]),
        new("javascript", "JavaScript / TS", "cpp", [".js", ".mjs", ".cjs", ".ts", ".mts", ".cts", ".tsx", ".jsx", ".vue"]),
        new("python", "Python", "python", [".py", ".pyw", ".pyi"]),
        new("csharp", "C#", "cpp", [".cs", ".csx", ".razor"]),
        new("cpp", "C / C++", "cpp", [".c", ".h", ".cpp", ".hpp", ".cc", ".cxx", ".hh", ".hxx", ".ino"]),
        new("java", "Java / Kotlin", "cpp", [".java", ".kt", ".kts", ".gradle", ".groovy"]),
        new("go", "Go", "cpp", [".go"]),
        new("rust", "Rust", "cpp", [".rs"]),
        new("php", "PHP", "cpp", [".php", ".phtml"]),
        new("css", "CSS", "css", [".css", ".scss", ".less", ".sass"]),
        new("markdown", "Markdown", "markdown", [".md", ".markdown", ".mdx"]),
        new("ini", "INI / Properties", "props", [".ini", ".cfg", ".conf", ".properties", ".env", ".toml", ".editorconfig", ".gitignore", ".gitattributes"]),
        new("shell", "Shell / Bash", "bash", [".sh", ".bash", ".zsh"]),
        new("batch", "Batch", "batch", [".bat", ".cmd"]),
        new("powershell", "PowerShell", "powershell", [".ps1", ".psm1", ".psd1"])
    ];

    public static LanguageInfo GetById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Languages[0];
        }

        return Languages.FirstOrDefault(l => l.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? Languages[0];
    }

    public static string DetectFromFilePath(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return "text";
        }

        var fileName = Path.GetFileName(filePath);
        if (string.IsNullOrEmpty(fileName))
        {
            return "text";
        }

        // Handle well-known dotfiles or extensionless filenames
        var specialMatch = fileName.ToLowerInvariant() switch
        {
            ".bashrc" or ".zshrc" or ".profile" or "dockerfile" => "shell",
            ".gitignore" or ".gitattributes" or ".editorconfig" or ".env" => "ini",
            ".eslintrc" or ".prettierrc" => "json",
            _ => null
        };
        if (specialMatch is not null)
        {
            return specialMatch;
        }

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext))
        {
            return "text";
        }

        var match = Languages.FirstOrDefault(l =>
            l.Extensions.Any(e => e.Equals(ext, StringComparison.OrdinalIgnoreCase)));

        return match?.Id ?? "text";
    }

    public static string GetLineCommentPrefix(string? languageId)
    {
        return (languageId ?? "text").ToLowerInvariant() switch
        {
            "csharp" or "cpp" or "javascript" or "java" or "go" or "rust" or "php" or "json" or "css" => "//",
            "python" or "yaml" or "shell" or "powershell" or "ini" => "#",
            "sql" => "--",
            "batch" => "REM",
            _ => "//"
        };
    }

    public static void ApplyLanguage(Scintilla editor, string languageId, ThemePalette palette, bool isLargeFileMode)
    {
        var lang = isLargeFileMode ? Languages[0] : GetById(languageId);

        editor.LexerName = lang.LexerName;
        editor.StyleClearAll();
        ApplyBaseStyles(editor, palette);

        if (isLargeFileMode || lang.Id == "text")
        {
            editor.SetProperty("fold", "0");
            return;
        }

        editor.SetProperty("fold", "1");
        editor.SetProperty("fold.compact", "1");

        switch (lang.Id)
        {
            case "json":
                ApplyJsonStyles(editor, palette);
                break;
            case "xml":
                ApplyXmlStyles(editor, palette);
                break;
            case "yaml":
                ApplyYamlStyles(editor, palette);
                break;
            case "sql":
                ApplySqlStyles(editor, palette);
                break;
            case "csharp":
                ApplyCppFamilyStyles(editor, palette,
                    "abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly record ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using var virtual void volatile while async await yield partial get set init required",
                    "Task ValueTask List Dictionary HashSet StringBuilder Console File Path Directory Guid DateTime TimeSpan CancellationToken Action Func");
                break;
            case "javascript":
                ApplyCppFamilyStyles(editor, palette,
                    "async await break case catch class const continue debugger default delete do else enum export extends false finally for from function if import in instanceof interface let new null of package private protected public return static super switch this throw true try type typeof undefined var void while with yield",
                    "Array Boolean Date Error Function JSON Map Math Number Object Promise Proxy Reflect RegExp Set String Symbol console window document globalThis");
                break;
            case "cpp":
                ApplyCppFamilyStyles(editor, palette,
                    "alignas alignof auto bool break case catch char class const constexpr continue default delete do double else enum explicit extern false float for friend goto if inline int long mutable namespace new noexcept nullptr operator private protected public register return short signed sizeof static struct switch template this throw true try typedef typename union unsigned using virtual void volatile while",
                    "std string vector map unordered_map set shared_ptr unique_ptr size_t int32_t int64_t uint32_t uint64_t");
                break;
            case "java":
                ApplyCppFamilyStyles(editor, palette,
                    "abstract assert boolean break byte case catch char class const continue default do double else enum extends final finally float for fun goto if implements import in instanceof int interface long native new null object open override package private protected public return sealed short static strictfp super switch synchronized this throw throws transient true false try val var void volatile when while",
                    "String Object Integer Long Double Boolean List Map Set ArrayList HashMap Optional Stream CompletableFuture Exception RuntimeException System");
                break;
            case "go":
                ApplyCppFamilyStyles(editor, palette,
                    "break case chan const continue default defer else fallthrough for func go goto if import interface map package range return select struct switch type var true false nil iota",
                    "bool byte complex64 complex128 error float32 float64 int int8 int16 int32 int64 rune string uint uint8 uint16 uint32 uint64 uintptr any comparable");
                break;
            case "rust":
                ApplyCppFamilyStyles(editor, palette,
                    "as async await break const continue crate dyn else enum extern false fn for if impl in let loop match mod move mut pub ref return self Self static struct super trait true type unsafe use where while",
                    "bool char str i8 i16 i32 i64 i128 isize u8 u16 u32 u64 u128 usize f32 f64 String Vec Option Result Box Arc Rc HashMap HashSet");
                break;
            case "php":
                ApplyCppFamilyStyles(editor, palette,
                    "abstract and array as break callable case catch class clone const continue declare default do echo else elseif empty enddeclare endfor endforeach endif endswitch endwhile enum eval exit extends final finally fn for foreach function global goto if implements include include_once instanceof insteadof interface isset list match namespace new or print private protected public readonly require require_once return static switch throw trait try unset use var while xor yield true false null",
                    "int float string bool array object iterable mixed void never self parent static Exception Throwable DateTime");
                break;
            case "shell":
                ApplyBashStyles(editor, palette);
                break;
            case "python":
                ApplyPythonStyles(editor, palette);
                break;
            case "css":
                ApplyCssStyles(editor, palette);
                break;
            case "markdown":
                ApplyMarkdownStyles(editor, palette);
                break;
            case "ini":
                ApplyPropertiesStyles(editor, palette);
                break;
            case "batch":
                ApplyBatchStyles(editor, palette);
                break;
            case "powershell":
                ApplyPowerShellStyles(editor, palette);
                break;
        }
    }

    private static void ApplyBaseStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Default].BackColor = palette.EditorBack;
        editor.Styles[Style.Default].ForeColor = palette.EditorFore;
        editor.Styles[Style.LineNumber].BackColor = palette.LineNumberBack;
        editor.Styles[Style.LineNumber].ForeColor = palette.LineNumberFore;
        editor.Styles[Style.BraceLight].BackColor = palette.BraceBack;
        editor.Styles[Style.BraceLight].ForeColor = palette.BraceFore;
        editor.Styles[Style.BraceBad].BackColor = Color.FromArgb(160, 40, 40);
        editor.Styles[Style.BraceBad].ForeColor = Color.White;
        editor.Styles[Style.IndentGuide].ForeColor = palette.BorderColor;
    }

    private static void ApplyJsonStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Json.Default].ForeColor = palette.EditorFore;
        editor.Styles[Style.Json.Number].ForeColor = palette.SyntaxNumber;
        editor.Styles[Style.Json.String].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Json.StringEol].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Json.PropertyName].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Json.EscapeSequence].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Json.LineComment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Json.BlockComment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Json.Operator].ForeColor = palette.SyntaxOperator;
        editor.Styles[Style.Json.Keyword].ForeColor = palette.SyntaxKeyword;
        editor.SetKeywords(0, "true false null");
    }

    private static void ApplyXmlStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Xml.Tag].ForeColor = palette.SyntaxTag;
        editor.Styles[Style.Xml.TagUnknown].ForeColor = palette.SyntaxTag;
        editor.Styles[Style.Xml.Attribute].ForeColor = palette.SyntaxAttribute;
        editor.Styles[Style.Xml.AttributeUnknown].ForeColor = palette.SyntaxAttribute;
        editor.Styles[Style.Xml.Number].ForeColor = palette.SyntaxNumber;
        editor.Styles[Style.Xml.DoubleString].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Xml.SingleString].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Xml.Comment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Xml.Entity].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Xml.TagEnd].ForeColor = palette.SyntaxTag;
        editor.Styles[Style.Xml.XmlStart].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Xml.XmlEnd].ForeColor = palette.SyntaxKeyword;
    }

    private static void ApplyYamlStyles(Scintilla editor, ThemePalette palette)
    {
        // Lexilla YAML style indices: 0=Default, 1=Comment, 2=Identifier, 3=Keyword, 4=Number, 5=Reference, 6=Document, 7=Text, 9=Operator
        editor.Styles[1].ForeColor = palette.SyntaxComment;
        editor.Styles[2].ForeColor = palette.SyntaxProperty;
        editor.Styles[3].ForeColor = palette.SyntaxKeyword;
        editor.Styles[4].ForeColor = palette.SyntaxNumber;
        editor.Styles[5].ForeColor = palette.SyntaxType;
        editor.Styles[6].ForeColor = palette.SyntaxKeyword;
        editor.Styles[7].ForeColor = palette.SyntaxString;
        editor.Styles[9].ForeColor = palette.SyntaxOperator;
        editor.SetKeywords(0, "true false yes no null on off");
    }

    private static void ApplySqlStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Sql.Comment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Sql.CommentLine].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Sql.CommentDoc].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Sql.Number].ForeColor = palette.SyntaxNumber;
        editor.Styles[Style.Sql.Word].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Sql.Word2].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Sql.String].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Sql.Character].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Sql.Operator].ForeColor = palette.SyntaxOperator;
        editor.SetKeywords(0, "select from where join inner left right outer full on group by order having union all distinct insert into values update set delete create alter drop table view index trigger procedure function as and or not in is null like between exists case when then else end top limit offset asc desc");
        editor.SetKeywords(1, "int bigint smallint tinyint bit decimal numeric float real varchar nvarchar char nchar text date datetime datetime2 timestamp uuid json count sum avg min max coalesce isnull cast convert");
    }

    private static void ApplyCppFamilyStyles(Scintilla editor, ThemePalette palette, string keywords, string types)
    {
        editor.Styles[Style.Cpp.Comment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Cpp.CommentLine].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Cpp.CommentDoc].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Cpp.Number].ForeColor = palette.SyntaxNumber;
        editor.Styles[Style.Cpp.Word].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Cpp.Word2].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Cpp.String].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Cpp.Character].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Cpp.Verbatim].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Cpp.Preprocessor].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Cpp.Operator].ForeColor = palette.SyntaxOperator;
        editor.SetKeywords(0, keywords);
        editor.SetKeywords(1, types);
    }

    private static void ApplyPythonStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Python.CommentLine].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Python.CommentBlock].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Python.Number].ForeColor = palette.SyntaxNumber;
        editor.Styles[Style.Python.String].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Python.Character].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Python.Triple].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Python.TripleDouble].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Python.Word].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Python.Word2].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Python.ClassName].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Python.DefName].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Python.Decorator].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Python.Operator].ForeColor = palette.SyntaxOperator;
        editor.SetKeywords(0, "and as assert async await break class continue def del elif else except False finally for from global if import in is lambda None nonlocal not or pass raise return True try while with yield match case");
        editor.SetKeywords(1, "int float str bool list dict set tuple bytes len range print open enumerate zip map filter isinstance type super object Exception");
    }

    private static void ApplyCssStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Css.Tag].ForeColor = palette.SyntaxTag;
        editor.Styles[Style.Css.Class].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Css.Id].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Css.PseudoClass].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Css.Identifier].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Css.Identifier2].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Css.Value].ForeColor = palette.SyntaxNumber;
        editor.Styles[Style.Css.Comment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Css.DoubleString].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Css.SingleString].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Css.Operator].ForeColor = palette.SyntaxOperator;
    }

    private static void ApplyMarkdownStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Markdown.Header1].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Markdown.Header1].Bold = true;
        editor.Styles[Style.Markdown.Header2].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Markdown.Header2].Bold = true;
        editor.Styles[Style.Markdown.Header3].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Markdown.Header3].Bold = true;
        editor.Styles[Style.Markdown.Strong1].Bold = true;
        editor.Styles[Style.Markdown.Strong2].Bold = true;
        editor.Styles[Style.Markdown.Em1].Italic = true;
        editor.Styles[Style.Markdown.Em2].Italic = true;
        editor.Styles[Style.Markdown.Code].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Markdown.Code2].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Markdown.CodeBk].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Markdown.Link].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Markdown.BlockQuote].ForeColor = palette.SyntaxComment;
    }

    private static void ApplyPropertiesStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Properties.Comment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Properties.Section].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Properties.Section].Bold = true;
        editor.Styles[Style.Properties.Assignment].ForeColor = palette.SyntaxOperator;
        editor.Styles[Style.Properties.Key].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Properties.DefVal].ForeColor = palette.SyntaxString;
    }

    private static void ApplyBatchStyles(Scintilla editor, ThemePalette palette)
    {
        editor.Styles[Style.Batch.Comment].ForeColor = palette.SyntaxComment;
        editor.Styles[Style.Batch.Word].ForeColor = palette.SyntaxKeyword;
        editor.Styles[Style.Batch.Label].ForeColor = palette.SyntaxType;
        editor.Styles[Style.Batch.Command].ForeColor = palette.SyntaxProperty;
        editor.Styles[Style.Batch.Identifier].ForeColor = palette.SyntaxString;
        editor.Styles[Style.Batch.Operator].ForeColor = palette.SyntaxOperator;
        editor.SetKeywords(0, "rem set if else for in do call goto echo off on exit setlocal endlocal cd dir copy move del mkdir rmdir start pause title");
    }

    private static void ApplyBashStyles(Scintilla editor, ThemePalette palette)
    {
        // Lexilla Bash style indices: 2=CommentLine, 3=Number, 4=Word, 5=String, 6=Character, 7=Operator, 9=Scalar, 10=Param
        editor.Styles[2].ForeColor = palette.SyntaxComment;
        editor.Styles[3].ForeColor = palette.SyntaxNumber;
        editor.Styles[4].ForeColor = palette.SyntaxKeyword;
        editor.Styles[5].ForeColor = palette.SyntaxString;
        editor.Styles[6].ForeColor = palette.SyntaxString;
        editor.Styles[7].ForeColor = palette.SyntaxOperator;
        editor.Styles[9].ForeColor = palette.SyntaxProperty;
        editor.Styles[10].ForeColor = palette.SyntaxType;
        editor.SetKeywords(0, "if then else elif fi case esac for select while until do done in function time coproc export local readonly declare unset return exit break continue shift trap eval exec source echo printf read cd pwd ls cp mv rm mkdir rmdir chmod chown grep sed awk find curl wget git docker");
    }

    private static void ApplyPowerShellStyles(Scintilla editor, ThemePalette palette)
    {
        // Lexilla PowerShell style indices: 1=Comment, 2=String, 3=Character, 4=Number, 5=Variable, 6=Operator, 8=Keyword, 9=Cmdlet, 13=CommentStream
        editor.Styles[1].ForeColor = palette.SyntaxComment;
        editor.Styles[13].ForeColor = palette.SyntaxComment;
        editor.Styles[2].ForeColor = palette.SyntaxString;
        editor.Styles[3].ForeColor = palette.SyntaxString;
        editor.Styles[4].ForeColor = palette.SyntaxNumber;
        editor.Styles[5].ForeColor = palette.SyntaxProperty;
        editor.Styles[6].ForeColor = palette.SyntaxOperator;
        editor.Styles[8].ForeColor = palette.SyntaxKeyword;
        editor.Styles[9].ForeColor = palette.SyntaxType;
        editor.SetKeywords(0, "begin break catch class continue data do dynamicparam else elseif end enum exit filter finally for foreach from function if in param process return switch throw trap try until using while");
    }
}
