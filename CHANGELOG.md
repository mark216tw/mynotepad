# Changelog

## [1.1.1] - 2026-12-10
### Added
- 專案文件：新增繁體中文 `docs/USAGE.md`、`docs/ARCHITECTURE.md`、`docs/DESIGN.md`、`docs/BUILD.md`、`docs/FAQ.md` 與 `LICENSE`（MIT）。
- 首度發佈 GitHub Release，提供 `win-x64` 與 `win-arm64` 非 Self-Contained 壓縮檔。

### Changed
- 重寫 `README.md`，補充下載、系統需求、快速上手與文件導覽。
- 更新 `RELEASE_NOTES.md` 為 v1.1.1 內容。

### Fixed
- 重繪多解析度應用程式圖示，改為藍色漸層圓角底色、右上左下鉛筆且筆尖朝內。
- 記住 `Ctrl+滑鼠滾輪` 調整的字型縮放，重開後自動還原。
- 修正尋找與取代視窗勾選框左側被截斷的問題。
- 修正工具列按鈕啟用後滑鼠移入變黑、難以辨識的問題。

## [1.1.0] - 2026-12-10
### Added
- 新增「主題顏色」設定，提供 10 種獨立於深淺模式的主題色（經典藍、黃色護眼、森林綠、暮色紫、中性灰、珊瑚紅、海洋青、日落橘、櫻花粉、靛藍夜），皆支援淺色與深色模式即時切換。
- 擴充副檔名與常見檔名（如 `Dockerfile`、`.gitignore`、`.env`）自動語法偵測，新增 Java/Kotlin、Go、Rust、PHP、Shell/Bash 語法支援，並於另存變更副檔名時自動切換語法。
- 新增 `SystemEvents.UserPreferenceChanged` 監聽，跟隨系統模式時可即時同步 Windows 深淺色切換。

### Changed
- 頁簽最大寬度由 210px 縮小至 148px。
- 工具列全部改為主題自適應向量圖示。
- 預設字型改為 `Courier New`。
- 「主題」選單更名為「顯示模式」（跟隨系統／淺色模式／深色模式），預設改為「跟隨系統」。
- 重繪高辨識度多解析度應用程式圖示（`mynotepad.ico`）。

### Fixed
- 修正尋找與取代視窗按鈕文字下方被截斷的問題（按鈕高度增至 30px 並重新調整版面間距）。

## [1.0.0] - 2026-12-09
### Added
- 初版 `mynotepad` Windows 純文字編輯器（.NET 10 + WinForms + Scintilla5.NET）。
- 自繪現代頁簽列：支援關閉按鈕、中鍵關閉、空白處雙擊開新頁簽、拖曳重排、Dirty 標記點與右鍵選單。
- 自動暫存與無提示退出（Atomic 原子寫入），啟動時自動還原上次頁簽與延遲建立背景編輯器。
- 單一頁簽關閉確認與 `Ctrl+Shift+T` 復原最近關閉頁簽（保留 20 筆）。
- 14 種語法高亮、括號配對、程式碼摺疊、深色/淺色/跟隨系統主題與 Windows 11 原生深色標題列。
- 尋找/取代/標記對話框（Normal / Extended / Regex）與跨頁簽搜尋結果面板。
- 書籤、多游標、欄編輯、20MB 大檔模式、外部檔案變更偵測、多編碼與 EOL 轉換。
- 單一實例（Mutex + Named Pipe，支援 `-n<line>`）與 Portable 免安裝模式。
- 視窗位置與大小記憶（含多螢幕邊界檢查）與應用程式圖示。
