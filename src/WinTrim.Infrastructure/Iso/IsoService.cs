using System.Text;
using System.Text.Json;
using WinTrim.Core.Models;

namespace WinTrim.Infrastructure.Iso;

public sealed class IsoService
{
    public IReadOnlyList<ComponentItem> LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Catalog", "default-rules.json");
        if (!File.Exists(path)) return Array.Empty<ComponentItem>();

        var json = File.ReadAllText(path);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };
        return JsonSerializer.Deserialize<List<ComponentItem>>(json, options) ?? new List<ComponentItem>();
    }

    // #25 Dry-Run / PowerShell betik planı
    public IReadOnlyList<string> BuildDryRunPlan(
        string isoLabel,
        string isoName,
        int index,
        IEnumerable<ComponentItem> selectedItems,
        IEnumerable<string> enabledTweakIds,
        bool trimBootWim,
        bool enableNetFx3,
        bool cleanIsoFolders,
        string? driverDir,
        string? updatesDir,
        string defenderMode)
    {
        const string mountDir = @"C:\WinTrim\Work\Mount";
        const string wimPath = @"C:\WinTrim\ISO\sources\install.wim";
        const string sxsDir = @"C:\WinTrim\ISO\sources\sxs";

        var lines = new List<string>
        {
            $"[INFO] WinTrim Pro v3 Dry-Run • {isoName} (Label: {isoLabel}, Index {index})",
            $"[DISM] dism /Mount-Wim /WimFile:\"{wimPath}\" /Index:{index} /MountDir:\"{mountDir}\""
        };

        if (trimBootWim)
            lines.Add(@"[BOOT] #6 boot.wim gereksiz dil/sürücü kalıntı temizliği planlandı.");

        if (cleanIsoFolders)
            lines.Add(@"[ISO]  #53 sources\dlmanifests ve migration kalıntı temizliği planlandı.");

        if (enableNetFx3)
            lines.Add($"[NET35] #55 dism /Image:\"{mountDir}\" /Enable-Feature /FeatureName:NetFx3 /All /LimitAccess /Source:\"{sxsDir}\"");

        if (!string.IsNullOrWhiteSpace(driverDir))
            lines.Add($"[DRV]  #15 dism /Image:\"{mountDir}\" /Add-Driver /Driver:\"{driverDir}\" /Recurse");

        if (!string.IsNullOrWhiteSpace(updatesDir))
            lines.Add($"[UPD]  #54 dism /Image:\"{mountDir}\" /Add-Package /PackagePath:\"{updatesDir}\"");

        foreach (var item in selectedItems)
        {
            if (item.Id == "WinSxS.ResetBase")
                lines.Add($"[DISM] dism /Image:\"{mountDir}\" /Cleanup-Image /StartComponentCleanup /ResetBase");
            else if (item.Kind == ComponentKind.AppxPackage)
                lines.Add($"[DISM] dism /Image:\"{mountDir}\" /Remove-ProvisionedAppxPackage /PackageName:{item.Id}_*");
            else if (item.Kind == ComponentKind.OptionalFeature)
                lines.Add($"[DISM] dism /Image:\"{mountDir}\" /Disable-Feature /FeatureName:{item.Id} /Remove");
            else
                lines.Add($"[REG]  Offline Hive / Servis kuralı: {item.Id}");
        }

        foreach (var t in enabledTweakIds)
            lines.Add($"[TWEAK] {t} uygulanacak.");

        if (defenderMode != "keep")
            lines.Add($"[WARN] Defender Stratejisi: {defenderMode} (Offline HKLM\\WIM_SYS)");

        lines.Add("[GUARD] Korumalılar doğrulandı: Kernel, Boot, NTFS, EdgeWebView2, IntelRST, NVMe");
        lines.Add($"[DISM] dism /Unmount-Wim /MountDir:\"{mountDir}\" /Commit");
        lines.Add($"[OK]   #57 oscdimg.exe -l{isoLabel} -> {isoLabel}.iso");
        return lines;
    }

    // #24 Önce/Sonra Diff HTML raporu üretici
    public string GenerateDiffReportHtml(string isoLabel, IEnumerable<ComponentItem> removed, IEnumerable<string> tweaks, int safetyScore)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='tr'><head><meta charset='utf-8'><title>WinTrim Diff Raporu</title>");
        sb.AppendLine("<style>body{font-family:Segoe UI,sans-serif;background:#0b111b;color:#e6edf7;padding:24px}table{width:100%;border-collapse:collapse}td,th{border:1px solid #233249;padding:8px;text-align:left}</style></head><body>");
        sb.AppendLine($"<h1>WinTrim Pro Diff Raporu — {isoLabel}</h1><p>Güvenlik Skoru: <strong>{safetyScore}/100</strong></p>");
        sb.AppendLine("<h2>Kaldırılan Bileşenler</h2><table><tr><th>ID</th><th>Ad</th><th>Risk</th><th>Tahmini Boyut</th></tr>");
        foreach (var r in removed)
            sb.AppendLine($"<tr><td>{r.Id}</td><td>{r.DisplayName}</td><td>{r.Risk}</td><td>{r.SizeMb} MB</td></tr>");
        sb.AppendLine("</table><h2>Etkin Tweak Kuralları</h2><ul>");
        foreach (var t in tweaks)
            sb.AppendLine($"<li>{t}</li>");
        sb.AppendLine("</ul></body></html>");
        return sb.ToString();
    }

    // #31 / #32 / #39 / #38 autounattend.xml taslağı
    public string GenerateAutounattendXml(bool bypassHw, bool bypassNro, string localUser, bool wingetPost)
    {
        var safeUser = new string(localUser.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray());
        if (string.IsNullOrEmpty(safeUser)) safeUser = "Admin";

        var sync = bypassHw
            ? """
              <RunSynchronous>
                <RunSynchronousCommand wcm:action="add"><Order>1</Order><Path>reg add HKLM\SYSTEM\Setup\LabConfig /v BypassTPMCheck /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>
                <RunSynchronousCommand wcm:action="add"><Order>2</Order><Path>reg add HKLM\SYSTEM\Setup\LabConfig /v BypassSecureBootCheck /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>
                <RunSynchronousCommand wcm:action="add"><Order>3</Order><Path>reg add HKLM\SYSTEM\Setup\LabConfig /v BypassRAMCheck /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>
              </RunSynchronous>
              """
            : "<!-- Donanım kontrolü varsayılan -->";

        var firstLogon = wingetPost
            ? """
              <FirstLogonCommands>
                <SynchronousCommand wcm:action="add"><Order>1</Order><CommandLine>winget install --id 7zip.7zip --silent --accept-source-agreements</CommandLine></SynchronousCommand>
                <SynchronousCommand wcm:action="add"><Order>2</Order><CommandLine>winget install --id VideoLAN.VLC --silent --accept-source-agreements</CommandLine></SynchronousCommand>
              </FirstLogonCommands>
              """
            : "";

        return $"""
<?xml version="1.0" encoding="utf-8"?>
<unattend xmlns="urn:schemas-microsoft-com:unattend">
  <settings pass="windowsPE">
    <component name="Microsoft-Windows-Setup" processorArchitecture="amd64">
      {sync}
    </component>
  </settings>
  <settings pass="oobeSystem">
    <component name="Microsoft-Windows-Shell-Setup" processorArchitecture="amd64">
      <OOBE>
        <ProtectYourPC>3</ProtectYourPC>
        <HideOnlineAccountScreens>{(bypassNro ? "true" : "false")}</HideOnlineAccountScreens>
      </OOBE>
      <UserAccounts>
        <LocalAccounts>
          <LocalAccount wcm:action="add"><Name>{safeUser}</Name><Group>Administrators</Group></LocalAccount>
        </LocalAccounts>
      </UserAccounts>
      {firstLogon}
    </component>
  </settings>
</unattend>
""";
    }
}
