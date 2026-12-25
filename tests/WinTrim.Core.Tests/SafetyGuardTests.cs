using WinTrim.Core.Guards;
using WinTrim.Core.Models;
using Xunit;

namespace WinTrim.Core.Tests;

public sealed class SafetyGuardTests
{
    private static Dictionary<string, ComponentItem> SampleCatalog() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Microsoft.Clipchamp"] = new("Microsoft.Clipchamp", "Clipchamp", "Store", ComponentKind.AppxPackage, RiskLevel.Safe, 185, 20, 0, "Safe", [], []),
        ["EdgeWebView2"] = new("EdgeWebView2", "WebView2", "Core", ComponentKind.ProtectedCore, RiskLevel.Protected, 0, 0, 0, "Protected", [], ["Widgets"]),
        ["Windows.Update.Core"] = new("Windows.Update.Core", "Update", "System", ComponentKind.DismPackage, RiskLevel.Risky, 380, 220, 3, "Risky", [], ["SFC"])
    };

    [Fact]
    public void Blocks_WebView2_Removal()
    {
        var guard = new SafetyGuardService();
        var result = guard.Evaluate(["EdgeWebView2"], SampleCatalog());
        Assert.False(result.IsAllowed);
        Assert.NotEmpty(result.BlockingReasons);
    }

    [Fact]
    public void Allows_Safe_Store_App()
    {
        var guard = new SafetyGuardService();
        var result = guard.Evaluate(["Microsoft.Clipchamp"], SampleCatalog());
        Assert.True(result.IsAllowed);
        Assert.Equal(100, result.SafetyScore);
    }

    [Fact]
    public void Flags_Risky_Component_For_Confirmation()
    {
        var guard = new SafetyGuardService();
        var result = guard.Evaluate(["Windows.Update.Core"], SampleCatalog());
        Assert.True(result.IsAllowed);
        Assert.True(result.RequiresExplicitConfirmation);
        Assert.True(result.SafetyScore < 100);
    }
}
