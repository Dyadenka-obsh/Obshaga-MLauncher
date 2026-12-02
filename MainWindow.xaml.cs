using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using LauncherC.Core;
using LauncherC.UI;

namespace LauncherC
{
    /// <summary>
    /// Главное окно лаунчера Aperture Science LauncherC для проекта OBSHAGA.
    /// Переписано с Python / Tkinter (launcher/gui/app.py) на C# / WPF.
    /// Поддерживает тему Modern 2.0 и Retro 1973 (в стиле v1.2), перетаскивание окна,
    /// синхронизацию модов packwiz и запуск Minecraft 1.21.1 NeoForge.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly LauncherSettings _settings;
        private readonly LocalizationManager _loc = LocalizationManager.Instance;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };

        private string? _packChangelog;
        private string? _launcherChangelog;
        private string _currentTab = "pack";
        private bool _isGameRunning = false;
        private PlayerProfile? _microsoftProfile;

        private sealed class Snowflake
        {
            public Ellipse Shape { get; init; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double SpeedY { get; set; }
            public double Phase { get; set; }
            public double DriftAmp { get; set; }
        }

        private DispatcherTimer? _snowTimer;
        private readonly List<Snowflake> _snowflakes = new();
        private readonly Random _rng = new();

        public MainWindow()
        {
            InitializeComponent();

            // 1. Загрузка сохранённых настроек пользователя
            _settings = SettingsManager.LoadSettings();

            // 2. Инициализация языка
            _loc.SetLanguage(_settings.Language);
            _loc.LanguageChanged += OnLanguageChanged;

            // 3. Подписка на смену темы
            ThemeManager.ThemeChanged += OnThemeChanged;

            // 4. Применение сохранённой темы (при "auto" с 1.12 по 10.01 включается новогодняя)
            var currentTheme = ThemeManager.Parse(_settings.Theme);
            ThemeManager.ApplyTheme(currentTheme);

            ApplyLocalization();
            UpdateThemeDisplay(currentTheme);
            InitUserProfile();

            // 5. Инициализация Discord RPC и тихое восстановление Microsoft-сессии
            Task.Run(() => DiscordRpcManager.Instance.Initialize());
            if (AuthService.ResolveAuthMode(_settings) == AuthMode.Microsoft)
            {
                _ = RestoreMicrosoftSessionAsync();
            }

            // 6. Фоновая проверка обновлений с GitHub
            Task.Run(CheckForUpdatesAsync);

            // 7. Загрузка новостей и чейнджлогов
            Task.Run(LoadChangelogsAsync);

            Log(_loc["log_sys_init"]);
            Log(_loc.Get("log_sys_version", Config.CurrentVersion, Config.CurrentVersion, ".NET 10 WPF"));
            Log(_loc.Get("log_sys_theme", GetThemeLocalizedName(currentTheme)));
            Log(_loc.Get("log_sys_game_dir", SettingsManager.GetActiveMinecraftPath(_settings)));
        }

        #region Перетаскивание и управление окном

        /// <summary>
        /// Позволяет свободно перетаскивать окно по экрану при нажатии на любую неинтерактивную область окна.
        /// </summary>
        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                var source = e.OriginalSource as DependencyObject;
                while (source != null && source != this)
                {
                    if (source is Button || source is TextBox || source is ProgressBar || 
                        source is ScrollBar || source is CheckBox || source is Slider)
                    {
                        return; // Не перетаскивать при клике по интерактивным элементам
                    }
                    source = VisualTreeHelper.GetParent(source);
                }

                try
                {
                    DragMove();
                }
                catch { }
            }
        }

        private void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                try
                {
                    DragMove();
                }
                catch { }
            }
        }

        private void MinimizeBtn_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentNickname();
            DiscordRpcManager.Instance.Dispose();
            Application.Current.Shutdown();
        }

        #endregion

        #region Управление темами (Modern / Retro 1973 / New Year)

        private string GetThemeLocalizedName(AppTheme theme)
        {
            return theme switch
            {
                AppTheme.Retro => _loc["theme_opt_retro"],
                AppTheme.NewYear => _loc["theme_opt_newyear"],
                AppTheme.Changed => _loc["theme_opt_changed"],
                _ => _loc["theme_opt_modern"]
            };
        }

        private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            var nextTheme = ThemeManager.ToggleTheme();
            _settings.Theme = ThemeManager.ToStringName(nextTheme);
            SettingsManager.SaveSettings(_settings);

            UpdateThemeDisplay(nextTheme);
            Log(_loc.Get("log_theme_switched", GetThemeLocalizedName(nextTheme)));
        }

        private void OnThemeChanged(AppTheme newTheme)
        {
            Dispatcher.Invoke(() => UpdateThemeDisplay(newTheme));
        }

        private void UpdateThemeDisplay(AppTheme theme)
        {
            if (theme == AppTheme.Retro)
            {
                BtnThemeToggle.Content = _loc["theme_btn_retro"];
                TxtThemeBadge.Text = "TERMINAL 1973 (v1.2)";
            }
            else if (theme == AppTheme.NewYear)
            {
                BtnThemeToggle.Content = _loc["theme_btn_newyear"];
                TxtThemeBadge.Text = "❄ NEW YEAR EDITION";
            }
            else if (theme == AppTheme.Changed)
            {
                BtnThemeToggle.Content = _loc["theme_btn_changed"];
                TxtThemeBadge.Text = "CHANGED // DARK LATEX";
            }
            else
            {
                BtnThemeToggle.Content = _loc["theme_btn_modern"];
                TxtThemeBadge.Text = "MODERN 2.1 BLUE";
            }

            UpdateSnowfall(theme == AppTheme.NewYear);
            UpdateNewsDisplay();
        }

        private void UpdateSnowfall(bool enable)
        {
            if (!enable)
            {
                _snowTimer?.Stop();
                SnowfallCanvas.Visibility = Visibility.Collapsed;
                SnowfallCanvas.Children.Clear();
                _snowflakes.Clear();
                return;
            }

            SnowfallCanvas.Visibility = Visibility.Visible;
            if (_snowflakes.Count == 0)
            {
                double w = Width > 0 ? Width : 1080;
                double h = Height > 0 ? Height : 720;

                for (int i = 0; i < 45; i++)
                {
                    double size = _rng.NextDouble() * 3.5 + 2.0;
                    var ellipse = new Ellipse
                    {
                        Width = size,
                        Height = size,
                        Fill = Brushes.White,
                        Opacity = _rng.NextDouble() * 0.45 + 0.25
                    };

                    var flake = new Snowflake
                    {
                        Shape = ellipse,
                        X = _rng.NextDouble() * w,
                        Y = _rng.NextDouble() * h,
                        SpeedY = _rng.NextDouble() * 1.3 + 0.6,
                        Phase = _rng.NextDouble() * Math.PI * 2,
                        DriftAmp = _rng.NextDouble() * 0.6 + 0.2
                    };

                    Canvas.SetLeft(ellipse, flake.X);
                    Canvas.SetTop(ellipse, flake.Y);
                    SnowfallCanvas.Children.Add(ellipse);
                    _snowflakes.Add(flake);
                }
            }

            if (_snowTimer == null)
            {
                _snowTimer = new DispatcherTimer(DispatcherPriority.Render)
                {
                    Interval = TimeSpan.FromMilliseconds(33)
                };
                _snowTimer.Tick += SnowTimer_Tick;
            }

            _snowTimer.Start();
        }

        private void SnowTimer_Tick(object? sender, EventArgs e)
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            foreach (var f in _snowflakes)
            {
                f.Y += f.SpeedY;
                f.Phase += 0.04;
                f.X += Math.Sin(f.Phase) * f.DriftAmp;

                if (f.Y > h + 5)
                {
                    f.Y = -6;
                    f.X = _rng.NextDouble() * w;
                }
                if (f.X < -10) f.X = w + 5;
                if (f.X > w + 10) f.X = -5;

                Canvas.SetLeft(f.Shape, f.X);
                Canvas.SetTop(f.Shape, f.Y);
            }
        }

        #endregion

        #region Локализация

        private void OnLanguageChanged()
        {
            Dispatcher.Invoke(ApplyLocalization);
        }

        private void ApplyLocalization()
        {
            LblProjectBadge.Text = _loc["header_project"];
            LblNickname.Text = _loc["nickname"];
            BtnLang.Content = "🌐 " + _loc.CurrentLanguage.ToUpperInvariant();
            BtnSettings.Content = "⚙ " + _loc["settings_title"];

            BtnTabPack.Content = "📦 " + _loc["tab_pack"];
            BtnTabLauncher.Content = "🚀 " + _loc["tab_launcher"];

            ChkAutoScroll.Content = _loc["log_autoscroll"];
            BtnClearLog.Content = _loc["log_clear"];

            UpdateAuthModeDisplay();
            UpdateThemeDisplay(ThemeManager.CurrentTheme);

            if (!_isGameRunning && BtnPlay.IsEnabled)
            {
                BtnPlay.Content = _loc["play"];
            }

            UpdateNewsDisplay();
        }

        private void BtnLang_Click(object sender, RoutedEventArgs e)
        {
            string next = _loc.ToggleNextLanguage();
            _settings.Language = next;
            SettingsManager.SaveSettings(_settings);
            Log(_loc.Get("log_lang_switched", next.ToUpperInvariant()));
        }

        #endregion

        #region Профиль игрока и ely.by / пиратский режим

        private void InitUserProfile()
        {
            TxtNickname.Text = !string.IsNullOrWhiteSpace(_settings.LastNickname) ? _settings.LastNickname : "Dyadenka";
            TxtRamHint.Text = $"{_settings.RamMb} MB";
            UpdateAuthModeDisplay();
            UpdateAvatarPreview();
        }

        private void SaveCurrentNickname()
        {
            string nick = TxtNickname.Text.Trim();
            if (!string.IsNullOrEmpty(nick))
            {
                _settings.LastNickname = nick;
                SettingsManager.SaveSettings(_settings);
            }
        }

        private void TxtNickname_LostFocus(object sender, RoutedEventArgs e)
        {
            SaveCurrentNickname();
            UpdateAvatarPreview();
        }

        private void TxtNickname_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                SaveCurrentNickname();
                UpdateAvatarPreview();
                Keyboard.ClearFocus();
            }
        }

        private void BtnAuthToggle_Click(object sender, RoutedEventArgs e)
        {
            var current = AuthService.ResolveAuthMode(_settings);
            var next = current switch
            {
                AuthMode.ElyBy => AuthMode.Pirate,
                AuthMode.Pirate => AuthMode.Microsoft,
                _ => AuthMode.ElyBy
            };

            _settings.AuthMode = next switch
            {
                AuthMode.Microsoft => "microsoft",
                AuthMode.Pirate => "pirate",
                _ => "elyby"
            };
            _settings.IsPirate = (next == AuthMode.Pirate);
            SettingsManager.SaveSettings(_settings);

            if (next == AuthMode.Microsoft && _microsoftProfile == null)
            {
                _ = RestoreMicrosoftSessionAsync();
            }

            UpdateAuthModeDisplay();
            UpdateAvatarPreview();
        }

        private async Task RestoreMicrosoftSessionAsync()
        {
            var profile = await AuthService.TrySilentMicrosoftLoginAsync();
            if (profile != null)
            {
                _microsoftProfile = profile;
                Dispatcher.Invoke(() =>
                {
                    if (AuthService.ResolveAuthMode(_settings) == AuthMode.Microsoft)
                    {
                        TxtNickname.Text = profile.Nickname;
                        UpdateAuthModeDisplay();
                        UpdateAvatarPreview();
                        Log(_loc.Get("log_ms_restored", profile.Nickname));
                    }
                });
            }
        }

        private async void BtnMsLogin_Click(object sender, RoutedEventArgs e)
        {
            if (_microsoftProfile != null)
            {
                await AuthService.LogoutMicrosoftAsync();
                _microsoftProfile = null;
                TxtNickname.IsReadOnly = false;
                TxtNickname.Text = !string.IsNullOrWhiteSpace(_settings.LastNickname) ? _settings.LastNickname : "Dyadenka";
                UpdateAuthModeDisplay();
                UpdateAvatarPreview();
                Log(_loc["log_ms_logout"]);
                return;
            }

            BtnMsLogin.IsEnabled = false;
            try
            {
                Log(_loc["log_ms_login_start"]);
                _microsoftProfile = await AuthService.LoginWithMicrosoftAsync();
                TxtNickname.Text = _microsoftProfile.Nickname;
                UpdateAuthModeDisplay();
                UpdateAvatarPreview();
                Log(_loc.Get("log_ms_authorized", _microsoftProfile.Nickname, _microsoftProfile.Uuid));
            }
            catch (Exception ex)
            {
                Log($"[MS AUTH ERROR] {ex.Message}");
                MessageBox.Show(this, _loc.Get("err_ms_auth", ex.Message), _loc["title_warning"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnMsLogin.IsEnabled = true;
            }
        }

        private void UpdateAuthModeDisplay()
        {
            var mode = AuthService.ResolveAuthMode(_settings);
            IconAuthEly.Visibility = mode == AuthMode.ElyBy ? Visibility.Visible : Visibility.Collapsed;
            IconAuthPirate.Visibility = mode == AuthMode.Pirate ? Visibility.Visible : Visibility.Collapsed;
            IconAuthMicrosoft.Visibility = mode == AuthMode.Microsoft ? Visibility.Visible : Visibility.Collapsed;

            if (mode == AuthMode.Pirate)
            {
                TxtAuthMode.Text = _loc["auth_pirate"];
                TxtAuthMode.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
                BtnMsLogin.Visibility = Visibility.Collapsed;
                TxtNickname.IsReadOnly = false;
            }
            else if (mode == AuthMode.Microsoft)
            {
                TxtAuthMode.Text = _loc["auth_microsoft"];
                TxtAuthMode.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextAccent");
                BtnMsLogin.Visibility = Visibility.Visible;
                BtnMsLogin.Content = _microsoftProfile != null ? _loc["ms_btn_logout"] : _loc["ms_btn_login"];
                TxtNickname.IsReadOnly = _microsoftProfile != null;
                if (_microsoftProfile != null)
                {
                    TxtNickname.Text = _microsoftProfile.Nickname;
                }
            }
            else
            {
                TxtAuthMode.Text = _loc["auth_ely"];
                TxtAuthMode.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextAccent");
                BtnMsLogin.Visibility = Visibility.Collapsed;
                TxtNickname.IsReadOnly = false;
            }
        }

        private void UpdateAvatarPreview()
        {
            string nick = TxtNickname.Text.Trim();
            if (string.IsNullOrWhiteSpace(nick)) nick = "Dyadenka";

            try
            {
                string avatarUrl = AuthService.GetAvatarUrl(nick, AuthService.ResolveAuthMode(_settings));
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(avatarUrl, UriKind.Absolute);
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DownloadCompleted += (_, _) =>
                {
                    Dispatcher.Invoke(() => ImgAvatar.Source = bitmap);
                };
                bitmap.DownloadFailed += (_, _) =>
                {
                    Dispatcher.Invoke(() => ImgAvatar.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/icon.ico")));
                };
                bitmap.EndInit();
            }
            catch
            {
                ImgAvatar.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/icon.ico"));
            }
        }

        #endregion

        #region Новости и чейнджлоги

        private async Task LoadChangelogsAsync()
        {
            try
            {
                _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
                _packChangelog = await _http.GetStringAsync(Config.PackChangelogUrl);
            }
            catch { }

            try
            {
                _launcherChangelog = await _http.GetStringAsync(Config.LauncherChangelogUrl);
            }
            catch { }

            Dispatcher.Invoke(UpdateNewsDisplay);
        }

        private void UpdateNewsDisplay()
        {
            string fallback = _loc["news_error"];
            if (_currentTab == "pack")
            {
                TxtNews.Text = !string.IsNullOrWhiteSpace(_packChangelog) ? _packChangelog : fallback;
                BtnTabPack.SetResourceReference(Button.BackgroundProperty, "BrushAccent");
                BtnTabPack.SetResourceReference(Button.ForegroundProperty, "BrushAccentText");
                BtnTabLauncher.SetResourceReference(Button.BackgroundProperty, "BrushBtnNormalBg");
                BtnTabLauncher.SetResourceReference(Button.ForegroundProperty, "BrushTextPrimary");
            }
            else
            {
                TxtNews.Text = !string.IsNullOrWhiteSpace(_launcherChangelog) ? _launcherChangelog : fallback;
                BtnTabPack.SetResourceReference(Button.BackgroundProperty, "BrushBtnNormalBg");
                BtnTabPack.SetResourceReference(Button.ForegroundProperty, "BrushTextPrimary");
                BtnTabLauncher.SetResourceReference(Button.BackgroundProperty, "BrushAccent");
                BtnTabLauncher.SetResourceReference(Button.ForegroundProperty, "BrushAccentText");
            }
        }

        private void BtnTabPack_Click(object sender, RoutedEventArgs e)
        {
            _currentTab = "pack";
            UpdateNewsDisplay();
        }

        private void BtnTabLauncher_Click(object sender, RoutedEventArgs e)
        {
            _currentTab = "launcher";
            UpdateNewsDisplay();
        }

        private void BtnRefreshNews_Click(object sender, RoutedEventArgs e)
        {
            TxtNews.Text = _loc["news_loading"];
            Task.Run(LoadChangelogsAsync);
        }

        #endregion

        #region Быстрые действия и Настройки

        private void BtnDiscord_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(Config.DiscordInviteUrl) { UseShellExecute = true });
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            var settingsWin = new SettingsWindow(_settings)
            {
                Owner = this
            };
            settingsWin.SettingsUpdated += () =>
            {
                TxtRamHint.Text = $"{_settings.RamMb} MB";
                Log(_loc.Get("log_settings_updated", SettingsManager.GetActiveMinecraftPath(_settings)));
            };
            settingsWin.ShowDialog();
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            TxtConsoleLog.Clear();
        }

        #endregion

        #region Логирование

        public void Log(string message)
        {
            Dispatcher.Invoke(() =>
            {
                string timestamp = DateTime.Now.ToString("HH:mm:ss");
                TxtConsoleLog.AppendText($"[{timestamp}] {message}\n");

                if (ChkAutoScroll.IsChecked == true)
                {
                    TxtConsoleLog.ScrollToEnd();
                }
            });
        }

        private void SetStatus(string text, Color dotColor)
        {
            Dispatcher.Invoke(() =>
            {
                LblStatusText.Text = $"[{text.ToUpperInvariant()}]";
                LblStatusText.Foreground = new SolidColorBrush(dotColor);
                StatusDot.Fill = new SolidColorBrush(dotColor);
            });
        }

        #endregion

        #region Проверка обновлений (2.1.0 Auto-Update)

        private async Task CheckForUpdatesAsync()
        {
            var result = await UpdateChecker.CheckForUpdatesAsync();
            if (result.HasUpdate && !string.IsNullOrEmpty(result.ReleaseUrl))
            {
                Dispatcher.Invoke(() =>
                {
                    var dialog = new UpdateDialog(result) { Owner = this };
                    dialog.ShowDialog();
                });
            }
        }

        #endregion

        #region Пайплайн запуска игры (Game Pipeline)

        private async void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            if (_isGameRunning)
            {
                MessageBox.Show(this, _loc["msg_game_running"], _loc["title_warning"], MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var authMode = AuthService.ResolveAuthMode(_settings);
            if (authMode == AuthMode.Microsoft)
            {
                if (_microsoftProfile == null)
                {
                    try
                    {
                        Log(_loc["log_ms_login_start"]);
                        _microsoftProfile = await AuthService.LoginWithMicrosoftAsync();
                        TxtNickname.Text = _microsoftProfile.Nickname;
                        UpdateAuthModeDisplay();
                        UpdateAvatarPreview();
                        Log(_loc.Get("log_ms_authorized", _microsoftProfile.Nickname, _microsoftProfile.Uuid));
                    }
                    catch (Exception ex)
                    {
                        Log($"[MS AUTH ERROR] {ex.Message}");
                        MessageBox.Show(this, _loc.Get("err_ms_auth", ex.Message), _loc["title_warning"], MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }
            }
            else
            {
                SaveCurrentNickname();
            }

            string rawNick = TxtNickname.Text.Trim();

            if (authMode != AuthMode.Microsoft)
            {
                try
                {
                    AuthService.ValidateNickname(rawNick);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, _loc["title_input_error"], MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            BtnPlay.IsEnabled = false;
            BtnPlay.Content = _loc["loading"];
            LaunchProgressBar.Visibility = Visibility.Visible;
            LaunchProgressBar.IsIndeterminate = true;

            SetStatus(_loc["status_syncing"], Color.FromRgb(255, 154, 0));

            await Task.Run(() => ExecuteLaunchPipeline(rawNick));
        }

        private async Task ExecuteLaunchPipeline(string nickname)
        {
            try
            {
                Log(_loc["log_sys_launch_init"]);

                // 1. Определение активной директории Minecraft
                string mcDir = SettingsManager.GetActiveMinecraftPath(_settings);
                Log(_loc.Get("log_game_dir", mcDir));

                // 2. Аутентификация игрока
                PlayerProfile profile;
                var authMode = AuthService.ResolveAuthMode(_settings);
                if (authMode == AuthMode.Microsoft && _microsoftProfile != null)
                {
                    profile = _microsoftProfile;
                    Log(_loc.Get("log_ms_authorized", profile.Nickname, profile.Uuid));
                }
                else if (authMode == AuthMode.Pirate)
                {
                    Log(_loc.Get("log_auth_pirate", nickname));
                    profile = AuthService.GetOfflineProfile(nickname);
                    Log(_loc.Get("log_auth_uuid", profile.Uuid));
                }
                else
                {
                    Log(_loc.Get("log_ely_request", nickname));
                    try
                    {
                        profile = await AuthService.GetElyProfileAsync(nickname);
                        Log(_loc.Get("log_ely_authorized", profile.Uuid));
                    }
                    catch (Exception ex)
                    {
                        Log($"[ELY ERROR] {ex.Message}");

                        bool switchToPirate = false;
                        Dispatcher.Invoke(() =>
                        {
                            var res = MessageBox.Show(this,
                                _loc.Get("msg_ely_fallback_prompt", nickname, ex.Message),
                                _loc["title_ely_unavailable"],
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question);
                            switchToPirate = (res == MessageBoxResult.Yes);
                        });

                        if (switchToPirate)
                        {
                            _settings.IsPirate = true;
                            _settings.AuthMode = "pirate";
                            SettingsManager.SaveSettings(_settings);
                            Dispatcher.Invoke(UpdateAuthModeDisplay);

                            profile = AuthService.GetOfflineProfile(nickname);
                            Log(_loc.Get("log_auth_fallback_offline", profile.Uuid));
                        }
                        else
                        {
                            throw new OperationCanceledException(_loc["msg_launch_cancelled"]);
                        }
                    }
                }

                // 3. Проверка и подготовка Java 21
                SetStatus(_loc["status_downloading_java"], Color.FromRgb(255, 154, 0));
                Log(_loc["log_jvm_checking"]);

                var javaProgress = new Progress<double>(p =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        LaunchProgressBar.IsIndeterminate = false;
                        LaunchProgressBar.Value = p;
                    });
                });

                string javaPath = await JavaManager.EnsureJava21Async(
                    mcDir,
                    _settings.CustomJavaPath,
                    Log,
                    javaProgress
                );

                Dispatcher.Invoke(() => LaunchProgressBar.IsIndeterminate = true);

                // 4. Синхронизация модпака через packwiz
                SetStatus(_loc["status_syncing"], Color.FromRgb(255, 154, 0));
                Log(_loc["log_packwiz_syncing"]);

                if (_settings.ForceUpdate)
                {
                    Log(_loc["log_packwiz_force_clean"]);
                    PackwizManager.ClearModsDirectory(mcDir);
                    _settings.ForceUpdate = false;
                    SettingsManager.SaveSettings(_settings);
                }

                await PackwizManager.SyncModpackAsync(mcDir, javaPath, Log);

                // 5. Установка Minecraft 1.21.1 и NeoForge
                SetStatus(_loc["status_installing_game"], Color.FromRgb(255, 154, 0));
                string versionId = await MinecraftLauncherService.EnsureGameAndNeoForgeInstalledAsync(
                    mcDir,
                    javaPath,
                    Log
                );

                // 6. Запуск игрового клиента
                Log(_loc.Get("log_game_transfer", versionId));
                DiscordRpcManager.Instance.UpdateStatus("В игре на OBSHAGA", $"Ник: {nickname}");

                int ram = _settings.RamMb > 0 ? _settings.RamMb : 4096;
                Log(_loc.Get("log_game_ram", ram));

                _isGameRunning = true;
                SetStatus(_loc["status_playing"], Color.FromRgb(0, 162, 255));

                Dispatcher.Invoke(() =>
                {
                    BtnPlay.Content = _loc["btn_in_game"];
                    BtnPlay.IsEnabled = false;
                    LaunchProgressBar.Visibility = Visibility.Collapsed;
                });

                await MinecraftLauncherService.LaunchGameAsync(
                    versionId,
                    mcDir,
                    javaPath,
                    profile,
                    ram,
                    _settings.JvmArguments,
                    Log,
                    onGameExited: () =>
                    {
                        _isGameRunning = false;
                        Dispatcher.Invoke(() =>
                        {
                            BtnPlay.IsEnabled = true;
                            BtnPlay.Content = _loc["play"];
                            SetStatus(_loc["status_ready"], Color.FromRgb(34, 197, 94));
                        });
                        DiscordRpcManager.Instance.UpdateStatus(_loc["status_in_launcher"], "Aperture Science Development Center");
                    }
                );

                Log(_loc["log_sys_launch_success"]);
            }
            catch (OperationCanceledException)
            {
                Log(_loc["log_sys_launch_cancelled"]);
            }
            catch (Exception ex)
            {
                Log(_loc.Get("log_error_launch", ex.Message));
                Dispatcher.Invoke(() =>
                {
                    MessageBox.Show(this, $"{_loc["error_launch_prefix"]}\n{ex.Message}", _loc["error_launch_title"], MessageBoxButton.OK, MessageBoxImage.Error);
                });
            }
            finally
            {
                if (!_isGameRunning)
                {
                    Dispatcher.Invoke(() =>
                    {
                        BtnPlay.IsEnabled = true;
                        BtnPlay.Content = _loc["play"];
                        LaunchProgressBar.Visibility = Visibility.Collapsed;
                        SetStatus(_loc["status_ready"], Color.FromRgb(34, 197, 94));
                    });
                }
            }
        }

        #endregion
    }
}
