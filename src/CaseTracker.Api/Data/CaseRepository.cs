using System.Data;
using CaseTracker.Api.Models;
using Microsoft.Data.SqlClient;

namespace CaseTracker.Api.Data;

// =====================================================================
// 本檔考點：interface、async/await + Task、using/IDisposable、
//           參數化查詢防 SQL Injection、try-catch-finally
//
// [考點] EF Core 定位（一句話）：EF Core 是 ORM，把 C# 物件操作自動轉成 SQL；
//        本專案刻意用純 ADO.NET，先看懂原生 SQL 與連線生命週期。
// =====================================================================

// [考點] interface：只定義合約（方法簽章），不寫實作；
//        Controller 依賴介面而非實作類別，之後換實作或寫測試都容易（DI 的核心價值）。
// [Java對照] 與 Java interface 相同；C# 介面命名慣例以 I 開頭。
public interface ICaseRepository
{
    Task<List<CaseItem>> GetCasesAsync(string? status, string? keyword, int? categoryId);
    Task<CaseItem?> GetCaseByIdAsync(int id);
    Task<CaseItem> CreateCaseAsync(CaseInput input);
    Task<bool> UpdateCaseAsync(int id, CaseInput input);
    Task<bool> DeleteCaseAsync(int id);
    Task<List<Category>> GetCategoriesAsync();
    Task<List<CaseCount>> GetStatsAsync();
}

public class CaseRepository : ICaseRepository
{
    private readonly string _connectionString;

    // [考點] 建構子注入：連線字串由 Program.cs 從 appsettings.json 讀出後傳入，
    //        類別本身不寫死任何帳號密碼。
    public CaseRepository(string connectionString) => _connectionString = connectionString;

    // [考點] async/await + Task<T>：等待資料庫 I/O 時不佔住執行緒，
    //        [Java對照] 概念接近 CompletableFuture，但 C# 語法像同步程式一樣好讀。
    public async Task<List<CaseItem>> GetCasesAsync(string? status, string? keyword, int? categoryId)
    {
        const string sql = """
            SELECT cs.Id, cs.CaseNo, cs.Title, cs.ApplicantName, cs.CategoryId,
                   cat.Name AS CategoryName, cs.Status, cs.Priority, cs.Amount,
                   cs.Description, cs.CreatedAt, cs.UpdatedAt
            FROM dbo.Cases cs
            INNER JOIN dbo.Categories cat ON cat.Id = cs.CategoryId
            WHERE (@Status IS NULL OR cs.Status = @Status)
              AND (@CategoryId IS NULL OR cs.CategoryId = @CategoryId)
              AND (@Keyword IS NULL
                   OR cs.Title LIKE N'%' + @Keyword + N'%'
                   OR cs.ApplicantName LIKE N'%' + @Keyword + N'%'
                   OR cs.CaseNo LIKE N'%' + @Keyword + N'%')
            ORDER BY cs.Priority ASC, cs.CreatedAt DESC;
            """;

        // [考點] using：物件實作 IDisposable，離開區塊時自動呼叫 Dispose() 釋放連線，
        //        就算中途丟例外也會釋放。等同 try-finally 手動 Close，但不會忘記。
        // [Java對照] 接近 Java try-with-resources。
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);

