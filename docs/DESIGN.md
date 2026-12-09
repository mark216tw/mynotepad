# 系統設計文件

本文件描述 `mynotepad` 的設計目標、使用情境、關鍵設計決策、資料模型、狀態流程與非功能需求。實作細節請搭配 [系統架構與技術文件](ARCHITECTURE.md) 閱讀。

---

## 1. 設計目標

1. **零摩擦編輯**：開啟即可寫、關閉不詢問、下次無縫還原，降低「忘了存檔」造成的焦慮與資料遺失。
2. **快速啟動**：即使保留數十個頁簽，冷啟動仍應迅速；背景頁簽延遲載入。
3. **接近 Notepad++ 的編輯體驗**：語法高亮、Regex 尋找取代、跨頁簽搜尋、書籤、多游標、編碼與換行切換。
4. **視覺一致性**：深淺模式與 10 種主題色即時套用，貼近 Windows 11 Fluent 風格。
5. **可攜與低依賴**：支援 Portable 模式，發佈檔為 framework-dependent，不安裝、不寫登錄檔。
6. **可維護與可測試**：服務與 UI 分離，核心邏輯以單元測試涵蓋。

## 2. 非目標

- 不作為 IDE：不提供專案系統、編譯、偵錯、LSP 或 Git 整合。
- 不提供雲端同步、帳號或多人協作。
- 不支援 Windows 10 以前版本、macOS 或 Linux。
- 不提供安裝程式、自動更新或系統匣常駐。
- 不追求完整支援所有程式語言的語法與語意分析（僅樣式著色）。

## 3. 使用情境

