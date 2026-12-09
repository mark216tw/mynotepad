# 系統架構與技術文件

本文件說明 `mynotepad` 的技術組成、專案結構、主要服務、資料流與重要實作細節，供維護與擴充參考。

---

## 1. 技術棧

| 分類 | 選用技術 |
| --- | --- |
| 語言 | C# 13（`LangVersion=latest`），啟用 nullable |
| 執行環境 | .NET 10（`net10.0-windows10.0.22000.0`） |
| UI 框架 | WinForms（`UseWindowsForms`，`OutputType=WinExe`） |
| 文字編輯器 | Scintilla5.NET 7.1.1（Scintilla + Lexilla 原生元件） |
| 高 DPI | `PerMonitorV2` |
| 序列化 | `System.Text.Json` |
| 測試 | xUnit 2.9.3 + Microsoft.NET.Test.Sdk |
| 套件管理 | Central Package Management（`Directory.Packages.props`） |
| 建置 | .NET SDK 風格專案 + `Directory.Build.props` |

最低平台為 Windows 11（`TargetPlatformMinVersion=10.0.22000.0`），目標框架亦提高至 `net10.0-windows10.0.22000.0` 以符合平台下限。

---

## 2. 方案與目錄結構

```
win-mynotepad-01/
├─ MyNotepad.sln
├─ Directory.Build.props          共用編譯設定與版本
├─ Directory.Packages.props       套件版本集中管理
├─ src/MyNotepad/
│  ├─ Program.cs                  程式進入點
│  ├─ Models/
│  │  ├─ AppSettings.cs           使用者設定
│  │  ├─ SessionState.cs          會話與已關閉頁簽紀錄
│  │  └─ TabDocument.cs           單一頁簽狀態（含延遲建立的編輯器）
│  ├─ Services/
│  │  ├─ AppPaths.cs              資料目錄與 Portable 判斷
│  │  ├─ EncodingService.cs       編碼偵測、讀寫與 EOL 處理
│  │  ├─ SessionService.cs        設定/會話/備份/回收桶持久化
│  │  ├─ SearchEngine.cs          一般/延伸/Regex 搜尋與取代
│  │  ├─ LanguageService.cs       語法定義與 Scintilla 樣式套用
│  │  ├─ ThemeService.cs          調色盤、主題顏色、工具列渲染、深色標題列
│  │  ├─ SingleInstanceService.cs Mutex + 具名管道單一實例
│  │  └─ FileWatcherService.cs    外部檔案變更偵測
│  ├─ UI/
│  │  ├─ MainForm.cs              主視窗與應用程式協調者
│  │  ├─ CustomTabStrip.cs        自繪頁簽列
│  │  ├─ ScintillaEditorFactory.cs 編輯器建立、設定、書籤、括號配對
│  │  ├─ FindReplaceDialog.cs     尋找/取代對話框
│  │  ├─ GoToLineDialog.cs        跳至行號
│  │  ├─ SearchResultsPanel.cs    跨頁簽搜尋結果面板
│  │  └─ ToolbarIconFactory.cs    向量工具列圖示
│  └─ Assets/mynotepad.ico        多解析度應用程式圖示
├─ tests/MyNotepad.Tests/         單元測試（44 項）
└─ docs/                          使用、架構、設計、建置與開發文件
```

命名空間根為 `MyNotepad`，組件名稱為 `mynotepad`。

---

## 3. 分層與職責

```
┌─────────────────────────────────────────────┐
│                  UI 層                        │
│  MainForm / CustomTabStrip / 對話框           │
│  ─ 事件協調、版面、使用者互動                  │
├─────────────────────────────────────────────┤
│                 服務層                        │
│  Session / Encoding / Search / Language      │
│  Theme / SingleInstance / FileWatcher        │
│  ─ 無 UI 相依（Theme/FileWatcher 除外）       │
├─────────────────────────────────────────────┤
│                 模型層                        │
│  AppSettings / SessionState / TabDocument    │
│  ─ 純資料與狀態                               │
└─────────────────────────────────────────────┘
```

