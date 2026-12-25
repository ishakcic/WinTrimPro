using WinTrim.Core.Guards;
using WinTrim.Core.History;
using WinTrim.Core.Models;
using Xunit;

namespace WinTrim.Core.Tests;

public sealed class CoreTests
{
    private static Dictionary<string, ComponentItem> SampleCatalog() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.Clipchamp"] = new("Microsoft.Clipchamp", "Clipchamp", "Store", ComponentKind.AppxPackage, RiskLevel.Safe, 185, 20, 0, "Safe", [], []),
        ["EdgeWebView2"] = new("EdgeWebView2", "WebView2", "Core", ComponentKind.ProtectedCore, RiskLevel.Protected, 0, 0, 0, "Locked", [], ["Widgets"]),
        ["Driver.IntelRST"] = new("Driver.IntelRST", "Intel RST", "Core", ComponentKind.ProtectedDriver, RiskLevel.Protected, 0, 0, 0, "Locked", [], ["Boot"])
    };

    [Fact]
    public void Blocks_WebView2_And_IntelRST()
    {
        var guard = new SafetyGuardService();
        var r1 = guard.Evaluate(["EdgeWebView2"], SampleCatalog());
        var r2 = guard.Evaluate(["Driver.IntelRST"], SampleCatalog());
        Assert.False(r1.IsAllowed);
        Assert.False(r2.IsAllowed);
    }

    [Fact]
    public void Undo_Redo_Restores_Selection()
    {
        var history = new SelectionHistoryService();
        history.Snapshot(["Microsoft.Clipchamp"]);
        var undone = history.Undo([]);
        Assert.NotNull(undone);
        Assert.Contains("Microsoft.Clipchamp", undone!);
        var redone = history.Redo(undone!);
        Assert.NotNull(redone);
        Assert.Empty(redone!);
    }
}