| 情境 | 期望行為 |
| --- | --- |
| 隨手記下草稿後直接關閉 | 不詢問儲存；下次開啟草稿仍在 |
| 同時開啟多個日誌／設定檔 | 頁簽各自保留游標與捲動位置 |
| 從命令列開啟日誌並跳至錯誤行 | `mynotepad app.log -n42`，已開啟時轉交既有視窗 |
| 編輯 Big5 舊檔 | 自動偵測或手動以 Big5 重新載入 |
| 在大量檔案中搜尋字串 | 跨頁簽搜尋結果面板，點擊跳轉 |
| 夜間使用 | 深色模式或跟隨系統，搭配主題色 |
| 隨身碟攜帶 | Portable 模式，資料集中於 `data\` |

---

## 4. 關鍵設計決策

### 4.1 關閉不詢問 + 自動暫存

- **決策**：關閉整個程式時不提示儲存，改以背景自動暫存保留未存內容。
- **理由**：符合「記事本」的低摩擦心智模型；使用者不需為暫存草稿做決定。
- **代價**：暫存不同於存檔；需在文件中清楚區分，並以原子寫入降低毀損風險。
- **配套**：單一頁簽關閉仍提示（避免誤關）、`Ctrl+Shift+T` 可復原。

### 4.2 延遲建立 Scintilla

- **決策**：只有作用中頁簽建立原生編輯器，其餘頁簽僅保存文字與狀態。
- **理由**：Scintilla 為原生控制項，建立成本高；大量頁簽時可明顯改善冷啟動。
- **代價**：切換頁簽時需即時建立與套用內容；狀態同步需謹慎。

### 4.3 原子寫入

- **決策**：所有持久化（設定、會話、備份、存檔）都先寫 `.tmp` 再 `File.Move` 覆蓋。
- **理由**：避免斷電或當機造成半寫入檔案毀損。
- **代價**：需要額外磁碟 I/O 與清理失敗的暫存檔。

### 4.4 備份與回收桶分離

- **決策**：作用中頁簽備份放 `backup\`；關閉頁簽內容放 `trash\`，最多 20 筆。
- **理由**：清楚區分「目前工作」與「可復原歷史」，並可安全清理孤立檔案。

### 4.5 顯示模式與主題顏色正交

- **決策**：`DisplayMode`（系統/淺/深）與 `ThemeColor`（10 色）獨立組合。
- **理由**：使用者可同時選擇深色 + 森林綠等組合；避免主題數量爆炸（10 × 3）。
- **實作**：由 `ThemeService.Resolve` 以強調色混色產生完整調色盤。

### 4.6 單一實例 + 具名管道

- **決策**：以 Mutex 判斷主要實例，具名管道傳遞後續啟動參數。
- **理由**：符合桌面編輯器習慣，避免多個視窗爭用同一份會話與備份。
- **代價**：跨使用者以各自實例運作；管道需處理逾時與例外。

### 4.7 framework-dependent 發佈

- **決策**：Release 提供非 Self-Contained 的 x64／arm64 zip。
- **理由**：檔案較小、建置與更新單純；多數使用者可安裝共用執行階段。
- **代價**：使用者需先安裝 .NET 10 Desktop Runtime。

---

## 5. 元件責任

| 元件 | 責任 | 不負責 |
| --- | --- | --- |
| `MainForm` | 事件協調、選單/工具列、頁簽切換、服務呼叫 | 檔案格式細節、編碼演算法 |
| `CustomTabStrip` | 頁簽繪製、點擊/拖曳/中鍵、關閉 | 檔案狀態管理 |
| `TabDocument` | 單頁簽狀態與延遲編輯器 | 持久化 |
| `SessionService` | 設定/會話/備份/回收桶讀寫與清理 | 編碼轉換 |
| `EncodingService` | 編碼偵測、解碼、原子寫檔、EOL | 會話管理 |
| `SearchEngine` | 模式轉換、尋找、取代、結果定位 | UI 呈現 |
| `LanguageService` | 語法偵測與 Scintilla 樣式 | 主題調色盤 |
| `ThemeService` | 調色盤、工具列渲染、深色標題列 | 版面配置 |
| `SingleInstanceService` | 互斥鎖、管道伺服器/客戶端、參數解析 | 檔案開啟 |
| `FileWatcherService` | 外部變更/刪除偵測 | 重新載入 |

---

## 6. 資料模型

### 6.1 AppSettings

保存顯示模式、主題色、字型、縮放、自動換行、行號、空白/換行顯示、工具列、Tab 寬度、是否用空白取代 Tab、大檔門檻與視窗狀態。預設值：

| 設定 | 預設 |
| --- | --- |
| `DisplayMode` | `System` |
| `ThemeColor` | `classic-blue` |
| `FontFamily` / `FontSize` | `Courier New` / 11 |
| `ShowLineNumbers` | `true` |
| `ShowToolbar` | `true` |
| `TabWidth` / `UseSpacesForTabs` | 4 / `true` |
| `LargeFileThresholdMb` | 20 |

### 6.2 SessionState

| 欄位 | 說明 |
| --- | --- |
| `ActiveTabIndex` | 啟動時作用中頁簽 |
| `NextUntitledNumber` | 下一個未命名頁簽編號 |
| `Tabs` | 作用中頁簽紀錄清單 |
| `ClosedTabs` | 已關閉頁簽紀錄（上限 20） |

### 6.3 頁簽狀態轉換

```
[未命名/已開啟]
      │ 編輯
      ▼
   IsDirty = true ──(1.5s debounce)──► backup\<id>.bak
      │
      ├─ Ctrl+S / 另存 ──► 寫回檔案（原子）──► IsDirty = false、更新基準時間
      │
      ├─ 關閉單一頁簽 ──► 有變更? 提示 ──► trash\<id>.bak + ClosedTabRecord
      │
      └─ 關閉程式 ──► FlushPendingBackups ──► 寫入 session.json（不提示）
```

### 6.4 已關閉頁簽

`ClosedTabRecord` 記錄標題、檔案路徑、是否曾修改、是否有 trash 備份、編碼、EOL、語法、游標、捲動與關閉時間。復原時取出最後一筆並讀回 trash 內容。

---

## 7. 主要流程

### 7.1 啟動還原

```
載入 settings.json / session.json
  ├─ 套用顯示模式、主題、字型、視窗狀態
  ├─ 重建頁簽列（不建立背景編輯器）
  ├─ 還原作用中頁簽內容（備份 > 檔案 > 空）
  └─ 清理孤立備份
```

### 7.2 儲存

```
SaveTab(doc)
  ├─ 未命名 → 顯示另存對話框
  ├─ EncodingService.WriteFile(path, text, encoding)（原子）
  ├─ 更新 OriginalFileLastWriteUtc、IsDirty、標題
  ├─ 刪除該頁簽備份
  └─ 更新 session
