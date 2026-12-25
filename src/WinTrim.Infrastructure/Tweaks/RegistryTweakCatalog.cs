using WinTrim.Core.Models;

namespace WinTrim.Infrastructure.Tweaks;

public static class RegistryTweakCatalog
{
    public static IReadOnlyList<TweakItem> GetAll() =>
    [
        new("bypass_hw", "TPM 2.0 / Secure Boot / RAM Bypass", "OOBE", "#31", "LabConfig anahtarları ile donanım kontrollerini atlar.", @"HKLM\SYSTEM\Setup\LabConfig", true),
        new("bypass_nro", "Yerel Hesap / BYPASSNRO", "OOBE", "#32", "Microsoft hesabı ve internet zorunluluğunu kaldırır.", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OOBE", true),
        new("classic_menu", "Klasik Sağ Tık Menüsü (Win11)", "UI", "#34", "Doğrudan eski tam içerik menüsünü açar.", @"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", true),
        new("disable_telemetry", "Telemetri & Reklam Kimliği Kapat", "Gizlilik", "#35", "AllowTelemetry=0 ve Bing aramasını kapatır.", @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection", true),
        new("power_ultimate", "Ultimate Performance Güç Planı", "Performans", "#37", "Yüksek performans güç şemasını etkinleştirir.", "powercfg -duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61", true),
        new("custom_theme", "Özel Duvar Kağıdı & Koyu Tema", "Görsel", "#38", "Varsayılan masaüstü görselini ve koyu temayı uygular.", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", true),
        new("winget_post", "Post-Install Winget Listesi", "Otomasyon", "#39", "İlk açılışta 7-Zip, VLC, Firefox/Chrome kurulum betiği üretir.", "winget install --silent", true),
        new("startup_clean", "Başlangıç (Startup) Engelleyici", "Performans", "#68", "OneDrive/Edge/Teams otomatik başlangıç girdilerini temizler.", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", true),
        new("dns_doh", "DNS-over-HTTPS (Cloudflare / Quad9)", "Ağ & Gizlilik", "#72", "İlk açılıştan itibaren şifreli DNS profili ayarlar.", @"HKLM\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters", true),
        new("app_perms_off", "Uygulama İzinlerini Varsayılan Kapat", "Gizlilik", "#74", "Kamera, mikrofon ve konum erişimlerini kapalı başlatır.", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager", true),
        new("bitlocker_off", "BitLocker Oto-Şifreleme Kapat (24H2)", "Güvenlik", "#75", "İstem dışı otomatik sürücü şifrelemeyi önler.", @"HKLM\SYSTEM\CurrentControlSet\Control\BitLocker", true),
        new("smb1_off", "SMB1 & Eski Protokolleri Kapat", "Güvenlik", "#76", "Savunmasız SMB1 protokolünü devre dışı bırakır.", "Disable-WindowsOptionalFeature SMB1Protocol", true),
        new("telemetry_scan", "Gizli Telemetri Anahtarı Tarayıcısı", "Analiz", "#80", "Yeni Windows sürümlerindeki şüpheli servisleri işaretler.", "Scan: DiagTrack, dmwappushservice, WpnService", true)
    ];
}
