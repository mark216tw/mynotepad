# mynotepad v1.6.0 發行說明

`mynotepad` 是主打「**開了就寫、關了不問、再開都在**」的 Windows 11 輕量純文字編輯器。本次更新大幅強化搜尋取代、選取編輯、外部檔案監控與頁簽操作體驗。

## 下載

| 檔案 | 架構 |
| --- | --- |
| `mynotepad-v1.6.0-win-x64.zip` | x64（Intel / AMD） |
| `mynotepad-v1.6.0-win-arm64.zip` | arm64（Windows on Arm） |

> 本版本為 **framework-dependent（非 Self-Contained）**，執行前請先安裝 **.NET 10 Desktop Runtime**（對應 x64 或 arm64）：<https://dotnet.microsoft.com/download/dotnet/10.0>

解壓縮後直接執行 `mynotepad.exe` 即可，**不提供安裝程式**。

## 重點特色

- **無痛自動暫存**：關閉程式完全不詢問儲存，下次開啟原封不動還原頁簽、內容、游標與捲動位置。
- **快速啟動**：背景頁簽採延遲載入，即使保留數十個頁簽依然迅速。
- **熟悉的編輯體驗**：19 種語法高亮、Regex 尋找取代、跨頁簽搜尋、書籤、多游標、欄編輯、編碼與換行切換、拖放開檔。
- **顯示模式與主題顏色**：跟隨系統／淺色／深色，搭配 10 種主題色，支援 Windows 11 深色標題列。
- **綠色免安裝**：在執行檔旁放置 `portable.flag` 或建立 `data/`，設定與暫存即集中於 `data/`。

## 本版變更

### 新增
- **選取同詞自動高亮**：選取長度 2 以上的字詞時，自動高亮文件中所有相同出現位置（大檔模式自動停用）。
- **主題化中文右鍵選單**：取代 Scintilla 原生英文選單，跟隨深淺色與主題配色，整合行註解、複製目前行、選取下一個相同詞、書籤、大小寫轉換與 JSON／XML 格式化。
- **行註解與多游標選詞**：`Ctrl+/` 依語法自動切換行註解，`Alt+J` 選取下一個相同詞，`Ctrl+Shift+L` 選取全部相同詞。
- **搜尋與取代升級**：搜尋／取代歷史紀錄（最近 20 筆）、高 DPI 友善版面、「僅在選取範圍內取代」、第 X / N 筆即時統計，結果面板可拖曳並支援右鍵複製。
- **外部變更通知條與 Tail 模式**：檔案被外部修改時改以編輯器上方橫條提示，不再阻塞操作；新增「檔案 → 監控檔案變化 (Tail)」自動追蹤並捲動至檔尾。
- **頁簽快速切換**：`Ctrl+1` ~ `Ctrl+8` 切換對應頁簽、`Ctrl+9` 跳至最後一個頁簽。
- 常用檔案連結、快速切換面板（`Ctrl+P`）、最近開啟檔案、頁簽釘選／重新命名、純文字整理與格式化工具、Windows 檔案總管右鍵選單等自 v1.1.1 以來累積的功能。

### 改進
- 一般／延伸模式改用 Scintilla 原生 `SearchInTarget`，避免每次搜尋配置整份文件字串；同步修正 Regex 單筆取代在 lookbehind／錨點情境的比對問題。
- 以 Scintilla `SavePointReached`／`SavePointLeft` 精準追蹤未儲存狀態，復原至存檔狀態時自動清除未儲存圓點。
- 背景非同步備份佇列、JSON Source Generation、SIMD 編碼驗證與大檔串流寫入，改善冷啟動與大檔讀寫。
- 狀態列換行、編碼與語法快捷選單即時勾選目前項目，編碼選單支援「以指定編碼重新載入」。

### 修正
- 「關於 MyNotepad」改讀 `AssemblyInformationalVersion`，修正修訂版號顯示不符。
- 修正 `ChooseFontDialog` 字型物件未釋放，以及 `FindReplaceDialog` 重複掛載 `HandleCreated` 的問題。
- 修正偏好設定「大檔案精簡模式門檻」標題與輸入欄在高 DPI 下重疊。

## 系統需求

- Windows 11（build 22000 以上）
- .NET 10 Desktop Runtime
- x64 或 arm64 架構

## 授權

MIT License，Copyright (c) 2026 mark216tw。詳見 [LICENSE](https://github.com/mark216tw/mynotepad/blob/main/LICENSE)。
