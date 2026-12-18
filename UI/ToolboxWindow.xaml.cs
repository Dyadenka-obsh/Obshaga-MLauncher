using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LauncherC.Core;

namespace LauncherC.UI
{
    public partial class ToolboxWindow : Window
    {
        private readonly string _mcDir;
        private readonly Action<string>? _log;
        private string _activeTab = "worlds";

        public event Action<SavedAccountProfile>? ProfileSelected;

        public ToolboxWindow(string minecraftDir, Action<string>? log = null, string initialTab = "worlds")
        {
            InitializeComponent();
            _mcDir = minecraftDir;
            _log = log;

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

            SwitchTab(initialTab);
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

        private void SetTabActive(Button btn, bool active)
        {
            btn.SetResourceReference(Button.BackgroundProperty, active ? "BrushAccent" : "BrushBtnNormalBg");
            btn.SetResourceReference(Button.ForegroundProperty, active ? "BrushAccentText" : "BrushTextPrimary");
        }

        private void SwitchTab(string tab)
        {
            _activeTab = tab;
            ViewWorlds.Visibility = tab == "worlds" ? Visibility.Visible : Visibility.Collapsed;
            ViewShaders.Visibility = tab == "shaders" ? Visibility.Visible : Visibility.Collapsed;
            ViewResourcePacks.Visibility = tab == "packs" ? Visibility.Visible : Visibility.Collapsed;
            ViewProfiles.Visibility = tab == "profiles" ? Visibility.Visible : Visibility.Collapsed;

            SetTabActive(TabWorlds, tab == "worlds");
            SetTabActive(TabShaders, tab == "shaders");
            SetTabActive(TabResourcePacks, tab == "packs");
            SetTabActive(TabProfiles, tab == "profiles");

            if (tab == "worlds") LoadWorldsAndBackups();
            else if (tab == "shaders") LoadPacks(true);
            else if (tab == "packs") LoadPacks(false);
            else LoadProfiles();
        }

        private void TabWorlds_Click(object sender, RoutedEventArgs e) => SwitchTab("worlds");
        private void TabShaders_Click(object sender, RoutedEventArgs e) => SwitchTab("shaders");
        private void TabResourcePacks_Click(object sender, RoutedEventArgs e) => SwitchTab("packs");
        private void TabProfiles_Click(object sender, RoutedEventArgs e) => SwitchTab("profiles");

        private void LoadWorldsAndBackups()
        {
            WorldsListPanel.Children.Clear();
            var worlds = BackupManager.ListWorlds(_mcDir);
            if (worlds.Count == 0)
            {
                WorldsListPanel.Children.Add(MakeHint("Одиночных миров в папке saves/ пока нет."));
            }
            else
            {
                foreach (var w in worlds)
                {
                    var row = MakeRowCard();
                    var dp = new DockPanel();
                    var btnBackup = new Button
                    {
                        Content = "💾 Бэкап",
                        Style = (Style)FindResource("ToolBtn"),
                        Padding = new Thickness(9, 4, 9, 4),
                        FontSize = 11
                    };
                    DockPanel.SetDock(btnBackup, Dock.Right);
                    btnBackup.Click += async (_, _) =>
                    {
                        btnBackup.IsEnabled = false;
                        TxtStatus.Text = $"Архивация мира {w.Name}...";
                        try
                        {
                            string zip = await BackupManager.CreateWorldBackupAsync(_mcDir, w.FullPath);
                            TxtStatus.Text = $"✓ Бэкап создан: {Path.GetFileName(zip)}";
                            _log?.Invoke($"[BACKUP] Создан бэкап мира '{w.Name}': {Path.GetFileName(zip)}");
                            LoadWorldsAndBackups();
                        }
                        catch (Exception ex)
                        {
                            TxtStatus.Text = $"Ошибка: {ex.Message}";
                            btnBackup.IsEnabled = true;
                        }
                    };
                    dp.Children.Add(btnBackup);

                    var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    sp.Children.Add(new TextBlock { Text = $"🌍 {w.Name}", FontWeight = FontWeights.Bold, FontSize = 12 });
                    var sub = new TextBlock { Text = $"{BackupManager.FormatBytes(w.SizeBytes)} • {w.LastModified:dd.MM.yyyy HH:mm}", FontSize = 10.5, Opacity = 0.7 };
                    sub.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
                    sp.Children.Add(sub);
                    dp.Children.Add(sp);
                    row.Child = dp;
                    WorldsListPanel.Children.Add(row);
                }
            }

            BackupsListPanel.Children.Clear();
            var backups = BackupManager.ListBackups(_mcDir);
            if (backups.Count == 0)
            {
                BackupsListPanel.Children.Add(MakeHint("Резервных копий пока нет."));
            }
            else
            {
                foreach (var b in backups)
                {
                    var row = MakeRowCard();
                    var dp = new DockPanel();
                    var actions = new StackPanel { Orientation = Orientation.Horizontal };
                    DockPanel.SetDock(actions, Dock.Right);

                    if (b.FileName.StartsWith("world_", StringComparison.OrdinalIgnoreCase))
                    {
                        var btnRestore = new Button { Content = "♻ Восстановить", Style = (Style)FindResource("ToolBtn"), Padding = new Thickness(8, 3, 8, 3), FontSize = 11, Margin = new Thickness(0, 0, 5, 0) };
                        btnRestore.Click += async (_, _) =>
                        {
                            var confirm = MessageBox.Show(this, $"Восстановить мир из архива {b.FileName}?\nТекущие файлы этого мира будут перезаписаны.", "Восстановление", MessageBoxButton.YesNo, MessageBoxImage.Question);
                            if (confirm == MessageBoxResult.Yes)
                            {
                                await BackupManager.RestoreWorldBackupAsync(_mcDir, b.FullPath);
                                TxtStatus.Text = $"✓ Восстановлено: {b.FileName}";
                                _log?.Invoke($"[BACKUP] Восстановлен архив: {b.FileName}");
                                LoadWorldsAndBackups();
                            }
                        };
                        actions.Children.Add(btnRestore);
                    }

                    var btnDel = new Button { Content = "🗑", Style = (Style)FindResource("ToolBtn"), Padding = new Thickness(8, 3, 8, 3), FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x7A)) };
                    btnDel.Click += (_, _) =>
                    {
                        try { File.Delete(b.FullPath); LoadWorldsAndBackups(); TxtStatus.Text = $"Удалён: {b.FileName}"; } catch { }
                    };
                    actions.Children.Add(btnDel);
                    dp.Children.Add(actions);

                    var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    sp.Children.Add(new TextBlock { Text = $"📦 {b.FileName}", FontSize = 11.5, FontWeight = FontWeights.SemiBold });
                    var sub = new TextBlock { Text = $"{BackupManager.FormatBytes(b.SizeBytes)} • {b.CreatedAt:dd.MM.yyyy HH:mm}", FontSize = 10.5, Opacity = 0.7 };
                    sub.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
                    sp.Children.Add(sub);
                    dp.Children.Add(sp);
                    row.Child = dp;
                    BackupsListPanel.Children.Add(row);
                }
            }
        }

