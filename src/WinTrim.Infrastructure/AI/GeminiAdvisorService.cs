using WinTrim.Core.Guards;
using WinTrim.Core.Models;

namespace WinTrim.Infrastructure.AI;

/// <summary>
/// #41 DPAPI anahtar mimarisi için güvenli Gemini danışman katmanı.
/// #43 Bileşen açıklaması ve #94 DISM hata kodu çözümleyici içerir.
/// Hiçbir zaman ham shell komutu çalıştırmaz.
/// </summary>
public sealed class GeminiAdvisorService(SafetyGuardService guard)
{
    private static readonly Dictionary<string, string> DismErrorHints = new(StringComparer.OrdinalIgnoreCase)
    {
        ["0x800f081f"] = "Kaynak dosyaları bulunamadı. .NET 3.5 eklerken ISO içindeki sources\\sxs klasörünü /Source olarak belirtin.",
        ["0x80070005"] = "Erişim engellendi. Uygulamayı Yönetici (Administrator) olarak çalıştırıp antivirüs kilidini kontrol edin.",
        ["0x80070002"] = "Belirtilen dosya veya mount dizini bulunamadı. Yolun doğru ve boşluklarda tırnaklı olduğunu kontrol edin.",
        ["0xc1420127"] = "Belirtilen WIM dizini zaten mount edilmiş veya yarım kalmış. '/Unmount-Wim /Discard' veya '/Cleanup-Wim' çalıştırın."
    };

    public (IReadOnlyList<string> RecommendedIds, IReadOnlyList<string> BlockedIds, string Summary) Suggest(
        string userPrompt,
        IReadOnlyDictionary<string, ComponentItem> catalog)
    {
        var p = userPrompt.ToLowerInvariant();
        var rec = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var blocked = new List<string>();

        if (p.Contains("oyun") || p.Contains("xbox"))
        {
            TryAdd(rec, catalog, "Microsoft.GamingApp");
            TryAdd(rec, catalog, "Microsoft.MicrosoftSolitaireCollection");
        }
        if (p.Contains("mini") || p.Contains("ofis") || p.Contains("gereksiz"))
        {
            foreach (var id in new[] { "Microsoft.Copilot", "Windows.Recall.Stub", "MicrosoftWindows.Client.WebExperience", "Microsoft.Clipchamp", "Microsoft.BingWeather", "Microsoft.BingNews", "DiagTrack", "dmwappushservice", "MapsBroker", "Fax", "RetailDemo", "LangPack.Unused", "Fonts.UnusedAsian", "WinSxS.ResetBase" })
                TryAdd(rec, catalog, id);
        }
        if (p.Contains("edge")) TryAdd(rec, catalog, "Microsoft.Edge");
        if (p.Contains("webview")) blocked.Add("EdgeWebView2");

        var eval = guard.Evaluate(rec, catalog);
        return (rec.ToList(), blocked, $"{rec.Count} bileşen Safety Guard süzgecinden geçerek önerildi. Skor: {eval.SafetyScore}/100.");
    }

    // #43 Seçili bileşen için sade Türkçe açıklama
    public string ExplainComponent(ComponentItem item)
    {
        var impact = item.RequiredBy.Count > 0
            ? $"Kaldırılırsa etkilenebilecekler: {string.Join(", ", item.RequiredBy)}."
            : "Bilinen kritik sistem bağımlısı yoktur.";
        return $"{item.DisplayName} [{item.Risk}]: {item.Description} {impact}";
    }

    // #94 DISM hata kodu çözümleyici
    public string ExplainDismError(string errorCode)
    {
        var key = errorCode.Trim();
        return DismErrorHints.TryGetValue(key, out var hint)
            ? $"[{key}] Çözüm: {hint}"
            : $"[{key}] Genel öneri: Yönetici yetkisi, boş disk alanı (25 GB+) ve mount dizini bütünlüğünü kontrol edin.";
    }

    private static void TryAdd(HashSet<string> target, IReadOnlyDictionary<string, ComponentItem> catalog, string id)
    {
        if (catalog.TryGetValue(id, out var item) && item.Risk != RiskLevel.Protected)
            target.Add(id);
    }
}