        // [考點] 參數化查詢：使用者輸入永遠走 @參數，不拼進 SQL 字串，
        //        這是防 SQL Injection 的根本做法（不是靠過濾關鍵字）。
        command.Parameters.AddWithValue("@Status", (object?)status ?? DBNull.Value);
        command.Parameters.AddWithValue("@CategoryId", (object?)categoryId ?? DBNull.Value);
        command.Parameters.AddWithValue("@Keyword", (object?)keyword ?? DBNull.Value);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        var result = new List<CaseItem>();
        while (await reader.ReadAsync())
        {
            result.Add(MapCase(reader));
        }
        return result;
    }

    public async Task<CaseItem?> GetCaseByIdAsync(int id)
    {
        const string sql = """
            SELECT cs.Id, cs.CaseNo, cs.Title, cs.ApplicantName, cs.CategoryId,
                   cat.Name AS CategoryName, cs.Status, cs.Priority, cs.Amount,
                   cs.Description, cs.CreatedAt, cs.UpdatedAt
            FROM dbo.Cases cs
            INNER JOIN dbo.Categories cat ON cat.Id = cs.CategoryId
            WHERE cs.Id = @Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", id);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapCase(reader) : null;
    }

    public async Task<CaseItem> CreateCaseAsync(CaseInput input)
    {
        // [考點] OUTPUT INSERTED.Id：INSERT 同時取回 IDENTITY 自動編號，
        //        [MySQL對照] MySQL 用 LAST_INSERT_ID()，SQL Server 常用 OUTPUT 或 SCOPE_IDENTITY()。
        const string sql = """
            INSERT INTO dbo.Cases
                (CaseNo, Title, ApplicantName, CategoryId, Status, Priority, Amount, Description)
            OUTPUT INSERTED.Id
            VALUES
                (@CaseNo, @Title, @ApplicantName, @CategoryId, @Status, @Priority, @Amount, @Description);
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        AddInputParameters(command, input);
        command.Parameters.AddWithValue("@CaseNo", $"CASE-{DateTime.Now:yyyyMMddHHmmss}");

        await connection.OpenAsync();
        int newId = Convert.ToInt32(await command.ExecuteScalarAsync());

        // 建立後回查完整資料（含分類名稱），讓前端拿到與列表一致的格式。
        return await GetCaseByIdAsync(newId)
               ?? throw new InvalidOperationException("案件建立後回查失敗。");
    }

    public async Task<bool> UpdateCaseAsync(int id, CaseInput input)
    {
        const string sql = """
            UPDATE dbo.Cases
            SET Title = @Title,
                ApplicantName = @ApplicantName,
                CategoryId = @CategoryId,
                Status = @Status,
                Priority = @Priority,
                Amount = @Amount,
                Description = @Description,
                UpdatedAt = GETDATE()
            WHERE Id = @Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        AddInputParameters(command, input);
        command.Parameters.AddWithValue("@Id", id);

        await connection.OpenAsync();
        int affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<bool> DeleteCaseAsync(int id)
    {
        const string sql = "DELETE FROM dbo.Cases WHERE Id = @Id;";

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@Id", id);

        await connection.OpenAsync();
        int affected = await command.ExecuteNonQueryAsync();
        return affected > 0;
    }

    public async Task<List<Category>> GetCategoriesAsync()
    {
        const string sql = """
            SELECT Id, Name, Description, CreatedAt
            FROM dbo.Categories
            ORDER BY Id;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        var result = new List<Category>();
        while (await reader.ReadAsync())
        {
            result.Add(new Category
            {
                Id = reader.GetInt32("Id"),
                Name = reader.GetString("Name"),
                Description = reader.IsDBNull("Description") ? null : reader.GetString("Description"),
                CreatedAt = reader.GetDateTime("CreatedAt")
            });
        }
        return result;
    }

    public async Task<List<CaseCount>> GetStatsAsync()
    {
        // [考點] GROUP BY 聚合在資料庫端算完，只回傳彙總列，不要把全表拉回程式再算。
        const string sql = """
            SELECT Status, COUNT(*) AS CaseCount, SUM(Amount) AS TotalAmount
            FROM dbo.Cases
            GROUP BY Status;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(sql, connection);

        await connection.OpenAsync();
        await using var reader = await command.ExecuteReaderAsync();

        var result = new List<CaseCount>();
        while (await reader.ReadAsync())
        {
            result.Add(new CaseCount
            {
                Status = reader.GetString("Status"),
                Count = reader.GetInt32("CaseCount"),
                TotalAmount = reader.GetDecimal("TotalAmount")
            });
        }
        return result;
    }

    private static void AddInputParameters(SqlCommand command, CaseInput input)
    {
        // 明確指定 SqlDbType 與長度，讓參數型別穩定（也避免 NVARCHAR 長度推斷造成索引失效）。
        command.Parameters.Add("@Title", SqlDbType.NVarChar, 100).Value = input.Title;
        command.Parameters.Add("@ApplicantName", SqlDbType.NVarChar, 50).Value = input.ApplicantName;
        command.Parameters.Add("@CategoryId", SqlDbType.Int).Value = input.CategoryId;
        command.Parameters.Add("@Status", SqlDbType.NVarChar, 20).Value = input.Status;
        command.Parameters.Add("@Priority", SqlDbType.Int).Value = input.Priority;
        command.Parameters.Add("@Amount", SqlDbType.Decimal).Value = input.Amount;
        command.Parameters.Add("@Description", SqlDbType.NVarChar, -1).Value =
            (object?)input.Description ?? DBNull.Value;
    }

    private static CaseItem MapCase(SqlDataReader reader) => new()
    {
        Id = reader.GetInt32("Id"),
        CaseNo = reader.GetString("CaseNo"),
        Title = reader.GetString("Title"),
        ApplicantName = reader.GetString("ApplicantName"),
        CategoryId = reader.GetInt32("CategoryId"),
        CategoryName = reader.GetString("CategoryName"),
        Status = reader.GetString("Status"),
        Priority = reader.GetInt32("Priority"),
        Amount = reader.GetDecimal("Amount"),
        Description = reader.IsDBNull("Description") ? null : reader.GetString("Description"),
        CreatedAt = reader.GetDateTime("CreatedAt"),
        UpdatedAt = reader.IsDBNull("UpdatedAt") ? null : reader.GetDateTime("UpdatedAt")
    };
}