- **UI 層**：`MainForm` 為協調者（coordinator），負責選單、工具列、頁簽切換、事件分派與服務呼叫。`CustomTabStrip` 為自繪控制項，`ScintillaEditorFactory` 封裝編輯器初始化。
- **服務層**：處理持久化、編碼、搜尋、語法、主題與跨程序通訊。`SessionService`、`EncodingService`、`SearchEngine`、`LanguageService`、`SingleInstanceService` 可獨立測試。
- **模型層**：`TabDocument` 持有頁簽狀態，並以 `Scintilla? Editor` 實作延遲建立。

> 本專案採 WinForms 直接事件模型，而非 MVVM。UI 狀態集中於 `MainForm`，模型與服務保持可測試性。

---

## 4. 啟動流程

```
Program.Main(args)
  ├─ EncodingService.EnsureCodePagesRegistered()  註冊 CodePages（Big5/GBK/Shift-JIS）
  ├─ SingleInstanceService.TryAcquirePrimary()
  │    ├─ 非主要實例 → SendArgsToPrimary(args) 後結束
  │    └─ 主要實例 → 繼續
  ├─ ApplicationConfiguration.Initialize()        初始化 WinForms / 高 DPI
  ├─ new AppPaths()                               決定資料目錄（Portable 判斷）
  ├─ new SessionService(paths)                    建立資料夾
  ├─ ParseArgs(args)                              解析初始檔案與行號
  ├─ SingleInstanceService.StartListening()        啟動具名管道伺服器
  └─ Application.Run(new MainForm(...))
```

`MainForm` 建構時載入 `AppSettings` 與 `SessionState`，建立選單、工具列、頁簽列與搜尋結果面板，並還原頁簽（僅作用中頁簽立即建立編輯器）。

---

## 5. 頁簽與編輯器

### TabDocument

| 欄位 | 用途 |
| --- | --- |
| `Id` | 頁簽唯一識別碼（GUID），對應備份檔名 |
| `FilePath` | 檔案路徑；`null` 表示未命名 |
| `IsDirty` | 是否有未儲存變更（顯示橘點） |
| `IsLargeFileMode` | 是否進入大檔模式 |
| `EncodingName` / `EolMode` | 目前編碼與換行格式 |
| `CaretPosition` / `FirstVisibleLine` | 還原游標與捲動位置 |
| `OriginalFileLastWriteUtc` | 外部變更比對基準 |
| `Editor` | 延遲建立的 `Scintilla` 實例 |
| `NeedsBackupFlush` | 是否需要將內容寫入備份 |

### 延遲建立（Lazy Scintilla）

還原會話時只為作用中頁簽呼叫 `ScintillaEditorFactory.Create`，其餘頁簽的 `Editor` 保持 `null`；切換到該頁簽時才建立並套用內容與樣式。此設計降低大量頁簽的冷啟動成本。

### 編輯器設定（ScintillaEditorFactory）

- 啟用多選取（`MultipleSelection`）、多游標輸入、矩形選取（`MouseSelectionRectangularSwitch`）。
- 邊界（margin）：行號、書籤、折疊。
- 書籤以 `MarkerSymbol.Circle` 表示，支援切換、前後跳躍、全部清除與循環。
- 括號配對使用 Scintilla 內建 `BraceHighlight`。

---

## 6. 持久化與資料流

### 資料目錄（AppPaths）

- Portable：程式目錄旁存在 `portable.flag` 或 `data\` 時使用 `.\data\`。
- 一般：`%LocalAppData%\mynotepad\`。
- 子目錄：`backup\`（作用中頁簽備份）、`trash\`（已關閉頁簽備份）。

### 自動暫存流程

```
使用者輸入
  └─ TextChanged / 編輯事件
       └─ ScheduleDebouncedBackup(doc)
            ├─ doc.NeedsBackupFlush = true
            └─ 重啟 1.5 秒 Timer
                 └─ FlushPendingBackups()
                      └─ SessionService.SaveBackup(id, text)
                           └─ WriteTextAtomic：寫 *.tmp → flush → File.Move(overwrite)