        private async void BtnBackupConfigs_Click(object sender, RoutedEventArgs e)
        {
            TxtStatus.Text = "Архивация options.txt и config/...";
            try
            {
                string zip = await BackupManager.CreateConfigBackupAsync(_mcDir);
                TxtStatus.Text = $"✓ Бэкап конфигов готов: {Path.GetFileName(zip)}";
                _log?.Invoke($"[BACKUP] Создан бэкап конфигов: {Path.GetFileName(zip)}");
                LoadWorldsAndBackups();
            }
            catch (Exception ex)
            {
                TxtStatus.Text = $"Ошибка: {ex.Message}";
            }
        }

        private void BtnOpenBackupsDir_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", BackupManager.GetBackupsDir(_mcDir)) { UseShellExecute = true });
        }

        private void LoadPacks(bool shaders)
        {
            var panel = shaders ? ShadersListPanel : ResourcePacksListPanel;
            panel.Children.Clear();

            var packs = ResourcePackManager.ListPacks(_mcDir, shaders);
            if (packs.Count == 0)
            {
                panel.Children.Add(MakeHint(shaders
                    ? "Шейдеры не найдены. Перетащите .zip сюда или нажмите «+ Добавить .zip»."
                    : "Ресурспаки не найдены. Перетащите .zip сюда или нажмите «+ Добавить .zip»."));
                return;
            }

            foreach (var p in packs)
            {
                var row = MakeRowCard();
                var dp = new DockPanel();
                var btnDel = new Button { Content = "🗑", Style = (Style)FindResource("ToolBtn"), Padding = new Thickness(8, 3, 8, 3), FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x7A)) };
                DockPanel.SetDock(btnDel, Dock.Right);
                btnDel.Click += (_, _) =>
                {
                    if (MessageBox.Show(this, $"Удалить {p.Name}?", "Удаление", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        try { ResourcePackManager.DeletePack(p); LoadPacks(shaders); TxtStatus.Text = $"Удалён: {p.Name}"; } catch { }
                    }
                };
                dp.Children.Add(btnDel);

                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new TextBlock { Text = (shaders ? "✨ " : "🎨 ") + p.Name, FontWeight = FontWeights.SemiBold, FontSize = 12 });
                var sub = new TextBlock { Text = p.IsDirectory ? $"Папка • {p.Modified:dd.MM.yyyy}" : $"{BackupManager.FormatBytes(p.SizeBytes)} • {p.Modified:dd.MM.yyyy}", FontSize = 10.5, Opacity = 0.7 };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
                sp.Children.Add(sub);
                dp.Children.Add(sp);
                row.Child = dp;
                panel.Children.Add(row);
            }
        }

        private void PackDrop_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void Shaders_Drop(object sender, DragEventArgs e) => HandlePackDrop(e, true);
        private void ResourcePacks_Drop(object sender, DragEventArgs e) => HandlePackDrop(e, false);

        private void HandlePackDrop(DragEventArgs e, bool shaders)
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            {
                int count = ResourcePackManager.ImportZipFiles(_mcDir, shaders, files);
                if (count > 0)
                {
                    TxtStatus.Text = $"✓ Добавлено архивов: {count}";
                    LoadPacks(shaders);
                }
            }
        }

        private void BtnAddShader_Click(object sender, RoutedEventArgs e) => BrowseAndImportPack(true);
        private void BtnAddResourcePack_Click(object sender, RoutedEventArgs e) => BrowseAndImportPack(false);

        private void BrowseAndImportPack(bool shaders)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = shaders ? "Выберите шейдерпак (.zip)" : "Выберите ресурспак (.zip)",
                Filter = "ZIP Archives (*.zip)|*.zip",
                Multiselect = true
            };
            if (dlg.ShowDialog(this) == true)
            {
                int count = ResourcePackManager.ImportZipFiles(_mcDir, shaders, dlg.FileNames);
                if (count > 0)
                {
                    TxtStatus.Text = $"✓ Добавлено: {count}";
                    LoadPacks(shaders);
                }
            }
        }

        private void BtnOpenShadersDir_Click(object sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo("explorer.exe", ResourcePackManager.GetFolder(_mcDir, true)) { UseShellExecute = true });

        private void BtnOpenResourcePacksDir_Click(object sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo("explorer.exe", ResourcePackManager.GetFolder(_mcDir, false)) { UseShellExecute = true });

        private void LoadProfiles()
        {
            ProfilesListPanel.Children.Clear();
            var profiles = ProfileManager.LoadProfiles();
            double totalMins = profiles.Sum(p => p.PlaytimeMinutes);
            TxtTotalPlaytime.Text = $"Всего в игре: {ProfileManager.FormatPlaytime(totalMins)}";

            if (profiles.Count == 0)
            {
                ProfilesListPanel.Children.Add(MakeHint("Сохранённых профилей пока нет — они появятся после входа или запуска игры."));
                return;
            }

            foreach (var p in profiles)
            {
                var row = MakeRowCard();
                var dp = new DockPanel();
                var actions = new StackPanel { Orientation = Orientation.Horizontal };
                DockPanel.SetDock(actions, Dock.Right);

                var btnUse = new Button { Content = "✓ Выбрать", Style = (Style)FindResource("ToolBtn"), Padding = new Thickness(9, 4, 9, 4), FontSize = 11, Margin = new Thickness(0, 0, 5, 0) };
                btnUse.SetResourceReference(Button.BackgroundProperty, "BrushAccent");
                btnUse.SetResourceReference(Button.ForegroundProperty, "BrushAccentText");
                btnUse.Click += (_, _) =>
                {
                    ProfileSelected?.Invoke(p);
                    TxtStatus.Text = $"✓ Профиль переключён на {p.Nickname}";
                    Close();
                };
                actions.Children.Add(btnUse);

                var btnDel = new Button { Content = "🗑", Style = (Style)FindResource("ToolBtn"), Padding = new Thickness(8, 4, 8, 4), FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x7A)) };
                btnDel.Click += (_, _) =>
                {
                    ProfileManager.DeleteProfile(p.Nickname, p.AuthMode);
                    LoadProfiles();
                };
                actions.Children.Add(btnDel);
                dp.Children.Add(actions);

                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new TextBlock { Text = $"👤 {p.Nickname}  [{p.AuthMode.ToUpperInvariant()}]", FontWeight = FontWeights.Bold, FontSize = 12.5 });
                var sub = new TextBlock
                {
                    Text = $"⏱ {ProfileManager.FormatPlaytime(p.PlaytimeMinutes)} • 🚀 Запусков: {p.LaunchCount} • Последний вход: {p.LastPlayedUtc.ToLocalTime():dd.MM.yyyy HH:mm}",
                    FontSize = 10.5,
                    Opacity = 0.75
                };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
                sp.Children.Add(sub);
                dp.Children.Add(sp);

                row.Child = dp;
                ProfilesListPanel.Children.Add(row);
            }
        }

        private Border MakeRowCard()
        {
            var b = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 6)
            };
            b.SetResourceReference(Border.BackgroundProperty, "BrushConsoleBg");
            b.SetResourceReference(Border.BorderBrushProperty, "BrushBorder");
            return b;
        }

        private TextBlock MakeHint(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 12,
                Opacity = 0.75,
                Margin = new Thickness(8, 18, 8, 18),
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
            return tb;
        }
    }
}
