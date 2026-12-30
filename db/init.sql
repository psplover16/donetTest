/* =====================================================================
   簡易申請案件追蹤系統 - SQL Server LocalDB 初始化腳本
   執行方式：在 Visual Studio 的 SQL Server 物件總管連到 (localdb)\MSSQLLocalDB，
             開啟本檔後按「執行」；或用 sqlcmd 執行。腳本可重複執行（idempotent）。

   [考點] 正規化速記：
     1NF：每個欄位只放單一值（不要把多個分類塞進同一格逗號字串）。
     2NF：非主鍵欄位完全依賴整個主鍵（本例主鍵都是單欄，天然符合）。
     3NF：非主鍵欄位不依賴其他非主鍵欄位 -> 分類名稱放 Categories，
          Cases 只存 CategoryId（FK），改分類名只改一列，避免更新異常。
   [MySQL對照] MySQL 建庫是 CREATE DATABASE ... CHARACTER SET utf8mb4；
               SQL Server 用 NVARCHAR 存 Unicode，不需指定字元集。
   ===================================================================== */

IF DB_ID(N'CaseTrackerDb') IS NULL
BEGIN
    CREATE DATABASE CaseTrackerDb;
END
GO

USE CaseTrackerDb;
GO

/* ---------------------------------------------------------------------
   資料表 1：Categories（案件分類）
   [考點] IDENTITY(1,1)：自動編號，起始值 1、每次加 1。
          [MySQL對照] 相當於 AUTO_INCREMENT。
   [考點] PRIMARY KEY 預設建立 Clustered Index（叢集索引）：
          資料列本身依主鍵排序存放，每張表最多只能有 1 個。
   [考點] NVARCHAR(n)：Unicode 字串，中文每字 2 bytes，n 是字元數上限。
          [MySQL對照] 相當於 VARCHAR + utf8mb4，但 SQL Server 需用 NVARCHAR。
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Categories
    (
        Id          INT IDENTITY(1,1) NOT NULL
                    CONSTRAINT PK_Categories PRIMARY KEY,
        Name        NVARCHAR(50)  NOT NULL
                    CONSTRAINT UQ_Categories_Name UNIQUE,
        Description NVARCHAR(200) NULL,
        -- [考點] GETDATE() 回傳伺服器目前日期時間；[MySQL對照] NOW()
        CreatedAt   DATETIME2     NOT NULL
                    CONSTRAINT DF_Categories_CreatedAt DEFAULT GETDATE()
    );
END
GO

/* ---------------------------------------------------------------------
   資料表 2：Cases（申請案件）
   [考點] FOREIGN KEY：CategoryId 必須存在於 Categories.Id，維持參照完整性。
   [考點] CHECK：欄位層級的資料正確性防線（狀態、優先級、金額不可亂填）。
   [考點] DECIMAL(18,2)：金額用精確小數，不要用 FLOAT（浮點誤差）。
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.Cases', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Cases
    (
        Id            INT IDENTITY(1,1) NOT NULL
                      CONSTRAINT PK_Cases PRIMARY KEY,
        CaseNo        NVARCHAR(20)  NOT NULL
                      CONSTRAINT UQ_Cases_CaseNo UNIQUE,
        Title         NVARCHAR(100) NOT NULL,
        ApplicantName NVARCHAR(50)  NOT NULL,
        CategoryId    INT           NOT NULL
                      CONSTRAINT FK_Cases_Categories
                      FOREIGN KEY REFERENCES dbo.Categories(Id),
        Status        NVARCHAR(20)  NOT NULL
                      CONSTRAINT DF_Cases_Status DEFAULT N'待處理'
                      CONSTRAINT CK_Cases_Status
                      CHECK (Status IN (N'待處理', N'處理中', N'已完成', N'已駁回')),
        Priority      INT           NOT NULL
                      CONSTRAINT DF_Cases_Priority DEFAULT 2
                      CONSTRAINT CK_Cases_Priority CHECK (Priority BETWEEN 1 AND 3),
        Amount        DECIMAL(18,2) NOT NULL
                      CONSTRAINT DF_Cases_Amount DEFAULT 0
                      CONSTRAINT CK_Cases_Amount CHECK (Amount >= 0),
        Description   NVARCHAR(MAX) NULL,
        CreatedAt     DATETIME2     NOT NULL
                      CONSTRAINT DF_Cases_CreatedAt DEFAULT GETDATE(),
        UpdatedAt     DATETIME2     NULL
    );
END
GO

/* ---------------------------------------------------------------------
   [考點] Non-clustered Index（非叢集索引）：像書的索引頁，另存排序鍵 + 指標，
          一張表可以有很多個；查詢快，但寫入要同步維護、佔空間。
   本例：依狀態篩選 + 依建立時間排序是最常用查詢，故建複合索引。
   --------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_Cases_Status_CreatedAt'
                 AND object_id = OBJECT_ID(N'dbo.Cases'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Cases_Status_CreatedAt
        ON dbo.Cases (Status, CreatedAt DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE name = N'IX_Cases_CategoryId'
                 AND object_id = OBJECT_ID(N'dbo.Cases'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Cases_CategoryId
        ON dbo.Cases (CategoryId);
END
GO

/* ---------------------------------------------------------------------
   假資料（seed）：用 IF NOT EXISTS 判斷，重跑腳本不會重複塞。
   [考點] 字串前加 N：N'中文' 表示 Unicode 字面值，不加可能變成 ? 或亂碼。
   --------------------------------------------------------------------- */