```

### 7.3 關閉與復原

```
關閉單頁簽
  ├─ 若 Dirty/未命名 → 確認對話框
  ├─ SessionService.RecordClosedTab（必要時寫 trash）
  ├─ 刪除 backup
  └─ 更新 session

Ctrl+Shift+T
  └─ PopClosedTab → 讀回 trash（若有）→ 建立頁簽 → 刪除 trash
```

### 7.4 外部變更

```
視窗 Activated
  └─ CheckActiveFileExternalChanges
       ├─ 檔案不存在 → 提示（內容保留）
       └─ 修改時間較新 → 詢問是否重新載入
```

---

## 8. 錯誤處理與韌性

| 情況 | 策略 |
| --- | --- |
| 設定/會話 JSON 毀損 | 回退為預設值，不中斷啟動 |
| 寫檔失敗 | 刪除 `.tmp` 後重新拋出，由 UI 顯示錯誤 |
| 管道連線失敗/逾時 | 回傳失敗，第二次啟動結束 |
| 外部檔案刪除 | 標記缺失、保留編輯器內容 |
| Regex 災難性回溯 | 5 秒逾時 |
| 備份/回收桶刪除失敗 | 盡力而為（best-effort），不影響主流程 |
| 視窗位置在螢幕外 | 還原前以工作區檢查並修正 |

例外僅在可復原處捕捉；不吞掉需要提示使用者的錯誤。

---

## 9. 非功能需求

### 效能

- 冷啟動不建立背景編輯器。
- 自動暫存以 1.5 秒防抖批次寫入。
- 搜尋建立行首索引，定位為二分搜尋。
- 大檔（預設 ≥ 20 MB）停用語法著色與摺疊。

### 可靠性

- 原子寫入避免半寫入。
- 會話毀損可回退預設。
- 孤立備份自動清理。

### 可用性

- 破壞性操作（關閉未存頁簽）二次確認。
- 完整快速鍵與右鍵選單。
- 高 DPI（PerMonitorV2）與自訂繪製控制項。

### 安全性與隱私

- 不收集遙測、不上傳內容。
- 所有資料僅存於本機資料目錄。
- 不寫入登錄檔（讀取系統主題設定例外）。
- 無網路功能。

### 可攜性

- Portable 模式以檔案標記判斷，無需安裝。
- 資料與程式分離，便於備份與移機。

---

## 10. 擴充點

| 想新增 | 建議位置 |
| --- | --- |
| 新語法 | `LanguageService.Languages` 與樣式方法 |
| 新主題色 | `ThemeService.ThemeColors` |
| 新編碼 | `EncodingService.SupportedEncodings` 與 `GetEncodingByName` |
| 新搜尋模式 | `SearchMode` 與 `SearchEngine.BuildRegex` |
| 新 CLI 參數 | `SingleInstanceService.ParseArgs` 與 `LaunchRequest` |
| 新設定項 | `AppSettings` + UI 選單 + `ApplySettingsToAllEditors` |

擴充時請同步新增單元測試，並更新 `docs/DEV_LOG.md` 與 `CHANGELOG.md`。

---

## 11. 測試策略

- **單元測試**：不依賴 UI 的服務與模型（路徑、編碼、會話、搜尋、單一實例參數、語言、主題），共 44 項。
- **手動驗證**：頁簽延遲載入、拖曳重排、多游標、欄編輯、外部變更提示、深淺模式即時切換、高 DPI。
- **建置驗證**：`dotnet build` 零警告零錯誤（`TreatWarningsAsErrors`）。

---

## 12. 版本與發佈

- 版本格式 `主.次.修`，定義於 `Directory.Build.props`。
- 功能變更遞增修訂版；主次版變更時同步調整 `AssemblyVersion`。
- Release 產出 `win-x64` 與 `win-arm64` 兩個非 Self-Contained zip，不含安裝程式。
- 發佈說明以 `RELEASE_NOTES.md` 為準，變更明細見 `CHANGELOG.md`。

---

## 13. 相關文件

- [使用指南](USAGE.md)
- [系統架構與技術文件](ARCHITECTURE.md)
- [建置與發佈](BUILD.md)
- [常見問題](FAQ.md)
