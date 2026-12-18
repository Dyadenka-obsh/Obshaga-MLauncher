using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LauncherC.Core;

namespace LauncherC.UI
{
    /// <summary>
    /// Логика взаимодействия для современного окна настроек SettingsWindow.xaml.
    /// Предоставляет выбор папки установки Minecraft, темы оформления, выделение ОЗУ и указание Java.
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private readonly LauncherSettings _settings;
        private readonly LocalizationManager _loc = LocalizationManager.Instance;
        private int _safeMaxRamMb = 8192;

        public event Action? SettingsUpdated;

        public SettingsWindow(LauncherSettings settings)
        {
            InitializeComponent();
            _settings = settings;

            CalculateSystemRam();
            ApplyLocalization();
            LoadCurrentValues();
            UpdateThemeButtonStates(ThemeManager.CurrentTheme);
            UpdateCursorButtonStates(ThemeManager.CurrentCursorStyle);
            UpdateChangedColorStates(ThemeManager.CurrentChangedAccentHex);
            ApplySliderStyle(ThemeManager.CurrentTheme);

            // Прожимание курсора (лапка в Changed / снежинка в New Year) при нажатии ЛКМ
            PreviewMouseLeftButtonDown += (_, _) =>
            {
                var pressed = ThemeManager.GetActivePressedCursor();
                if (pressed != null)
                {
                    Mouse.OverrideCursor = pressed;
                }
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

        #region Перетаскивание окна

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ApplySliderStyle(ThemeManager.CurrentTheme);
        }

        private void ApplySliderStyle(AppTheme theme)
        {
            string key = theme switch
            {
                AppTheme.Retro => "RetroSliderStyle",
                AppTheme.Changed => "ChangedSliderStyle",
                _ => "ModernSliderStyle"
            };
            if (Application.Current?.TryFindResource(key) is Style appStyle)
            {
                SliderRam.Style = appStyle;
            }
            else if (TryFindResource(key) is Style winStyle)
            {
                SliderRam.Style = winStyle;
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                var source = e.OriginalSource as DependencyObject;
                while (source != null && source != this)
                {
                    if (source is Button || source is TextBox || source is ScrollBar || source is Slider || source is CheckBox)
                        return;
                    source = VisualTreeHelper.GetParent(source);
                }

                try { DragMove(); } catch { }
            }
        }

        private void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                try { DragMove(); } catch { }
            }
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        #endregion

        #region Управление темами в настройках

