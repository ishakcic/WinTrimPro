# WinTrim Pro v3.0 — Windows Mini Lite ISO Architect

Seçtiğin **40 özelliğin tamamı** modüler `.NET 8 WPF` (Clean Architecture) mimarisine eklendi:
- **İlk Grup (27):** `2, 3, 4, 6, 11, 12, 13, 14, 15, 16, 17, 18, 19, 21, 24, 25, 31, 32, 34, 35, 37, 38, 39, 41, 43, 47, 49`
- **İkinci Grup (13):** `51, 53, 54, 55, 57, 68, 72, 74, 75, 76, 80, 94, 99`

## GitHub Actions ile Derleme
1. ZIP içeriğini GitHub depona yükle (`main` branch).
2. **Actions → Build WinTrim Pro v3 (Windows x64)** iş akışı otomatik çalışır, unit testleri geçer ve tek dosya `.exe` (`WinTrimPro-v3-win-x64`) üretir.
3. **Artifacts** sekmesinden indirip Windows'ta çalıştırabilirsin.

## Önemli Güvenlik Notu
- Gerçek ISO/WIM düzenleme işlemleri için yönetici yetkisi (`requireAdministrator`) ve Windows ADK (`oscdimg.exe`) gerekir.
- **Gemini API anahtarı** koda gömülmez; Windows DPAPI (`DpapiSecretStore`) ile şifrelenerek saklanır.
- Üretilen her ISO'yu fiziksel cihaza kurmadan önce Hyper-V / VMware / VirtualBox ortamında test edin.
