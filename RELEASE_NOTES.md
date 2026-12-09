# mynotepad v1.1.1 發行說明

`mynotepad` 是主打「**開了就寫、關了不問、再開都在**」的 Windows 11 輕量純文字編輯器。本次為首度公開釋出，提供 x64 與 arm64 兩種架構的免安裝壓縮檔。

## 下載

| 檔案 | 架構 |
| --- | --- |
| `mynotepad-v1.1.1-win-x64.zip` | x64（Intel / AMD） |
| `mynotepad-v1.1.1-win-arm64.zip` | arm64（Windows on Arm） |

> 本版本為 **framework-dependent（非 Self-Contained）**，執行前請先安裝 **.NET 10 Desktop Runtime**（對應 x64 或 arm64）：<https://dotnet.microsoft.com/download/dotnet/10.0>

解壓縮後直接執行 `mynotepad.exe` 即可，**不提供安裝程式**。

## 重點特色

- **無痛自動暫存**：關閉程式完全不詢問儲存，下次開啟原封不動還原頁簽、內容、游標與捲動位置。
- **快速啟動**：背景頁簽採延遲載入，即使保留數十個頁簽依然迅速。
- **熟悉的編輯體驗**：19 種語法高亮、Regex 尋找取代、跨頁簽搜尋、書籤、多游標、欄編輯、編碼與換行切換、拖放開檔。
- **單一頁簽安全關閉與復原**：手動關閉未存檔頁簽才提示；`Ctrl+Shift+T` 可復原最近 20 個頁簽。
- **顯示模式與主題顏色**：跟隨系統／淺色／深色，搭配 10 種主題色，支援 Windows 11 深色標題列。
- **綠色免安裝**：在執行檔旁放置 `portable.flag` 或建立 `data/`，設定與暫存即集中於 `data/`。

## 本版變更

### 新增
- 繁體中文專案文件：使用指南、系統架構、系統設計、建置發佈、常見問題與 MIT License。
- 首度提供 x64 與 arm64 非 Self-Contained 壓縮檔。

### 修正
- 重繪多解析度應用程式圖示（藍色漸層圓角底色、右上左下鉛筆、筆尖朝內）。
- 記住 `Ctrl+滑鼠滾輪` 調整的字型縮放，重開後自動還原。
- 修正尋找與取代視窗勾選框左側被截斷。
- 修正工具列按鈕啟用後滑鼠移入變黑、難以辨識。

## 系統需求

- Windows 11（build 22000 以上）
- .NET 10 Desktop Runtime
- x64 或 arm64 架構

## 授權

MIT License，Copyright (c) 2026 mark216tw。詳見 [LICENSE](https://github.com/mark216tw/mynotepad/blob/main/LICENSE)。