        private void BtnThemeModern_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyTheme(AppTheme.Modern);
            _settings.Theme = "modern";
            UpdateThemeButtonStates(AppTheme.Modern);
            ApplySliderStyle(AppTheme.Modern);
        }

        private void BtnThemeRetro_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyTheme(AppTheme.Retro);
            _settings.Theme = "retro";
            UpdateThemeButtonStates(AppTheme.Retro);
            ApplySliderStyle(AppTheme.Retro);
        }

        private void BtnThemeNewYear_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyTheme(AppTheme.NewYear);
            _settings.Theme = "newyear";
            UpdateThemeButtonStates(AppTheme.NewYear);
            ApplySliderStyle(AppTheme.NewYear);
        }

        private void BtnThemeChanged_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.ApplyTheme(AppTheme.Changed);
            _settings.Theme = "changed";
            UpdateThemeButtonStates(AppTheme.Changed);
            ApplySliderStyle(AppTheme.Changed);
        }

        private void SelectCursorStyle(string style)
        {
            ThemeManager.ApplyCursorStyle(style);
            _settings.CursorStyle = ThemeManager.CurrentCursorStyle;
            UpdateCursorButtonStates(ThemeManager.CurrentCursorStyle);
        }

        private void BtnCursorAuto_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("auto");
        private void BtnCursorPortal_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("portal");
        private void BtnCursorEmerald_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("emerald");
        private void BtnCursorCrimson_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("crimson");
        private void BtnCursorAmethyst_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("amethyst");
        private void BtnCursorThunder_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("thunder");
        private void BtnCursorCyber_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("cyber");
        private void BtnCursorGold_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("gold");
        private void BtnCursorMatrix_Click(object sender, RoutedEventArgs e) => SelectCursorStyle("matrix");

        private void BtnChangedColor_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string hex)
            {
                ThemeManager.SetChangedAccentColor(hex);
                _settings.ChangedAccentColor = ThemeManager.CurrentChangedAccentHex;
                UpdateChangedColorStates(ThemeManager.CurrentChangedAccentHex);
            }
        }

        private void UpdateChangedColorStates(string activeHex)
        {
            Button[] swatches = { BtnColorWhite, BtnColorSky, BtnColorPink, BtnColorViolet, BtnColorCrimson, BtnColorEmerald, BtnColorGold };
            foreach (var btn in swatches)
            {
                bool isSelected = string.Equals(btn.Tag as string, activeHex, StringComparison.OrdinalIgnoreCase);
                btn.BorderBrush = isSelected
                    ? new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF))
                    : new SolidColorBrush(Color.FromArgb(0x55, 0x94, 0xA3, 0xB8));
                btn.Opacity = isSelected ? 1.0 : 0.72;
            }
        }

        private void UpdateCursorButtonStates(string activeStyle)
        {
            string active = ThemeManager.NormalizeCursorStyle(activeStyle);
            SetThemeBtnActive(BtnCursorAuto, active == "auto");
            SetThemeBtnActive(BtnCursorPortal, active == "portal");
            SetThemeBtnActive(BtnCursorEmerald, active == "emerald");
            SetThemeBtnActive(BtnCursorCrimson, active == "crimson");
            SetThemeBtnActive(BtnCursorAmethyst, active == "amethyst");
            SetThemeBtnActive(BtnCursorThunder, active == "thunder");
            SetThemeBtnActive(BtnCursorCyber, active == "cyber");
            SetThemeBtnActive(BtnCursorGold, active == "gold");
            SetThemeBtnActive(BtnCursorMatrix, active == "matrix");
        }

        private void UpdateThemeButtonStates(AppTheme active)
        {
            SetThemeBtnActive(BtnThemeModern, active == AppTheme.Modern);
            SetThemeBtnActive(BtnThemeRetro, active == AppTheme.Retro);
            SetThemeBtnActive(BtnThemeNewYear, active == AppTheme.NewYear);
            SetThemeBtnActive(BtnThemeChanged, active == AppTheme.Changed);

            string sliderKey = active switch
            {
                AppTheme.Retro => "RetroSliderStyle",
                AppTheme.Changed => "ChangedSliderStyle",
                _ => "ModernSliderStyle"
            };
            SliderRam.Style = (Style)FindResource(sliderKey);
        }

        private static void SetThemeBtnActive(Button btn, bool isActive)
        {
            if (isActive)
            {
                btn.SetResourceReference(Button.BackgroundProperty, "BrushAccent");
                btn.SetResourceReference(Button.ForegroundProperty, "BrushAccentText");
            }
            else
            {
                btn.SetResourceReference(Button.BackgroundProperty, "BrushBtnNormalBg");
                btn.SetResourceReference(Button.ForegroundProperty, "BrushTextPrimary");
            }
        }

        #endregion

        private void ApplyLocalization()
        {
            TxtTitle.Text = _loc["settings_title"];
            LblTheme.Text = _loc["theme_label"];
            BtnThemeModern.Content = _loc["theme_opt_modern"];
            BtnThemeRetro.Content = _loc["theme_opt_retro"];
            BtnThemeNewYear.Content = _loc["theme_opt_newyear"];
            BtnThemeChanged.Content = _loc["theme_opt_changed"];
            ChkSnowCursor.Content = _loc["snow_cursor_label"];

            LblCursorStyle.Text = _loc["cursor_label"];
            BtnCursorAuto.Content = _loc["cursor_opt_auto"];
            BtnCursorPortal.Content = _loc["cursor_opt_portal"];
            BtnCursorEmerald.Content = _loc["cursor_opt_emerald"];
            BtnCursorCrimson.Content = _loc["cursor_opt_crimson"];
            BtnCursorAmethyst.Content = _loc["cursor_opt_amethyst"];
            BtnCursorThunder.Content = _loc["cursor_opt_thunder"];
            BtnCursorCyber.Content = _loc["cursor_opt_cyber"];
            BtnCursorGold.Content = _loc["cursor_opt_gold"];
            BtnCursorMatrix.Content = _loc["cursor_opt_matrix"];
            LblChangedColor.Text = _loc["changed_color_label"];
            LblBehavior.Text = _loc["behavior_label"];
            ChkUiSounds.Content = _loc["opt_ui_sounds"];
            ChkAutoJoinServer.Content = _loc["opt_auto_join"];
            ChkHideOnLaunch.Content = _loc["opt_hide_on_launch"];
            ChkEcoMode.Content = _loc["opt_eco_mode"];
            ChkAutoUpdate.Content = _loc["opt_auto_update"];
            BtnCheckUpdates.Content = _loc["btn_check_updates"];
            BtnResetSettings.Content = _loc["btn_reset_settings"];

            LblGameDir.Text = _loc["game_dir_label"];
            BtnBrowsePath.Content = _loc["game_dir_browse"];
            BtnDefaultPath.Content = _loc["game_dir_default"];
            LblGameDirHint.Text = _loc["game_dir_hint"];

            LblRamAlloc.Text = _loc["ram_alloc"];
            LblMaxSafeRam.Text = _loc.Get("max_safe_ram", _safeMaxRamMb);

            LblCustomJava.Text = _loc["custom_java_label"];
            BtnBrowseJava.Content = _loc["custom_java_browse"];
            LblCustomJavaHint.Text = _loc["custom_java_hint"];

            LblJvmArgs.Text = _loc["jvm_args_label"];
            BtnDefaultJvmArgs.Content = _loc["jvm_args_default"];
            LblJvmArgsHint.Text = _loc["jvm_args_hint"];

            LblFilesCommunity.Text = _loc["files_community_label"];

            BtnOpenGameDir.Content = "📁 " + _loc["open_game_dir"];
            BtnOpenMods.Content = "📦 " + _loc["open_mods"];
            BtnRepairBuild.Content = "🛠 " + _loc["repair_build"];
            BtnJoinDiscord.Content = "💬 " + _loc["join_discord"];
            BtnSaveClose.Content = _loc["save_close"];
        }

        private void LoadCurrentValues()
        {
            // Путь к папке Minecraft
            string currentPath = !string.IsNullOrWhiteSpace(_settings.CustomMinecraftPath)
                ? _settings.CustomMinecraftPath
                : SettingsManager.GetDefaultMinecraftPath();

            TxtMinecraftPath.Text = currentPath;

            // Выделение ОЗУ
            SliderRam.Maximum = _safeMaxRamMb;
            int savedRam = _settings.RamMb > 0 ? _settings.RamMb : 4096;
            if (savedRam > _safeMaxRamMb) savedRam = _safeMaxRamMb;
            SliderRam.Value = savedRam;
            UpdateRamDisplay(savedRam);

            // Путь к Java
            TxtCustomJava.Text = _settings.CustomJavaPath ?? "";

            // Аргументы запуска JVM
            TxtJvmArgs.Text = !string.IsNullOrWhiteSpace(_settings.JvmArguments)
                ? _settings.JvmArguments
                : Config.DefaultJvmArguments;

            // Реакция снега на курсор и поведение лаунчера
            ChkSnowCursor.IsChecked = _settings.SnowCursorInteraction;
            ChkUiSounds.IsChecked = _settings.UiSoundsEnabled;
            ChkAutoJoinServer.IsChecked = _settings.AutoJoinServer;
            ChkHideOnLaunch.IsChecked = _settings.HideLauncherOnLaunch;
            ChkEcoMode.IsChecked = _settings.EcoMode;
            ChkAutoUpdate.IsChecked = _settings.AutoInstallUpdates;
        }

        private async void BtnCheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            BtnCheckUpdates.IsEnabled = false;
            TxtUpdateCheckStatus.Text = _loc["update_check_progress"];
            try
            {
                var result = await UpdateChecker.CheckForUpdatesAsync();
                if (result.HasUpdate && !string.IsNullOrEmpty(result.ReleaseUrl))
                {
                    TxtUpdateCheckStatus.Text = _loc.Get("update_check_found", result.LatestVersion ?? "");
                    var dlg = new UpdateDialog(result, autoStart: ChkAutoUpdate.IsChecked == true) { Owner = this };
                    dlg.ShowDialog();
                }
                else
                {
                    TxtUpdateCheckStatus.Text = _loc.Get("update_check_latest", Config.CurrentVersion);
                }
            }
            catch
            {
                TxtUpdateCheckStatus.Text = _loc["update_check_error"];
            }
            finally
            {
                BtnCheckUpdates.IsEnabled = true;
            }
        }

        private void CalculateSystemRam()
        {
            try
            {
                var memStatus = new MEMORYSTATUSEX();
                memStatus.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref memStatus))
                {
                    long totalMb = (long)(memStatus.ullTotalPhys / (1024 * 1024));
                    long safe = totalMb - 2048;
                    safe = (safe / 1024) * 1024;
                    _safeMaxRamMb = (int)Math.Max(2048, safe);
                    return;
                }
            }
            catch { }

            _safeMaxRamMb = 8192;
        }

        private void SliderRam_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int mb = (int)Math.Round(e.NewValue / 512.0) * 512;
            UpdateRamDisplay(mb);
        }

        private void UpdateRamDisplay(int mb)
        {
            if (TxtRamValue == null) return;
            double gb = mb / 1024.0;
            TxtRamValue.Text = $"{mb} МБ ({gb:0.0} ГБ)";
        }

        private void BtnBrowsePath_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog
                {
                    Title = "Выберите папку для установки сборки Minecraft",
                    InitialDirectory = Directory.Exists(TxtMinecraftPath.Text) ? TxtMinecraftPath.Text : SettingsManager.GetDefaultMinecraftPath()
                };

                if (dlg.ShowDialog(this) == true)
                {
                    TxtMinecraftPath.Text = dlg.FolderName;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Ошибка открытия диалога выбора папки: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDefaultPath_Click(object sender, RoutedEventArgs e)
        {
            TxtMinecraftPath.Text = SettingsManager.GetDefaultMinecraftPath();
        }

        private void BtnBrowseJava_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Выберите javaw.exe или java.exe",
                Filter = "Java Executable (javaw.exe;java.exe)|javaw.exe;java.exe|Все файлы (*.*)|*.*",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            };

            if (dlg.ShowDialog(this) == true)
            {
                TxtCustomJava.Text = dlg.FileName;
            }
        }

        private void BtnOpenGameDir_Click(object sender, RoutedEventArgs e)
        {
            string dir = TxtMinecraftPath.Text.Trim();
            if (string.IsNullOrEmpty(dir)) dir = SettingsManager.GetDefaultMinecraftPath();

            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }

        private void BtnOpenMods_Click(object sender, RoutedEventArgs e)
        {
            string dir = TxtMinecraftPath.Text.Trim();
            if (string.IsNullOrEmpty(dir)) dir = SettingsManager.GetDefaultMinecraftPath();

            string mods = Path.Combine(dir, "mods");
            if (!Directory.Exists(mods)) Directory.CreateDirectory(mods);
            Process.Start(new ProcessStartInfo("explorer.exe", mods) { UseShellExecute = true });
        }

        private void BtnRepairBuild_Click(object sender, RoutedEventArgs e)
        {
            string dir = TxtMinecraftPath.Text.Trim();
            if (string.IsNullOrEmpty(dir)) dir = SettingsManager.GetDefaultMinecraftPath();

            try
            {
                PackwizManager.ClearModsDirectory(dir);
                _settings.ForceUpdate = true;
                SettingsManager.SaveSettings(_settings);

                MessageBox.Show(this, _loc["msg_repair_info"], _loc["settings_title"], MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Ошибка очистки: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnJoinDiscord_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(Config.DiscordInviteUrl) { UseShellExecute = true });
        }

        private void BtnDefaultJvmArgs_Click(object sender, RoutedEventArgs e)
        {
            TxtJvmArgs.Text = Config.DefaultJvmArguments;
        }

        private void TxtJvmArgs_LostFocus(object sender, RoutedEventArgs e)
        {
            ValidateJvmArgs();
        }

        private bool ValidateJvmArgs()
        {
            string text = TxtJvmArgs.Text ?? string.Empty;
            if (System.Text.RegularExpressions.Regex.IsMatch(text, @"-Xm[xs]\S*", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                MessageBox.Show(this, _loc["jvm_args_memory_warning"], _loc["settings_title"], MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtJvmArgs.Text = MinecraftLauncherService.SanitizeJvmArguments(text);
                return false;
            }
            return true;
        }

        private void BtnSaveClose_Click(object sender, RoutedEventArgs e)
        {
            string newPath = TxtMinecraftPath.Text.Trim();
            string defaultPath = SettingsManager.GetDefaultMinecraftPath();

            if (string.Equals(newPath, defaultPath, StringComparison.OrdinalIgnoreCase))
            {
                _settings.CustomMinecraftPath = "";
            }
            else
            {
                _settings.CustomMinecraftPath = newPath;
            }

            _settings.RamMb = (int)SliderRam.Value;
            _settings.CustomJavaPath = TxtCustomJava.Text.Trim();

            // Защита от дурака: санитизация JVM аргументов
            ValidateJvmArgs();
            _settings.JvmArguments = MinecraftLauncherService.SanitizeJvmArguments(TxtJvmArgs.Text);

            _settings.Theme = ThemeManager.ToStringName(ThemeManager.CurrentTheme);
            _settings.CursorStyle = ThemeManager.CurrentCursorStyle;
            _settings.ChangedAccentColor = ThemeManager.CurrentChangedAccentHex;
            _settings.SnowCursorInteraction = ChkSnowCursor.IsChecked == true;
            _settings.UiSoundsEnabled = ChkUiSounds.IsChecked == true;
            _settings.AutoJoinServer = ChkAutoJoinServer.IsChecked == true;
            _settings.HideLauncherOnLaunch = ChkHideOnLaunch.IsChecked == true;
            _settings.EcoMode = ChkEcoMode.IsChecked == true;
            _settings.AutoInstallUpdates = ChkAutoUpdate.IsChecked == true;
            SoundEffectService.IsEnabled = _settings.UiSoundsEnabled;

            SettingsManager.SaveSettings(_settings);
            SettingsUpdated?.Invoke();

            Close();
        }

        private void BtnResetSettings_Click(object sender, RoutedEventArgs e)
        {
            var res = MessageBox.Show(this,
                "Сбросить все настройки оформления, ОЗУ, JVM и поведения по умолчанию?",
                _loc["settings_title"],
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res != MessageBoxResult.Yes) return;

            var def = new LauncherSettings { LastNickname = _settings.LastNickname };
            _settings.RamMb = def.RamMb;
            _settings.CustomMinecraftPath = def.CustomMinecraftPath;
            _settings.CustomJavaPath = def.CustomJavaPath;
            _settings.JvmArguments = def.JvmArguments;
            _settings.Theme = def.Theme;
            _settings.CursorStyle = def.CursorStyle;
            _settings.ChangedAccentColor = def.ChangedAccentColor;
            _settings.SnowCursorInteraction = def.SnowCursorInteraction;
            _settings.UiSoundsEnabled = def.UiSoundsEnabled;
            _settings.AutoJoinServer = def.AutoJoinServer;
            _settings.HideLauncherOnLaunch = def.HideLauncherOnLaunch;
            _settings.EcoMode = def.EcoMode;
            _settings.AutoInstallUpdates = def.AutoInstallUpdates;

            ThemeManager.SetChangedAccentColor(_settings.ChangedAccentColor);
            ThemeManager.ApplyTheme(ThemeManager.Parse(_settings.Theme));
            ThemeManager.ApplyCursorStyle(_settings.CursorStyle);
            SoundEffectService.IsEnabled = _settings.UiSoundsEnabled;

            LoadCurrentValues();
            UpdateThemeButtonStates(ThemeManager.CurrentTheme);
            UpdateCursorButtonStates(ThemeManager.CurrentCursorStyle);
            UpdateChangedColorStates(ThemeManager.CurrentChangedAccentHex);
            ApplySliderStyle(ThemeManager.CurrentTheme);
            SettingsManager.SaveSettings(_settings);
            SettingsUpdated?.Invoke();
        }

        #region Win32 API
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
        #endregion
    }
}