```

### 原子寫入

`SessionService.WriteTextAtomic` 與 `EncodingService.WriteFile` 都採「暫存檔 + 原子搬移」：

1. 在目標目錄建立唯一 `.tmp` 檔。
2. 寫入內容並 `Flush(flushToDisk: true)`。
3. 以 `File.Move(temp, target, overwrite: true)` 取代目標。
4. 失敗時盡力刪除 `.tmp`。

此策略避免寫入途中斷造成設定、會話或檔案毀損。

### 會話內容（session.json）

`SessionState` 包含 `ActiveTabIndex`、`NextUntitledNumber`、`Tabs`（`SessionTabRecord`）與 `ClosedTabs`（`ClosedTabRecord`）。已關閉頁簽最多保留 20 筆，超出時刪除最舊紀錄與其 trash 備份。

### 啟動清理

`SessionService.CleanupOrphanedFiles` 會刪除不屬於任何作用中或已關閉頁簽的孤立 `.bak`，避免暫存區累積。

---

## 7. 編碼處理（EncodingService）

- 讀取時依序偵測：UTF-8 BOM → UTF-16 LE/BE BOM → 合法 UTF-8 → 系統代碼頁回退。
- 合法 UTF-8 以 `throwOnInvalidBytes: true` 嚴格驗證。
- 支援編碼：UTF-8、UTF-8 BOM、UTF-16 LE/BE、Big5（950）、GBK（936）、Shift-JIS（932）、Windows-1252（1252）。
- 需要 `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)` 才能使用非 Unicode 代碼頁（於啟動時註冊）。
- EOL 偵測回傳 CRLF/LF/CR，並可正規化轉換。

---

## 8. 搜尋引擎（SearchEngine）

- `SearchMode`：`Normal`、`Extended`、`Regex`。
- 所有模式最終都轉為 `Regex`（Normal/Extended 會先 `Regex.Escape`）：
  - Normal：特殊字元跳脫。
  - Extended：先解析 `\n \r \t \0 \\` 再跳脫。
  - Regex：直接使用使用者樣式。
- 選項：大小寫、全字（`\b(?:...)\b`）、循環搜尋。
- 逾時保護：`TimeSpan.FromSeconds(5)`，避免災難性回溯。
- `FindAll` 會建立行首索引（二分搜尋），回傳行號、欄位、字元索引、長度與該行預覽（最多 200 字元）。
- `ReplaceAll` 依模式處理 `$` 跳脫與 Regex 群組替換。

---

## 9. 語法系統（LanguageService）

- 以 `LanguageInfo(Id, DisplayName, LexerName, Extensions)` 描述每種語言。
- `DetectFromFilePath`：先比對常見 dotfile／無副檔名檔名，再比對副檔名。
- `ApplyLanguage`：設定 `LexerName`、清除樣式、套用基底樣式與各語言關鍵字/樣式。
- 共用 `ThemePalette` 的語法色，確保主題切換一致。
- 大檔模式或純文字時關閉摺疊（`fold=0`），其餘啟用 `fold=1`。

支援 19 種語言，包含以 C++ lexer 模擬的 JavaScript/TypeScript、C#、Java/Kotlin、Go、Rust、PHP 等。

---

## 10. 主題系統（ThemeService）

- `ThemeColorOption` 定義 10 種主題顏色的強調色（淺色/深色各一）、選用的編輯區底色覆寫與色調強度。
- `Resolve(displayMode, themeColorId)` 產生 `ThemePalette`：
  - `displayMode`：`System`（讀取登錄檔 `AppsUseLightTheme`）、`Light`、`Dark`。
  - 以強調色與基底色 `Blend` 混色，產生視窗、頁簽、邊界、語法色等完整調色盤。
- `ApplyTitleBarTheme` 透過 `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE)` 套用深色標題列。
- `CreateToolStripRenderer` 回傳自訂 `ToolStripProfessionalRenderer`：
  - 覆寫 `OnRenderButtonBackground` 繪製圓角按鈕（含 checked/hover/pressed 狀態）。
  - `ThemedColorTable` 補齊選單與按鈕各狀態色彩，避免深色模式下回退為系統深色漸層。
- 跟隨系統模式時，`MainForm` 監聽 `SystemEvents.UserPreferenceChanged` 即時重繪。

---

## 11. 單一實例與 CLI（SingleInstanceService）

```mermaid
sequenceDiagram
    participant A as 第二個 mynotepad.exe
    participant B as 既有主要實例
    A->>A: TryAcquirePrimary() 失敗
    A->>B: Named Pipe 傳送 LaunchRequest(JSON)
    B->>B: LaunchRequestReceived 事件
    B->>B: 開啟/切換頁簽、跳至行號
    A->>A: 結束
