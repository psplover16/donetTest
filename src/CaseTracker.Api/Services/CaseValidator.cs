using CaseTracker.Api.Models;

namespace CaseTracker.Api.Services;

// =====================================================================
// 本檔考點：ref/out 參數、多載 overload、private 封裝、
//           DI 三種生命週期的示範類別（註冊在 Program.cs）
// =====================================================================

/// <summary>驗證案件輸入。註冊為 Transient：每次注入都產生新實例（無狀態，適合）。</summary>
public class CaseValidator
{
    // [考點] private：只有本類別內部可用，外界看不到（封裝）。
    private static readonly string[] AllowedStatuses = ["待處理", "處理中", "已完成", "已駁回"];

    // [考點] out 參數：方法除了回傳 bool，還能透過 out 把錯誤訊息交回呼叫端；
    //        呼叫端必須先宣告變數，方法內必須賦值。
    // [Java對照] Java 沒有 out，通常改用回傳物件或丟例外；C# 的 TryXxx(out ...) 是慣用寫法，
    //            例如 int.TryParse(text, out int n)。
    public bool TryValidate(CaseInput input, out string error)
    {
        // [考點] ref 參數：傳入變數本身，方法內修改會反映到呼叫端變數。
        string title = input.Title;
        TrimInPlace(ref title);
        input.Title = title;

        string applicant = input.ApplicantName;
        TrimInPlace(ref applicant);
        input.ApplicantName = applicant;

        if (string.IsNullOrWhiteSpace(input.Title))
        {
            error = "標題不可空白。";
            return false;
        }
        if (input.Title.Length > 100)
        {
            error = "標題最多 100 個字。";
            return false;
        }
        if (string.IsNullOrWhiteSpace(input.ApplicantName))
        {
            error = "申請人不可空白。";
            return false;
        }
        if (input.CategoryId <= 0)
        {
            error = "請選擇案件分類。";
            return false;
        }
        if (!AllowedStatuses.Contains(input.Status))
        {
            error = $"狀態必須是：{string.Join("、", AllowedStatuses)}。";
            return false;
        }
        if (input.Priority is < 1 or > 3)
        {
            error = "優先級必須是 1（高）到 3（低）。";
            return false;
        }
        if (input.Amount < 0)
        {
            error = "金額不可為負數。";
            return false;
        }

        error = string.Empty;
        return true;
    }

    // [考點] 多載 overload：同名方法、參數不同（多一個 id），編譯器依參數挑選；
    //        與 override（覆寫父類別同簽章方法）是兩回事，筆試常混淆。
    public bool TryValidate(int id, CaseInput input, out string error)
    {
        if (id <= 0)
        {
            error = "案件編號不正確。";
            return false;
        }
        return TryValidate(input, out error);
    }

    private static void TrimInPlace(ref string value) => value = value?.Trim() ?? string.Empty;
}

/// <summary>應用程式資訊。註冊為 Singleton：整個程式只建立一個實例，所有請求共用。</summary>
public class AppInfo
{
    public string Name { get; } = "簡易申請案件追蹤系統";
    public DateTime StartedAt { get; } = DateTime.Now;
}

/// <summary>每個 HTTP 請求的上下文。註冊為 Scoped：同一個請求內共用一個，請求結束即釋放。</summary>
public class RequestContext
{
    public Guid RequestId { get; } = Guid.NewGuid();
}
