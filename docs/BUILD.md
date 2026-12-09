# 建置與發佈

本文件說明開發環境、建置、測試與產生 Release 壓縮檔的流程。

---

## 1. 開發環境需求

| 項目 | 版本 |
| --- | --- |
| Windows | 11（build 22000 以上） |
| .NET SDK | 10.0（本專案以 10.0.404 驗證） |
| PowerShell | 7+（建議，用於打包） |
| Git | 任意近期版本 |
| （選用）Visual Studio | 2022 17.12+ 或支援 .NET 10 的版本 |

確認環境：

```powershell
dotnet --info
```

---

## 2. 取得原始碼

```powershell
git clone https://github.com/mark216tw/mynotepad.git
cd mynotepad
```

---

## 3. 還原與建置

```powershell
# 還原套件
dotnet restore MyNotepad.sln

# 建置（Debug，開發一律使用 Debug）
dotnet build MyNotepad.sln -c Debug

# 執行
dotnet run --project src/MyNotepad/MyNotepad.csproj
```

專案啟用 `TreatWarningsAsErrors=true`，任何警告都會視為錯誤。建置成功應為：

```
0 個警告
0 個錯誤
```

---

## 4. 執行測試

```powershell
dotnet test MyNotepad.sln -c Debug
```

目前測試涵蓋：`AppPaths`、`EncodingService`、`SessionService`、`SearchEngine`、`SingleInstanceService`、`LanguageService`、`ThemeService`（共 44 項）。

---

## 5. 程式碼格式檢查

```powershell
dotnet format MyNotepad.sln --verify-no-changes
```

若未通過，可先執行 `dotnet format MyNotepad.sln` 自動修正，再重新驗證。

---

## 6. 版本管理

版本集中於 `Directory.Build.props`：

```xml
<Version>1.1.1</Version>
<AssemblyVersion>1.1.0.0</AssemblyVersion>
<FileVersion>1.1.1.0</FileVersion>
```

- `Version`：語意化版本（`主.次.修`）。
- `AssemblyVersion`：主次版變更時調整。
- `FileVersion`：每次功能變更調整。

發佈前請同步更新：

1. `Directory.Build.props`
2. `CHANGELOG.md`
3. `RELEASE_NOTES.md`
4. `docs/DEV_LOG.md`

---

## 7. 產生 Release 壓縮檔

本專案提供 **framework-dependent（非 Self-Contained）** 的 x64 與 arm64 版本，不提供安裝程式。

```powershell
# 清理舊輸出（選用）
Remove-Item publish -Recurse -Force -ErrorAction SilentlyContinue

# win-x64
dotnet publish src/MyNotepad/MyNotepad.csproj `
  -c Release -r win-x64 --self-contained false `
  -o publish/win-x64

# win-arm64
dotnet publish src/MyNotepad/MyNotepad.csproj `
  -c Release -r win-arm64 --self-contained false `
  -o publish/win-arm64
```

> 非 Self-Contained 表示使用者需安裝 .NET 10 Desktop Runtime。請勿加上 `-p:PublishSingleFile=true`，本專案依賴 Scintilla/Lexilla 原生 DLL。

### 打包 zip

```powershell
$version = "1.1.1"

Compress-Archive -Path publish/win-x64/* `
  -DestinationPath "publish/mynotepad-v$version-win-x64.zip" -Force

Compress-Archive -Path publish/win-arm64/* `
  -DestinationPath "publish/mynotepad-v$version-win-arm64.zip" -Force
```

建議在 zip 內附上 `README.txt`（可複製根目錄說明），提醒使用者安裝執行階段。

### 檢查輸出內容

`publish/win-x64` 應包含：

```
mynotepad.exe
mynotepad.dll
mynotepad.deps.json
mynotepad.runtimeconfig.json
Scintilla.NET.dll
runtimes/win-x64/native/Scintilla.dll
runtimes/win-x64/native/Lexilla.dll
...（其餘執行階段 DLL）
```

arm64 版本的 `runtimes/` 應為 `win-arm64`。

---

## 8. 發佈至 GitHub Release

```powershell
gh release create v1.1.1 `
  "publish/mynotepad-v1.1.1-win-x64.zip" `
  "publish/mynotepad-v1.1.1-win-arm64.zip" `
  --repo mark216tw/mynotepad `
  --title "mynotepad v1.1.1" `
  --notes-file RELEASE_NOTES.md
```

若 Release 已存在，改用：

```powershell
gh release upload v1.1.1 `
  "publish/mynotepad-v1.1.1-win-x64.zip" `
  "publish/mynotepad-v1.1.1-win-arm64.zip" `
  --repo mark216tw/mynotepad --clobber
```

---

## 9. 發佈檢查清單

- [ ] `dotnet build MyNotepad.sln -c Debug` 零警告零錯誤
- [ ] `dotnet test MyNotepad.sln` 全數通過
- [ ] 版本號已更新（`Directory.Build.props`）
- [ ] `CHANGELOG.md`、`RELEASE_NOTES.md`、`docs/DEV_LOG.md` 已更新
- [ ] x64 與 arm64 發佈成功
- [ ] zip 檔名含版本與架構
- [ ] 在乾淨機器（僅安裝 .NET 10 Desktop Runtime）實際啟動測試
- [ ] GitHub Release 已上傳並標記為 Latest

---

## 10. 常見建置問題

| 問題 | 原因與解法 |
| --- | --- |
| `NETSDK1135` | `TargetPlatformMinVersion` 高於 `TargetPlatformVersion`；本專案 TFM 已設為 `net10.0-windows10.0.22000.0` |
| `NU1510` | .NET 10 已內建 `System.Text.Encoding.CodePages`，勿再顯式參照 |
| 原生 DLL 找不到 | 未指定 `-r win-x64` / `-r win-arm64`，導致未帶入 Scintilla/Lexilla |
| arm64 無法啟動 | 使用 x64 執行階段或 x64 佈署檔；請改用 arm64 版本與執行階段 |
| 建置警告被當錯誤 | 本專案啟用 `TreatWarningsAsErrors`，請修正警告而非關閉設定 |

---

## 11. 相關文件

- [使用指南](USAGE.md)
- [系統架構與技術文件](ARCHITECTURE.md)
- [系統設計文件](DESIGN.md)
- [開發紀錄](DEV_LOG.md)
