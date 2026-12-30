using CaseTracker.Api.Data;
using CaseTracker.Api.Services;

// =====================================================================
// Program.cs：ASP.NET Core 啟動管線（.NET 6 之後把舊版 Startup.cs 合併進來）
// 兩大段：1) builder 階段 = 註冊服務（DI）  2) app 階段 = 組 Middleware 管線
//
// [考點] appsettings.json：新版設定檔（JSON），連線字串放在 ConnectionStrings 區段。
//        [對照] 舊版 .NET Framework 用 web.config（XML），連線字串在 <connectionStrings>；
//        升級到 .NET Core 時，設定搬移是必做步驟之一。
// [考點] 若 LocalDB 安裝失敗改用 SQLite：需換 NuGet 套件（Microsoft.Data.Sqlite）、
//        連線字串改 Data Source=case.db，並調整 SQL 方言（IDENTITY->AUTOINCREMENT、
//        NVARCHAR->TEXT、GETDATE()->datetime('now')）。本教材仍以 T-SQL 為主，不內建雙模式。
// =====================================================================

var builder = WebApplication.CreateBuilder(args);

// ---- 1) 註冊服務（DI 容器）------------------------------------------
// [考點] DI 三種生命週期：
//   AddTransient：每次注入都 new 一個（無狀態的輕量服務，如驗證器）。
//   AddScoped   ：同一個 HTTP 請求內共用一個，請求結束釋放（Repository 典型選擇）。
//   AddSingleton：整個程式只建立一個、所有請求共用（設定、快取；注意執行緒安全）。
builder.Services.AddTransient<CaseValidator>();
builder.Services.AddScoped<RequestContext>();
builder.Services.AddSingleton<AppInfo>();

string connectionString = builder.Configuration.GetConnectionString("CaseTrackerDb")
    ?? throw new InvalidOperationException("appsettings.json 缺少 ConnectionStrings:CaseTrackerDb。");
builder.Services.AddScoped<ICaseRepository>(_ => new CaseRepository(connectionString));

builder.Services.AddControllers();

var app = builder.Build();

// ---- 2) Middleware 管線（順序就是請求經過的順序）--------------------
// [考點] Middleware：請求進來、回應出去都會依序經過的處理站（像洋蔥一層層）。
//        順序寫錯會出 bug，例如例外處理要放最前面才接得到後面的例外。

// 全域例外處理：任何未預期例外都轉成 500 JSON，不把堆疊細節洩漏給前端。
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            message = "伺服器發生未預期錯誤，請查看主控台紀錄。"
        });
    });
});

// 自訂 Middleware 範例：每個回應加上 X-Request-Id，方便對照紀錄除錯。
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Request-Id"] = context.TraceIdentifier;
    await next();   // [考點] 呼叫 next() 才會往下一站走；不呼叫就短路回應。
});

// 靜態檔案：wwwroot/index.html 會在根路徑 / 直接開啟（UseDefaultFiles 找 index.html）。
app.UseDefaultFiles();
app.UseStaticFiles();

// 把 [Route] 標註的 Controller 掛上路由表。
app.MapControllers();

// 健康檢查小端點：確認 API 活著（不連資料庫）。
app.MapGet("/api/health", (AppInfo info) => Results.Ok(new
{
    status = "ok",
    app = info.Name,
    startedAt = info.StartedAt
}));

app.Run();
