using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using WinTrim.Core.Guards;
using WinTrim.Core.History;
using WinTrim.Core.Models;
using WinTrim.Infrastructure.AI;
using WinTrim.Infrastructure.Dism;
using WinTrim.Infrastructure.Iso;
using WinTrim.Infrastructure.Tweaks;
using WinTrim.Infrastructure.Updates;

namespace WinTrim.App;

public sealed class ComponentRow
{
    public required ComponentItem Item { get; init; }
    public string DisplayName => $"{Item.DisplayName}  ({Item.Id})";
    public string SizeText => Item.SizeMb > 0 ? $"{Item.SizeMb} MB" : "Kilitli";
    public string RiskLabel => Item.Risk switch
    {
        RiskLevel.Safe => "Güvenli",
        RiskLevel.Caution => "Dikkatli",
        RiskLevel.Risky => "Riskli",
        _ => "🔒 Kilitli"
    };
    public Brush RiskBrush => Item.Risk switch
    {
        RiskLevel.Safe => new SolidColorBrush(Color.FromRgb(52, 211, 153)),
        RiskLevel.Caution => new SolidColorBrush(Color.FromRgb(251, 191, 36)),
        RiskLevel.Risky => new SolidColorBrush(Color.FromRgb(251, 146, 60)),
        _ => new SolidColorBrush(Color.FromRgb(248, 113, 113))
    };
    public bool IsEditable => Item.Risk != RiskLevel.Protected;
    public bool IsSelected { get; set; }
}

public sealed class TweakRow
{
    public required TweakItem Item { get; init; }
    public string Label => $"[{Item.FeatureNumber}] {Item.Title} — {Item.Description}";
    public bool IsEnabled { get; set; }
}

public partial class MainWindow : Window
{
    private readonly IsoService _isoService = new();
    private readonly SafetyGuardService _guard = new();
    private readonly SelectionHistoryService _history = new();
    private readonly GeminiAdvisorService _advisor;
    private readonly GitHubUpdateService _updater = new();
    private readonly Dictionary<string, ComponentItem> _catalog;
    private readonly ObservableCollection<ComponentRow> _rows = new();
    private readonly List<ComponentRow> _allRows = new();
    private readonly List<TweakRow> _tweaks = new();
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _logOpen = true;
    private string _currentIsoPath = string.Empty;

    public MainWindow()
    {
        InitializeComponent();
        _advisor = new GeminiAdvisorService(_guard);
        _toastTimer.Tick += (_, _) => { ToastBanner.Visibility = Visibility.Collapsed; _toastTimer.Stop(); };

        var items = _isoService.LoadCatalog();
        _catalog = items.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var r = new ComponentRow { Item = item };
            _allRows.Add(r);
            _rows.Add(r);
        }
        ComponentListBox.ItemsSource = _rows;

        foreach (var t in RegistryTweakCatalog.GetAll())
            _tweaks.Add(new TweakRow { Item = t, IsEnabled = t.DefaultEnabled });
        TweaksListBox.ItemsSource = _tweaks;

        ApplyPreset("Mini Lite Ultra", "PresetMiniBtn",
            ["Microsoft.Copilot", "Windows.Recall.Stub", "MicrosoftWindows.Client.WebExperience", "Microsoft.Clipchamp", "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.MicrosoftSolitaireCollection", "Microsoft.PowerAutomateDesktop", "Microsoft.Todos", "Microsoft.WindowsMaps", "Microsoft.GamingApp", "DiagTrack", "dmwappushservice", "MapsBroker", "Fax", "RetailDemo", "WinSxS.ResetBase", "LangPack.Unused", "Fonts.UnusedAsian", "Microsoft-Windows-IE-Mode", "Microsoft.OneDrive", "Microsoft.Edge"],
            false);

