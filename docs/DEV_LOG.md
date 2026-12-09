# 開發過程紀錄

## 2026-12-10 - v1.1.1（文件與首次發佈）

### 目標
補齊繁體中文專案文件，採用 MIT License，建立 GitHub 公開儲存庫，並發佈 x64／arm64 非 Self-Contained 壓縮檔。

### 變更
- 新增 `LICENSE`（MIT，Copyright (c) 2026 mark216tw）。
- 重寫 `README.md`：功能、下載、系統需求、快速上手、文件導覽與建置說明。
- 新增 `docs/USAGE.md`、`docs/ARCHITECTURE.md`、`docs/DESIGN.md`、`docs/BUILD.md`、`docs/FAQ.md`。
- 更新 `CHANGELOG.md`（補上 v1.1.1）與 `RELEASE_NOTES.md`（v1.1.1 發行說明）。
- 以 `dotnet publish -c Release -r win-x64|win-arm64 --self-contained false` 產生兩個 zip。
- 建立 GitHub 公開儲存庫 `mark216tw/mynotepad` 並推送。

### 問題與解法
- 非 Self-Contained 需確認 Scintilla5.NET 原生 DLL 是否涵蓋 arm64 → 檢查 NuGet 套件含 `runtimes/win-arm64/native/Scintilla.dll`、`Lexilla.dll`，可正常發佈。
- 發佈指令不可使用 `PublishSingleFile`，否則 Scintilla/Lexilla 原生 DLL 無法正確載入 → 保持一般資料夾輸出再壓縮。

### 待辦
- 於乾淨的 Windows 11 x64 與 arm64 機器實際啟動驗證。

## 2026-12-10 - v1.1.1

### 目標
修正四項使用體驗與視覺問題：重繪 AP 圖示（鉛筆右上左下、筆尖朝內、移除上方藍色列、增加底色）、記住 Ctrl+滑鼠滾輪調整的字型大小、修正搜尋視窗勾選框左側被截斷、修正工具列「自動換行」啟用後滑鼠移入變黑難以辨識。

### 變更
- `src/MyNotepad/Assets/mynotepad.ico`：重繪 16～256px 多解析度圖示，加入藍色漸層圓角方塊底色、移除原記事本上方藍色列，並將鉛筆改為右上左下方向、筆尖朝內指向文字區。
- `src/MyNotepad/Models/AppSettings.cs`、`src/MyNotepad/UI/ScintillaEditorFactory.cs`、`src/MyNotepad/UI/MainForm.cs`：新增 `EditorZoom` 設定欄位，監聽 `ZoomChanged` 同步所有頁簽縮放與行號欄寬度並防抖寫入設定檔，重開自動還原。
- `src/MyNotepad/UI/FindReplaceDialog.cs`：將「區分大小寫」、「全字拼寫須符合」、「循環搜尋」三個 `CheckBox` 改放於 `FlowLayoutPanel` 自動排版，避免高 DPI 與中文字型下彼此重疊截斷左側勾選框。
- `src/MyNotepad/Services/ThemeService.cs`：於 `ThemedToolStripRenderer` 自繪 `OnRenderButtonBackground`（圓角半透明主題色底＋邊框）並補齊 `ThemedColorTable` 缺少的 `Middle`／`ButtonCheckedHighlight` 色彩，修正啟用中工具列按鈕 hover 變黑問題。
- `tests/MyNotepad.Tests/SessionServiceTests.cs`：新增 `EditorZoom` 設定存取單元測試。

### 問題與解法
- 工具列 `ToolStripButton` 勾選後 hover 變黑：`ThemedColorTable` 未覆寫 `ButtonCheckedHighlight` 與 `Button*GradientMiddle`，導致 WinForms `ToolStripProfessionalRenderer` 在 `Checked && Selected` 時回退到深色系統預設漸層 → 改為在 `ThemedToolStripRenderer` 覆寫 `OnRenderButtonBackground` 統一依目前主題色與 `SurfaceBack` 混色繪製。
- 搜尋視窗勾選框左側被截掉：三個 `CheckBox` 原採固定 `X` 座標（14 / 122 / 262），中文字型實際寬度超出間距後由前一個控制項不透明背景覆蓋後一個控制項左側 → 改用 `FlowLayoutPanel` 動態排列。

### 待辦
- 無。

## 2026-12-10 - v1.1.0

### 目標
改善介面細節與客製化體驗：縮小頁簽最大寬度、工具列改為純向量圖示、強化副檔名自動語法偵測、預設字型改為 Courier New、重繪高辨識度 AP 圖示、將主題拆分為「顯示模式」（預設跟隨系統）與 10 種「主題顏色」，並修正搜尋視窗按鈕文字下方截斷問題。