INSERT INTO dbo.Categories (Name, Description)
SELECT v.Name, v.Description
FROM (VALUES
    (N'信用保證申請', N'中小企業融資信用保證相關申請'),
    (N'資料補件',     N'申請人需補齊文件或說明'),
    (N'系統維護',     N'內部系統問題與需求追蹤')
) AS v (Name, Description)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories c WHERE c.Name = v.Name);
GO

INSERT INTO dbo.Cases (CaseNo, Title, ApplicantName, CategoryId, Status, Priority, Amount, Description)
SELECT v.CaseNo, v.Title, v.ApplicantName, c.Id, v.Status, v.Priority, v.Amount, v.Description
FROM (VALUES
    (N'CASE-2027-001', N'小型餐飲業營運資金保證申請', N'王小明', N'信用保證申請', N'待處理', 1, 1500000.00, N'首次申請，待審核財務報表。'),
    (N'CASE-2027-002', N'製造業設備貸款保證申請',     N'陳美玲', N'信用保證申請', N'處理中', 2, 4800000.00, NULL),
    (N'CASE-2027-003', N'補齊最近三年營所稅申報書',   N'林志豪', N'資料補件',     N'處理中', 1, 0.00,       N'已通知申請人，期限一週。'),
    (N'CASE-2027-004', N'案件查詢頁面載入緩慢',       N'資訊室', N'系統維護',     N'已完成', 3, 0.00,       N'已加上索引並調整查詢。'),
    (N'CASE-2027-005', N'零售業週轉金保證申請',       N'張雅婷', N'信用保證申請', N'已駁回', 2, 800000.00,  N'財務條件未符合規定。')
) AS v (CaseNo, Title, ApplicantName, CategoryName, Status, Priority, Amount, Description)
INNER JOIN dbo.Categories c ON c.Name = v.CategoryName
WHERE NOT EXISTS (SELECT 1 FROM dbo.Cases x WHERE x.CaseNo = v.CaseNo);
GO

/* ---------------------------------------------------------------------
   [考點] View（檢視表）：存起來的 SELECT，不存資料（一般 View），
          用來封裝常用 JOIN、隱藏欄位、簡化查詢。
   --------------------------------------------------------------------- */
CREATE OR ALTER VIEW dbo.vw_CaseSummary
AS
SELECT
    cs.Id,
    cs.CaseNo,
    cs.Title,
    cs.ApplicantName,
    cat.Name AS CategoryName,
    cs.Status,
    cs.Priority,
    cs.Amount,
    cs.CreatedAt,
    cs.UpdatedAt
FROM dbo.Cases cs
INNER JOIN dbo.Categories cat ON cat.Id = cs.CategoryId;
GO