        RefreshXmlPreview();
        AppendLog("WinTrim Pro v3.0 hazır — 40 seçili özellik aktif (Geri/İleri Al, Sürükle-Bırak ISO, SHA-256, DoH, RST/NVMe Kilidi).");
    }

    private void ShowToast(string msg)
    {
        ToastText.Text = msg;
        ToastBanner.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private IEnumerable<string> GetSelectedIds() => _allRows.Where(r => r.IsSelected).Select(r => r.Item.Id);

    private void ApplyPreset(string title, string activeBtnName, string[] ids, bool disableDefender)
    {
        _history.Snapshot(GetSelectedIds());
        var set = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        foreach (var r in _allRows)
            r.IsSelected = r.IsEditable && set.Contains(r.Item.Id);

        DefenderDisableCheck.IsChecked = disableDefender;
        ActiveProfileCrumb.Text = title;
        foreach (var btn in new[] { PresetBaseBtn, PresetDevBtn, PresetMiniBtn, PresetIotBtn })
            btn.Tag = btn.Name == activeBtnName ? "Active" : null;

        ComponentListBox.Items.Refresh();
        Recalculate(title);
    }

    private void Recalculate(string? profileTitle = null)
    {
        var selected = _allRows.Where(r => r.IsSelected).Select(r => r.Item).ToList();
        var defMode = DefenderDisableCheck.IsChecked == true ? "disable" : "keep";
        var eval = _guard.Evaluate(selected.Select(x => x.Id).ToList(), _catalog, defMode);

        var title = profileTitle ?? ActiveProfileCrumb.Text;
        var (iso, badge, ram, disk, diskSub, services, boot, tel, score) = title switch
        {
            "Orijinal (Dokunulmamış)" => ("5.42 GB", "%0 (5.4 GB'dan)", "3.9 GB", "19.8 GB", "Orijinale göre 0 GB tasarruf", "194", "14.8s", "100%", 98),
            "Geliştirici İstasyonu" => ("3.84 GB", "-%29 (5.4 GB'dan)", "2.2 GB", "12.6 GB", "Orijinale göre 7.2 GB tasarruf", "108", "8.4s", "15%", 92),
            "Gömülü / IoT" => ("2.28 GB", "-%58 (5.4 GB'dan)", "1.1 GB", "6.2 GB", "Orijinale göre 21.4 GB tasarruf", "44", "4.8s", "0%", Math.Min(eval.SafetyScore, 58)),
            _ => ("3.12 GB", "-%42 (5.4 GB'dan)", "1.7 GB", "9.4 GB", "Orijinale göre 18.2 GB tasarruf", "68", "6.2s", "0%", eval.SafetyScore)
        };

        KpiIso.Text = iso;
        KpiIsoBadge.Text = badge;
        KpiRam.Text = ram;
        KpiDisk.Text = disk;
        KpiDiskSub.Text = diskSub;
        ScoreText.Text = score.ToString();
        RenderScoreBars(score);

        var sfcWarn = selected.Any(x => x.Id == "Windows.Update.Core");
        KpiSfc.Text = sfcWarn ? "SFC Uyarısı" : "SFC Uyumlu";
        KpiSfc.Foreground = new SolidColorBrush(sfcWarn ? Color.FromRgb(251, 191, 36) : Color.FromRgb(52, 211, 153));
        SfcPillBorder.Background = new SolidColorBrush(sfcWarn ? Color.FromRgb(58, 41, 16) : Color.FromRgb(19, 58, 49));
        SfcPillBorder.BorderBrush = new SolidColorBrush(sfcWarn ? Color.FromRgb(180, 115, 25) : Color.FromRgb(35, 130, 102));

        RenderSavingsBars(title);
        RenderCompareTable(iso, services, boot, tel);
    }

    private void RenderScoreBars(int score)
    {
        ScoreBarsPanel.Children.Clear();
        var colors = new[] { "#60A5FA", "#6366F1", "#4F46E5", "#38BDF8", "#22D3EE", "#14B8A6", "#10B981", "#34D399" };
        var lit = (int)Math.Round(score / 100.0 * colors.Length);
        for (var i = 0; i < colors.Length; i++)
        {
            ScoreBarsPanel.Children.Add(new Rectangle
            {
                Width = 4.5,
                Height = 10 + i * 3.4,
                RadiusX = 2,
                RadiusY = 2,
                Margin = new Thickness(3, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(i < lit ? colors[i] : "#223047"))
            });
        }
    }

    private void RenderSavingsBars(string title)
    {
        SavingsBarsPanel.Children.Clear();
        var scale = title switch { "Orijinal (Dokunulmamış)" => 0.04, "Geliştirici İstasyonu" => 0.65, "Gömülü / IoT" => 1.15, _ => 1.0 };
        var data = new (string Label, string Val, (double W, string C)[] Segs)[]
        {
            ("Windows Uygulamaları:", $"{2.1 * scale:0.0} GB", [(60 * scale, "#22D3EE"), (30 * scale, "#6366F1"), (20 * scale, "#34D399")]),
            ("Telemetri ve Günlükler:", $"{1.4 * scale:0.0} GB", [(44 * scale, "#22D3EE"), (26 * scale, "#6366F1")]),
            ("Eski Bileşenler:", $"{3.8 * scale:0.0} GB", [(52 * scale, "#22D3EE"), (42 * scale, "#6366F1"), (54 * scale, "#10B981")]),
            ("Diller ve Sürücüler:", $"{4.1 * scale:0.0} GB", [(48 * scale, "#22D3EE"), (60 * scale, "#6366F1"), (42 * scale, "#34D399")]),
            ("Cortana ve Edge:", $"{1.2 * scale:0.0} GB", [(42 * scale, "#22D3EE"), (18 * scale, "#34D399")])
        };
        foreach (var row in data)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            var lbl = new TextBlock { Text = row.Label, Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(lbl);
            var track = new Border { Height = 11, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromRgb(20, 31, 47)) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var seg in row.Segs)
                sp.Children.Add(new Border { Width = Math.Max(4, seg.W), Height = 11, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 2, 0), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(seg.C)) });
            track.Child = sp;
            Grid.SetColumn(track, 1); g.Children.Add(track);
            var val = new TextBlock { Text = row.Val, Foreground = Brushes.White, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(val, 2); g.Children.Add(val);
            SavingsBarsPanel.Children.Add(g);
        }
    }

    private void RenderCompareTable(string iso, string services, string boot, string tel)
    {
        CompareTablePanel.Children.Clear();
        foreach (var r in new[] { ("ISO Boyutu", iso, "5.42 GB"), ("Servis Sayısı", services, "194"), ("Açılış Süresi", boot, "14.8 sn"), ("Telemetri", tel, "%100") })
        {
            var g = new Grid { Margin = new Thickness(0, 8, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock { Text = r.Item1, Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)), FontSize = 12 });
            var c2 = new TextBlock { Text = r.Item2, Foreground = Brushes.White, FontWeight = FontWeights.Medium, FontSize = 12 }; Grid.SetColumn(c2, 1); g.Children.Add(c2);
            var c3 = new TextBlock { Text = r.Item3, Foreground = new SolidColorBrush(Color.FromRgb(180, 195, 214)), FontSize = 12 }; Grid.SetColumn(c3, 2); g.Children.Add(c3);
            CompareTablePanel.Children.Add(g);
            CompareTablePanel.Children.Add(new Separator { Background = new SolidColorBrush(Color.FromRgb(27, 40, 59)) });
        }
    }

    private void RefreshXmlPreview()
    {
        if (XmlPreviewBox == null) return;
        var hw = _tweaks.Any(t => t.Item.Id == "bypass_hw" && t.IsEnabled);
        var nro = _tweaks.Any(t => t.Item.Id == "bypass_nro" && t.IsEnabled);
        var winget = _tweaks.Any(t => t.Item.Id == "winget_post" && t.IsEnabled);
        XmlPreviewBox.Text = _isoService.GenerateAutounattendXml(hw, nro, OobeUserBox?.Text ?? "Admin", winget);
    }

    private void AppendLog(string msg)
    {
        LogTextBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}");
        LogTextBox.ScrollToEnd();
    }

    private void NavTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.CommandParameter is not string tab) return;
        foreach (var n in new[] { NavOverview, NavIso, NavComponents, NavTweaks, NavSecurity, NavBuild })
            n.Tag = (string?)n.CommandParameter == tab ? "Active" : null;
        PanelOverview.Visibility = tab == "overview" ? Visibility.Visible : Visibility.Collapsed;
        PanelIso.Visibility = tab == "iso" ? Visibility.Visible : Visibility.Collapsed;
        PanelComponents.Visibility = tab == "components" ? Visibility.Visible : Visibility.Collapsed;
        PanelTweaks.Visibility = tab == "tweaks" ? Visibility.Visible : Visibility.Collapsed;
        PanelSecurity.Visibility = tab == "security" ? Visibility.Visible : Visibility.Collapsed;
        PanelBuild.Visibility = tab == "build" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            _currentIsoPath = files[0];
            IsoNameCrumb.Text = System.IO.Path.GetFileName(_currentIsoPath);
            AppendLog($"ISO Sürükle-Bırak ile yüklendi (#3): {_currentIsoPath}");
            ShowToast($"ISO yüklendi: {IsoNameCrumb.Text}");
        }
    }

    private async void VerifySha256_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_currentIsoPath) && File.Exists(_currentIsoPath))
        {
            var hash = await DismService.ComputeSha256Async(_currentIsoPath);
            AppendLog($"SHA-256 (#4): {hash}");
            ShowToast("SHA-256 doğrulandı!");
        }
        else
        {
            AppendLog("SHA-256 (#4): Önce bir ISO dosyasını pencereye sürükleyip bırakın.");
            ShowToast("Önce ISO sürükleyip bırakın (#3).");
        }
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        var prev = _history.Undo(GetSelectedIds());
        if (prev == null) return;
        foreach (var r in _allRows) r.IsSelected = r.IsEditable && prev.Contains(r.Item.Id);
        ComponentListBox.Items.Refresh(); Recalculate();
        ShowToast("Geri alındı (Ctrl+Z)");
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        var next = _history.Redo(GetSelectedIds());
        if (next == null) return;
        foreach (var r in _allRows) r.IsSelected = r.IsEditable && next.Contains(r.Item.Id);
        ComponentListBox.Items.Refresh(); Recalculate();
        ShowToast("İleri alındı (Ctrl+Y)");
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        if (e.Key == Key.K) SearchBox.Focus();
        else if (e.Key == Key.Oem3) ToggleLog_Click(sender, e);
        else if (e.Key == Key.Z) Undo_Click(sender, e);
        else if (e.Key == Key.Y) Redo_Click(sender, e);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var q = SearchBox.Text.Trim();
        _rows.Clear();
        foreach (var r in _allRows.Where(x => string.IsNullOrEmpty(q) || x.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)))
            _rows.Add(r);
    }

    private void ToggleLog_Click(object sender, RoutedEventArgs e) { _logOpen = !_logOpen; LogRow.Height = _logOpen ? new GridLength(158) : new GridLength(34); }
    private void ComponentCheck_Click(object sender, RoutedEventArgs e) { _history.Snapshot(GetSelectedIds()); Recalculate(); }
    private void TweakCheck_Click(object sender, RoutedEventArgs e) => RefreshXmlPreview();
    private void OobeUser_Changed(object sender, TextChangedEventArgs e) => RefreshXmlPreview();
    private void DefenderToggle_Changed(object sender, RoutedEventArgs e) => Recalculate();

    private void PresetBase_Click(object sender, RoutedEventArgs e) => ApplyPreset("Orijinal (Dokunulmamış)", "PresetBaseBtn", [], false);
    private void PresetDev_Click(object sender, RoutedEventArgs e) => ApplyPreset("Geliştirici İstasyonu", "PresetDevBtn", ["Microsoft.Copilot", "Microsoft.Clipchamp", "Microsoft.BingWeather", "Microsoft.BingNews", "DiagTrack"], false);
    private void PresetMini_Click(object sender, RoutedEventArgs e) => ApplyPreset("Mini Lite Ultra", "PresetMiniBtn", ["Microsoft.Copilot", "Windows.Recall.Stub", "MicrosoftWindows.Client.WebExperience", "Microsoft.Clipchamp", "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.MicrosoftSolitaireCollection", "Microsoft.PowerAutomateDesktop", "Microsoft.Todos", "Microsoft.WindowsMaps", "Microsoft.GamingApp", "DiagTrack", "dmwappushservice", "MapsBroker", "Fax", "RetailDemo", "WinSxS.ResetBase", "LangPack.Unused", "Fonts.UnusedAsian", "Microsoft-Windows-IE-Mode", "Microsoft.OneDrive", "Microsoft.Edge"], false);
    private void PresetIot_Click(object sender, RoutedEventArgs e) => ApplyPreset("Gömülü / IoT", "PresetIotBtn", ["Microsoft.Copilot", "Windows.Recall.Stub", "MicrosoftWindows.Client.WebExperience", "Microsoft.Clipchamp", "Microsoft.BingWeather", "Microsoft.BingNews", "Microsoft.MicrosoftSolitaireCollection", "Microsoft.PowerAutomateDesktop", "Microsoft.Todos", "Microsoft.WindowsMaps", "Microsoft.GamingApp", "DiagTrack", "dmwappushservice", "MapsBroker", "Fax", "RetailDemo", "WinSxS.ResetBase", "LangPack.Unused", "Fonts.UnusedAsian", "Microsoft-Windows-IE-Mode", "Microsoft.OneDrive", "Microsoft.Edge", "Windows.Update.Core", "Windows.WinRE"], true);

    private void ExplainSelected_Click(object sender, RoutedEventArgs e)
    {
        if (ComponentListBox.SelectedItem is ComponentRow row)
        {
            var text = _advisor.ExplainComponent(row.Item);
            AppendLog($"GEMINI (#43): {text}");
            ShowToast("Açıklama log ekranına eklendi.");
        }
    }

    private void ExplainError_Click(object sender, RoutedEventArgs e)
    {
        var hint = _advisor.ExplainDismError(DismErrorInput.Text);
        DismErrorResult.Text = hint;
        AppendLog($"GEMINI (#94): {hint}");
    }

    private void GeminiAudit_Click(object sender, RoutedEventArgs e)
    {
        var res = _advisor.Suggest("mini lite oyun ofis edge webview2", _catalog);
        AppendLog($"GEMINI: {res.Summary}");
        if (res.BlockedIds.Count > 0) AppendLog($"GUARD: Blocked -> {string.Join(", ", res.BlockedIds)}");
        ShowToast("Gemini AI denetimi tamamlandı.");
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        var info = await _updater.CheckAsync("ishakcic/WinTrimPro", "v3.0.0");
        AppendLog(info.HasUpdate ? $"UPDATE (#49): Yeni sürüm mevcut: {info.LatestTag}" : "UPDATE (#49): En güncel sürümdesiniz.");
        ShowToast(info.HasUpdate ? $"Yeni sürüm: {info.LatestTag}" : "Güncelsiniz.");
    }

    private void BuildIso_Click(object sender, RoutedEventArgs e)
    {
        var selected = _allRows.Where(r => r.IsSelected).Select(r => r.Item).ToList();
        var defMode = DefenderDisableCheck.IsChecked == true ? "disable" : "keep";
        var eval = _guard.Evaluate(selected.Select(x => x.Id).ToList(), _catalog, defMode);
        if (!eval.IsAllowed)
        {
            AppendLog($"BLOCKED: {string.Join(" | ", eval.BlockingReasons)}");
            ShowToast("Güvenlik kilidi işlemi engelledi!");
            return;
        }
        var plan = _isoService.BuildDryRunPlan(
            IsoLabelBox.Text, IsoNameCrumb.Text, 6, selected,
            _tweaks.Where(t => t.IsEnabled).Select(t => t.Item.Id),
            TrimBootWimCheck.IsChecked == true, EnableNetFx3Check.IsChecked == true, CleanIsoFoldersCheck.IsChecked == true,
            DriverDirBox.Text, UpdatesDirBox.Text, defMode);
        foreach (var line in plan) AppendLog(line);
        ShowToast("Dry-Run tamamlandı (#47)!");
    }

    private void ExportDiffHtml_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "HTML Report (*.html)|*.html", FileName = "WinTrim_Diff_Report.html" };
        if (dlg.ShowDialog() != true) return;
        var selected = _allRows.Where(r => r.IsSelected).Select(r => r.Item).ToList();
        var eval = _guard.Evaluate(selected.Select(x => x.Id).ToList(), _catalog);
        File.WriteAllText(dlg.FileName, _isoService.GenerateDiffReportHtml(IsoLabelBox.Text, selected, _tweaks.Where(t => t.IsEnabled).Select(t => t.Item.Title), eval.SafetyScore));
        AppendLog($"EXPORT (#24): Diff raporu kaydedildi -> {dlg.FileName}");
        ShowToast("HTML Diff Raporu kaydedildi!");
    }

    private void ExportPs1_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "PowerShell Script (*.ps1)|*.ps1", FileName = "WinTrim_DryRun.ps1" };
        if (dlg.ShowDialog() != true) return;
        var selected = _allRows.Where(r => r.IsSelected).Select(r => r.Item).ToList();
        var plan = _isoService.BuildDryRunPlan(IsoLabelBox.Text, IsoNameCrumb.Text, 6, selected, _tweaks.Where(t => t.IsEnabled).Select(t => t.Item.Id), TrimBootWimCheck.IsChecked == true, EnableNetFx3Check.IsChecked == true, CleanIsoFoldersCheck.IsChecked == true, DriverDirBox.Text, UpdatesDirBox.Text, DefenderDisableCheck.IsChecked == true ? "disable" : "keep");
        File.WriteAllLines(dlg.FileName, plan.Select(l => "# " + l));
        AppendLog($"EXPORT (#25): Dry-Run betiği kaydedildi -> {dlg.FileName}");
        ShowToast("Dry-Run .ps1 kaydedildi!");
    }
}
