using System.Text;

namespace CaseTracker.Api.Models;

// =====================================================================
// 本檔考點：class vs struct、abstract class、interface、存取修飾詞、
//           virtual/override、多載 overload、屬性 { get; set; }、
//           string 不可變 vs StringBuilder、ref/out（在 Services/CaseValidator.cs）
// =====================================================================

// [考點] abstract class：抽象類別，不能直接 new，只能被繼承；
//        可含已實作的成員，也可含 abstract 方法要求子類別實作。
// [Java對照] 與 Java abstract class 幾乎相同。
public abstract class BaseEntity
{
    // [考點] { get; set; } 是自動屬性（auto-property），編譯器自動產生幕後欄位。
    // [Java對照] 相當於 Java 手寫 private 欄位 + getId()/setId()，但一行搞定。
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }

    // [考點] protected：自己與子類別可存取，外界不行（與 Java 相同）。
    protected string EntityName => GetType().Name;

    // [考點] virtual：允許子類別用 override 覆寫；沒加 virtual 的方法不能被覆寫。
    // [Java對照] Java 方法預設可覆寫（除非 final）；C# 預設不可，必須明寫 virtual。
    public virtual string Describe() => $"{EntityName} #{Id}";
}

// [考點] class 是參考型別（reference type）：變數存的是物件的參考（位址），
//        兩個變數指向同一物件時，改一個會影響另一個。
// [考點] 單一繼承 + 多介面：冒號後第一個若是類別就是繼承，其餘是介面。
// [Java對照] class CaseItem extends BaseEntity implements ... 的 C# 寫法。
public class CaseItem : BaseEntity
{
    public string CaseNo { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ApplicantName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Status { get; set; } = "待處理";
    public int Priority { get; set; } = 2;
    public decimal Amount { get; set; }
    public string? Description { get; set; }   // string? 表示可為 null（Nullable 參考型別）
    public DateTime? UpdatedAt { get; set; }

    // [考點] override：覆寫父類別的 virtual 方法（同名、同參數、同回傳）。
    public override string Describe() => $"{CaseNo}｜{Title}｜{Status}";
}

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

// [考點] struct 是值型別（value type）：變數直接存資料本身，
//        賦值時整份複製，改副本不影響原值。適合小型、不可變的資料。
// [Java對照] Java 沒有 struct（只有基本型別是值型別），這是 C# 特有考點。
public struct CaseCount
{
    public string Status { get; set; }
    public int Count { get; set; }
    public decimal TotalAmount { get; set; }
}

// DTO（Data Transfer Object）：API 對外接收的格式，與資料庫實體分開，
// 避免前端把 Id、CreatedAt 等不該由它決定的欄位塞進來。
public class CaseInput
{
    public string Title { get; set; } = string.Empty;
    public string ApplicantName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string Status { get; set; } = "待處理";
    public int Priority { get; set; } = 2;
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}

// [考點] internal：只在同一個組件（assembly，通常就是這個專案）內可見。
// [Java對照] 接近 Java 不寫修飾詞的 package-private，但範圍是專案而非 package。
internal static class CaseText
{
    // [考點] string 不可變（immutable）：每次 += 都產生新字串物件，迴圈拼接很浪費；
    //        大量拼接用 StringBuilder（可變緩衝區），最後 ToString() 一次成形。
    // [Java對照] 與 Java String / StringBuilder 觀念完全相同。
    public static string BuildSummary(IEnumerable<CaseCount> counts)
    {
        var sb = new StringBuilder();
        foreach (var c in counts)
        {
            sb.Append(c.Status).Append('：').Append(c.Count).Append(" 件；");
        }
        return sb.ToString();
    }
}