/* ---------------------------------------------------------------------
   [考點] Stored Procedure（預存程序）：存在資料庫端的程式，參數化傳入，
          可封裝交易與商業規則；@Status 是參數，天然防 SQL Injection。
   本例同時示範 Transaction（交易）：
     BEGIN TRAN -> 全部成功 COMMIT；任一步失敗 ROLLBACK 全部還原。
     ACID：原子性 Atomicity、一致性 Consistency、隔離性 Isolation、持久性 Durability。
   --------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_UpdateCaseStatus
    @Id     INT,
    @Status NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.Cases
        SET Status = @Status,
            UpdatedAt = GETDATE()
        WHERE Id = @Id;

        IF @@ROWCOUNT = 0
            THROW 50001, N'找不到指定案件。', 1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetCasesByStatus
    @Status NVARCHAR(20) = NULL   -- [考點] 參數可給預設值，NULL 代表查全部
AS
BEGIN
    SET NOCOUNT ON;
    SELECT Id, CaseNo, Title, CategoryName, Status, Priority, Amount, CreatedAt
    FROM dbo.vw_CaseSummary
    WHERE (@Status IS NULL OR Status = @Status)
    ORDER BY CreatedAt DESC;
END
GO

/* =====================================================================
   練習查詢區（可逐段反白執行；這些 SELECT 不會改資料）
   ===================================================================== */

-- [考點] TOP n：只取前 n 列；[MySQL對照] LIMIT n（寫在句尾）
SELECT TOP 3 Id, CaseNo, Title, CreatedAt
FROM dbo.Cases
ORDER BY CreatedAt DESC;

-- [考點] ISNULL(a,b)：a 為 NULL 時回傳 b（只接受 2 個參數）
-- [考點] COALESCE(a,b,c)：回傳第一個非 NULL，參數不限個數，標準 SQL
-- [MySQL對照] MySQL 有 IFNULL 與 COALESCE，概念相同
SELECT CaseNo, Title,
       ISNULL(Description, N'（無說明）') AS DescriptionText,
       COALESCE(UpdatedAt, CreatedAt)   AS LastChangedAt
FROM dbo.Cases;

-- [考點] INNER JOIN：兩邊都符合才出現（每個案件都有分類，所以全列出）
SELECT cs.CaseNo, cs.Title, cat.Name AS CategoryName
FROM dbo.Cases cs
INNER JOIN dbo.Categories cat ON cat.Id = cs.CategoryId;

-- [考點] LEFT JOIN：左表全保留，右表沒對應到補 NULL
--        例：列出所有分類與其案件數，沒案件的分類也會出現（件數 0）
SELECT cat.Name AS CategoryName, COUNT(cs.Id) AS CaseCount
FROM dbo.Categories cat
LEFT JOIN dbo.Cases cs ON cs.CategoryId = cat.Id
GROUP BY cat.Name
ORDER BY CaseCount DESC;

-- [考點] WHERE vs HAVING：
--        WHERE 在分組「前」篩選資料列（不能用聚合函數）；
--        HAVING 在分組「後」篩選群組（可以用 COUNT/SUM 等聚合結果）
SELECT Status, COUNT(*) AS CaseCount, SUM(Amount) AS TotalAmount
FROM dbo.Cases
WHERE Priority <= 2              -- 先排除低優先級案件
GROUP BY Status
HAVING COUNT(*) >= 1;            -- 再篩選群組

-- [考點] UNION：合併兩組結果並去除重複列（會多一次排序去重成本）
-- [考點] UNION ALL：合併且保留重複，較快；確定不需去重時用 ALL
SELECT Name AS Label FROM dbo.Categories
UNION
SELECT Status FROM dbo.Cases;

SELECT Name AS Label FROM dbo.Categories
UNION ALL
SELECT Status FROM dbo.Cases;

-- 呼叫預存程序與 View
EXEC dbo.usp_GetCasesByStatus @Status = N'處理中';
SELECT * FROM dbo.vw_CaseSummary ORDER BY CreatedAt DESC;

/* [考點] DELETE vs TRUNCATE vs DROP（筆試高頻）：
     DELETE  ：逐列刪除，可加 WHERE；可被交易回滾；不重置 IDENTITY；觸發 DELETE trigger。
     TRUNCATE：整表清空、不可加 WHERE；速度快（釋放資料頁）；重置 IDENTITY；
               有 FK 參照的表不能直接 TRUNCATE。
     DROP    ：刪除整個資料表物件（含結構、索引），資料與表都不存在。
   本腳本不實際執行上面三者，避免誤刪練習資料。
*/
