using System;
using System.Collections.Concurrent;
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
        private CancellationTokenSource? _avatarCts;

        private sealed class Snowflake
        {
            public FrameworkElement Shape { get; init; } = null!;
            public RotateTransform? Rotation { get; init; }
            public TranslateTransform Transform { get; init; } = null!;
            public double Size { get; init; }
            public double Depth { get; init; } // 0.35 (дальний план) .. 1.0 (ближний план)
            public double X { get; set; }
            public double Y { get; set; }
            public double SpeedY { get; set; }
            public double Phase { get; set; }
            public double PhaseSpeed { get; set; }
            public double DriftAmp { get; set; }
            public double Angle { get; set; }
            public double SpinSpeed { get; set; }
            public double BaseOpacity { get; set; }
            public double TwinklePhase { get; set; }
            public double TwinkleSpeed { get; set; }
        }

        private sealed class SnowDrift
        {
            public FrameworkElement Target { get; init; } = null!;
            public System.Windows.Shapes.Path Visual { get; init; } = null!;
            public double[] Heights { get; init; } = null!;
            public double MaxHeight { get; init; }
            public double CatchChance { get; init; }
            public bool AllowPlow { get; init; }
            public Rect LastRect { get; set; }
            public bool IsDirty { get; set; }
        }

        private sealed class SnowPlow
        {
            public SnowDrift Drift { get; init; } = null!;
            public Canvas Visual { get; init; } = null!;
            public Ellipse Beacon { get; init; } = null!;
            public double X { get; set; }
            public double Speed { get; set; }
            public int Dir { get; set; }
            public double BeaconPhase { get; set; }
        }

        private sealed class FallingSnowChunk
        {
            public Ellipse Shape { get; init; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double Vx { get; set; }
            public double Vy { get; set; }
            public double Opacity { get; set; }
        }

        private sealed class ChimneySmokePuff
        {
            public Ellipse Shape { get; init; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double Size { get; set; }
            public double SpeedY { get; set; }
            public double Phase { get; set; }
            public double Opacity { get; set; }
        }

        private sealed class LabSegment
        {
            public Canvas Visual { get; init; } = null!;
            public TranslateTransform Transform { get; init; } = null!;
            public double X { get; set; }
        }

        private sealed class LabDustPuff
        {
            public Ellipse Shape { get; init; } = null!;
            public double X { get; set; }
            public double Y { get; set; }
            public double Vx { get; set; }
            public double Vy { get; set; }
            public double Size { get; set; }
            public double Opacity { get; set; }
        }

        private static readonly SolidColorBrush BrushIceChunk = CreateFrozenBrush(0xD8, 0xF3, 0xFF);
        private static readonly SolidColorBrush BrushSmokePuff = CreateFrozenBrush(0xD8, 0xE6, 0xF5);
        private static readonly SolidColorBrush BrushOnlineDot = CreateFrozenBrush(0x22, 0xC5, 0x5E);
        private static readonly SolidColorBrush BrushOnlineText = CreateFrozenBrush(0x4A, 0xDE, 0x80);
        private static readonly SolidColorBrush BrushOfflineDot = CreateFrozenBrush(0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush BrushOfflineText = CreateFrozenBrush(0xF8, 0x71, 0x71);
        private static readonly SolidColorBrush BrushNeutralDot = CreateFrozenBrush(0x94, 0xA3, 0xB8);

        private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private sealed class CursorClickFx
        {
            public Canvas Root { get; init; } = null!;
            public ScaleTransform? Scale { get; init; }
            public RotateTransform? Spin { get; init; }
            public List<(UIElement Elem, double X, double Y, double Vx, double Vy, double Gravity)> Particles { get; init; } = new();
            public double Elapsed { get; set; }
            public double Duration { get; init; } = 0.55;
            public bool IsPortal { get; init; }
            public double SpinSpeed { get; init; } = 45.0;
        }

        private DispatcherTimer? _cursorFxTimer;
        private readonly List<CursorClickFx> _cursorClickEffects = new();
        private bool _nextPortalIsOrange = false;

        private DispatcherTimer? _snowTimer;
        private DispatcherTimer? _changedLabTimer;
        private DispatcherTimer? _ambientFxTimer;
        private DispatcherTimer? _serverStatusTimer;
        private DispatcherTimer? _telemetryTimer;
        private DispatcherTimer? _logFlushTimer;
        private DispatcherTimer? _easterEggScheduleTimer;
        private DispatcherTimer? _easterEggAnimTimer;
        private Action<double>? _activeEasterEggTick;
        private double _easterEggElapsed = 0;
        private double _easterEggDuration = 0;
        private double _changedSuperJumpBoost = 0;
        private double _changedClickJumpVel = 0;
        private double _retroScanY = -50;
        private bool _driftRectsDirty = true;
        private DateTime _gameSessionStartUtc;
        private string _logLevelFilter = "ALL";
        private readonly ConcurrentQueue<string> _pendingLogs = new();
        private readonly List<string> _logHistory = new();
        private readonly List<(Ellipse Shape, TranslateTransform Transform, double X, double Y, double Vx, double Vy, double Phase)> _modernParticles = new();
        private TranslateTransform? _retroScanTransform;
        private readonly List<Ellipse> _garlandBulbs = new();
        private Ellipse[]? _cachedTreeLights;
        private readonly List<Snowflake> _snowflakes = new();
        private readonly List<SnowDrift> _snowDrifts = new();
        private readonly List<SnowPlow> _snowPlows = new();
        private readonly List<FallingSnowChunk> _fallingChunks = new();
        private readonly List<ChimneySmokePuff> _smokePuffs = new();
        private readonly List<LabSegment> _labSegments = new();
        private readonly List<LabDustPuff> _labDustPuffs = new();
        private double _changedRunPhase = 0;
        private int _labDustCooldown = 0;
        private int _plowSpawnCooldownTicks = 60;
        private int _smokeSpawnCooldownTicks = 8;
        private double _winterDecorPhase = 0;
        private int _newYearClockTicks = 0;
        private double _windCurrent = 0.15;
        private double _windTarget = 0.25;
        private int _windGustTicks = 90;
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

            // 4. Применение сохранённой темы (при "auto" с 1.12 по 10.01 включается новогодняя), цвета Changed, звуков и курсора
            SoundEffectService.IsEnabled = _settings.UiSoundsEnabled;
            ThemeManager.SetChangedAccentColor(_settings.ChangedAccentColor);
            var currentTheme = ThemeManager.Parse(_settings.Theme);
            ThemeManager.ApplyTheme(currentTheme);
            ThemeManager.ApplyCursorStyle(_settings.CursorStyle);

            // Прожимание курсора + уникальная живая анимация клика для КАЖДОГО курсора
            PreviewMouseLeftButtonDown += (_, _) =>
            {
                var pressed = ThemeManager.GetActivePressedCursor();
                if (pressed != null)
                {
                    Mouse.OverrideCursor = pressed;
                }
                if (!_settings.EcoMode)
                {
                    var pos = Mouse.GetPosition(EasterEggCanvas);
                    SpawnCursorClickAnimation(pos, forceOrangePortal: false);
                }
            };
            PreviewMouseRightButtonDown += (_, _) =>
            {
                if (!_settings.EcoMode && ThemeManager.CurrentCursorStyle == "portal")
                {
                    var pos = Mouse.GetPosition(EasterEggCanvas);
                    SpawnCursorClickAnimation(pos, forceOrangePortal: true);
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

            // Живые случайные пасхалки (1–10 минут), пакетный буфер логов, авто-пауза анимаций и горячие клавиши
            InitBatchedLogFlusher();
            InitEasterEggs();
            InitTelemetryMonitor();
            UpdateLogFilterButtons();
            PreviewKeyDown += MainWindow_PreviewKeyDown;
            SizeChanged += (_, _) => _driftRectsDirty = true;
            StateChanged += (_, _) => SyncBackgroundAnimationsState();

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

            // 7. Загрузка новостей и чейнджлогов + живой статус сервера
            Task.Run(LoadChangelogsAsync);
            InitServerStatusMonitor();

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
                    if (ThemeManager.CurrentTheme == AppTheme.Changed && !_settings.EcoMode && _changedSuperJumpBoost < 5)
                    {
                        _changedClickJumpVel = 11.5;
                    }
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
                    if (ThemeManager.CurrentTheme == AppTheme.Changed && !_settings.EcoMode && _changedSuperJumpBoost < 5)
                    {
                        _changedClickJumpVel = 11.5;
                    }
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
            SoundEffectService.PlayThemeClick();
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

            SyncBackgroundAnimationsState();
            UpdateNewsDisplay();
        }

        private bool ShouldPauseAnimations =>
            _settings.EcoMode || _isGameRunning || WindowState == WindowState.Minimized;

        private void SyncBackgroundAnimationsState()
        {
            var theme = ThemeManager.CurrentTheme;
            bool pause = ShouldPauseAnimations;
            _driftRectsDirty = true;

            UpdateSnowfall(theme == AppTheme.NewYear && !pause);
            UpdateChangedLab(theme == AppTheme.Changed && !pause);
            UpdateAmbientThemeFx(theme, pause);
        }

        private void UpdateAmbientThemeFx(AppTheme theme, bool pause)
        {
            TxtEcoBadge.Visibility = _settings.EcoMode ? Visibility.Visible : Visibility.Collapsed;

            bool needAmbient = !pause && (theme == AppTheme.Modern || theme == AppTheme.Retro);
            if (!needAmbient)
            {
                _ambientFxTimer?.Stop();
                ModernParticlesCanvas.Children.Clear();
                _modernParticles.Clear();
                Canvas.SetTop(RetroScanBar, -60);
                return;
            }

            if (theme == AppTheme.Modern && _modernParticles.Count == 0)
            {
                double w = ActualWidth > 0 ? ActualWidth : 1080;
                double h = ActualHeight > 0 ? ActualHeight : 720;
                var pBrush = new SolidColorBrush(Color.FromArgb(140, 56, 189, 248));
                pBrush.Freeze();

                for (int i = 0; i < 24; i++)
                {
                    double sz = 2.5 + _rng.NextDouble() * 4.5;
                    var dot = new Ellipse { Width = sz, Height = sz, Fill = pBrush, Opacity = 0.25 + _rng.NextDouble() * 0.45, IsHitTestVisible = false };
                    double x = _rng.NextDouble() * w;
                    double y = _rng.NextDouble() * h;
                    var transform = new TranslateTransform(x, y);
                    dot.RenderTransform = transform;
                    ModernParticlesCanvas.Children.Add(dot);
                    _modernParticles.Add((dot, transform, x, y, (_rng.NextDouble() - 0.5) * 0.4, -(0.25 + _rng.NextDouble() * 0.45), _rng.NextDouble() * Math.PI * 2));
                }
            }
            else if (theme != AppTheme.Modern)
            {
                ModernParticlesCanvas.Children.Clear();
                _modernParticles.Clear();
            }

            if (_ambientFxTimer == null)
            {
                _ambientFxTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(45) };
                _ambientFxTimer.Tick += AmbientFxTimer_Tick;
            }
            _ambientFxTimer.Start();
        }

        private void AmbientFxTimer_Tick(object? sender, EventArgs e)
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            if (ThemeManager.CurrentTheme == AppTheme.Modern)
            {
                for (int i = 0; i < _modernParticles.Count; i++)
                {
                    var p = _modernParticles[i];
                    p.Phase += 0.04;
                    p.X += p.Vx + Math.Sin(p.Phase) * 0.25;
                    p.Y += p.Vy;
                    if (p.Y < -10) { p.Y = h + 10; p.X = _rng.NextDouble() * w; }
                    if (p.X < -10) p.X = w + 8;
                    if (p.X > w + 10) p.X = -8;
                    _modernParticles[i] = p;
                    p.Transform.X = p.X;
                    p.Transform.Y = p.Y;
                    p.Shape.Opacity = 0.20 + 0.40 * (0.5 + 0.5 * Math.Sin(p.Phase));
                }
            }
            else if (ThemeManager.CurrentTheme == AppTheme.Retro)
            {
                _retroScanY += 2.2;
                if (_retroScanY > h + 60) _retroScanY = -60;
                if (_retroScanTransform == null)
                {
                    _retroScanTransform = new TranslateTransform(0, _retroScanY);
                    RetroScanBar.RenderTransform = _retroScanTransform;
                    Canvas.SetTop(RetroScanBar, 0);
                }
                _retroScanTransform.Y = _retroScanY;
            }
        }

        private void InitTelemetryMonitor()
        {
            RefreshTelemetry();
            _telemetryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _telemetryTimer.Tick += (_, _) => RefreshTelemetry();
            _telemetryTimer.Start();
        }

        private void RefreshTelemetry()
        {
            string mcDir = SettingsManager.GetActiveMinecraftPath(_settings);
            var snap = SystemTelemetryService.Capture(mcDir);
            TxtTelemetryRam.Text = $"RAM: {snap.RamLoadPercent}% ({snap.RamUsedGb:0.0}/{snap.RamTotalGb:0.0} GB)";
            TxtTelemetryDisk.Text = _loc.Get("telemetry_disk", snap.DiskRoot, snap.DiskFreeGb);
            TxtEcoBadge.Visibility = _settings.EcoMode ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F5)
            {
                BtnRefreshNews_Click(this, new RoutedEventArgs());
                _ = RefreshServerStatusAsync();
                e.Handled = true;
            }
            else if (e.Key == Key.F12)
            {
                BtnScreenshots_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.T && Keyboard.Modifiers == ModifierKeys.Control)
            {
                BtnToolbox_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.P && Keyboard.Modifiers == ModifierKeys.Control)
            {
                BtnQuickProfiles_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
            {
                BtnSettings_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
            {
                BtnClearLog_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private void UpdateSnowfall(bool enable)
        {
            if (!enable)
            {
                _snowTimer?.Stop();
                SnowfallCanvas.Visibility = Visibility.Collapsed;
                WinterBackdropGrid.Visibility = Visibility.Collapsed;
                SnowfallCanvas.Children.Clear();
                ChimneySmokeCanvas.Children.Clear();
                NewYearGarlandCanvas.Children.Clear();
                _garlandBulbs.Clear();
                _snowflakes.Clear();
                _snowDrifts.Clear();
                _snowPlows.Clear();
                _fallingChunks.Clear();
                _smokePuffs.Clear();
                _plowSpawnCooldownTicks = 60;
                _smokeSpawnCooldownTicks = 8;
                _windCurrent = 0.15;
                _windTarget = 0.25;
                _windGustTicks = 90;
                return;
            }

            SnowfallCanvas.Visibility = Visibility.Visible;
            WinterBackdropGrid.Visibility = Visibility.Visible;
            UpdateNewYearDateBanner();
            if (_garlandBulbs.Count == 0)
            {
                InitNewYearGarland();
            }

            if (_snowDrifts.Count == 0)
            {
                InitSnowDrifts();
            }

            if (_snowflakes.Count == 0)
            {
                double w = ActualWidth > 0 ? ActualWidth : (Width > 0 ? Width : 1080);
                double h = ActualHeight > 0 ? ActualHeight : (Height > 0 ? Height : 720);

                var farBrush = new SolidColorBrush(Color.FromRgb(0xC8, 0xE9, 0xFF));
                farBrush.Freeze();
                var midBrush = new SolidColorBrush(Color.FromRgb(0xEB, 0xF8, 0xFF));
                midBrush.Freeze();
                var crystalStroke = new SolidColorBrush(Color.FromRgb(0xF5, 0xFB, 0xFF));
                crystalStroke.Freeze();

                // 85 снежинок в 3 слоях глубины (дальний, средний, ближний с резными кристаллами)
                const int totalFlakes = 85;
                for (int i = 0; i < totalFlakes; i++)
                {
                    int layer = i < 38 ? 0 : (i < 70 ? 1 : 2);
                    double depth;
                    double size;
                    double speedY;
                    double baseOpacity;
                    double driftAmp;
                    FrameworkElement visual;
                    RotateTransform? rotation = null;

                    if (layer == 0)
                    {
                        // Дальний план: мелкие, мягкие, медленные
                        depth = 0.35 + _rng.NextDouble() * 0.20;
                        size = 1.8 + _rng.NextDouble() * 1.4;
                        speedY = 0.45 + _rng.NextDouble() * 0.40;
                        baseOpacity = 0.22 + _rng.NextDouble() * 0.22;
                        driftAmp = 0.15 + _rng.NextDouble() * 0.22;
                        visual = new Ellipse
                        {
                            Width = size,
                            Height = size,
                            Fill = farBrush,
                            Opacity = baseOpacity,
                            IsHitTestVisible = false
                        };
                    }
                    else if (layer == 1)
                    {
                        // Средний план: классические пушистые снежинки
                        depth = 0.60 + _rng.NextDouble() * 0.22;
                        size = 3.0 + _rng.NextDouble() * 2.0;
                        speedY = 0.85 + _rng.NextDouble() * 0.65;
                        baseOpacity = 0.48 + _rng.NextDouble() * 0.30;
                        driftAmp = 0.30 + _rng.NextDouble() * 0.42;
                        visual = new Ellipse
                        {
                            Width = size,
                            Height = size,
                            Fill = _rng.NextDouble() > 0.4 ? Brushes.White : midBrush,
                            Opacity = baseOpacity,
                            IsHitTestVisible = false
                        };
                    }
                    else
                    {
                        // Ближний план: резные 6-лучевые кристаллы с плавным вращением
                        depth = 0.88 + _rng.NextDouble() * 0.22;
                        size = 7.0 + _rng.NextDouble() * 4.0;
                        speedY = 1.25 + _rng.NextDouble() * 0.85;
                        baseOpacity = 0.62 + _rng.NextDouble() * 0.30;
                        driftAmp = 0.45 + _rng.NextDouble() * 0.55;
                        rotation = new RotateTransform(_rng.NextDouble() * 360.0);
                        visual = new System.Windows.Shapes.Path
                        {
                            Width = size,
                            Height = size,
                            Data = CreateSnowflakeCrystalGeometry(size),
                            Stroke = crystalStroke,
                            StrokeThickness = size > 9.0 ? 1.15 : 0.95,
                            StrokeStartLineCap = PenLineCap.Round,
                            StrokeEndLineCap = PenLineCap.Round,
                            Opacity = baseOpacity,
                            RenderTransformOrigin = new Point(0.5, 0.5),
                            RenderTransform = rotation,
                            IsHitTestVisible = false
                        };
                    }

                    double initX = _rng.NextDouble() * w;
                    double initY = _rng.NextDouble() * h;
                    var translate = new TranslateTransform(initX, initY);
                    if (rotation != null)
                    {
                        var group = new TransformGroup();
                        group.Children.Add(rotation);
                        group.Children.Add(translate);
                        visual.RenderTransform = group;
                    }
                    else
                    {
                        visual.RenderTransform = translate;
                    }

                    var flake = new Snowflake
                    {
                        Shape = visual,
                        Rotation = rotation,
                        Transform = translate,
                        Size = size,
                        Depth = depth,
                        X = initX,
                        Y = initY,
                        SpeedY = speedY,
                        Phase = _rng.NextDouble() * Math.PI * 2,
                        PhaseSpeed = 0.025 + _rng.NextDouble() * 0.035,
                        DriftAmp = driftAmp,
                        Angle = rotation?.Angle ?? 0,
                        SpinSpeed = (_rng.NextDouble() - 0.5) * 2.2,
                        BaseOpacity = baseOpacity,
                        TwinklePhase = _rng.NextDouble() * Math.PI * 2,
                        TwinkleSpeed = 0.03 + _rng.NextDouble() * 0.05
                    };

                    SnowfallCanvas.Children.Add(visual);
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

        private static StreamGeometry CreateSnowflakeCrystalGeometry(double size)
        {
            double c = size * 0.5;
            double r = size * 0.46;
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                for (int arm = 0; arm < 6; arm++)
                {
                    double rad = arm * Math.PI / 3.0;
                    double cos = Math.Cos(rad);
                    double sin = Math.Sin(rad);

                    // Основной луч
                    ctx.BeginFigure(new Point(c, c), false, false);
                    ctx.LineTo(new Point(c + cos * r, c + sin * r), true, false);

                    // Боковые веточки-кристаллики на 60% длины луча
                    double bx = c + cos * (r * 0.58);
                    double by = c + sin * (r * 0.58);
                    double branchLen = r * 0.34;
                    double a1 = rad + 0.65;
                    double a2 = rad - 0.65;

                    ctx.BeginFigure(new Point(bx, by), false, false);
                    ctx.LineTo(new Point(bx + Math.Cos(a1) * branchLen, by + Math.Sin(a1) * branchLen), true, false);

                    ctx.BeginFigure(new Point(bx, by), false, false);
                    ctx.LineTo(new Point(bx + Math.Cos(a2) * branchLen, by + Math.Sin(a2) * branchLen), true, false);
                }
            }
            geom.Freeze();
            return geom;
        }

        private void InitSnowDrifts()
        {
            var driftBrush = new LinearGradientBrush(
                Color.FromArgb(245, 250, 253, 255),
                Color.FromArgb(230, 196, 232, 255),
                new Point(0, 0), new Point(0, 1));
            driftBrush.Freeze();

            var driftStroke = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255));
            driftStroke.Freeze();

            void AddDrift(FrameworkElement target, int bins, double maxHeight, double catchChance, bool allowPlow)
            {
                var path = new System.Windows.Shapes.Path
                {
                    Fill = driftBrush,
                    Stroke = driftStroke,
                    StrokeThickness = 0.8,
                    IsHitTestVisible = false
                };
                SnowfallCanvas.Children.Add(path);
                _snowDrifts.Add(new SnowDrift
                {
                    Target = target,
                    Visual = path,
                    Heights = new double[bins],
                    MaxHeight = maxHeight,
                    CatchChance = catchChance,
                    AllowPlow = allowPlow
                });
            }

            const double stickChance = 0.25; // 25% шанс прилипания снежинки к сугробу при касании интерфейса
            AddDrift(CardConsole, 32, 15.0, stickChance, true);
            AddDrift(BorderNewYearDate, 22, 11.0, stickChance, true);
            AddDrift(CardProfile, 22, 13.0, stickChance, true);
            AddDrift(CardNews, 22, 13.0, stickChance, true);
            AddDrift(CardLaunch, 22, 13.0, stickChance, true);
            AddDrift(BtnPlay, 18, 8.5, stickChance, false);
            AddDrift(BtnThemeToggle, 8, 6.5, stickChance, false);
            AddDrift(BtnDiscord, 8, 6.5, stickChance, false);
            AddDrift(BtnLang, 6, 6.0, stickChance, false);
            AddDrift(BtnSettings, 8, 6.5, stickChance, false);
        }

        private Canvas CreateSnowPlowVisual(int dir, out Ellipse beacon)
        {
            var truck = new Canvas
            {
                Width = 38,
                Height = 20,
                IsHitTestVisible = false,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(dir, 1)
            };

            // Свет фары вперёд
            var headlight = new Polygon
            {
                Points = new PointCollection { new Point(31, 11), new Point(45, 7), new Point(45, 16) },
                Fill = new SolidColorBrush(Color.FromArgb(60, 254, 240, 138)),
                IsHitTestVisible = false
            };
            truck.Children.Add(headlight);

            // Кузов / бункер с реагентом
            var bed = new Rectangle
            {
                Width = 17,
                Height = 8,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = new SolidColorBrush(Color.FromRgb(0xEA, 0x58, 0x0C)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x7C, 0x2D, 0x12)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(bed, 3);
            Canvas.SetTop(bed, 7);
            truck.Children.Add(bed);

            // Светоотражающая полоса на кузове
            var stripe = new Rectangle
            {
                Width = 13,
                Height = 2,
                Fill = new SolidColorBrush(Color.FromRgb(0xFE, 0xF0, 0x8A))
            };
            Canvas.SetLeft(stripe, 5);
            Canvas.SetTop(stripe, 10);
            truck.Children.Add(stripe);

            // Кабина
            var cab = new Rectangle
            {
                Width = 11,
                Height = 11,
                RadiusX = 2,
                RadiusY = 2,
                Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x7C, 0x2D, 0x12)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(cab, 20);
            Canvas.SetTop(cab, 4);
            truck.Children.Add(cab);

            // Лобовое стекло
            var window = new Rectangle
            {
                Width = 5.5,
                Height = 4.5,
                RadiusX = 1,
                RadiusY = 1,
                Fill = new SolidColorBrush(Color.FromRgb(0xBA, 0xE6, 0xFD))
            };
            Canvas.SetLeft(window, 24.5);
            Canvas.SetTop(window, 5.8);
            truck.Children.Add(window);

            // Мигалка на крыше
            beacon = new Ellipse
            {
                Width = 4.5,
                Height = 3.5,
                Fill = new SolidColorBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                Stroke = new SolidColorBrush(Color.FromRgb(0xF9, 0x73, 0x16)),
                StrokeThickness = 0.7
            };
            Canvas.SetLeft(beacon, 23);
            Canvas.SetTop(beacon, 1);
            truck.Children.Add(beacon);

            // Снегоуборочный отвал (ковш) спереди
            var blade = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 31,11 L 34,9 Q 38,13 36,18 L 31,17 Z"),
                Fill = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                StrokeThickness = 1
            };
            truck.Children.Add(blade);

            // Колёса
            void AddWheel(double left)
            {
                var tire = new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Fill = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
                    StrokeThickness = 1
                };
                Canvas.SetLeft(tire, left);
                Canvas.SetTop(tire, 13.5);
                truck.Children.Add(tire);
            }

            AddWheel(6);
            AddWheel(22);

            return truck;
        }

        private void SpawnPlowSnowSpray(double x, double y, int dir)
        {
            if (_fallingChunks.Count >= 140) return;

            double size = _rng.NextDouble() * 3.2 + 2.0;
            var ellipse = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = _rng.NextDouble() > 0.3 ? Brushes.White : BrushIceChunk,
                Opacity = _rng.NextDouble() * 0.3 + 0.7,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(ellipse, x);
            Canvas.SetTop(ellipse, y);
            SnowfallCanvas.Children.Add(ellipse);

            _fallingChunks.Add(new FallingSnowChunk
            {
                Shape = ellipse,
                X = x,
                Y = y,
                Vx = dir * (_rng.NextDouble() * 2.2 + 1.2),
                Vy = -(_rng.NextDouble() * 2.2 + 1.2),
                Opacity = ellipse.Opacity
            });
        }

        private void UpdateSnowPlows()
        {
            // Диспетчер выпуска новых снегоуборочных машин (игнорируют курсор)
            _plowSpawnCooldownTicks--;
            if (_plowSpawnCooldownTicks <= 0 && _snowPlows.Count < 2)
            {
                SnowDrift? bestDrift = null;
                double bestScore = 0;

                foreach (var drift in _snowDrifts)
                {
                    if (!drift.AllowPlow || drift.LastRect.IsEmpty || drift.LastRect.Width < 120) continue;

                    bool alreadyAssigned = false;
                    foreach (var p in _snowPlows)
                    {
                        if (p.Drift == drift) { alreadyAssigned = true; break; }
                    }
                    if (alreadyAssigned) continue;

                    double sum = 0, max = 0;
                    for (int i = 0; i < drift.Heights.Length; i++)
                    {
                        sum += drift.Heights[i];
                        if (drift.Heights[i] > max) max = drift.Heights[i];
                    }
                    double avg = sum / drift.Heights.Length;

                    if ((max >= 5.0 || avg >= 2.8) && sum > bestScore)
                    {
                        bestScore = sum;
                        bestDrift = drift;
                    }
                }

                if (bestDrift != null)
                {
                    int dir = _rng.Next(2) == 0 ? 1 : -1;
                    var visual = CreateSnowPlowVisual(dir, out var beacon);
                    double startX = dir > 0 ? bestDrift.LastRect.Left - 34 : bestDrift.LastRect.Right - 4;

                    Canvas.SetLeft(visual, startX);
                    Canvas.SetTop(visual, bestDrift.LastRect.Top - 18.5);
                    SnowfallCanvas.Children.Add(visual);

                    _snowPlows.Add(new SnowPlow
                    {
                        Drift = bestDrift,
                        Visual = visual,
                        Beacon = beacon,
                        X = startX,
                        Speed = _rng.NextDouble() * 0.6 + 1.7,
                        Dir = dir,
                        BeaconPhase = _rng.NextDouble() * Math.PI * 2
                    });

                    _plowSpawnCooldownTicks = _rng.Next(75, 130);
                }
                else
                {
                    _plowSpawnCooldownTicks = 30;
                }
            }

            // Движение машин и уборка сугробов отвалом (без реакции на курсор)
            for (int i = _snowPlows.Count - 1; i >= 0; i--)
            {
                var plow = _snowPlows[i];
                var rect = plow.Drift.LastRect;
                if (rect.IsEmpty)
                {
                    SnowfallCanvas.Children.Remove(plow.Visual);
                    _snowPlows.RemoveAt(i);
                    continue;
                }

                plow.X += plow.Dir * plow.Speed;
                plow.BeaconPhase += 0.28;
                plow.Beacon.Opacity = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(plow.BeaconPhase));

                Canvas.SetLeft(plow.Visual, plow.X);
                Canvas.SetTop(plow.Visual, rect.Top - 18.5);

                // Плавное появление и исчезновение на краях карточки
                double leftEdge = rect.Left - 28;
                double edgeDist = plow.Dir > 0
                    ? Math.Min(plow.X - leftEdge, (rect.Right + 2) - plow.X)
                    : Math.Min((rect.Right + 2) - plow.X, plow.X - (rect.Left - 38));
                plow.Visual.Opacity = Math.Clamp(edgeDist / 22.0, 0.0, 1.0);

                // Уборка снега передним отвалом
                double bladeX = plow.Dir > 0 ? plow.X + 35 : plow.X + 3;
                double inset = Math.Min(6.0, rect.Width * 0.08);
                double left = rect.Left + inset;
                double span = Math.Max(1.0, (rect.Right - inset) - left);
                int n = plow.Drift.Heights.Length;

                for (int b = 0; b < n; b++)
                {
                    if (plow.Drift.Heights[b] <= 0.2) continue;

                    double binX = left + ((b + 0.5) / n) * span;
                    if (Math.Abs(binX - bladeX) <= 10.5)
                    {
                        double oldH = plow.Drift.Heights[b];
                        plow.Drift.Heights[b] = 0;
                        plow.Drift.IsDirty = true;

                        if (oldH > 0.7 && _rng.NextDouble() < 0.85)
                        {
                            SpawnPlowSnowSpray(bladeX, rect.Top - oldH * 0.5, plow.Dir);
                        }
                    }
                }

                bool finished = (plow.Dir > 0 && plow.X > rect.Right + 4) ||
                                (plow.Dir < 0 && plow.X < rect.Left - 42);
                if (finished)
                {
                    SnowfallCanvas.Children.Remove(plow.Visual);
                    _snowPlows.RemoveAt(i);
                }
            }
        }

        private bool TryGetTargetRect(FrameworkElement target, out Rect rect)
        {
            rect = Rect.Empty;
            if (!target.IsVisible || target.ActualWidth < 8 || target.ActualHeight < 8)
                return false;

            try
            {
                if (PresentationSource.FromVisual(target) == null || PresentationSource.FromVisual(SnowfallCanvas) == null)
                    return false;

                var transform = target.TransformToVisual(SnowfallCanvas);
                var topLeft = transform.Transform(new Point(0, 0));
                rect = new Rect(topLeft, new Size(target.ActualWidth, target.ActualHeight));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void SpawnFallingSnowChunk(double x, double y, double speedBiasX = 0)
        {
            if (_fallingChunks.Count >= 140) return;

            double size = _rng.NextDouble() * 3.8 + 2.4;
            var ellipse = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = _rng.NextDouble() > 0.35 ? Brushes.White : BrushIceChunk,
                Opacity = _rng.NextDouble() * 0.35 + 0.65,
                IsHitTestVisible = false
            };

            Canvas.SetLeft(ellipse, x);
            Canvas.SetTop(ellipse, y);
            SnowfallCanvas.Children.Add(ellipse);

            _fallingChunks.Add(new FallingSnowChunk
            {
                Shape = ellipse,
                X = x,
                Y = y,
                Vx = (_rng.NextDouble() - 0.5) * 2.4 + speedBiasX,
                Vy = _rng.NextDouble() * 1.4 + 0.6,
                Opacity = ellipse.Opacity
            });
        }

        private void RebuildSnowDriftGeometry(SnowDrift drift)
        {
            var rect = drift.LastRect;
            if (rect.IsEmpty || rect.Width < 12)
            {
                drift.Visual.Data = Geometry.Empty;
                return;
            }

            double maxH = 0;
            for (int i = 0; i < drift.Heights.Length; i++)
            {
                if (drift.Heights[i] > maxH) maxH = drift.Heights[i];
            }

            if (maxH < 0.35)
            {
                drift.Visual.Data = Geometry.Empty;
                return;
            }

            double inset = Math.Min(6.0, rect.Width * 0.08);
            double left = rect.Left + inset;
            double right = rect.Right - inset;
            double span = right - left;
            double baseY = rect.Top + 1.5;
            int n = drift.Heights.Length;

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(new Point(left, baseY), true, true);

                var prev = new Point(left, baseY - drift.Heights[0] * 0.45);
                ctx.LineTo(prev, true, false);

                for (int i = 0; i < n; i++)
                {
                    double t = (i + 0.5) / n;
                    double x = left + t * span;
                    double edgeTaper = (i == 0 || i == n - 1) ? 0.65 : 1.0;
                    double y = baseY - drift.Heights[i] * edgeTaper;
                    var curr = new Point(x, y);
                    var mid = new Point((prev.X + curr.X) * 0.5, (prev.Y + curr.Y) * 0.5);
                    ctx.QuadraticBezierTo(prev, mid, true, false);
                    prev = curr;
                }

                var endTop = new Point(right, baseY - drift.Heights[n - 1] * 0.45);
                ctx.QuadraticBezierTo(prev, endTop, true, false);
                ctx.LineTo(new Point(right, baseY), true, false);
            }

            geom.Freeze();
            drift.Visual.Data = geom;
        }

        private void SnowTimer_Tick(object? sender, EventArgs e)
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            bool cursorEnabled = _settings.SnowCursorInteraction && IsMouseOver;
            Point mousePos = cursorEnabled ? Mouse.GetPosition(SnowfallCanvas) : new Point(-1000, -1000);

            // 1. Обновление позиций элементов интерфейса (кэшировано, пересчёт только при изменении размера) и курсор
            bool needRectRefresh = _driftRectsDirty;
            _driftRectsDirty = false;
            for (int d = 0; d < _snowDrifts.Count; d++)
            {
                var drift = _snowDrifts[d];
                if (needRectRefresh || drift.LastRect.IsEmpty)
                {
                    if (!TryGetTargetRect(drift.Target, out var measured))
                    {
                        drift.LastRect = Rect.Empty;
                        drift.Visual.Data = Geometry.Empty;
                        continue;
                    }
                    bool rectChanged = Math.Abs(measured.X - drift.LastRect.X) > 0.5 ||
                                       Math.Abs(measured.Y - drift.LastRect.Y) > 0.5 ||
                                       Math.Abs(measured.Width - drift.LastRect.Width) > 0.5;
                    drift.LastRect = measured;
                    if (rectChanged) drift.IsDirty = true;
                }

                var rect = drift.LastRect;
                if (rect.IsEmpty) continue;

                bool cursorOverUi = cursorEnabled &&
                                    mousePos.X >= rect.Left - 8 &&
                                    mousePos.X <= rect.Right + 8 &&
                                    mousePos.Y >= rect.Top - drift.MaxHeight - 10 &&
                                    mousePos.Y <= rect.Bottom;

                if (cursorOverUi)
                {
                    double inset = Math.Min(6.0, rect.Width * 0.08);
                    double left = rect.Left + inset;
                    double span = Math.Max(1.0, (rect.Right - inset) - left);
                    int n = drift.Heights.Length;

                    for (int i = 0; i < n; i++)
                    {
                        if (drift.Heights[i] <= 0.3) continue;

                        double binX = left + ((i + 0.5) / n) * span;
                        double dist = Math.Abs(mousePos.X - binX);
                        double fallRate = dist < 55 ? 3.8 : 2.1;
                        double oldH = drift.Heights[i];
                        drift.Heights[i] = Math.Max(0, oldH - fallRate);
                        drift.IsDirty = true;

                        if (oldH > 0.8 && _rng.NextDouble() < 0.72)
                        {
                            double biasX = (binX >= mousePos.X ? 0.5 : -0.5);
                            SpawnFallingSnowChunk(binX + (_rng.NextDouble() - 0.5) * 8, rect.Top - oldH * 0.6, biasX);
                        }
                    }
                }
            }

            // Плавные порывы зимнего ветра
            _windGustTicks--;
            if (_windGustTicks <= 0)
            {
                // Иногда лёгкий бриз, иногда более заметный порыв ветра
                bool strongGust = _rng.NextDouble() < 0.35;
                _windTarget = strongGust
                    ? (_rng.NextDouble() * 1.9 - 0.85)
                    : (_rng.NextDouble() * 0.7 - 0.25);
                _windGustTicks = _rng.Next(85, 190);
            }
            _windCurrent += (_windTarget - _windCurrent) * 0.025;

            // 2. Движение снежинок и их накопление в сугробах (строго при касании интерфейса, шанс 25%)
            foreach (var f in _snowflakes)
            {
                double prevY = f.Y;
                double flakeSize = f.Size;

                f.Phase += f.PhaseSpeed;
                f.TwinklePhase += f.TwinkleSpeed;

                // Двухгармоническое покачивание + влияние ветра по слою глубины + лёгкое порхание по вертикали
                double sway = Math.Sin(f.Phase) * f.DriftAmp + Math.Cos(f.Phase * 0.43) * f.DriftAmp * 0.45;
                double flutterY = 0.86 + 0.14 * Math.Sin(f.Phase * 0.75);
                f.X += sway + _windCurrent * f.Depth;
                f.Y += f.SpeedY * flutterY;

                // Плавное вращение резных снежинок и мягкое мерцание
                if (f.Rotation != null)
                {
                    f.Angle += f.SpinSpeed + _windCurrent * 0.65;
                    f.Rotation.Angle = f.Angle;
                }
                f.Shape.Opacity = Math.Clamp(f.BaseOpacity * (0.82 + 0.18 * Math.Sin(f.TwinklePhase)), 0.12, 0.98);

                double flakeCenterX = f.X + flakeSize * 0.5;
                double prevBottom = prevY + flakeSize;
                double currBottom = f.Y + flakeSize;

                bool landed = false;
                for (int d = 0; d < _snowDrifts.Count; d++)
                {
                    var drift = _snowDrifts[d];
                    var rect = drift.LastRect;
                    if (rect.IsEmpty) continue;

                    double inset = Math.Min(6.0, rect.Width * 0.08);
                    double left = rect.Left + inset;
                    double right = rect.Right - inset;
                    if (flakeCenterX < left || flakeCenterX > right) continue;

                    int n = drift.Heights.Length;
                    int idx = (int)Math.Clamp(((flakeCenterX - left) / Math.Max(1.0, right - left)) * n, 0, n - 1);
                    double contactY = rect.Top - drift.Heights[idx];

                    // Строгая однократная проверка пересечения границы интерфейса/сугроба
                    if (prevBottom < contactY && currBottom >= contactY)
                    {
                        // Не копим сугроб, если курсор прямо сейчас наведён на этот элемент (и реакция включена)
                        bool cursorBlocking = cursorEnabled &&
                                              mousePos.X >= rect.Left - 8 &&
                                              mousePos.X <= rect.Right + 8 &&
                                              mousePos.Y >= rect.Top - drift.MaxHeight - 10 &&
                                              mousePos.Y <= rect.Bottom;
                        if (cursorBlocking) continue;

                        // Шанс 25%, что коснувшаяся снежинка станет частью сугроба
                        if (_rng.NextDouble() < drift.CatchChance)
                        {
                            double add = Math.Clamp(flakeSize * 0.28, 0.75, 1.9);
                            drift.Heights[idx] = Math.Min(drift.MaxHeight, drift.Heights[idx] + add);
                            if (idx > 0)
                                drift.Heights[idx - 1] = Math.Min(drift.MaxHeight, drift.Heights[idx - 1] + add * 0.5);
                            if (idx < n - 1)
                                drift.Heights[idx + 1] = Math.Min(drift.MaxHeight, drift.Heights[idx + 1] + add * 0.5);

                            drift.IsDirty = true;
                            landed = true;
                            break;
                        }
                    }
                }

                if (landed || f.Y > h + flakeSize + 4)
                {
                    f.Y = -flakeSize - _rng.NextDouble() * 24;
                    f.X = _rng.NextDouble() * (w + 40) - 20;
                    f.Phase = _rng.NextDouble() * Math.PI * 2;
                }
                if (f.X < -flakeSize - 12) f.X = w + 8;
                if (f.X > w + flakeSize + 12) f.X = -flakeSize - 8;

                f.Transform.X = f.X;
                f.Transform.Y = f.Y;
            }

            // 3. Снегоуборочные машины (ездят по карточкам и убирают снег, не реагируя на курсор)
            UpdateSnowPlows();

            // 4. Перерисовка изменившихся сугробов
            for (int d = 0; d < _snowDrifts.Count; d++)
            {
                var drift = _snowDrifts[d];
                if (drift.IsDirty)
                {
                    RebuildSnowDriftGeometry(drift);
                    drift.IsDirty = false;
                }
            }

            // 5. Физика осыпающихся комков снега
            for (int i = _fallingChunks.Count - 1; i >= 0; i--)
            {
                var c = _fallingChunks[i];
                c.Vy += 0.42;
                c.Vx *= 0.985;
                c.X += c.Vx;
                c.Y += c.Vy;

                if (c.Y > h - 80)
                {
                    c.Opacity = Math.Max(0, c.Opacity - 0.06);
                    c.Shape.Opacity = c.Opacity;
                }

                if (c.Y > h + 12 || c.Opacity <= 0.02)
                {
                    SnowfallCanvas.Children.Remove(c.Shape);
                    _fallingChunks.RemoveAt(i);
                }
                else
                {
                    Canvas.SetLeft(c.Shape, c.X);
                    Canvas.SetTop(c.Shape, c.Y);
                }
            }

            // 6. Анимация дыма из трубы, тёплого света в окне и огоньков на ёлке
            UpdateWinterVillageBackdrop();
        }

        private void InitNewYearGarland()
        {
            NewYearGarlandCanvas.Children.Clear();
            _garlandBulbs.Clear();

            double w = ActualWidth > 0 ? ActualWidth : (Width > 0 ? Width : 1080);
            var wireGeom = new StreamGeometry();
            using (var ctx = wireGeom.Open())
            {
                ctx.BeginFigure(new Point(0, 2), false, false);
                for (double x = 0; x < w; x += 120)
                {
                    ctx.QuadraticBezierTo(new Point(x + 60, 14), new Point(x + 120, 2), true, false);
                }
            }
            wireGeom.Freeze();
            NewYearGarlandCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = wireGeom,
                Stroke = new SolidColorBrush(Color.FromArgb(140, 148, 163, 184)),
                StrokeThickness = 1.2,
                IsHitTestVisible = false
            });

            Color[] bulbColors =
            {
                Color.FromRgb(0xFF, 0x59, 0x5E),
                Color.FromRgb(0xFF, 0xCA, 0x3A),
                Color.FromRgb(0x70, 0xD6, 0xFF),
                Color.FromRgb(0x8A, 0xC9, 0x26),
                Color.FromRgb(0xC7, 0x7D, 0xFF)
            };

            int count = 26;
            for (int i = 0; i < count; i++)
            {
                double x = 24 + i * ((w - 48) / Math.Max(1, count - 1));
                double segT = (x % 120.0) / 120.0;
                double wireY = 2.0 + 4.0 * segT * (1.0 - segT) * 12.0;
                var col = bulbColors[i % bulbColors.Length];

                var bulb = new Ellipse
                {
                    Width = 7,
                    Height = 9,
                    Fill = new SolidColorBrush(col),
                    Opacity = 0.8,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(bulb, x - 3.5);
                Canvas.SetTop(bulb, wireY + 1);
                NewYearGarlandCanvas.Children.Add(bulb);
                _garlandBulbs.Add(bulb);
            }
        }

        private void InitServerStatusMonitor()
        {
            _ = RefreshServerStatusAsync();
            _serverStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
            _serverStatusTimer.Tick += (_, _) => _ = RefreshServerStatusAsync();
            _serverStatusTimer.Start();
        }

        private async Task RefreshServerStatusAsync()
        {
            var info = await ServerStatusService.QueryAsync(Config.ServerHost);
            Dispatcher.Invoke(() =>
            {
                if (info == null)
                {
                    ServerStatusDot.Fill = BrushNeutralDot;
                    TxtServerOnline.Text = "";
                    return;
                }

                if (info.IsOnline)
                {
                    ServerStatusDot.Fill = BrushOnlineDot;
                    TxtServerOnline.Text = $" • {info.PlayersOnline}/{info.PlayersMax}";
                    TxtServerOnline.Foreground = BrushOnlineText;
                }
                else
                {
                    ServerStatusDot.Fill = BrushOfflineDot;
                    TxtServerOnline.Text = _loc.CurrentLanguage == "en" ? " • Offline" : " • Оффлайн";
                    TxtServerOnline.Foreground = BrushOfflineText;
                }
            });
        }

        private void UpdateNewYearDateBanner()
        {
            if (TxtNewYearDate == null || TxtNewYearCountdown == null) return;

            var now = DateTime.Now;
            string lang = _loc.CurrentLanguage;
            var culture = lang switch
            {
                "en" => new System.Globalization.CultureInfo("en-US"),
                "uk" => new System.Globalization.CultureInfo("uk-UA"),
                _ => new System.Globalization.CultureInfo("ru-RU")
            };

            string dateStr = now.ToString("d MMMM yyyy", culture);
            TxtNewYearDate.Text = $"❄ {dateStr} ❄";

            string timeStr = now.ToString("HH:mm:ss");
            if (now.Month == 1 && now.Day <= 10)
            {
                TxtNewYearCountdown.Text = lang switch
                {
                    "en" => $"{timeStr} • 🎄 Happy New Year {now.Year}!",
                    "uk" => $"{timeStr} • 🎄 З Новим {now.Year} роком!",
                    _ => $"{timeStr} • 🎄 С Новым {now.Year} годом!"
                };
            }
            else
            {
                var nextNewYear = new DateTime(now.Year + 1, 1, 1, 0, 0, 0);
                var left = nextNewYear - now;
                TxtNewYearCountdown.Text = lang switch
                {
                    "en" => $"{timeStr} • New Year in: {left.Days}d {left.Hours:D2}h {left.Minutes:D2}m",
                    "uk" => $"{timeStr} • До Нового року: {left.Days} дн. {left.Hours:D2} г {left.Minutes:D2} хв",
                    _ => $"{timeStr} • До Нового года: {left.Days} дн. {left.Hours:D2} ч {left.Minutes:D2} м"
                };
            }
        }

        private void UpdateWinterVillageBackdrop()
        {
            _winterDecorPhase += 0.08;
            if (++_newYearClockTicks >= 15)
            {
                _newYearClockTicks = 0;
                UpdateNewYearDateBanner();
            }

            // Мягкое тёплое мерцание света в окне домика (эффект камина)
            double windowFlicker = 0.5 + 0.5 * Math.Sin(_winterDecorPhase * 0.9) * Math.Cos(_winterDecorPhase * 0.37);
            CabinWindowGlow.Opacity = 0.65 + windowFlicker * 0.24;
            CabinWindowGlass.Opacity = 0.90 + windowFlicker * 0.10;
            TreeStarGlow.Opacity = 0.55 + 0.35 * (0.5 + 0.5 * Math.Sin(_winterDecorPhase * 0.7));

            // Мерцание гирлянды на новогодней ёлке (кэшированный массив без аллокаций) и вдоль верхнего края окна
            _cachedTreeLights ??= new[] { TreeLight1, TreeLight2, TreeLight3, TreeLight4, TreeLight5, TreeLight6, TreeLight7, TreeLight8, TreeLight9 };
            for (int i = 0; i < _cachedTreeLights.Length; i++)
            {
                double wave = 0.5 + 0.5 * Math.Sin(_winterDecorPhase * 1.15 + i * 1.1);
                _cachedTreeLights[i].Opacity = 0.35 + wave * 0.65;
            }
            for (int i = 0; i < _garlandBulbs.Count; i++)
            {
                double wave = 0.5 + 0.5 * Math.Sin(_winterDecorPhase * 1.1 + i * 0.85);
                _garlandBulbs[i].Opacity = 0.30 + wave * 0.70;
            }

            // Появление клубов дыма из трубы дома
            _smokeSpawnCooldownTicks--;
            if (_smokeSpawnCooldownTicks <= 0 && _smokePuffs.Count < 22)
            {
                double size = 8.0 + _rng.NextDouble() * 4.0;
                var puffShape = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = BrushSmokePuff,
                    Opacity = 0.42,
                    IsHitTestVisible = false
                };

                double startX = 199.0 + (_rng.NextDouble() - 0.5) * 4.0;
                double startY = 80.0;
                Canvas.SetLeft(puffShape, startX - size * 0.5);
                Canvas.SetTop(puffShape, startY - size * 0.5);
                ChimneySmokeCanvas.Children.Add(puffShape);

                _smokePuffs.Add(new ChimneySmokePuff
                {
                    Shape = puffShape,
                    X = startX,
                    Y = startY,
                    Size = size,
                    SpeedY = 0.55 + _rng.NextDouble() * 0.35,
                    Phase = _rng.NextDouble() * Math.PI * 2,
                    Opacity = 0.42
                });

                _smokeSpawnCooldownTicks = _rng.Next(10, 17);
            }

            // Подъём, расширение и рассеивание дыма по ветру
            for (int i = _smokePuffs.Count - 1; i >= 0; i--)
            {
                var p = _smokePuffs[i];
                p.Phase += 0.06;
                p.Y -= p.SpeedY;
                p.X += _windCurrent * 0.72 + Math.Sin(p.Phase) * 0.32 + 0.12;
                p.Size += 0.24;
                p.Opacity -= 0.0062;

                if (p.Opacity <= 0.01 || p.Y < -30)
                {
                    ChimneySmokeCanvas.Children.Remove(p.Shape);
                    _smokePuffs.RemoveAt(i);
                    continue;
                }

                p.Shape.Width = p.Size;
                p.Shape.Height = p.Size;
                p.Shape.Opacity = p.Opacity;
                Canvas.SetLeft(p.Shape, p.X - p.Size * 0.5);
                Canvas.SetTop(p.Shape, p.Y - p.Size * 0.5);
            }
        }

        private const double LabSegmentWidth = 280.0;

        private void UpdateChangedLab(bool enable)
        {
            if (!enable)
            {
                _changedLabTimer?.Stop();
                ChangedLabBackdropGrid.Visibility = Visibility.Collapsed;
                ChangedLabScrollCanvas.Children.Clear();
                ChangedStepDustCanvas.Children.Clear();
                _labSegments.Clear();
                _labDustPuffs.Clear();
                return;
            }

            ChangedLabBackdropGrid.Visibility = Visibility.Visible;

            if (_labSegments.Count == 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    var segCanvas = CreateLabSegmentVisual(i);
                    segCanvas.CacheMode = new BitmapCache();
                    double x = i * LabSegmentWidth;
                    var segTransform = new TranslateTransform(x, 0);
                    segCanvas.RenderTransform = segTransform;
                    Canvas.SetTop(segCanvas, 0);
                    ChangedLabScrollCanvas.Children.Add(segCanvas);
                    _labSegments.Add(new LabSegment { Visual = segCanvas, Transform = segTransform, X = x });
                }
            }

            if (_changedLabTimer == null)
            {
                _changedLabTimer = new DispatcherTimer(DispatcherPriority.Render)
                {
                    Interval = TimeSpan.FromMilliseconds(33)
                };
                _changedLabTimer.Tick += ChangedLabTimer_Tick;
            }

            _changedLabTimer.Start();
        }

        private static Canvas CreateLabSegmentVisual(int index)
        {
            var seg = new Canvas
            {
                Width = LabSegmentWidth,
                Height = 360,
                IsHitTestVisible = false
            };

            // Задняя стена лаборатории с вертикальными швами панелей
            var wall = new Rectangle
            {
                Width = LabSegmentWidth,
                Height = 258,
                Fill = new SolidColorBrush(Color.FromRgb(0x13, 0x13, 0x1B))
            };
            Canvas.SetTop(wall, 12);
            seg.Children.Add(wall);

            for (double sx = 70; sx < LabSegmentWidth; sx += 70)
            {
                seg.Children.Add(new Line
                {
                    X1 = sx, Y1 = 12, X2 = sx, Y2 = 270,
                    Stroke = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x28)),
                    StrokeThickness = 1
                });
            }

            // Потолочная балка и лампа лаборатории
            var ceiling = new Rectangle
            {
                Width = LabSegmentWidth,
                Height = 14,
                Fill = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x10))
            };
            seg.Children.Add(ceiling);

            var lamp = new Rectangle
            {
                Width = 64,
                Height = 4,
                RadiusX = 2,
                RadiusY = 2,
                Opacity = 0.85
            };
            lamp.SetResourceReference(Shape.FillProperty, "BrushAccent");
            Canvas.SetLeft(lamp, 108);
            Canvas.SetTop(lamp, 12);
            seg.Children.Add(lamp);

            // Мягкий конус света от лампы
            var lightCone = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(112, 16), new Point(168, 16),
                    new Point(225, 270), new Point(55, 270)
                },
                Opacity = 0.055
            };
            lightCone.SetResourceReference(Shape.FillProperty, "BrushAccent");
            seg.Children.Add(lightCone);

            // Несущая стальная колонна слева
            var pillar = new Rectangle
            {
                Width = 22,
                Height = 258,
                Fill = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x27)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x2E, 0x2E, 0x3D)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(pillar, 0);
            Canvas.SetTop(pillar, 12);
            seg.Children.Add(pillar);

            if (index % 2 == 0)
            {
                // Капсула-инкубатор лаборатории со светящейся жидкостью и пузырьками
                var podFrame = new Rectangle
                {
                    Width = 56,
                    Height = 144,
                    RadiusX = 6,
                    RadiusY = 6,
                    Fill = new SolidColorBrush(Color.FromRgb(0x17, 0x1B, 0x24)),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x36, 0x38, 0x4A)),
                    StrokeThickness = 1.5
                };
                Canvas.SetLeft(podFrame, 112);
                Canvas.SetTop(podFrame, 102);
                seg.Children.Add(podFrame);

                var podLiquid = new Rectangle
                {
                    Width = 44,
                    Height = 112,
                    RadiusX = 4,
                    RadiusY = 4,
                    Opacity = 0.22
                };
                podLiquid.SetResourceReference(Shape.FillProperty, "BrushAccent");
                Canvas.SetLeft(podLiquid, 118);
                Canvas.SetTop(podLiquid, 118);
                seg.Children.Add(podLiquid);

                // Блики стекла и пузырьки
                var glassShine = new Line
                {
                    X1 = 124, Y1 = 122, X2 = 124, Y2 = 220,
                    Stroke = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
                    StrokeThickness = 2
                };
                seg.Children.Add(glassShine);

                foreach (var (bx, by, bs) in new[] { (134.0, 198.0, 5.0), (146.0, 174.0, 4.0), (138.0, 148.0, 6.0) })
                {
                    var bubble = new Ellipse { Width = bs, Height = bs, Opacity = 0.45 };
                    bubble.SetResourceReference(Shape.StrokeProperty, "BrushAccent");
                    bubble.StrokeThickness = 1;
                    Canvas.SetLeft(bubble, bx);
                    Canvas.SetTop(bubble, by);
                    seg.Children.Add(bubble);
                }

                // Верхняя и нижняя металлические крышки капсулы
                var capTop = new Rectangle { Width = 62, Height = 12, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x38)) };
                Canvas.SetLeft(capTop, 109); Canvas.SetTop(capTop, 96);
                seg.Children.Add(capTop);

                var capBot = new Rectangle { Width = 62, Height = 16, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x38)) };
                Canvas.SetLeft(capBot, 109); Canvas.SetTop(capBot, 240);
                seg.Children.Add(capBot);
            }
            else
            {
                // Лабораторная стальная дверь сектора + табличка + латексные следы
                var door = new Rectangle
                {
                    Width = 76,
                    Height = 148,
                    RadiusX = 3,
                    RadiusY = 3,
                    Fill = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x22)),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x32, 0x32, 0x42)),
                    StrokeThickness = 1.5
                };
                Canvas.SetLeft(door, 104);
                Canvas.SetTop(door, 122);
                seg.Children.Add(door);

                var doorWindow = new Rectangle
                {
                    Width = 44,
                    Height = 26,
                    RadiusX = 2,
                    RadiusY = 2,
                    Fill = new SolidColorBrush(Color.FromRgb(0x0D, 0x10, 0x18)),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x3B, 0x3B, 0x4F)),
                    StrokeThickness = 1
                };
                Canvas.SetLeft(doorWindow, 120);
                Canvas.SetTop(doorWindow, 140);
                seg.Children.Add(doorWindow);

                var statusLed = new Ellipse { Width = 6, Height = 6, Opacity = 0.85 };
                statusLed.SetResourceReference(Shape.FillProperty, "BrushAccent");
                Canvas.SetLeft(statusLed, 188);
                Canvas.SetTop(statusLed, 176);
                seg.Children.Add(statusLed);

                var sectorTag = new TextBlock
                {
                    Text = $"LAB-0{index}",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Opacity = 0.55
                };
                sectorTag.SetResourceReference(TextBlock.ForegroundProperty, "BrushAccent");
                Canvas.SetLeft(sectorTag, 122);
                Canvas.SetTop(sectorTag, 102);
                seg.Children.Add(sectorTag);
            }

            // Акцентная полоса-плинтус вдоль стены
            var trim = new Rectangle { Width = LabSegmentWidth, Height = 3, Opacity = 0.35 };
            trim.SetResourceReference(Shape.FillProperty, "BrushAccent");
            Canvas.SetTop(trim, 267);
            seg.Children.Add(trim);

            // Пол лаборатории с плитками
            var floor = new Rectangle
            {
                Width = LabSegmentWidth,
                Height = 90,
                Fill = new SolidColorBrush(Color.FromRgb(0x0B, 0x0B, 0x10))
            };
            Canvas.SetTop(floor, 270);
            seg.Children.Add(floor);

            for (double fx = 0; fx < LabSegmentWidth; fx += 70)
            {
                seg.Children.Add(new Line
                {
                    X1 = fx, Y1 = 270, X2 = fx - 28, Y2 = 360,
                    Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x2B)),
                    StrokeThickness = 1
                });
            }

            // Небольшая лужица тёмного латекса на полу
            if (index % 3 == 0)
            {
                var puddle = new Ellipse
                {
                    Width = 46,
                    Height = 10,
                    Fill = new SolidColorBrush(Color.FromRgb(0x05, 0x05, 0x07)),
                    Opacity = 0.9
                };
                puddle.SetResourceReference(Shape.StrokeProperty, "BrushAccent");
                puddle.StrokeThickness = 0.8;
                Canvas.SetLeft(puddle, 195);
                Canvas.SetTop(puddle, 294);
                seg.Children.Add(puddle);
            }

            return seg;
        }

        private void ChangedLabTimer_Tick(object? sender, EventArgs e)
        {
            const double scrollSpeed = 4.2;

            // 1. Бесконечная прокрутка сегментов лаборатории влево
            double maxX = double.MinValue;
            foreach (var seg in _labSegments)
            {
                seg.X -= scrollSpeed;
                if (seg.X > maxX) maxX = seg.X;
            }

            foreach (var seg in _labSegments)
            {
                if (seg.X <= -LabSegmentWidth)
                {
                    seg.X = maxX + LabSegmentWidth;
                    maxX = seg.X;
                }
                seg.Transform.X = seg.X;
            }

            // 2. Естественная биомеханика бега (руки и ноги в полной противофазе, подъём коленей, голова, хвост)
            _changedRunPhase += 0.30;
            double stride = Math.Sin(_changedRunPhase);
            double strideCos = Math.Cos(_changedRunPhase);
            double rawHop = Math.Abs(stride);
            // Баллистическая дуга прыжка (энергичный толчок + плавное зависание)
            double hop = Math.Pow(rawHop, 0.72);

            // Ноги: полный мах вперёд-назад, подъём колена при выносе вперёд и опора при толчке назад
            ChangedLegFrontAngle.Angle = -26.0 - stride * 35.0;
            ChangedLegBackAngle.Angle = 26.0 + stride * 35.0;
            ChangedLegFrontLift.Y = strideCos < 0 ? strideCos * 5.0 : strideCos * 1.5;
            ChangedLegBackLift.Y = strideCos > 0 ? -strideCos * 5.0 : -strideCos * 1.5;

            // Руки: естественный полный мах в строгой противофазе к ногам
            // (когда передняя нога впереди -> передняя рука отведена назад, задняя рука вынесена вперёд)
            ChangedArmFrontAngle.Angle = -38.0 + stride * 38.0;
            ChangedArmBackAngle.Angle = 38.0 - stride * 38.0;

            // Запаздывающее живое движение головы и пушистого хвоста (follow-through)
            ChangedHeadAngle.Angle = Math.Sin(_changedRunPhase * 2.0 - 0.55) * 4.0 + 1.5;
            ChangedTailAngle.Angle = Math.Sin(_changedRunPhase - 1.1) * 14.0 + Math.Cos(_changedRunPhase * 2.0 - 0.8) * 4.5;

            // Лёгкий squash & stretch при отталкивании и приземлении
            double squash = (hop - 0.5) * 0.085; // >0 в воздухе (вытягивается), <0 при касании земли (пружинит)
            ChangedRunnerSquash.ScaleX = -(1.0 - squash * 0.55);
            ChangedRunnerSquash.ScaleY = 1.0 + squash;

            // Прыжок + лёгкий рывок вперёд на каждом шаге (+ клик-прыжок и супер-прыжок во время пасхалки)
            if (_changedClickJumpVel != 0 || _changedSuperJumpBoost > 0 && _activeEasterEggTick == null)
            {
                _changedSuperJumpBoost = Math.Max(0, _changedSuperJumpBoost + _changedClickJumpVel);
                _changedClickJumpVel -= 1.35;
                if (_changedSuperJumpBoost <= 0) { _changedSuperJumpBoost = 0; _changedClickJumpVel = 0; }
            }
            ChangedRunnerBounce.Y = -hop * 12.5 - _changedSuperJumpBoost;
            ChangedRunnerBounce.X = Math.Cos(_changedRunPhase * 2.0) * 3.5;
            ChangedRunnerTilt.Angle = Math.Sin(_changedRunPhase * 2.0 - 0.3) * 3.4 + 3.2 - _changedSuperJumpBoost * 0.25;

            double shadowW = 78.0 - hop * 18.0;
            ChangedRunnerShadow.Width = shadowW;
            ChangedRunnerShadow.Opacity = 0.72 - hop * 0.25;
            Canvas.SetLeft(ChangedRunnerShadow, 140.0 - shadowW * 0.5);

            // 3. Лёгкие частицы пыли/искр от быстрых шагов
            _labDustCooldown--;
            if (_labDustCooldown <= 0 && hop < 0.28 && _labDustPuffs.Count < 16)
            {
                double size = 4.5 + _rng.NextDouble() * 4.0;
                var dust = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Opacity = 0.55,
                    IsHitTestVisible = false
                };
                dust.SetResourceReference(Shape.FillProperty, "BrushAccent");

                double sx = 112.0 + (_rng.NextDouble() - 0.5) * 14.0;
                double sy = 216.0 + (_rng.NextDouble() - 0.5) * 5.0;
                Canvas.SetLeft(dust, sx);
                Canvas.SetTop(dust, sy);
                ChangedStepDustCanvas.Children.Add(dust);

                _labDustPuffs.Add(new LabDustPuff
                {
                    Shape = dust,
                    X = sx,
                    Y = sy,
                    Vx = -(3.4 + _rng.NextDouble() * 1.8),
                    Vy = -(0.4 + _rng.NextDouble() * 0.9),
                    Size = size,
                    Opacity = 0.55
                });
                _labDustCooldown = 5;
            }

            for (int i = _labDustPuffs.Count - 1; i >= 0; i--)
            {
                var d = _labDustPuffs[i];
                d.X += d.Vx;
                d.Y += d.Vy;
                d.Size += 0.25;
                d.Opacity -= 0.032;

                if (d.Opacity <= 0.02 || d.X < -20)
                {
                    ChangedStepDustCanvas.Children.Remove(d.Shape);
                    _labDustPuffs.RemoveAt(i);
                    continue;
                }

                d.Shape.Width = d.Size;
                d.Shape.Height = d.Size;
                d.Shape.Opacity = d.Opacity;
                Canvas.SetLeft(d.Shape, d.X);
                Canvas.SetTop(d.Shape, d.Y);
            }
        }

        #region Живые случайные пасхалки (1–10 минут)

        private void SpawnCursorClickAnimation(Point pos, bool forceOrangePortal)
        {
            if (_cursorClickEffects.Count >= 7)
            {
                var oldest = _cursorClickEffects[0];
                EasterEggCanvas.Children.Remove(oldest.Root);
                _cursorClickEffects.RemoveAt(0);
            }

            string activeKey = ThemeManager.CurrentCursorStyle == "auto"
                ? ThemeManager.ToStringName(ThemeManager.CurrentTheme)
                : ThemeManager.CurrentCursorStyle;

            var scale = new ScaleTransform(0.2, 0.2);
            var spin = new RotateTransform(0);
            var tg = new TransformGroup();
            tg.Children.Add(scale);
            tg.Children.Add(spin);

            var root = new Canvas { Width = 64, Height = 64, IsHitTestVisible = false };
            var particles = new List<(UIElement Elem, double X, double Y, double Vx, double Vy, double Gravity)>();
            bool isPortal = false;
            double duration = 0.50;
            double spinSpeed = 40.0;

            void AddRadialParticles(int count, Brush brush, double size, double speedMin, double speedRange, bool square = false, double gravity = 0)
            {
                for (int i = 0; i < count; i++)
                {
                    double ang = (i / (double)count) * Math.PI * 2.0 + _rng.NextDouble() * 0.45;
                    double spd = speedMin + _rng.NextDouble() * speedRange;
                    Shape sh = square
                        ? new Rectangle { Width = size, Height = size, Fill = brush, IsHitTestVisible = false }
                        : new Ellipse { Width = size, Height = size, Fill = brush, IsHitTestVisible = false };
                    Canvas.SetLeft(sh, 32 - size * 0.5);
                    Canvas.SetTop(sh, 32 - size * 0.5);
                    root.Children.Add(sh);
                    particles.Add((sh, 32 - size * 0.5, 32 - size * 0.5, Math.Cos(ang) * spd, Math.Sin(ang) * spd, gravity));
                }
            }

            if (activeKey == "portal")
            {
                isPortal = true;
                duration = 0.62;
                bool isOrange = forceOrangePortal || _nextPortalIsOrange;
                if (!forceOrangePortal) _nextPortalIsOrange = !_nextPortalIsOrange;

                var outerBrush = CreateFrozenBrush(isOrange ? (byte)0xFF : (byte)0x38, isOrange ? (byte)0x8A : (byte)0xBD, isOrange ? (byte)0x00 : (byte)0xF8);
                var innerBrush = new SolidColorBrush(isOrange ? Color.FromArgb(145, 255, 196, 60) : Color.FromArgb(145, 14, 165, 233));
                innerBrush.Freeze();

                var ring = new Ellipse { Width = 28, Height = 46, Fill = innerBrush, Stroke = outerBrush, StrokeThickness = 3.2, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(ring, 18); Canvas.SetTop(ring, 9);
                root.Children.Add(ring);
                AddRadialParticles(6, outerBrush, 4.0, 1.5, 1.6);
            }
            else if (activeKey == "changed")
            {
                // Отпечаток лапки + капли латекса в выбранном цвете акцента Changed
                Color accent = Color.FromRgb(0xF4, 0xF4, 0xF5);
                try { if (ColorConverter.ConvertFromString(ThemeManager.CurrentChangedAccentHex) is Color c) accent = c; } catch { }
                var accBrush = CreateFrozenBrush(accent.R, accent.G, accent.B);
                var pawCanvas = new Canvas { Width = 36, Height = 36, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                void AddPad(double x, double y, double w, double h)
                {
                    var e = new Ellipse { Width = w, Height = h, Fill = accBrush, Opacity = 0.85 };
                    Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
                    pawCanvas.Children.Add(e);
                }
                AddPad(6, 12, 5.5, 7); AddPad(12, 6, 5.5, 7.5); AddPad(19, 6, 5.5, 7.5); AddPad(25, 12, 5.5, 7);
                AddPad(11, 17, 14, 11);
                Canvas.SetLeft(pawCanvas, 14); Canvas.SetTop(pawCanvas, 14);
                root.Children.Add(pawCanvas);
                AddRadialParticles(5, accBrush, 4.2, 1.2, 1.4, gravity: 0.14);
                spinSpeed = 12.0;
            }
            else if (activeKey == "newyear")
            {
                // Морозная 6-лучевая снежинка-вспышка + золотые искры
                var iceBrush = CreateFrozenBrush(0x70, 0xD6, 0xFF);
                var goldBrush = CreateFrozenBrush(0xFF, 0xD1, 0x66);
                var star = new System.Windows.Shapes.Path
                {
                    Width = 34, Height = 34,
                    Data = CreateSnowflakeCrystalGeometry(34),
                    Stroke = iceBrush, StrokeThickness = 1.8,
                    RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg
                };
                Canvas.SetLeft(star, 15); Canvas.SetTop(star, 15);
                root.Children.Add(star);
                AddRadialParticles(6, goldBrush, 3.8, 1.4, 1.6);
                spinSpeed = 90.0;
            }
            else if (activeKey == "retro")
            {
                // Винтажная янтарная пиксельная рамка CRT
                var amber = CreateFrozenBrush(0xD4, 0xAF, 0x37);
                var box = new Rectangle { Width = 28, Height = 28, Stroke = amber, StrokeThickness = 2.0, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(box, 18); Canvas.SetTop(box, 18);
                root.Children.Add(box);
                AddRadialParticles(4, amber, 4.0, 1.6, 1.2, square: true);
                spinSpeed = 0.0;
            }
            else if (activeKey == "emerald")
            {
                // Изумрудный неон-ромб + частицы
                var em = CreateFrozenBrush(0x34, 0xD3, 0x99);
                var diamond = new Polygon { Points = new PointCollection { new Point(18, 2), new Point(34, 18), new Point(18, 34), new Point(2, 18) }, Stroke = em, StrokeThickness = 2.4, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(diamond, 14); Canvas.SetTop(diamond, 14);
                root.Children.Add(diamond);
                AddRadialParticles(6, em, 3.8, 1.5, 1.5);
                spinSpeed = 65.0;
            }
            else if (activeKey == "crimson")
            {
                // Красный клинковый X-разрез + алые искры
                var red = CreateFrozenBrush(0xF8, 0x71, 0x71);
                var slash = new Canvas { Width = 36, Height = 36, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                slash.Children.Add(new Line { X1 = 4, Y1 = 4, X2 = 32, Y2 = 32, Stroke = red, StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                slash.Children.Add(new Line { X1 = 32, Y1 = 4, X2 = 4, Y2 = 32, Stroke = red, StrokeThickness = 2.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                Canvas.SetLeft(slash, 14); Canvas.SetTop(slash, 14);
                root.Children.Add(slash);
                AddRadialParticles(6, red, 3.6, 1.8, 1.8);
                spinSpeed = 25.0;
            }
            else if (activeKey == "amethyst")
            {
                // Аметистовый фиолетовый кристалл + осколки
                var purple = CreateFrozenBrush(0xC0, 0x84, 0xFC);
                var lightP = CreateFrozenBrush(0xE9, 0xD5, 0xFF);
                var gem = new Polygon { Points = new PointCollection { new Point(18, 2), new Point(30, 18), new Point(18, 34), new Point(6, 18) }, Stroke = purple, StrokeThickness = 2.2, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(gem, 14); Canvas.SetTop(gem, 14);
                root.Children.Add(gem);
                AddRadialParticles(6, lightP, 4.2, 1.5, 1.5, square: true);
                spinSpeed = 80.0;
            }
            else if (activeKey == "thunder")
            {
                // Электрический разряд молнии: зигзаг-разряд + плазменное кольцо + жёлто-голубые искры
                var volt = CreateFrozenBrush(0xFA, 0xCC, 0x15);
                var arc = CreateFrozenBrush(0x38, 0xBD, 0xF8);
                var core = CreateFrozenBrush(0xFE, 0xF9, 0xC3);

                var shockRing = new Ellipse
                {
                    Width = 30,
                    Height = 30,
                    Stroke = arc,
                    StrokeThickness = 1.8,
                    StrokeDashArray = new DoubleCollection { 3, 2 },
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = tg
                };
                Canvas.SetLeft(shockRing, 17); Canvas.SetTop(shockRing, 17);
                root.Children.Add(shockRing);

                var boltPts = new PointCollection
                {
                    new Point(18, 2), new Point(10, 16), new Point(18, 16),
                    new Point(11, 32), new Point(25, 14), new Point(17, 14), new Point(23, 2)
                };
                var boltGlow = new Polyline
                {
                    Points = boltPts,
                    Stroke = arc,
                    StrokeThickness = 4.2,
                    StrokeLineJoin = PenLineJoin.Round,
                    Opacity = 0.55,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = tg
                };
                var bolt = new Polyline
                {
                    Points = boltPts,
                    Stroke = volt,
                    StrokeThickness = 2.2,
                    StrokeLineJoin = PenLineJoin.Round,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = tg
                };
                Canvas.SetLeft(boltGlow, 14); Canvas.SetTop(boltGlow, 14);
                Canvas.SetLeft(bolt, 14); Canvas.SetTop(bolt, 14);
                root.Children.Add(boltGlow);
                root.Children.Add(bolt);

                AddRadialParticles(4, volt, 3.8, 2.0, 2.2, square: true);
                AddRadialParticles(4, arc, 3.2, 1.8, 2.4);
                AddRadialParticles(2, core, 2.6, 2.4, 2.0);
                spinSpeed = 40.0;
                duration = 0.46;
            }
            else if (activeKey == "cyber")
            {
                // Синтвейв двойное кольцо (розовый + бирюзовый)
                var pink = CreateFrozenBrush(0xF4, 0x72, 0xB6);
                var cyan = CreateFrozenBrush(0x22, 0xD3, 0xEE);
                var r1 = new Ellipse { Width = 34, Height = 34, Stroke = pink, StrokeThickness = 2.4, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                var r2 = new Ellipse { Width = 22, Height = 22, Stroke = cyan, StrokeThickness = 1.8, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(r1, 15); Canvas.SetTop(r1, 15);
                Canvas.SetLeft(r2, 21); Canvas.SetTop(r2, 21);
                root.Children.Add(r1); root.Children.Add(r2);
                AddRadialParticles(5, cyan, 3.6, 1.6, 1.6, square: true);
            }
            else if (activeKey == "gold")
            {
                // Королевское золотое сияние + звёздные блёстки
                var gold = CreateFrozenBrush(0xFA, 0xCC, 0x15);
                var cream = CreateFrozenBrush(0xFE, 0xF9, 0xC3);
                var ring = new Ellipse { Width = 32, Height = 32, Stroke = gold, StrokeThickness = 2.4, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(ring, 16); Canvas.SetTop(ring, 16);
                root.Children.Add(ring);
                AddRadialParticles(7, cream, 4.0, 1.4, 1.8);
                spinSpeed = 70.0;
            }
            else if (activeKey == "matrix")
            {
                // Зелёные биты Матрицы (0 / 1)
                var green = CreateFrozenBrush(0x22, 0xC5, 0x5E);
                for (int i = 0; i < 6; i++)
                {
                    var bit = new TextBlock
                    {
                        Text = _rng.Next(2) == 0 ? "0" : "1",
                        Foreground = green,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        IsHitTestVisible = false
                    };
                    double sx = 28 + (_rng.NextDouble() - 0.5) * 14;
                    double sy = 26 + (_rng.NextDouble() - 0.5) * 10;
                    Canvas.SetLeft(bit, sx); Canvas.SetTop(bit, sy);
                    root.Children.Add(bit);
                    particles.Add((bit, sx, sy, (_rng.NextDouble() - 0.5) * 1.4, 0.8 + _rng.NextDouble() * 1.6, 0.08));
                }
                duration = 0.60;
            }
            else
            {
                // Modern (Aperture Blue сонар-кольцо + техно-частицы)
                var blue = CreateFrozenBrush(0x38, 0xBD, 0xF8);
                var ring = new Ellipse { Width = 32, Height = 32, Stroke = blue, StrokeThickness = 2.2, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = tg };
                Canvas.SetLeft(ring, 16); Canvas.SetTop(ring, 16);
                root.Children.Add(ring);
                AddRadialParticles(4, blue, 3.6, 1.6, 1.2);
            }

            Canvas.SetLeft(root, pos.X - 32);
            Canvas.SetTop(root, pos.Y - 32);
            EasterEggCanvas.Children.Add(root);

            _cursorClickEffects.Add(new CursorClickFx
            {
                Root = root,
                Scale = scale,
                Spin = spin,
                Particles = particles,
                Duration = duration,
                IsPortal = isPortal,
                SpinSpeed = spinSpeed
            });

            if (_cursorFxTimer == null)
            {
                _cursorFxTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(25) };
                _cursorFxTimer.Tick += CursorFxTimer_Tick;
            }
            if (!_cursorFxTimer.IsEnabled) _cursorFxTimer.Start();
        }

        private void CursorFxTimer_Tick(object? sender, EventArgs e)
        {
            for (int i = _cursorClickEffects.Count - 1; i >= 0; i--)
            {
                var fx = _cursorClickEffects[i];
                fx.Elapsed += 0.025;
                double p = fx.Elapsed / fx.Duration;
                if (p >= 1.0)
                {
                    EasterEggCanvas.Children.Remove(fx.Root);
                    _cursorClickEffects.RemoveAt(i);
                    continue;
                }

                double s;
                if (fx.IsPortal)
                {
                    s = p < 0.25 ? 0.15 + (p / 0.25) * 0.90
                      : p < 0.65 ? 1.05 - ((p - 0.25) / 0.40) * 0.08
                      : Math.Max(0.01, (1.0 - p) / 0.35);
                }
                else
                {
                    s = 0.25 + p * 1.15;
                }

                if (fx.Scale != null) { fx.Scale.ScaleX = s; fx.Scale.ScaleY = s; }
                if (fx.Spin != null) fx.Spin.Angle = p * fx.SpinSpeed;
                fx.Root.Opacity = fx.IsPortal
                    ? (p > 0.72 ? Math.Max(0, (1.0 - p) / 0.28) : 1.0)
                    : Math.Max(0, 1.0 - p);

                for (int k = 0; k < fx.Particles.Count; k++)
                {
                    var pt = fx.Particles[k];
                    pt.X += pt.Vx;
                    pt.Y += pt.Vy;
                    pt.Vy += pt.Gravity;
                    pt.Vx *= 0.94;
                    fx.Particles[k] = pt;
                    Canvas.SetLeft(pt.Elem, pt.X);
                    Canvas.SetTop(pt.Elem, pt.Y);
                    pt.Elem.Opacity = Math.Max(0, 1.0 - p * 1.1);
                }
            }

            if (_cursorClickEffects.Count == 0)
            {
                _cursorFxTimer?.Stop();
            }
        }

        private void InitEasterEggs()
        {
            _easterEggScheduleTimer = new DispatcherTimer();
            _easterEggScheduleTimer.Tick += (_, _) =>
            {
                _easterEggScheduleTimer.Stop();
                TriggerRandomEasterEgg();
            };

            _easterEggAnimTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _easterEggAnimTimer.Tick += (_, _) =>
            {
                _easterEggElapsed += 0.033;
                if (_easterEggElapsed >= _easterEggDuration || _activeEasterEggTick == null)
                {
                    StopActiveEasterEgg();
                    ScheduleNextEasterEgg();
                    return;
                }
                _activeEasterEggTick(_easterEggElapsed);
            };

            ScheduleNextEasterEgg();
        }

        private void ScheduleNextEasterEgg()
        {
            if (_easterEggScheduleTimer == null) return;
            // Случайный интервал от 1 до 2 минут (60..120 секунд)
            int seconds = _rng.Next(60, 121);
            _easterEggScheduleTimer.Interval = TimeSpan.FromSeconds(seconds);
            _easterEggScheduleTimer.Start();
        }

        private void StopActiveEasterEgg()
        {
            _easterEggAnimTimer?.Stop();
            _activeEasterEggTick = null;
            _changedSuperJumpBoost = 0;
            _cursorFxTimer?.Stop();
            _cursorClickEffects.Clear();
            EasterEggCanvas.Children.Clear();
        }

        private void TriggerRandomEasterEgg()
        {
            if (_activeEasterEggTick != null) return;

            var pool = new List<Action>
            {
                StartPortalCubeEasterEgg,
                StartPeekingCreeperEasterEgg,
                StartFloatingCakeEasterEgg,
                StartSpaceCoreEasterEgg,
                StartEndermanEyesEasterEgg
            };

            if (ThemeManager.CurrentTheme == AppTheme.NewYear)
            {
                pool.Add(StartWinterFireworkEasterEgg);
                pool.Add(StartWinterFireworkEasterEgg);
            }
            else if (ThemeManager.CurrentTheme == AppTheme.Retro)
            {
                pool.Add(StartRetroCrtGlitchEasterEgg);
                pool.Add(StartCaveBlackMesaAlertEasterEgg);
                pool.Add(StartCaveBlackMesaAlertEasterEgg);
                pool.Add(StartCaveCombustibleLemonEasterEgg);
            }
            else if (ThemeManager.CurrentTheme == AppTheme.Changed)
            {
                pool.Add(StartChangedSuperJumpEasterEgg);
                pool.Add(StartChangedSuperJumpEasterEgg);
            }

            var chosen = pool[_rng.Next(pool.Count)];
            chosen();
        }

        private void BeginEasterEggAnimation(double durationSeconds, Action<double> onTick)
        {
            _easterEggElapsed = 0;
            _easterEggDuration = durationSeconds;
            _activeEasterEggTick = onTick;
            _easterEggAnimTimer?.Start();
        }

        // 1. Порталы Aperture + пролетающий Куб-Компаньон
        private void StartPortalCubeEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            double portalY = h * 0.42;

            var bluePortal = new Ellipse
            {
                Width = 20, Height = 64,
                Fill = new SolidColorBrush(Color.FromArgb(140, 14, 165, 233)),
                Stroke = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)),
                StrokeThickness = 3.5,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.01, 0.01)
            };
            Canvas.SetLeft(bluePortal, 12);
            Canvas.SetTop(bluePortal, portalY);
            EasterEggCanvas.Children.Add(bluePortal);

            var orangePortal = new Ellipse
            {
                Width = 20, Height = 64,
                Fill = new SolidColorBrush(Color.FromArgb(140, 249, 115, 22)),
                Stroke = new SolidColorBrush(Color.FromRgb(0xFB, 0x92, 0x3C)),
                StrokeThickness = 3.5,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.01, 0.01)
            };
            Canvas.SetLeft(orangePortal, w - 34);
            Canvas.SetTop(orangePortal, portalY);
            EasterEggCanvas.Children.Add(orangePortal);

            // Куб-Компаньон с розовым сердечком
            var cubeRot = new RotateTransform(0);
            var cube = new Grid
            {
                Width = 34, Height = 34,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = cubeRot,
                Opacity = 0
            };
            cube.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderThickness = new Thickness(3),
                CornerRadius = new CornerRadius(4)
            });
            cube.Children.Add(new TextBlock
            {
                Text = "♥",
                Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0x72, 0xB6)),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            EasterEggCanvas.Children.Add(cube);

            Log(_loc["egg_portal_cube_log"]);

            BeginEasterEggAnimation(3.6, t =>
            {
                double portalScale = t < 0.45 ? t / 0.45 : (t > 3.1 ? Math.Max(0, (3.6 - t) / 0.5) : 1.0);
                ((ScaleTransform)bluePortal.RenderTransform).ScaleX = portalScale;
                ((ScaleTransform)bluePortal.RenderTransform).ScaleY = portalScale;
                ((ScaleTransform)orangePortal.RenderTransform).ScaleX = portalScale;
                ((ScaleTransform)orangePortal.RenderTransform).ScaleY = portalScale;

                if (t >= 0.45 && t <= 3.15)
                {
                    double p = (t - 0.45) / 2.7;
                    double cx = 22 + p * (w - 64);
                    double cy = portalY + 14 - Math.Sin(p * Math.PI) * 95.0;
                    Canvas.SetLeft(cube, cx);
                    Canvas.SetTop(cube, cy);
                    cubeRot.Angle = p * 540.0;
                    cube.Opacity = p < 0.06 ? p / 0.06 : (p > 0.94 ? (1.0 - p) / 0.06 : 1.0);
                }
                else
                {
                    cube.Opacity = 0;
                }
            });
        }

        // 2. Выглядывающий Крипер из нижнего края экрана
        private void StartPeekingCreeperEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            var creeper = new Canvas { Width = 56, Height = 56 };
            creeper.Children.Add(new Rectangle { Width = 56, Height = 56, Fill = new SolidColorBrush(Color.FromRgb(0x3B, 0x9E, 0x3A)), Stroke = new SolidColorBrush(Color.FromRgb(0x1E, 0x5C, 0x1D)), StrokeThickness = 2 });
            // Пиксельные глаза и рот Крипера
            void AddPx(double x, double y, double pw, double ph)
            {
                var r = new Rectangle { Width = pw, Height = ph, Fill = new SolidColorBrush(Color.FromRgb(0x0D, 0x14, 0x0D)) };
                Canvas.SetLeft(r, x); Canvas.SetTop(r, y);
                creeper.Children.Add(r);
            }
            AddPx(10, 12, 12, 12);
            AddPx(34, 12, 12, 12);
            AddPx(22, 24, 12, 14);
            AddPx(16, 30, 6, 16);
            AddPx(34, 30, 6, 16);

            var bubble = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 3, 7, 3),
                Opacity = 0,
                Child = new TextBlock { Text = "Sssss...", Foreground = Brushes.White, FontFamily = new FontFamily("Consolas"), FontSize = 11, FontWeight = FontWeights.Bold }
            };

            double baseX = w - 135;
            Canvas.SetLeft(creeper, baseX);
            Canvas.SetTop(creeper, h + 10);
            Canvas.SetLeft(bubble, baseX - 10);
            Canvas.SetTop(bubble, h - 84);
            EasterEggCanvas.Children.Add(creeper);
            EasterEggCanvas.Children.Add(bubble);

            Log(_loc["egg_creeper_log"]);

            BeginEasterEggAnimation(4.2, t =>
            {
                double offset;
                if (t < 0.8) offset = (t / 0.8) * 52.0;
                else if (t < 3.4) offset = 52.0 + Math.Sin((t - 0.8) * 3.0) * 2.5;
                else offset = Math.Max(0, (4.2 - t) / 0.8) * 52.0;

                Canvas.SetTop(creeper, h - offset);
                bubble.Opacity = (t > 1.0 && t < 3.2) ? 1.0 : 0.0;
            });
        }

        // 3. Торт из Portal (The Cake Is A Lie)
        private void StartFloatingCakeEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            var cake = new Canvas { Width = 44, Height = 44 };
            // Шоколадная основа
            var body = new Rectangle { Width = 36, Height = 20, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromRgb(0x5C, 0x33, 0x17)), Stroke = new SolidColorBrush(Color.FromRgb(0x3B, 0x1E, 0x0A)), StrokeThickness = 1.5 };
            Canvas.SetLeft(body, 4); Canvas.SetTop(body, 20);
            cake.Children.Add(body);
            // Белая глазурь сверху
            var icing = new Rectangle { Width = 38, Height = 8, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)) };
            Canvas.SetLeft(icing, 3); Canvas.SetTop(icing, 17);
            cake.Children.Add(icing);
            // Свечка и огонёк
            var candle = new Rectangle { Width = 4, Height = 10, Fill = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)) };
            Canvas.SetLeft(candle, 20); Canvas.SetTop(candle, 8);
            cake.Children.Add(candle);
            var flame = new Ellipse { Width = 6, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0xFD, 0xE0, 0x47)) };
            Canvas.SetLeft(flame, 19); Canvas.SetTop(flame, 1);
            cake.Children.Add(flame);

            EasterEggCanvas.Children.Add(cake);
            Log(_loc["egg_cake_log"]);

            BeginEasterEggAnimation(4.8, t =>
            {
                double p = t / 4.8;
                double x = -50 + p * (w + 100);
                double y = h * 0.25 + Math.Sin(t * 3.2) * 18.0;
                Canvas.SetLeft(cake, x);
                Canvas.SetTop(cake, y);
                flame.Opacity = 0.7 + 0.3 * Math.Sin(t * 25.0);
                cake.Opacity = p < 0.1 ? p / 0.1 : (p > 0.9 ? (1.0 - p) / 0.1 : 0.92);
            });
        }

        // 4. Новогодний салют (только в зимней теме)
        private void StartWinterFireworkEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            double cx = w * (0.22 + _rng.NextDouble() * 0.42);
            double cy = h * (0.20 + _rng.NextDouble() * 0.22);

            Color[] colors =
            {
                Color.FromRgb(0xFF, 0xD1, 0x66),
                Color.FromRgb(0x70, 0xD6, 0xFF),
                Color.FromRgb(0xFF, 0x6B, 0x9D),
                Color.FromRgb(0x4A, 0xDE, 0x80)
            };

            var sparks = new List<(Ellipse Shape, double X, double Y, double Vx, double Vy)>();
            for (int i = 0; i < 32; i++)
            {
                double ang = (i / 32.0) * Math.PI * 2.0 + (_rng.NextDouble() - 0.5) * 0.15;
                double spd = 2.2 + _rng.NextDouble() * 3.4;
                var col = colors[i % colors.Length];
                var dot = new Ellipse { Width = 5, Height = 5, Fill = new SolidColorBrush(col) };
                Canvas.SetLeft(dot, cx);
                Canvas.SetTop(dot, cy);
                EasterEggCanvas.Children.Add(dot);
                sparks.Add((dot, cx, cy, Math.Cos(ang) * spd, Math.Sin(ang) * spd));
            }

            Log(_loc["egg_firework_log"]);

            BeginEasterEggAnimation(2.4, t =>
            {
                double fade = Math.Max(0, 1.0 - t / 2.4);
                for (int i = 0; i < sparks.Count; i++)
                {
                    var s = sparks[i];
                    s.X += s.Vx;
                    s.Y += s.Vy;
                    s.Vy += 0.08;
                    s.Vx *= 0.97;
                    sparks[i] = s;

                    Canvas.SetLeft(s.Shape, s.X);
                    Canvas.SetTop(s.Shape, s.Y);
                    s.Shape.Opacity = fade;
                }
            });
        }

        // 5. Винтажный CRT-глитч + передача Кейва Джонсона (только в теме Ретро 1973)
        private void StartRetroCrtGlitchEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            var band = new Rectangle
            {
                Width = w,
                Height = 26,
                Fill = new SolidColorBrush(Color.FromArgb(95, 212, 175, 55))
            };
            EasterEggCanvas.Children.Add(band);

            string[] quoteKeys =
            {
                "egg_retro_cave_1",
                "egg_retro_cave_2",
                "egg_retro_cave_3",
                "egg_retro_cave_4",
                "egg_retro_cave_5",
                "egg_retro_cave_6",
                "egg_retro_cave_7",
                "egg_retro_cave_8",
                "egg_retro_cave_9"
            };
            Log(_loc[quoteKeys[_rng.Next(quoteKeys.Length)]]);

            BeginEasterEggAnimation(1.8, t =>
            {
                double p = t / 1.8;
                Canvas.SetTop(band, p * h);
                band.Opacity = (Math.Sin(t * 40.0) > -0.3) ? (1.0 - p) * 0.85 : 0.15;
            });
        }

        // 6. Супер-прыжок бегущего персонажа (только в теме Changed)
        private void StartChangedSuperJumpEasterEgg()
        {
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 9, 9, 12)),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 3, 8, 3),
                Child = new TextBlock { Text = "🐾 !!", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
            };
            badge.SetResourceReference(Border.BorderBrushProperty, "BrushAccent");
            EasterEggCanvas.Children.Add(badge);

            double h = ActualHeight > 0 ? ActualHeight : 720;
            Log(_loc["egg_changed_jump_log"]);

            BeginEasterEggAnimation(1.5, t =>
            {
                double p = t / 1.5;
                _changedSuperJumpBoost = Math.Sin(p * Math.PI) * 58.0;
                Canvas.SetLeft(badge, 265);
                Canvas.SetTop(badge, h - 220 - _changedSuperJumpBoost);
                badge.Opacity = Math.Sin(p * Math.PI);
            });
        }

        // 7. Пролёт Модуля Космоса (Space Core из Portal 2)
        private void StartSpaceCoreEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            var coreRot = new RotateTransform(0);
            var core = new Grid
            {
                Width = 38, Height = 38,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = coreRot
            };
            core.Children.Add(new Ellipse { Fill = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)), Stroke = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), StrokeThickness = 3 });
            core.Children.Add(new Ellipse { Width = 16, Height = 16, Fill = new SolidColorBrush(Color.FromRgb(0xFA, 0xCC, 0x15)), Stroke = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)), StrokeThickness = 2 });
            core.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = Brushes.White });

            var label = new TextBlock
            {
                Text = _loc["egg_space_core_label"],
                Foreground = new SolidColorBrush(Color.FromRgb(0xFD, 0xE0, 0x47)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                FontWeight = FontWeights.Bold
            };
            EasterEggCanvas.Children.Add(core);
            EasterEggCanvas.Children.Add(label);

            Log(_loc["egg_space_core_log"]);

            BeginEasterEggAnimation(4.2, t =>
            {
                double p = t / 4.2;
                double x = w + 40 - p * (w + 180);
                double y = 78 + Math.Sin(t * 4.0) * 16.0;
                Canvas.SetLeft(core, x);
                Canvas.SetTop(core, y);
                Canvas.SetLeft(label, x + 42);
                Canvas.SetTop(label, y + 10);
                coreRot.Angle = -p * 720.0;
            });
        }

        // 8. Телепортация Эндермена (фиолетовые глаза и частицы)
        private void StartEndermanEyesEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;
            double ex = w * (0.25 + _rng.NextDouble() * 0.45);
            double ey = h * (0.30 + _rng.NextDouble() * 0.30);

            var eyes = new Canvas { Width = 64, Height = 16, Opacity = 0 };
            var leftEye = new Rectangle { Width = 22, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0xE8, 0x79, 0xF9)) };
            var leftPupil = new Rectangle { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0x93, 0x33, 0xEA)) };
            var rightEye = new Rectangle { Width = 22, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0xE8, 0x79, 0xF9)) };
            var rightPupil = new Rectangle { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0x93, 0x33, 0xEA)) };
            Canvas.SetLeft(leftEye, 0); Canvas.SetLeft(leftPupil, 7);
            Canvas.SetLeft(rightEye, 42); Canvas.SetLeft(rightPupil, 49);
            eyes.Children.Add(leftEye); eyes.Children.Add(leftPupil);
            eyes.Children.Add(rightEye); eyes.Children.Add(rightPupil);

            Canvas.SetLeft(eyes, ex);
            Canvas.SetTop(eyes, ey);
            EasterEggCanvas.Children.Add(eyes);

            var particles = new List<(Rectangle R, double X, double Y, double Vx, double Vy)>();
            for (int i = 0; i < 16; i++)
            {
                var r = new Rectangle { Width = 5, Height = 5, Fill = new SolidColorBrush(Color.FromRgb(0xC0, 0x84, 0xFC)), Opacity = 0 };
                double px = ex + 32 + (_rng.NextDouble() - 0.5) * 40;
                double py = ey + 8 + (_rng.NextDouble() - 0.5) * 30;
                Canvas.SetLeft(r, px); Canvas.SetTop(r, py);
                EasterEggCanvas.Children.Add(r);
                particles.Add((r, px, py, (_rng.NextDouble() - 0.5) * 2.2, (_rng.NextDouble() - 0.5) * 2.2));
            }

            Log(_loc["egg_enderman_log"]);

            BeginEasterEggAnimation(2.8, t =>
            {
                double op = t < 0.4 ? t / 0.4 : (t > 2.2 ? Math.Max(0, (2.8 - t) / 0.6) : 1.0);
                eyes.Opacity = op;
                for (int i = 0; i < particles.Count; i++)
                {
                    var pt = particles[i];
                    pt.X += pt.Vx; pt.Y += pt.Vy;
                    particles[i] = pt;
                    Canvas.SetLeft(pt.R, pt.X); Canvas.SetTop(pt.R, pt.Y);
                    pt.R.Opacity = op * 0.75;
                }
            });
        }

        // 9. Интерком Кейва Джонсона 1973: Тревога Black Mesa (эксклюзив Retro 1973)
        private void StartCaveBlackMesaAlertEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            const double bannerW = 430;
            double bannerX = Math.Max(20, (w - bannerW) * 0.5);

            var amber = CreateFrozenBrush(0xD4, 0xAF, 0x37);
            var red = CreateFrozenBrush(0xEF, 0x44, 0x44);
            var cream = CreateFrozenBrush(0xFE, 0xF3, 0xC7);
            var bg = new SolidColorBrush(Color.FromArgb(232, 27, 16, 7));
            bg.Freeze();

            var stampBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(55, 239, 68, 68)),
                BorderBrush = red,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = new TextBlock
                {
                    Text = _loc["egg_cave_bm_banner_stamp"],
                    Foreground = red,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold
                }
            };

            var headerGrid = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(stampBorder, Dock.Right);
            headerGrid.Children.Add(stampBorder);
            headerGrid.Children.Add(new TextBlock
            {
                Text = _loc["egg_cave_bm_banner_title"],
                Foreground = amber,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });

            var wavePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Height = 20
            };
            var bars = new List<Rectangle>();
            for (int i = 0; i < 16; i++)
            {
                var bar = new Rectangle
                {
                    Width = 5,
                    Height = 6,
                    Fill = amber,
                    Margin = new Thickness(2, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Bottom
                };
                bars.Add(bar);
                wavePanel.Children.Add(bar);
            }

            string[] rantKeys =
            {
                "egg_cave_bm_rant_1",
                "egg_cave_bm_rant_2",
                "egg_cave_bm_rant_3",
                "egg_cave_bm_rant_4"
            };
            string rantText = _loc[rantKeys[_rng.Next(rantKeys.Length)]];

            var content = new StackPanel();
            content.Children.Add(headerGrid);
            content.Children.Add(wavePanel);
            content.Children.Add(new TextBlock
            {
                Text = rantText,
                Foreground = cream,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0)
            });

            var banner = new Border
            {
                Width = bannerW,
                Background = bg,
                BorderBrush = amber,
                BorderThickness = new Thickness(1.8),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(12, 8, 12, 8),
                Child = content,
                Opacity = 0
            };

            Canvas.SetLeft(banner, bannerX);
            Canvas.SetTop(banner, -110);
            EasterEggCanvas.Children.Add(banner);

            Log(rantText);

            BeginEasterEggAnimation(4.8, t =>
            {
                double y;
                double op;
                if (t < 0.45)
                {
                    double p = t / 0.45;
                    y = -110 + p * 126;
                    op = p;
                }
                else if (t < 4.25)
                {
                    y = 16;
                    op = 1.0;
                }
                else
                {
                    double p = (t - 4.25) / 0.55;
                    y = 16 - p * 126;
                    op = Math.Max(0, 1.0 - p);
                }

                Canvas.SetTop(banner, y);
                banner.Opacity = op;
                stampBorder.Opacity = 0.55 + 0.45 * Math.Sin(t * 14.0);

                for (int i = 0; i < bars.Count; i++)
                {
                    double wave = 0.5 + 0.5 * Math.Sin(t * 16.0 + i * 0.75) * Math.Cos(t * 7.0 - i * 0.4);
                    bars[i].Height = 4.0 + wave * 15.0;
                }
            });
        }

        // 10. Горючий лимон Кейва Джонсона для Black Mesa (эксклюзив Retro 1973)
        private void StartCaveCombustibleLemonEasterEgg()
        {
            double w = ActualWidth > 0 ? ActualWidth : 1080;
            double h = ActualHeight > 0 ? ActualHeight : 720;

            var lemonYellow = CreateFrozenBrush(0xFA, 0xCC, 0x15);
            var lemonBorder = CreateFrozenBrush(0xCA, 0x8A, 0x04);
            var leafGreen = CreateFrozenBrush(0x4A, 0xDE, 0x80);
            var sparkOrange = CreateFrozenBrush(0xFB, 0x92, 0x3C);
            var amber = CreateFrozenBrush(0xD4, 0xAF, 0x37);

            var lemonRot = new RotateTransform(0);
            var lemon = new Canvas
            {
                Width = 44,
                Height = 32,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = lemonRot
            };
            var body = new Ellipse { Width = 34, Height = 24, Fill = lemonYellow, Stroke = lemonBorder, StrokeThickness = 2 };
            Canvas.SetLeft(body, 5); Canvas.SetTop(body, 6);
            lemon.Children.Add(body);
            var leaf = new Ellipse { Width = 10, Height = 5, Fill = leafGreen, RenderTransform = new RotateTransform(-25) };
            Canvas.SetLeft(leaf, 18); Canvas.SetTop(leaf, 2);
            lemon.Children.Add(leaf);
            var fuse = new Line { X1 = 36, Y1 = 10, X2 = 43, Y2 = 3, Stroke = amber, StrokeThickness = 2 };
            lemon.Children.Add(fuse);
            var fuseSpark = new Ellipse { Width = 7, Height = 7, Fill = sparkOrange };
            Canvas.SetLeft(fuseSpark, 39); Canvas.SetTop(fuseSpark, -1);
            lemon.Children.Add(fuseSpark);

            var tag = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(220, 27, 16, 7)),
                BorderBrush = amber,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock
                {
                    Text = _loc["egg_cave_lemon_tag"],
                    Foreground = lemonYellow,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                }
            };

            EasterEggCanvas.Children.Add(lemon);
            EasterEggCanvas.Children.Add(tag);

            var boomSparks = new List<(Ellipse Shape, double X, double Y, double Vx, double Vy)>();
            bool exploded = false;

            Log(_loc["egg_cave_lemon_log"]);

            BeginEasterEggAnimation(3.2, t =>
            {
                const double explodeAt = 2.0;
                if (t < explodeAt)
                {
                    double p = t / explodeAt;
                    double lx = -40 + p * (w * 0.78);
                    double ly = h * 0.62 - Math.Sin(p * Math.PI) * (h * 0.36);
                    Canvas.SetLeft(lemon, lx);
                    Canvas.SetTop(lemon, ly);
                    Canvas.SetLeft(tag, lx - 10);
                    Canvas.SetTop(tag, ly - 24);
                    lemonRot.Angle = p * 540.0;
                    fuseSpark.Opacity = 0.5 + 0.5 * Math.Sin(t * 45.0);
                }
                else
                {
                    if (!exploded)
                    {
                        exploded = true;
                        double ex = Canvas.GetLeft(lemon) + 22;
                        double ey = Canvas.GetTop(lemon) + 16;
                        lemon.Visibility = Visibility.Collapsed;
                        tag.Visibility = Visibility.Collapsed;

                        for (int i = 0; i < 18; i++)
                        {
                            double ang = (i / 18.0) * Math.PI * 2.0 + (_rng.NextDouble() - 0.5) * 0.2;
                            double spd = 2.4 + _rng.NextDouble() * 3.8;
                            var dot = new Ellipse
                            {
                                Width = 6,
                                Height = 6,
                                Fill = (i % 2 == 0) ? lemonYellow : sparkOrange
                            };
                            Canvas.SetLeft(dot, ex);
                            Canvas.SetTop(dot, ey);
                            EasterEggCanvas.Children.Add(dot);
                            boomSparks.Add((dot, ex, ey, Math.Cos(ang) * spd, Math.Sin(ang) * spd));
                        }
                    }

                    double fade = Math.Max(0, 1.0 - (t - explodeAt) / (3.2 - explodeAt));
                    for (int i = 0; i < boomSparks.Count; i++)
                    {
                        var sp = boomSparks[i];
                        sp.X += sp.Vx;
                        sp.Y += sp.Vy;
                        sp.Vy += 0.12;
                        sp.Vx *= 0.96;
                        boomSparks[i] = sp;
                        Canvas.SetLeft(sp.Shape, sp.X);
                        Canvas.SetTop(sp.Shape, sp.Y);
                        sp.Shape.Opacity = fade;
                    }
                }
            });
        }

        #endregion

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
            LblTerminalTitle.Text = _loc["terminal_title"];
            BtnLang.Content = "🌐 " + _loc.CurrentLanguage.ToUpperInvariant();
            BtnToolbox.ToolTip = _loc["btn_toolbox_tip"];
            BtnScreenshots.ToolTip = _loc["btn_screenshots"] + " (F12)";
            BtnSettings.Content = _loc["btn_settings"];
            BtnAntiCheat.Content = _loc["btn_anticheat"];
            BtnAntiCheat.ToolTip = _loc["btn_anticheat_tip"];
            BtnDiagnostics.Content = _loc["btn_diag"];
            BtnDiagnostics.ToolTip = _loc["btn_diag_tip"];
            BtnExportLog.ToolTip = _loc["btn_export_log"];
            BtnCopyLog.ToolTip = _loc["btn_copy_log"];
            BtnClearLog.ToolTip = _loc["log_clear"] + " (Ctrl+L)";
            PanelServerIp.ToolTip = _loc["server_ip_tip"];
            TxtHotkeysHint.Text = _loc["hotkeys_hint"];

            BtnLogAll.Content = _loc["log_filter_all"];
            TxtLogSearchHint.Text = _loc["log_search_hint"];
            TxtTerminalCmdHint.Text = _loc["terminal_cmd_hint"];
            BtnQuickProfiles.ToolTip = _loc["btn_profiles_tip"];

            BtnTabPack.Content = "📦 " + _loc["tab_pack"];
            BtnTabLauncher.Content = "🚀 " + _loc["tab_launcher"];
            BtnTabMods.Content = "🧩 " + _loc["tab_mods"];
            BtnApplyMods.Content = _loc["mods_apply"];
            BtnAddMod.Content = _loc["mods_add"];
            BtnOpenModsTab.Content = _loc["mods_folder"];
            TxtModsEmpty.Text = _loc["mods_empty"];
            TxtModSearchHint.Text = _loc["mods_search_hint"];
            BtnModsAllOn.ToolTip = _loc["mods_all_on"];
            BtnModsAllOff.ToolTip = _loc["mods_all_off"];

            ChkAutoScroll.Content = _loc["log_autoscroll"];

            UpdateAuthModeDisplay();
            UpdateThemeDisplay(ThemeManager.CurrentTheme);
            UpdatePlaytimeDisplay();
            RefreshTelemetry();
            UpdateNewYearDateBanner();

            if (!_isGameRunning && BtnPlay.IsEnabled)
            {
                BtnPlay.Content = _loc["play"];
                SetStatus(_loc["status_ready"], Color.FromRgb(34, 197, 94));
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
            UpdatePlaytimeDisplay();
        }

        private void UpdatePlaytimeDisplay()
        {
            if (TxtPlaytimeHint == null) return;
            string nick = TxtNickname.Text.Trim();
            if (string.IsNullOrWhiteSpace(nick)) nick = _settings.LastNickname;
            string mode = AuthService.ResolveAuthMode(_settings) switch
            {
                AuthMode.Microsoft => "microsoft",
                AuthMode.Pirate => "pirate",
                _ => "elyby"
            };
            var p = ProfileManager.TouchProfile(nick, mode);
            TxtPlaytimeHint.Text = $"⏱ {ProfileManager.FormatPlaytime(p.PlaytimeMinutes, _loc.CurrentLanguage)}";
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
            _avatarCts?.Cancel();
            _avatarCts?.Dispose();
            var cts = new CancellationTokenSource();
            _avatarCts = cts;

            string nick = TxtNickname.Text.Trim();
            var mode = AuthService.ResolveAuthMode(_settings);
            string? knownUuid = mode == AuthMode.Microsoft ? _microsoftProfile?.Uuid : null;

            _ = LoadAvatarAsync(nick, mode, knownUuid, cts.Token);
        }

        private async Task LoadAvatarAsync(string nick, AuthMode mode, string? knownUuid, CancellationToken ct)
        {
            try
            {
                var avatar = await SkinPreviewService.GetAvatarAsync(nick, mode, knownUuid, ct);
                if (ct.IsCancellationRequested) return;

                await Dispatcher.InvokeAsync(() =>
                {
                    if (!ct.IsCancellationRequested)
                    {
                        ImgAvatar.Source = avatar;
                    }
                });
            }
            catch (OperationCanceledException)
            {
                // Запрос отменён новым обновлением ника или режима входа
            }
            catch
            {
                // При ошибке оставляем текущий или запасной аватар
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

        private sealed class ModItemInfo
        {
            public string FilePath { get; set; } = "";
            public string DisplayName { get; set; } = "";
            public bool IsEnabled { get; set; }
        }

        private void SetTabButtonStyle(Button btn, bool active)
        {
            btn.SetResourceReference(Button.BackgroundProperty, active ? "BrushAccent" : "BrushBtnNormalBg");
            btn.SetResourceReference(Button.ForegroundProperty, active ? "BrushAccentText" : "BrushTextPrimary");
        }

        private void UpdateNewsDisplay()
        {
            string fallback = _loc["news_error"];
            bool isMods = _currentTab == "mods";

            TxtNews.Visibility = isMods ? Visibility.Collapsed : Visibility.Visible;
            PanelMods.Visibility = isMods ? Visibility.Visible : Visibility.Collapsed;

            SetTabButtonStyle(BtnTabPack, _currentTab == "pack");
            SetTabButtonStyle(BtnTabLauncher, _currentTab == "launcher");
            SetTabButtonStyle(BtnTabMods, isMods);

            if (_currentTab == "pack")
            {
                TxtNews.Text = !string.IsNullOrWhiteSpace(_packChangelog) ? _packChangelog : fallback;
            }
            else if (_currentTab == "launcher")
            {
                TxtNews.Text = !string.IsNullOrWhiteSpace(_launcherChangelog) ? _launcherChangelog : fallback;
            }
            else
            {
                LoadModsList();
            }
        }

        private string GetModsDirectory()
        {
            string dir = System.IO.Path.Combine(SettingsManager.GetActiveMinecraftPath(_settings), "mods");
            if (!Directory.Exists(dir))
            {
                try { Directory.CreateDirectory(dir); } catch { }
            }
            return dir;
        }

        private void LoadModsList()
        {
            ModsListPanel.Children.Clear();
            string modsDir = GetModsDirectory();
            var items = new List<ModItemInfo>();

            try
            {
                if (Directory.Exists(modsDir))
                {
                    foreach (var file in Directory.GetFiles(modsDir))
                    {
                        string name = System.IO.Path.GetFileName(file);
                        if (name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
                        {
                            items.Add(new ModItemInfo
                            {
                                FilePath = file,
                                DisplayName = name[..^4],
                                IsEnabled = true
                            });
                        }
                        else if (name.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase))
                        {
                            items.Add(new ModItemInfo
                            {
                                FilePath = file,
                                DisplayName = name[..^13],
                                IsEnabled = false
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"[MODS ERROR] {ex.Message}");
            }

            items.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));

            TxtModsEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var mod in items)
            {
                string sizeStr = "";
                try
                {
                    long bytes = new FileInfo(mod.FilePath).Length;
                    sizeStr = bytes >= 1024 * 1024 ? $"{bytes / (1024.0 * 1024.0):0.1} MB" : $"{Math.Max(1, bytes / 1024)} KB";
                }
                catch { }

                var row = new DockPanel { Margin = new Thickness(4, 2.5, 4, 2.5), Tag = mod };
                var lblSize = new TextBlock
                {
                    Text = sizeStr,
                    FontSize = 10,
                    Opacity = 0.55,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 2, 0)
                };
                lblSize.SetResourceReference(TextBlock.ForegroundProperty, "BrushTextSecondary");
                lblSize.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamilyMono");
                DockPanel.SetDock(lblSize, Dock.Right);
                row.Children.Add(lblSize);

                var cb = new CheckBox
                {
                    Content = mod.DisplayName,
                    IsChecked = mod.IsEnabled,
                    Tag = mod,
                    FontSize = 11.5,
                    Opacity = mod.IsEnabled ? 1.0 : 0.55,
                    ToolTip = System.IO.Path.GetFileName(mod.FilePath)
                };
                cb.SetResourceReference(CheckBox.ForegroundProperty, "BrushTextPrimary");
                cb.SetResourceReference(CheckBox.FontFamilyProperty, "FontFamilyMono");
                cb.SetResourceReference(CheckBox.CursorProperty, "ThemeCursorHand");
                cb.Checked += (_, _) => { cb.Opacity = 1.0; SoundEffectService.PlayThemeClick(); UpdateModsCounter(); };
                cb.Unchecked += (_, _) => { cb.Opacity = 0.55; SoundEffectService.PlayThemeClick(); UpdateModsCounter(); };

                // Контекстное меню на ПКМ для каждого мода
                var ctx = new ContextMenu();
                var miOpen = new MenuItem { Header = _loc["mods_ctx_open"] };
                miOpen.Click += (_, _) =>
                {
                    try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{mod.FilePath}\"") { UseShellExecute = true }); } catch { }
                };
                var miCopy = new MenuItem { Header = _loc["mods_ctx_copy"] };
                miCopy.Click += (_, _) => { try { Clipboard.SetText(mod.DisplayName); } catch { } };
                var miDel = new MenuItem { Header = _loc["mods_ctx_delete"] };
                miDel.Click += (_, _) =>
                {
                    if (MessageBox.Show(this, _loc.Get("mods_delete_confirm", System.IO.Path.GetFileName(mod.FilePath)), _loc["mods_delete_title"], MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        try { File.Delete(mod.FilePath); Log(_loc.Get("log_mods_deleted", mod.DisplayName)); LoadModsList(); }
                        catch (Exception ex) { Log($"[MODS ERROR] {ex.Message}"); }
                    }
                };
                ctx.Items.Add(miOpen);
                ctx.Items.Add(miCopy);
                ctx.Items.Add(new Separator());
                ctx.Items.Add(miDel);
                row.ContextMenu = ctx;

                row.Children.Add(cb);
                ModsListPanel.Children.Add(row);
            }

            ApplyModSearchFilter();
            UpdateModsCounter();
        }

        private void BtnModsAllOn_Click(object sender, RoutedEventArgs e)
        {
            foreach (var child in ModsListPanel.Children)
            {
                var cb = GetRowCheckBox(child);
                if (cb != null && ((FrameworkElement)child).Visibility == Visibility.Visible)
                    cb.IsChecked = true;
            }
            UpdateModsCounter();
        }

        private void BtnModsAllOff_Click(object sender, RoutedEventArgs e)
        {
            foreach (var child in ModsListPanel.Children)
            {
                var cb = GetRowCheckBox(child);
                if (cb != null && ((FrameworkElement)child).Visibility == Visibility.Visible)
                    cb.IsChecked = false;
            }
            UpdateModsCounter();
        }

        private CheckBox? GetRowCheckBox(object child)
        {
            if (child is CheckBox direct) return direct;
            if (child is DockPanel dp)
            {
                foreach (var c in dp.Children)
                    if (c is CheckBox cb) return cb;
            }
            return null;
        }

        private void TxtModSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            TxtModSearchHint.Visibility = string.IsNullOrEmpty(TxtModSearch.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
            ApplyModSearchFilter();
        }

        private void ApplyModSearchFilter()
        {
            string query = (TxtModSearch?.Text ?? "").Trim();
            foreach (var child in ModsListPanel.Children)
            {
                if (child is FrameworkElement fe && fe.Tag is ModItemInfo mod)
                {
                    bool match = string.IsNullOrEmpty(query) ||
                                 mod.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase);
                    fe.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                }
            }
        }

        private void UpdateModsCounter()
        {
            if (TxtModsCount == null) return;
            int total = 0, enabled = 0;
            foreach (var child in ModsListPanel.Children)
            {
                var cb = GetRowCheckBox(child);
                if (cb != null)
                {
                    total++;
                    if (cb.IsChecked == true) enabled++;
                }
            }
            TxtModsCount.Text = $"{enabled} / {total}";
        }

        private void PanelMods_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void PanelMods_Drop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;

            string modsDir = GetModsDirectory();
            int added = 0;
            foreach (var f in files)
            {
                if (!f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    File.Copy(f, System.IO.Path.Combine(modsDir, System.IO.Path.GetFileName(f)), overwrite: true);
                    added++;
                }
                catch (Exception ex)
                {
                    Log($"[MODS ERROR] {ex.Message}");
                }
            }

            if (added > 0)
            {
                SoundEffectService.PlayThemeClick();
                Log(_loc.Get("log_mods_dropped", added));
                LoadModsList();
            }
        }

        private void BtnApplyMods_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            int enabledCount = 0;
            int disabledCount = 0;

            foreach (var child in ModsListPanel.Children)
            {
                var cb = GetRowCheckBox(child);
                if (cb == null || cb.Tag is not ModItemInfo mod) continue;

                bool wantEnabled = cb.IsChecked == true;
                if (wantEnabled == mod.IsEnabled) continue;

                try
                {
                    if (!File.Exists(mod.FilePath)) continue;

                    string targetPath = wantEnabled
                        ? (mod.FilePath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
                            ? mod.FilePath[..^9]
                            : mod.FilePath)
                        : mod.FilePath + ".disabled";

                    if (!string.Equals(mod.FilePath, targetPath, StringComparison.OrdinalIgnoreCase))
                    {
                        if (File.Exists(targetPath)) File.Delete(targetPath);
                        File.Move(mod.FilePath, targetPath);
                        if (wantEnabled) enabledCount++;
                        else disabledCount++;
                    }
                }
                catch (Exception ex)
                {
                    Log($"[MODS ERROR] {mod.DisplayName}: {ex.Message}");
                }
            }

            if (enabledCount > 0 || disabledCount > 0)
            {
                Log(_loc.Get("log_mods_applied", enabledCount, disabledCount));
            }
            else
            {
                Log(_loc["log_mods_unchanged"]);
            }

            LoadModsList();
        }

        private void BtnAddMod_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = _loc["mods_add_dialog_title"],
                Filter = "Minecraft Mods (*.jar)|*.jar",
                Multiselect = true
            };

            if (dlg.ShowDialog(this) != true) return;

            string modsDir = GetModsDirectory();
            int added = 0;
            foreach (string srcFile in dlg.FileNames)
            {
                try
                {
                    string dest = System.IO.Path.Combine(modsDir, System.IO.Path.GetFileName(srcFile));
                    File.Copy(srcFile, dest, overwrite: true);
                    added++;
                }
                catch (Exception ex)
                {
                    Log($"[MODS ERROR] {ex.Message}");
                }
            }

            if (added > 0)
            {
                Log(_loc.Get("log_mods_added", added));
                LoadModsList();
            }
        }

        private void BtnOpenModsTab_Click(object sender, RoutedEventArgs e)
        {
            string modsDir = GetModsDirectory();
            Process.Start(new ProcessStartInfo("explorer.exe", modsDir) { UseShellExecute = true });
        }

        private void BtnTabPack_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            _currentTab = "pack";
            UpdateNewsDisplay();
        }

        private void BtnTabLauncher_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            _currentTab = "launcher";
            UpdateNewsDisplay();
        }

        private void BtnTabMods_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            _currentTab = "mods";
            UpdateNewsDisplay();
        }

        private void BtnRefreshNews_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTab == "mods")
            {
                LoadModsList();
                return;
            }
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
            SoundEffectService.PlayThemeClick();
            var settingsWin = new SettingsWindow(_settings)
            {
                Owner = this
            };
            settingsWin.SettingsUpdated += () =>
            {
                TxtRamHint.Text = $"{_settings.RamMb} MB";
                UpdateThemeDisplay(ThemeManager.CurrentTheme);
                RefreshTelemetry();
                Log(_loc.Get("log_settings_updated", SettingsManager.GetActiveMinecraftPath(_settings)));
            };
            settingsWin.ShowDialog();
        }

        private void BtnToolbox_Click(object sender, RoutedEventArgs e) => OpenToolbox("worlds");
        private void BtnQuickProfiles_Click(object sender, RoutedEventArgs e) => OpenToolbox("profiles");

        private void OpenToolbox(string initialTab)
        {
            string mcDir = SettingsManager.GetActiveMinecraftPath(_settings);
            var win = new ToolboxWindow(mcDir, Log, initialTab) { Owner = this };
            win.ProfileSelected += prof =>
            {
                TxtNickname.Text = prof.Nickname;
                _settings.LastNickname = prof.Nickname;
                _settings.AuthMode = prof.AuthMode;
                _settings.IsPirate = prof.AuthMode == "pirate";
                SettingsManager.SaveSettings(_settings);
                UpdateAuthModeDisplay();
                UpdateAvatarPreview();
                UpdatePlaytimeDisplay();
                Log(_loc.Get("log_profile_switched", prof.Nickname, prof.AuthMode));
            };
            win.ShowDialog();
        }

        private void ServerIp_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            string host = Config.ServerHost.TrimEnd('.');
            try
            {
                Clipboard.SetText(host);
                TxtServerHost.Text = _loc["server_ip_copied"];
                var restore = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                restore.Tick += (_, _) =>
                {
                    restore.Stop();
                    TxtServerHost.Text = host;
                };
                restore.Start();
            }
            catch { }
        }

        private void BtnExportLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string path = LogExporterService.ExportDiagnosticLog(_settings, string.Join("\n", _logHistory));
                Log(_loc.Get("log_diag_exported", path));
            }
            catch (Exception ex)
            {
                Log(_loc.Get("log_export_error", ex.Message));
            }
        }

        private void BtnLogFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                _logLevelFilter = tag;
                UpdateLogFilterButtons();
                RebuildFilteredConsoleText();
            }
        }

        private void UpdateLogFilterButtons()
        {
            if (BtnLogAll == null) return;
            SetTabButtonStyle(BtnLogAll, _logLevelFilter == "ALL");
            SetTabButtonStyle(BtnLogMc, _logLevelFilter == "MC");
            SetTabButtonStyle(BtnLogSys, _logLevelFilter == "SYS");
            SetTabButtonStyle(BtnLogErr, _logLevelFilter == "ERR");
        }

        private void TxtLogSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            TxtLogSearchHint.Visibility = string.IsNullOrEmpty(TxtLogSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            RebuildFilteredConsoleText();
        }

        private bool MatchesLogFilter(string line)
        {
            if (_logLevelFilter == "MC" && !line.Contains("[MC]", StringComparison.OrdinalIgnoreCase)) return false;
            if (_logLevelFilter == "SYS" && line.Contains("[MC]", StringComparison.OrdinalIgnoreCase)) return false;
            if (_logLevelFilter == "ERR" &&
                !line.Contains("ERROR", StringComparison.OrdinalIgnoreCase) &&
                !line.Contains("CRASH", StringComparison.OrdinalIgnoreCase) &&
                !line.Contains("WARN", StringComparison.OrdinalIgnoreCase) &&
                !line.Contains("⛔", StringComparison.Ordinal)) return false;

            string q = (TxtLogSearch?.Text ?? "").Trim();
            if (!string.IsNullOrEmpty(q) && !line.Contains(q, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        private void RebuildFilteredConsoleText()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var line in _logHistory)
            {
                if (MatchesLogFilter(line)) sb.AppendLine(line);
            }
            TxtConsoleLog.Text = sb.ToString();
            if (ChkAutoScroll.IsChecked == true) TxtConsoleLog.ScrollToEnd();
        }

        private void TxtTerminalCmd_TextChanged(object sender, TextChangedEventArgs e)
        {
            TxtTerminalCmdHint.Visibility = string.IsNullOrEmpty(TxtTerminalCmd.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void TxtTerminalCmd_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            string raw = TxtTerminalCmd.Text.Trim();
            TxtTerminalCmd.Clear();
            if (string.IsNullOrEmpty(raw)) return;

            Log($"> {raw}");
            var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts[0].ToLowerInvariant();
            string arg = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";

            switch (cmd)
            {
                case "help":
                case "?":
                    Log(_loc["cli_help"]);
                    break;
                case "clear":
                case "cls":
                    _logHistory.Clear();
                    TxtConsoleLog.Clear();
                    break;
                case "status":
                case "ping":
                    Log(_loc.Get("cli_ping", Config.ServerHost.TrimEnd('.')));
                    await RefreshServerStatusAsync();
                    Log(_loc.Get("cli_status", TxtServerHost.Text, TxtServerOnline.Text));
                    break;
                case "diag":
                    await DiagnosticsService.RunDiagnosticsAsync(_settings, Log);
                    break;
                case "ac":
                case "anticheat":
                    BtnAntiCheat_Click(this, new RoutedEventArgs());
                    break;
                case "tools":
                case "toolbox":
                    BtnToolbox_Click(this, new RoutedEventArgs());
                    break;
                case "shots":
                case "screenshots":
                    BtnScreenshots_Click(this, new RoutedEventArgs());
                    break;
                case "egg":
                case "easteregg":
                    TriggerRandomEasterEgg();
                    break;
                case "cave":
                case "lemon":
                    StopActiveEasterEgg();
                    if (_rng.Next(2) == 0) StartRetroCrtGlitchEasterEgg();
                    else StartCaveCombustibleLemonEasterEgg();
                    break;
                case "blackmesa":
                case "bm":
                    StopActiveEasterEgg();
                    StartCaveBlackMesaAlertEasterEgg();
                    break;
                case "mods":
                    _currentTab = "mods";
                    UpdateNewsDisplay();
                    Log(_loc.Get("cli_mods_opened", TxtModsCount.Text));
                    break;
                case "update":
                    Log(_loc.Get("cli_update_check", Config.GitHubRepo));
                    var upd = await UpdateChecker.CheckForUpdatesAsync();
                    if (upd.HasUpdate && !string.IsNullOrEmpty(upd.ReleaseUrl))
                    {
                        Log(_loc.Get("cli_update_found", upd.LatestVersion ?? ""));
                        var dlg = new UpdateDialog(upd, autoStart: _settings.AutoInstallUpdates) { Owner = this };
                        dlg.ShowDialog();
                    }
                    else
                    {
                        Log(_loc.Get("cli_update_latest", Config.CurrentVersion));
                    }
                    break;
                case "theme":
                    if (string.IsNullOrEmpty(arg))
                    {
                        Log(_loc.Get("cli_theme_current", ThemeManager.CurrentTheme));
                    }
                    else
                    {
                        var t = ThemeManager.Parse(arg);
                        ThemeManager.ApplyTheme(t);
                        _settings.Theme = ThemeManager.ToStringName(t);
                        SettingsManager.SaveSettings(_settings);
                        UpdateThemeDisplay(t);
                        Log(_loc.Get("cli_theme_switched", GetThemeLocalizedName(t)));
                    }
                    break;
                case "ram":
                    if (int.TryParse(arg, out int newRam) && newRam >= 1024 && newRam <= 32768)
                    {
                        _settings.RamMb = newRam;
                        SettingsManager.SaveSettings(_settings);
                        TxtRamHint.Text = $"{newRam} MB";
                        Log(_loc.Get("cli_ram_set", newRam));
                    }
                    else
                    {
                        Log(_loc.Get("cli_ram_usage", _settings.RamMb));
                    }
                    break;
                case "eco":
                    bool ecoVal = arg == "on" || arg == "1" || arg == "true";
                    _settings.EcoMode = ecoVal;
                    SettingsManager.SaveSettings(_settings);
                    UpdateThemeDisplay(ThemeManager.CurrentTheme);
                    RefreshTelemetry();
                    Log(ecoVal ? _loc["cli_eco_on"] : _loc["cli_eco_off"]);
                    break;
                case "version":
                    Log($"[CLI] Aperture Science LauncherC v{Config.CurrentVersion} OMEGA (.NET 10 WPF) | Minecraft {Config.MinecraftVersion} NeoForge");
                    break;
                case "cake":
                    Log(_loc["cli_cake"]);
                    StartFloatingCakeEasterEgg();
                    break;
                default:
                    Log(_loc.Get("cli_unknown", cmd));
                    break;
            }
        }

        private void BtnScreenshots_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            string mcDir = SettingsManager.GetActiveMinecraftPath(_settings);
            var win = new ScreenshotsWindow(mcDir) { Owner = this };
            win.ShowDialog();
        }

        private void BtnAntiCheat_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            var win = new AntiCheatWindow(_settings, Log) { Owner = this };
            win.ModsCleaned += () =>
            {
                if (_currentTab == "mods") LoadModsList();
            };
            win.ShowDialog();
        }

        private async void BtnDiagnostics_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            BtnDiagnostics.IsEnabled = false;
            try
            {
                await DiagnosticsService.RunDiagnosticsAsync(_settings, Log);
            }
            finally
            {
                BtnDiagnostics.IsEnabled = true;
            }
        }

        private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            try
            {
                if (!string.IsNullOrEmpty(TxtConsoleLog.Text))
                {
                    Clipboard.SetText(TxtConsoleLog.Text);
                    Log(_loc["log_copied"]);
                }
            }
            catch { }
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            _logHistory.Clear();
            TxtConsoleLog.Clear();
        }

        #endregion

        #region Логирование (пакетный буфер без фризов UI)

        private void InitBatchedLogFlusher()
        {
            _logFlushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            _logFlushTimer.Tick += (_, _) => FlushPendingLogs();
            _logFlushTimer.Start();
        }

        public void Log(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            _pendingLogs.Enqueue($"[{timestamp}] {message}");
        }

        private void FlushPendingLogs()
        {
            if (_pendingLogs.IsEmpty) return;

            var sb = new System.Text.StringBuilder();
            int processed = 0;
            while (processed < 250 && _pendingLogs.TryDequeue(out var formatted))
            {
                processed++;
                _logHistory.Add(formatted);
                if (_logHistory.Count > 2000) _logHistory.RemoveAt(0);

                if (MatchesLogFilter(formatted))
                {
                    sb.AppendLine(formatted);
                }
            }

            if (sb.Length > 0)
            {
                if (TxtConsoleLog.Text.Length > 120000)
                {
                    RebuildFilteredConsoleText();
                }
                else
                {
                    TxtConsoleLog.AppendText(sb.ToString());
                }

                if (ChkAutoScroll.IsChecked == true)
                {
                    TxtConsoleLog.ScrollToEnd();
                }
            }
        }

        private void SetStatus(string text, Color dotColor)
        {
            Dispatcher.Invoke(() =>
            {
                var brush = new SolidColorBrush(dotColor);
                brush.Freeze();
                LblStatusText.Text = $"[{text.ToUpperInvariant()}]";
                LblStatusText.Foreground = brush;
                StatusDot.Fill = brush;
            });
        }

        #endregion

        #region Проверка обновлений (2.1.0 Auto-Update)

        private async Task CheckForUpdatesAsync()
        {
            var result = await UpdateChecker.CheckForUpdatesAsync();
            if (result.HasUpdate && !string.IsNullOrEmpty(result.ReleaseUrl))
            {
                Log(_loc.Get("log_update_found", result.LatestVersion ?? "", Config.CurrentVersion));
                Dispatcher.Invoke(() =>
                {
                    var dialog = new UpdateDialog(result, autoStart: _settings.AutoInstallUpdates) { Owner = this };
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

                // 4.5 Античит-проверка на софт, читы, аимбот, X-Ray и инжекторы перед запуском
                Log(_loc["log_ac_preflight"]);
                var acReport = await AntiCheatService.ScanAsync(_settings);
                if (acReport.HasCritical)
                {
                    foreach (var f in acReport.Findings.Where(x => x.Severity == CheatSeverity.Critical))
                    {
                        Log(_loc.Get("log_ac_detected", f.Category, f.Title));
                    }
                    Log(_loc["log_ac_blocked"]);

                    Dispatcher.Invoke(() =>
                    {
                        var acWin = new AntiCheatWindow(_settings, Log) { Owner = this };
                        acWin.ModsCleaned += () =>
                        {
                            if (_currentTab == "mods") LoadModsList();
                        };
                        acWin.ShowDialog();
                    });

                    throw new OperationCanceledException(_loc["err_ac_cancelled"]);
                }
                else
                {
                    Log(_loc.Get("log_ac_passed", acReport.VerificationHash));
                }

                string signedAcReport = AntiCheatService.BuildSignedLauncherReport(
                    acReport,
                    profile.Nickname,
                    profile.Uuid,
                    mcDir);
                Log(_loc.Get("log_ac_signed_ready", acReport.VerificationHash));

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
                _gameSessionStartUtc = DateTime.UtcNow;
                string activeAuthModeStr = authMode switch { AuthMode.Microsoft => "microsoft", AuthMode.Pirate => "pirate", _ => "elyby" };
                ProfileManager.RecordLaunch(profile.Nickname, activeAuthModeStr);
                SetStatus(_loc["status_playing"], Color.FromRgb(0, 162, 255));

                Dispatcher.Invoke(() =>
                {
                    SoundEffectService.PlayLaunchChime();
                    BtnPlay.Content = _loc["btn_in_game"];
                    BtnPlay.IsEnabled = false;
                    LaunchProgressBar.Visibility = Visibility.Collapsed;
                    SyncBackgroundAnimationsState();
                    if (_settings.HideLauncherOnLaunch)
                    {
                        WindowState = WindowState.Minimized;
                    }
                });

                await MinecraftLauncherService.LaunchGameAsync(
                    versionId,
                    mcDir,
                    javaPath,
                    profile,
                    ram,
                    _settings.JvmArguments,
                    Log,
                    signedAcReport: signedAcReport,
                    onGameExited: exitCode =>
                    {
                        _isGameRunning = false;
                        double elapsedMins = (DateTime.UtcNow - _gameSessionStartUtc).TotalMinutes;
                        ProfileManager.RecordSessionMinutes(profile.Nickname, activeAuthModeStr, elapsedMins);
                        if (exitCode != 0)
                        {
                            DiagnosticsService.AnalyzeCrash(mcDir, exitCode, Log);
                        }
                        Dispatcher.Invoke(() =>
                        {
                            BtnPlay.IsEnabled = true;
                            BtnPlay.Content = _loc["play"];
                            SetStatus(_loc["status_ready"], Color.FromRgb(34, 197, 94));
                            UpdatePlaytimeDisplay();
                            SyncBackgroundAnimationsState();
                            if (_settings.HideLauncherOnLaunch && WindowState == WindowState.Minimized)
                            {
                                WindowState = WindowState.Normal;
                                Activate();
                            }
                        });
                        DiscordRpcManager.Instance.UpdateStatus(_loc["status_in_launcher"], "Aperture Science Development Center");
                    },
                    autoJoinServer: _settings.AutoJoinServer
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