```

- 互斥鎖名稱：`Local\MyNotepad_<使用者名>_Mutex`。
- 具名管道名稱：`MyNotepad_<使用者名>_Pipe`。
- 傳輸格式：JSON 序列化的 `LaunchRequest(FilePaths, GoToLine)`。
- 參數解析：`-n<行號>` 或 `-n <行號>`；其餘非 `-` 開頭視為檔案路徑（轉為完整路徑）。
- 主要實例以非同步迴圈持續等待連線，透過 `CancellationToken` 於結束時停止。

---

## 12. 外部檔案變更（FileWatcherService）

- 於主視窗 `Activated` 時檢查作用中頁簽。
- 以 `LastWriteTimeUtc` 與紀錄基準比對，容忍 1 秒誤差；同一時間戳只提示一次。
- 檔案被刪除時標記 `IsMissingOnDisk` 並提示，內容仍保留。
- 重新載入或儲存後呼叫 `MarkSynced` 更新基準。

---

## 13. 高 DPI 與視窗狀態

- `ApplicationHighDpiMode=PerMonitorV2`。
- `AppSettings` 保存 `WindowX/Y/Width/Height/WindowMaximized` 與 `HasSavedWindowBounds`。
- 還原前檢查目前螢幕工作區，避免視窗落在可見範圍外。

---

## 14. 建置、測試與版本

- `Directory.Build.props`：`Version`、`AssemblyVersion`、`FileVersion`、nullable、`TreatWarningsAsErrors`。
- `Directory.Packages.props`：集中管理 `Scintilla5.NET`、xUnit 等版本。
- 測試涵蓋：路徑與 Portable、編碼偵測/轉換、會話與設定、搜尋引擎、單一實例參數解析、語言偵測與主題。
- 指令：`dotnet build`、`dotnet test`、`dotnet format --verify-no-changes`。

---

## 15. 發佈架構

發佈為 **framework-dependent（非 Self-Contained）**，依 RID 產生：

```
dotnet publish src/MyNotepad/MyNotepad.csproj -c Release -r win-x64 --self-contained false
dotnet publish src/MyNotepad/MyNotepad.csproj -c Release -r win-arm64 --self-contained false
```

Scintilla5.NET 套件已內含 `win-x64` 與 `win-arm64` 原生 `Scintilla.dll`、`Lexilla.dll`，發佈時會依 RID 帶入對應原生檔。使用者需另行安裝 .NET 10 Desktop Runtime。

---

## 16. 已知限制

- 僅支援 Windows 11 以上。
- 未提供安裝程式與自動更新。
- 大檔模式會停用語法著色以維持效能。
- 自動暫存以 UTF-8 無 BOM 寫入備份，還原後再依頁簽編碼處理。
- 單一實例以使用者為單位，不同使用者可各自執行。

---

## 17. 相關文件

- [使用指南](USAGE.md)
- [系統設計文件](DESIGN.md)
- [建置與發佈](BUILD.md)
- [開發紀錄](DEV_LOG.md)
