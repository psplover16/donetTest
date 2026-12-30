using CaseTracker.Api.Data;
using CaseTracker.Api.Models;
using CaseTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CaseTracker.Api.Controllers;

// =====================================================================
// 本檔考點：RESTful 狀態碼、LINQ（Where/Select/OrderBy/FirstOrDefault）、
//           建構子 DI 注入、async/await
// [考點] [ApiController]：自動把 JSON body 綁到參數、模型驗證失敗自動回 400。
// [考點] [Route("api/[controller]")]：[controller] 會被類別名取代（CasesController -> cases），
//        所以本控制器所有路由都以 /api/cases 開頭。
// =====================================================================
[ApiController]
[Route("api/[controller]")]
public class CasesController : ControllerBase
{
    private readonly ICaseRepository _repository;
    private readonly CaseValidator _validator;
    private readonly RequestContext _requestContext;

    // [考點] 建構子注入（constructor injection）：需要什麼就宣告在建構子，
    //        DI 容器（Program.cs 註冊）會自動把實例送進來，不用自己 new。
    public CasesController(ICaseRepository repository, CaseValidator validator, RequestContext requestContext)
    {
        _repository = repository;
        _validator = validator;
        _requestContext = requestContext;
    }

    // GET /api/cases?status=處理中&keyword=保證&categoryId=1
    [HttpGet]
    public async Task<IActionResult> GetCases(
        [FromQuery] string? status,
        [FromQuery] string? keyword,
        [FromQuery] int? categoryId)
    {
        var cases = await _repository.GetCasesAsync(
            string.IsNullOrWhiteSpace(status) ? null : status,
            string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim(),
            categoryId);

        // [考點] 200 OK：查詢成功（就算結果是空陣列也是 200，不是 404）。
        return Ok(cases);
    }

    // GET /api/cases/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetCase(int id)
    {
        var item = await _repository.GetCaseByIdAsync(id);
        if (item is null)
        {
            // [考點] 404 Not Found：指定的資源不存在。
            return NotFound(new { message = $"找不到編號 {id} 的案件。" });
        }
        return Ok(item);
    }

    // POST /api/cases
    [HttpPost]
    public async Task<IActionResult> CreateCase([FromBody] CaseInput input)
    {
        if (!_validator.TryValidate(input, out string error))
        {
            // [考點] 400 Bad Request：輸入不合法（前端送錯資料），不是伺服器的錯。
            return BadRequest(new { message = error });
        }

        var created = await _repository.CreateCaseAsync(input);

        // [考點] 201 Created：新增成功；CreatedAtAction 同時在 Location 標頭
        //        回傳新資源的網址（/api/cases/{id}），是 RESTful 慣例。
        return CreatedAtAction(nameof(GetCase), new { id = created.Id }, created);
    }

    // PUT /api/cases/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateCase(int id, [FromBody] CaseInput input)
    {
        if (!_validator.TryValidate(id, input, out string error))
        {
            return BadRequest(new { message = error });
        }

        bool updated = await _repository.UpdateCaseAsync(id, input);
        if (!updated)
        {
            return NotFound(new { message = $"找不到編號 {id} 的案件。" });
        }

        var item = await _repository.GetCaseByIdAsync(id);
        return Ok(item);
    }

    // DELETE /api/cases/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteCase(int id)
    {
        bool deleted = await _repository.DeleteCaseAsync(id);
        if (!deleted)
        {
            return NotFound(new { message = $"找不到編號 {id} 的案件。" });
        }

        // [考點] 204 No Content：成功但沒有回傳內容，DELETE 常用。
        return NoContent();
    }

    // GET /api/categories（前端下拉選單用；路由寫死，不走 api/cases）
    [HttpGet("/api/categories")]
    public async Task<IActionResult> GetCategories()
    {
        var categories = await _repository.GetCategoriesAsync();
        return Ok(categories);
    }

    // GET /api/cases/stats
    [HttpGet("stats")]
    public async Task<IActionResult> GetStats()
    {
        var stats = await _repository.GetStatsAsync();

        // [考點] LINQ：在 C# 裡用宣告式語法處理集合。
        //   Where  = 篩選（類似 SQL WHERE）
        //   Select = 投影/轉換（類似 SQL SELECT 欄位）
        //   OrderByDescending = 排序（類似 SQL ORDER BY ... DESC）
        //   FirstOrDefault = 取第一筆，沒有就回傳預設值（struct 預設為全 0/null 欄位）
        // [Java對照] 接近 Java Stream API（filter/map/sorted/findFirst）。
        var ordered = stats
            .Where(s => s.Count > 0)
            .OrderByDescending(s => s.Count)
            .Select(s => new { s.Status, s.Count, s.TotalAmount })
            .ToList();

        var top = stats.OrderByDescending(s => s.Count).FirstOrDefault();
        int total = stats.Sum(s => s.Count);

        return Ok(new
        {
            requestId = _requestContext.RequestId,
            total,
            topStatus = top.Status,
            summary = CaseText.BuildSummary(stats),
            items = ordered
        });
    }
}
