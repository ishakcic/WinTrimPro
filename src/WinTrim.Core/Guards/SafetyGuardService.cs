using WinTrim.Core.Models;

namespace WinTrim.Core.Guards;

public sealed class SafetyGuardService
{
    // #16 Intel RST / NVMe boot sürücüleri ve çekirdek bileşenler kalıcı kilitlidir.
    private static readonly string[] HardBlockedPatterns =
    [
        "Microsoft-Windows-Kernel",
        "Microsoft-Windows-Boot",
        "Microsoft-Windows-Setup",
        "Microsoft-Windows-FileSystem",
        "EdgeWebView2",
        "Driver.IntelRST",
        "Driver.NVMe"
    ];

    public GuardResult Evaluate(
        IReadOnlyCollection<string> selectedIds,
        IReadOnlyDictionary<string, ComponentItem> catalog,
        string defenderMode = "keep")
    {
        var blocks = new List<string>();
        var warnings = new List<string>();
        var requiresConfirm = false;
        var riskyCount = 0;
        var cautionCount = 0;

        foreach (var id in selectedIds)
        {
            if (HardBlockedPatterns.Any(p => id.Contains(p, StringComparison.OrdinalIgnoreCase)))
            {
                blocks.Add($"'{id}' korumalı çekirdek/sürücü bileşenidir ve kaldırılamaz.");
                continue;
            }

            if (!catalog.TryGetValue(id, out var item))
            {
                blocks.Add($"'{id}' katalogda tanımlı değil.");
                continue;
            }

            switch (item.Risk)
            {
                case RiskLevel.Protected:
                    blocks.Add($"'{item.DisplayName}' korumalı kategoridedir.");
                    break;
                case RiskLevel.Risky:
                    riskyCount++;
                    requiresConfirm = true;
                    warnings.Add($"RİSKLİ: '{item.DisplayName}' SFC/Update kararlılığını etkileyebilir.");
                    break;
                case RiskLevel.Caution:
                    cautionCount++;
                    requiresConfirm = true;
                    warnings.Add($"DİKKATLİ: '{item.DisplayName}' bağımlılık testi önerilir.");
                    break;
            }

            foreach (var dep in item.RequiredBy)
                warnings.Add($"BAĞIMLILIK: '{item.DisplayName}' -> '{dep}' tarafından kullanılıyor.");
        }

        var defPenalty = defenderMode switch { "disable" => 12, "deep" => 28, _ => 0 };
        if (defenderMode == "deep")
        {
            requiresConfirm = true;
            warnings.Add("KRİTİK: Defender derin kaldırma Güvenlik Merkezi ve SFC yapısını bozabilir.");
        }

        var score = Math.Clamp(100 - riskyCount * 20 - cautionCount * 3 - defPenalty, 20, 100);
        return new GuardResult(blocks.Count == 0, requiresConfirm, score, blocks, warnings);
    }
}
