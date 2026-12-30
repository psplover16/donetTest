# 簡易申請案件追蹤系統（Case Tracker）

個人自學練習作品：用 ASP.NET Core Web API + SQL Server LocalDB + 純 HTML/CSS/JS，
實作一個小而完整的申請案件 CRUD 與狀態統計系統，並在程式碼中以 `[考點]` 註解整理
C# / .NET / T-SQL 基礎觀念。

> 誠實說明：本專案為個人自學練習，透過 AI 協助建立範例程式碼，
> 本人負責建置測試、調整修改與學習驗證。

## 作品功能

- 案件列表查詢：關鍵字（標題／申請人／案件編號）、狀態、分類三種條件篩選
- 案件新增、編輯、刪除（完整 CRUD）
- 狀態統計：各狀態件數與金額合計（SQL `GROUP BY` + 後端 LINQ 彙整）
- 輸入驗證：標題／申請人必填、狀態與優先級範圍、金額不可為負，錯誤回傳 HTTP 400
- RESTful 狀態碼：200 查詢成功、201 新增成功、204 刪除成功、400 輸入錯誤、404 找不到、500 未預期錯誤

## 使用技術

| 區塊 | 技術 |
| --- | --- |
| 後端 | ASP.NET Core Web API（.NET 10 LTS，支援至 2028-11-14）、C# |
| 資料存取 | `Microsoft.Data.SqlClient` 純 ADO.NET（刻意不用 ORM，先學原生 SQL） |
| 資料庫 | SQL Server LocalDB、T-SQL（參數化查詢、JOIN、GROUP BY、View、Stored Procedure、Transaction） |
| 前端 | 純 HTML / CSS / JavaScript（`fetch` 呼叫 API，無框架） |
| 工具 | Visual Studio Community（免費版）、Git / GitHub |

## 我負責的部分

- 需求定義與功能範圍取捨（2 張資料表、CRUD + 篩選 + 統計，不做過度設計）
- 本機建置與測試：安裝 .NET SDK 與 LocalDB、執行 `db/init.sql` 建置資料庫、啟動 API 並逐項驗證 CRUD 與篩選功能
- 程式碼閱讀與學習驗證：對照既有 HTML/CSS/JS 與基礎 Java / MySQL 經驗，理解 C# OOP、DI、async/await、參數化 T-SQL 等觀念，並依理解調整修改
- 前端畫面調整與操作流程確認

## 防 SQL Injection 作法

所有 SQL 都使用參數化查詢（`@Status`、`@Keyword` 等參數 + `SqlParameter`），
使用者輸入永遠以參數傳入、不拼進 SQL 字串；前端輸出時另做 HTML 跳脫防 XSS。
連線字串使用 Windows 整合驗證（`Trusted_Connection=True`），不寫死帳號密碼。

## 專案結構

```text
CaseTracker.sln
db/
  init.sql                  建庫、建表、假資料、索引、View、Stored Procedure、練習查詢
src/CaseTracker.Api/
  Program.cs                啟動管線、DI 註冊、Middleware、全域例外處理
  appsettings.json          連線字串（LocalDB，Windows 整合驗證）
  Controllers/CasesController.cs   REST API 端點與狀態碼、LINQ 統計
  Data/CaseRepository.cs    ICaseRepository + 純 ADO.NET 參數化 T-SQL
  Models/CaseModels.cs      BaseEntity / CaseItem / DTO / struct 範例
  Services/CaseValidator.cs 輸入驗證（ref/out、多載）、DI 生命週期示範類別
  wwwroot/                  index.html、app.js、style.css（前端單頁）
```

## 執行步驟

前置需求（皆免費）：Visual Studio Community（含「ASP.NET 與網頁程式開發」工作負載
與 SQL Server LocalDB）或 .NET 10 SDK。

1. 建立資料庫：在 Visual Studio「檢視 → SQL Server 物件總管」連到 `(localdb)\MSSQLLocalDB`，
   開啟 `db/init.sql` 後按「執行」（腳本可重複執行，不會重複塞假資料）。
2. 用 Visual Studio 開啟 `CaseTracker.sln`，按 F5（偵錯）或 Ctrl+F5（不偵錯）啟動；
   或在終端機執行：

   ```powershell
   dotnet run --project src/CaseTracker.Api
   ```

3. 瀏覽器開啟 <http://localhost:5080> 即可操作；
   API 健康檢查：<http://localhost:5080/api/health>。

若 LocalDB 安裝失敗，可改用免費 SQLite：換 `Microsoft.Data.Sqlite` 套件、
連線字串改 `Data Source=case.db`，並調整 SQL 方言
（`IDENTITY(1,1)` → `AUTOINCREMENT`、`NVARCHAR` → `TEXT`、`GETDATE()` → `datetime('now')`）。
本專案教材 SQL 仍以 T-SQL 為主，未內建雙模式。
