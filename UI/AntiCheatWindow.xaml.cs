using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LauncherC.Core;

namespace LauncherC.UI
{
    public partial class AntiCheatWindow : Window
    {
        private readonly LauncherSettings _settings;
        private readonly Action<string>? _externalLog;
        private readonly LocalizationManager _loc = LocalizationManager.Instance;
        private AntiCheatReport? _lastReport;
        private bool _isScanning;

        public event Action? ModsCleaned;

        public AntiCheatWindow(LauncherSettings settings, Action<string>? externalLog = null)
        {
            InitializeComponent();
            _settings = settings;
            _externalLog = externalLog;
            ApplyLocalization();

            PreviewMouseLeftButtonDown += (_, _) =>
            {
                var pressed = ThemeManager.GetActivePressedCursor();
                if (pressed != null) Mouse.OverrideCursor = pressed;
            };
            PreviewMouseLeftButtonUp += (_, _) =>
            {
                if (Mouse.OverrideCursor != null) Mouse.OverrideCursor = null;
            };
            Deactivated += (_, _) =>
            {
                if (Mouse.OverrideCursor != null) Mouse.OverrideCursor = null;
            };
        }

        private void ApplyLocalization()
        {
            Title = _loc["ac_window_title"];
            LblAcTitle.Text = _loc["ac_header_title"];
            TxtVerdictTitle.Text = _loc["ac_init_title"];
            TxtVerdictSub.Text = _loc["ac_init_sub"];
            BtnRescan.Content = _loc["ac_btn_rescan"];
            BtnCleanCheats.Content = _loc["ac_btn_clean"];
            BtnCopyReport.Content = _loc["ac_btn_copy"];
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await RunScanAsync();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                var source = e.OriginalSource as DependencyObject;
                while (source != null && source != this)
                {
                    if (source is Button || source is ScrollBar) return;
                    source = VisualTreeHelper.GetParent(source);
                }
                try { DragMove(); } catch { }
            }
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

        private async Task RunScanAsync()
        {
            if (_isScanning) return;
            _isScanning = true;

            BtnRescan.IsEnabled = false;
            BtnCopyReport.IsEnabled = false;
            BtnCleanCheats.Visibility = Visibility.Collapsed;
            ResultsPanel.Children.Clear();
            TxtStatusHint.Text = "";
            ScanProgress.Visibility = Visibility.Visible;
            ScanProgress.Value = 5;

            BorderVerdict.SetResourceReference(Border.BorderBrushProperty, "BrushAccent");
            TxtVerdictTitle.Text = _loc["ac_scanning_title"];
            TxtVerdictTitle.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextPrimary");

            var progress = new Progress<(double Percent, string Stage)>(p =>
            {
                ScanProgress.Value = p.Percent;
                TxtVerdictSub.Text = p.Stage;
            });

            // Небольшая пауза для плавной визуализации прогресса
            await Task.Delay(120);
            _lastReport = await AntiCheatService.ScanAsync(_settings, progress);

            RenderReport(_lastReport);

            _isScanning = false;
            BtnRescan.IsEnabled = true;
            BtnCopyReport.IsEnabled = true;
        }

        private void RenderReport(AntiCheatReport report)
        {
            ResultsPanel.Children.Clear();
            ScanProgress.Visibility = Visibility.Collapsed;

            TxtVerdictSub.Text = _loc.Get("ac_summary", report.ScannedMods, report.ScannedResourcePacks, report.ScannedProcesses, report.VerificationHash);

            if (report.HasCritical)
            {
                BorderVerdict.BorderBrush = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
                TxtVerdictTitle.Text = _loc.Get("ac_verdict_critical", report.Findings.Count);
                TxtVerdictTitle.Foreground = new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71));
            }
            else if (report.HasWarnings)
            {
                BorderVerdict.BorderBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                TxtVerdictTitle.Text = _loc.Get("ac_verdict_warnings", report.Findings.Count);
                TxtVerdictTitle.Foreground = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            }
            else
            {
                BorderVerdict.BorderBrush = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
                TxtVerdictTitle.Text = _loc["ac_verdict_clean"];
                TxtVerdictTitle.Foreground = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
            }

            BtnCleanCheats.Visibility = report.Findings.Any(f => f.CanAutoRemove)
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (report.Findings.Count == 0)
            {
                AddCheckRow(_loc["ac_check_jvm_title"], _loc["ac_check_jvm_ok"], Color.FromRgb(0x4A, 0xDE, 0x80));
                AddCheckRow(_loc["ac_check_mods_title"], _loc.Get("ac_check_mods_ok", report.ScannedMods), Color.FromRgb(0x4A, 0xDE, 0x80));
                AddCheckRow(_loc["ac_check_rp_title"], _loc.Get("ac_check_rp_ok", report.ScannedResourcePacks), Color.FromRgb(0x4A, 0xDE, 0x80));
                AddCheckRow(_loc["ac_check_proc_title"], _loc.Get("ac_check_proc_ok", report.ScannedProcesses), Color.FromRgb(0x4A, 0xDE, 0x80));
            }
            else
            {
                foreach (var f in report.Findings.OrderByDescending(x => x.Severity))
                {
                    Color accent = f.Severity == CheatSeverity.Critical
                        ? Color.FromRgb(0xF8, 0x71, 0x71)
                        : Color.FromRgb(0xFB, 0xBF, 0x24);
                    string icon = f.Severity == CheatSeverity.Critical ? "⛔" : "⚠";
                    AddCheckRow($"{icon} [{f.Category}] {f.Title}", f.Details, accent);
                }
            }

            _externalLog?.Invoke(report.IsClean
                ? _loc.Get("ac_log_clean", report.ScannedMods, report.VerificationHash)
                : _loc.Get("ac_log_found", report.Findings.Count, report.VerificationHash));
        }

        private void AddCheckRow(string title, string details, Color indicatorColor)
        {
            var card = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, indicatorColor.R, indicatorColor.G, indicatorColor.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 7)
            };
            card.SetResourceReference(Border.BackgroundProperty, "BrushCardBg");

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(indicatorColor),
                TextWrapping = TextWrapping.Wrap
            });
            sp.Children.Add(new TextBlock
            {
                Text = details,
                FontSize = 11,
                Margin = new Thickness(0, 3, 0, 0),
                Opacity = 0.85,
                TextWrapping = TextWrapping.Wrap
            });
            ((TextBlock)sp.Children[1]).SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");

            card.Child = sp;
            ResultsPanel.Children.Add(card);
        }

        private async void BtnRescan_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            await RunScanAsync();
        }

        private async void BtnCleanCheats_Click(object sender, RoutedEventArgs e)
        {
            if (_lastReport == null) return;
            SoundEffectService.PlayThemeClick();

            int removed = AntiCheatService.CleanupFindings(_lastReport, _settings, _externalLog);
            ModsCleaned?.Invoke();
            TxtStatusHint.Text = _loc.Get("ac_cleaned_hint", removed);
            await RunScanAsync();
        }

        private void BtnCopyReport_Click(object sender, RoutedEventArgs e)
        {
            if (_lastReport == null) return;
            SoundEffectService.PlayThemeClick();
            try
            {
                Clipboard.SetText(AntiCheatService.FormatTextReport(_lastReport));
                TxtStatusHint.Text = _loc["ac_copied_hint"];
            }
            catch { }
        }
    }
}