### 變更
- `src/MyNotepad/UI/CustomTabStrip.cs`：縮小 `MaxTabWidth`（210 → 148）與 `MinTabWidth`（96 → 84），並修正 `+` 字型資源釋放。
- `src/MyNotepad/UI/ToolbarIconFactory.cs`：新增 GDI+ 向量繪製工具列圖示與主題顏色色票圖示，跟隨目前顯示模式與主題色即時重繪。
- `src/MyNotepad/Services/LanguageService.cs`：擴充至 19 種語法（新增 Java/Kotlin、Go、Rust、PHP、Shell/Bash 與常見 dotfile/副檔名偵測）。
- `src/MyNotepad/Models/AppSettings.cs`：預設字型改為 `Courier New`，設定拆分為 `DisplayMode`（預設 `System`）與 `ThemeColor`（預設 `classic-blue`）。
- `src/MyNotepad/Services/ThemeService.cs`：新增 10 種主題顏色（經典藍、黃色護眼、森林綠、暮色紫、中性灰、珊瑚紅、海洋青、日落橘、櫻花粉、靛藍夜），均獨立支援淺色與深色模式。
- `src/MyNotepad/UI/MainForm.cs`：工具列全改圖示、檢視選單改為「顯示模式」與「主題顏色」、監聽 `SystemEvents.UserPreferenceChanged` 即時同步系統模式、另存/改副檔名時自動重偵測語法、語法選單新增自動偵測與勾選同步。
- `src/MyNotepad/UI/FindReplaceDialog.cs`、`GoToLineDialog.cs`：按鈕高度增至 30px 並調整間距，避免高 DPI 與中文字型下方截斷。
- `src/MyNotepad/UI/SearchResultsPanel.cs`：結果清單字型改為 `Courier New`。
- `src/MyNotepad/Assets/mynotepad.ico`：重繪多解析度（16～256px）高對比記事本＋鉛筆圖示。
- `tests/MyNotepad.Tests/LanguageAndThemeTests.cs`：新增副檔名語法偵測、10 色主題與預設設定單元測試。

### 問題與解法
- 搜尋視窗按鈕原高度 25px 在 Windows 11 高 DPI 與中文微軟正黑體下會截斷文字底部 → 調整為 30px、加寬右側欄並統一設定 `TextAlign = MiddleCenter`。

### 待辦
- 若舊版已產生 `%AppData%\mynotepad\settings.json`，原本儲存的 `fontFamily` 仍會保留使用者先前設定，新安裝或重設設定檔將套用預設 `Courier New`。

## 2026-12-09 - v1.0.0

### 目標
從零建立 `mynotepad` Windows 輕量純文字編輯器，實現頁簽自動暫存、關閉 AP 不詢問儲存、重開自動還原上次頁簽，並提供類似 Notepad++ 的核心編輯體驗。

### 變更
- 專案骨架：`MyNotepad.sln`、`Directory.Build.props`、`Directory.Packages.props`、`src/MyNotepad/MyNotepad.csproj`、`tests/MyNotepad.Tests/MyNotepad.Tests.csproj`
- 核心模型與服務：`TabDocument`、`SessionState`、`AppSettings`、`AppPaths`、`EncodingService`、`SessionService`、`SearchEngine`、`SingleInstanceService`、`FileWatcherService`、`LanguageService`、`ThemeService`
- UI 與編輯器：`CustomTabStrip`、`ScintillaEditorFactory`、`MainForm`、`FindReplaceDialog`、`SearchResultsPanel`、`GoToLineDialog`、`Program.cs`、`Assets/mynotepad.ico`
- 單元測試：`AppPathsTests`、`EncodingServiceTests`、`SessionServiceTests`、`SearchEngineTests`、`SingleInstanceServiceTests`

### 問題與解法
- `NU1510` 警告（因 `TreatWarningsAsErrors` 視為錯誤）：.NET 10 已內建 `System.Text.Encoding.CodePages` → 從 `Directory.Packages.props` 與 `MyNotepad.csproj` 移除顯式套件參照。
- `NETSDK1135` 錯誤：`TargetPlatformMinVersion`（`10.0.22000.0`）高於 `TargetPlatformVersion`（`10.0.19041.0`）→ 將 `Directory.Build.props` 的 `TargetFramework` 調整為 `net10.0-windows10.0.22000.0`。
- `Scintilla5.NET` 7.1.1 過時 API 警告（`CS0618`）與 WinForms `WFO1000` → 改用 `SelectionBackColor`、`WhitespaceTextColor`、含 alpha 的 `CaretLineBackColor`，並為 `CustomTabStrip.SelectedIndex` 加上 `DesignerSerializationVisibility.Hidden`。

### 待辦
- 若需獨立單檔發佈（Release），可依使用者需求再執行 `dotnet publish`。
