using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LauncherC.Core
{
    public enum AppTheme
    {
        Modern,
        Retro,
        NewYear,
        Changed
    }

    /// <summary>
    /// Менеджер тем оформления для LauncherC.
    /// Поддерживает:
    /// 1. «Современная» (Aperture Modern 2.0 hi-tech: глубокий тёмный фон и неоновые синие акценты, логотип logo_m.png).
    /// 2. «Ретро 1973» (Aperture 1973 Terminal в стиле v1.2 с CRT-сканлайнами и логотипом logo_1973.png).
    /// 3. «Новогодняя» (New Year Edition: зимняя палитра, ледяные акценты, снегопад; по умолчанию с 1.12 по 10.01).
    /// 4. «Changed» (Dark Latex Lab: тёмный латекс, контрастный белый, уникальный латексный ползунок, логотип logo_m.png).
    /// </summary>
    public static class ThemeManager
    {
        public static AppTheme CurrentTheme { get; private set; } = AppTheme.Modern;
        public static string CurrentCursorStyle { get; private set; } = "auto";
        public static string CurrentChangedAccentHex { get; private set; } = "#F4F4F5";
        public static bool IsChangedPawActive => CurrentTheme == AppTheme.Changed && CurrentCursorStyle == "auto";
        public static bool HasPressedCursor => CurrentCursorStyle == "auto";

        public static event Action<AppTheme>? ThemeChanged;

        private static readonly Dictionary<string, Cursor> _cursorCache = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Возвращает true, если текущая дата попадает в новогодний сезон (с 1 декабря по 10 января включительно).
        /// </summary>
        public static bool IsNewYearSeason(DateTime? now = null)
        {
            var date = now ?? DateTime.Now;
            return (date.Month == 12 && date.Day >= 1) || (date.Month == 1 && date.Day <= 10);
        }

        /// <summary>
        /// Применяет тему (Modern, Retro, NewYear или Changed) ко всем ресурсам приложения на лету.
        /// </summary>
        public static void ApplyTheme(AppTheme theme)
        {
            CurrentTheme = theme;
            var res = Application.Current.Resources;

            if (theme == AppTheme.Retro)
            {
                // ===== РЕТРО ТЕМА (1.2 / 1973 CRT TERMINAL) =====
                res["BrushWindowBg"] = FrozenBrush(0x1B, 0x10, 0x07);
                res["BrushCardBg"] = FrozenBrush(0xC6, 0x2A, 0x19, 0x0C);
                res["BrushConsoleBg"] = FrozenBrush(0xB4, 0x14, 0x0B, 0x04);
                res["BrushBorder"] = FrozenBrush(0x4A, 0x2E, 0x14);
                res["BrushWindowBorder"] = FrozenBrush(0xD4, 0xAF, 0x37);

                res["BrushAccent"] = FrozenBrush(0xD4, 0xAF, 0x37);
                res["BrushAccentHover"] = FrozenBrush(0xE5, 0xC4, 0x58);
                res["BrushAccentPressed"] = FrozenBrush(0xB8, 0x93, 0x26);
                res["BrushAccentText"] = FrozenBrush(0x1B, 0x10, 0x07);

                res["BrushTextPrimary"] = FrozenBrush(0xF5, 0xEC, 0xDF);
                res["BrushTextSecondary"] = FrozenBrush(0xC8, 0xB6, 0x9E);
                res["BrushTextAccent"] = FrozenBrush(0xD4, 0xAF, 0x37);

                res["BrushBtnNormalBg"] = FrozenBrush(0x34, 0x1F, 0x0E);
                res["BrushBtnNormalHover"] = FrozenBrush(0x48, 0x2C, 0x15);
                res["BrushBtnNormalBorder"] = FrozenBrush(0x56, 0x37, 0x18);

                res["BrushPlayBtnBg"] = FrozenBrush(0x3D, 0x25, 0x10);
                res["BrushPlayBtnText"] = FrozenBrush(0xF5, 0xEC, 0xDF);
                res["BrushPlayBtnBorder"] = FrozenBrush(0xD4, 0xAF, 0x37);

                res["FontFamilyMain"] = new FontFamily("Consolas");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(0);
                res["CornerRadiusButton"] = new CornerRadius(0);
                res["CornerRadiusThumb"] = new CornerRadius(0);

                res["BrushScrollTrack"] = FrozenBrush(0x14, 0x0B, 0x04);
                res["BrushScrollThumb"] = FrozenBrush(0x8B, 0x5A, 0x2B);
                res["BrushScrollThumbHover"] = FrozenBrush(0xD4, 0xAF, 0x37);

                if (Application.Current?.TryFindResource("RetroSliderStyle") is Style retroSlider)
                {
                    res["ThemedSliderStyle"] = retroSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Visible;
                res["RetroBannerVisibility"] = Visibility.Visible;
                res["ModernBackdropVisibility"] = Visibility.Collapsed;
                res["NewYearBannerVisibility"] = Visibility.Collapsed;
                res["ThemeBannerVisibility"] = Visibility.Visible;
                res["ChangedDecorVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "TERMINAL 1973 (v1.2)";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/logo_1973.png");
            }
            else if (theme == AppTheme.NewYear)
            {
                // ===== НОВОГОДНЯЯ ТЕМА (WINTER / NEW YEAR EDITION) =====
                res["BrushWindowBg"] = FrozenBrush(0x0A, 0x15, 0x26);
                res["BrushCardBg"] = FrozenBrush(0xC8, 0x11, 0x22, 0x3B);
                res["BrushConsoleBg"] = FrozenBrush(0xB4, 0x07, 0x0F, 0x1C);
                res["BrushBorder"] = FrozenBrush(0x25, 0x46, 0x70);
                res["BrushWindowBorder"] = FrozenBrush(0x70, 0xD6, 0xFF);

                res["BrushAccent"] = FrozenBrush(0x5C, 0xE1, 0xE6);
                res["BrushAccentHover"] = FrozenBrush(0x8C, 0xEE, 0xF2);
                res["BrushAccentPressed"] = FrozenBrush(0x35, 0xB8, 0xBE);
                res["BrushAccentText"] = FrozenBrush(0x07, 0x12, 0x20);

                res["BrushTextPrimary"] = FrozenBrush(0xF1, 0xF8, 0xFF);
                res["BrushTextSecondary"] = FrozenBrush(0x9A, 0xBA, 0xDC);
                res["BrushTextAccent"] = FrozenBrush(0xFF, 0xD1, 0x66);

                res["BrushBtnNormalBg"] = FrozenBrush(0x16, 0x2D, 0x4C);
                res["BrushBtnNormalHover"] = FrozenBrush(0x20, 0x3F, 0x69);
                res["BrushBtnNormalBorder"] = FrozenBrush(0x32, 0x5A, 0x8C);

                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0xD6, 0x28, 0x28),
                    Color.FromRgb(0xF7, 0x7F, 0x00),
                    new Point(0, 0), new Point(1, 1));
                playGrad.Freeze();
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = FrozenBrush(0xFF, 0xFF, 0xFF);
                res["BrushPlayBtnBorder"] = FrozenBrush(0xFF, 0xD1, 0x66);

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = FrozenBrush(0x07, 0x0F, 0x1C);
                res["BrushScrollThumb"] = FrozenBrush(0x28, 0x4E, 0x7A);
                res["BrushScrollThumbHover"] = FrozenBrush(0x70, 0xD6, 0xFF);

                if (Application.Current?.TryFindResource("ModernSliderStyle") is Style modernSlider)
                {
                    res["ThemedSliderStyle"] = modernSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ModernBackdropVisibility"] = Visibility.Collapsed;
                res["NewYearBannerVisibility"] = Visibility.Visible;
                res["ThemeBannerVisibility"] = Visibility.Collapsed;
                res["ChangedDecorVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "❄ NEW YEAR EDITION";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
            }
            else if (theme == AppTheme.Changed)
            {
                // ===== ТЕМА CHANGED (DARK LATEX LAB + КАСТОМНЫЙ ЦВЕТ АКЦЕНТА) =====
                Color accent = ParseHexColor(CurrentChangedAccentHex, Color.FromRgb(0xF4, 0xF4, 0xF5));
                Color accentHover = AdjustBrightness(accent, 1.15);
                Color accentPressed = AdjustBrightness(accent, 0.80);

                res["BrushWindowBg"] = FrozenBrush(0x09, 0x09, 0x0B);     // Глубокий тёмный латекс
                res["BrushCardBg"] = FrozenBrush(0xC6, 0x12, 0x12, 0x16); // Полупрозрачные матовые панели лаборатории
                res["BrushConsoleBg"] = FrozenBrush(0xAE, 0x05, 0x05, 0x07); // Полупрозрачный угольный терминал
                res["BrushBorder"] = FrozenBrush(0x27, 0x27, 0x2E);       // Графитовая окантовка
                res["BrushWindowBorder"] = FrozenBrush(accent);           // Выбранный акцентный цвет

                res["BrushAccent"] = FrozenBrush(accent);
                res["BrushAccentHover"] = FrozenBrush(accentHover);
                res["BrushAccentPressed"] = FrozenBrush(accentPressed);
                res["BrushAccentText"] = FrozenBrush(0x09, 0x09, 0x0B);

                res["BrushTextPrimary"] = FrozenBrush(0xFA, 0xFA, 0xFA);
                res["BrushTextSecondary"] = FrozenBrush(0xA1, 0xA1, 0xAA);
                res["BrushTextAccent"] = FrozenBrush(accent);

                res["BrushBtnNormalBg"] = FrozenBrush(0x18, 0x18, 0x1D);
                res["BrushBtnNormalHover"] = FrozenBrush(0x26, 0x26, 0x2E);
                res["BrushBtnNormalBorder"] = FrozenBrush(0x3F, 0x3F, 0x46);

                // Кнопка PLAY в стиле тёмного латекса с контрастной акцентной окантовкой
                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0x20, 0x20, 0x26),
                    Color.FromRgb(0x0B, 0x0B, 0x0E),
                    new Point(0, 0), new Point(1, 1));
                playGrad.Freeze();
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = FrozenBrush(0xFF, 0xFF, 0xFF);
                res["BrushPlayBtnBorder"] = FrozenBrush(accent);

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = FrozenBrush(0x05, 0x05, 0x07);
                res["BrushScrollThumb"] = FrozenBrush(0x32, 0x32, 0x3A);
                res["BrushScrollThumbHover"] = FrozenBrush(accent);

                if (Application.Current?.TryFindResource("ChangedSliderStyle") is Style changedSlider)
                {
                    res["ThemedSliderStyle"] = changedSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ModernBackdropVisibility"] = Visibility.Collapsed;
                res["NewYearBannerVisibility"] = Visibility.Collapsed;
                res["ThemeBannerVisibility"] = Visibility.Visible;
                res["ChangedDecorVisibility"] = Visibility.Visible;
                res["ThemeTitleBadge"] = "CHANGED // DARK LATEX";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/logo_m.png");
            }
            else
            {
                // ===== СОВРЕМЕННАЯ ТЕМА (MODERN HI-TECH APERTURE BLUE) =====
                res["BrushWindowBg"] = FrozenBrush(0x0B, 0x10, 0x18);
                res["BrushCardBg"] = FrozenBrush(0xC6, 0x12, 0x19, 0x26);
                res["BrushConsoleBg"] = FrozenBrush(0xB4, 0x08, 0x0C, 0x13);
                res["BrushBorder"] = FrozenBrush(0x1E, 0x2B, 0x40);
                res["BrushWindowBorder"] = FrozenBrush(0x38, 0xBD, 0xF8); // Aperture Blue

                res["BrushAccent"] = FrozenBrush(0x38, 0xBD, 0xF8);
                res["BrushAccentHover"] = FrozenBrush(0x60, 0xCD, 0xFA);
                res["BrushAccentPressed"] = FrozenBrush(0x02, 0x84, 0xC7);
                res["BrushAccentText"] = FrozenBrush(0x08, 0x0E, 0x17);

                res["BrushTextPrimary"] = FrozenBrush(0xF8, 0xFA, 0xFC);
                res["BrushTextSecondary"] = FrozenBrush(0x94, 0xA3, 0xB8);
                res["BrushTextAccent"] = FrozenBrush(0x38, 0xBD, 0xF8);

                res["BrushBtnNormalBg"] = FrozenBrush(0x16, 0x20, 0x30);
                res["BrushBtnNormalHover"] = FrozenBrush(0x1F, 0x2D, 0x44);
                res["BrushBtnNormalBorder"] = FrozenBrush(0x28, 0x3A, 0x56);

                // Кнопка PLAY в современном синем стиле с градиентом
                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0x0E, 0xA5, 0xE9),
                    Color.FromRgb(0x25, 0x63, 0xEB),
                    new Point(0, 0), new Point(1, 1));
                playGrad.Freeze();
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = FrozenBrush(0xFF, 0xFF, 0xFF);
                res["BrushPlayBtnBorder"] = FrozenBrush(0x7D, 0xD3, 0xFC);

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = FrozenBrush(0x08, 0x0C, 0x13);
                res["BrushScrollThumb"] = FrozenBrush(0x24, 0x36, 0x52);
                res["BrushScrollThumbHover"] = FrozenBrush(0x38, 0xBD, 0xF8);

                if (Application.Current?.TryFindResource("ModernSliderStyle") is Style modernSlider)
                {
                    res["ThemedSliderStyle"] = modernSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ModernBackdropVisibility"] = Visibility.Visible;
                res["NewYearBannerVisibility"] = Visibility.Collapsed;
                res["ThemeBannerVisibility"] = Visibility.Visible;
                res["ChangedDecorVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "MODERN 2.1 BLUE";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/logo_m.png");
            }

            ApplyCursorStyle(CurrentCursorStyle);
            ThemeChanged?.Invoke(CurrentTheme);
        }

        /// <summary>
        /// Применяет выбранный стиль курсора ("auto", "portal", "emerald", "crimson", "amethyst", "thunder", "cyber", "gold", "matrix").
        /// При "auto" используется курсор текущей активной темы.
        /// </summary>
        public static void ApplyCursorStyle(string? style)
        {
            string normalized = NormalizeCursorStyle(style);
            CurrentCursorStyle = normalized;

            var res = Application.Current?.Resources;
            if (res == null) return;

            string prefix = normalized == "auto"
                ? ToStringName(CurrentTheme)
                : normalized;

            if (prefix == "changed")
            {
                Color accent = ParseHexColor(CurrentChangedAccentHex, Color.FromRgb(0xF4, 0xF4, 0xF5));
                res["ThemeCursor"] = LoadTintedCursor("pack://application:,,,/Assets/Cursors/changed_normal.cur", accent, Cursors.Arrow);
                res["ThemeCursorHand"] = LoadTintedCursor("pack://application:,,,/Assets/Cursors/changed_hand.cur", accent, Cursors.Hand);
            }
            else
            {
                res["ThemeCursor"] = LoadCursor($"pack://application:,,,/Assets/Cursors/{prefix}_normal.cur", Cursors.Arrow);
                res["ThemeCursorHand"] = LoadCursor($"pack://application:,,,/Assets/Cursors/{prefix}_hand.cur", Cursors.Hand);
            }
        }

        public static string NormalizeCursorStyle(string? style)
        {
            if (string.IsNullOrWhiteSpace(style)) return "auto";
            return style.Trim().ToLowerInvariant() switch
            {
                "portal" => "portal",
                "emerald" => "emerald",
                "crimson" => "crimson",
                "amethyst" => "amethyst",
                "thunder" => "thunder",
                "cyber" => "cyber",
                "gold" => "gold",
                "matrix" => "matrix",
                _ => "auto"
            };
        }

        public static Cursor GetChangedPressedCursor()
        {
            Color accent = ParseHexColor(CurrentChangedAccentHex, Color.FromRgb(0xF4, 0xF4, 0xF5));
            return LoadTintedCursor("pack://application:,,,/Assets/Cursors/changed_pressed.cur", accent, Cursors.Hand);
        }

        public static Cursor? GetActivePressedCursor()
        {
            if (CurrentCursorStyle == "portal")
                return LoadCursor("pack://application:,,,/Assets/Cursors/portal_pressed.cur", Cursors.Hand);
            if (CurrentCursorStyle != "auto") return null;
            return CurrentTheme switch
            {
                AppTheme.Changed => GetChangedPressedCursor(),
                AppTheme.NewYear => LoadCursor("pack://application:,,,/Assets/Cursors/newyear_pressed.cur", Cursors.Hand),
                AppTheme.Retro => LoadCursor("pack://application:,,,/Assets/Cursors/retro_pressed.cur", Cursors.Hand),
                _ => LoadCursor("pack://application:,,,/Assets/Cursors/modern_pressed.cur", Cursors.Hand)
            };
        }

        /// <summary>
        /// Задаёт пользовательский акцентный цвет для темы Changed и мгновенно обновляет её, если она активна.
        /// </summary>
        public static void SetChangedAccentColor(string? hex)
        {
            string clean = string.IsNullOrWhiteSpace(hex) ? "#F4F4F5" : hex.Trim().ToUpperInvariant();
            if (!clean.StartsWith('#')) clean = "#" + clean;
            CurrentChangedAccentHex = clean;

            if (CurrentTheme == AppTheme.Changed)
            {
                ApplyTheme(AppTheme.Changed);
            }
        }

        private static Color ParseHexColor(string? hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex) is Color c)
                {
                    return c;
                }
            }
            catch { }
            return fallback;
        }

        private static Color AdjustBrightness(Color c, double factor)
        {
            byte r = (byte)Math.Clamp((int)(c.R * factor), 0, 255);
            byte g = (byte)Math.Clamp((int)(c.G * factor), 0, 255);
            byte b = (byte)Math.Clamp((int)(c.B * factor), 0, 255);
            return Color.FromRgb(r, g, b);
        }

        /// <summary>
        /// Циклически переключает тему (Modern -> Retro -> NewYear -> Changed -> Modern).
        /// </summary>
        public static AppTheme ToggleTheme()
        {
            var target = CurrentTheme switch
            {
                AppTheme.Modern => AppTheme.Retro,
                AppTheme.Retro => AppTheme.NewYear,
                AppTheme.NewYear => AppTheme.Changed,
                _ => AppTheme.Modern
            };
            ApplyTheme(target);
            return target;
        }

        /// <summary>
        /// Парсит строковое название темы ("modern", "retro", "newyear", "changed" или "auto").
        /// </summary>
        public static AppTheme Parse(string? name)
        {
            if (string.IsNullOrWhiteSpace(name) || string.Equals(name, "auto", StringComparison.OrdinalIgnoreCase))
            {
                return IsNewYearSeason() ? AppTheme.NewYear : AppTheme.Modern;
            }
            if (string.Equals(name, "retro", StringComparison.OrdinalIgnoreCase))
            {
                return AppTheme.Retro;
            }
            if (string.Equals(name, "newyear", StringComparison.OrdinalIgnoreCase))
            {
                return AppTheme.NewYear;
            }
            if (string.Equals(name, "changed", StringComparison.OrdinalIgnoreCase))
            {
                return AppTheme.Changed;
            }
            return AppTheme.Modern;
        }

        public static string ToStringName(AppTheme theme)
        {
            return theme switch
            {
                AppTheme.Retro => "retro",
                AppTheme.NewYear => "newyear",
                AppTheme.Changed => "changed",
                _ => "modern"
            };
        }

        private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush FrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static SolidColorBrush FrozenBrush(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        private static ImageSource LoadImageSource(string packUri)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(packUri, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private static Cursor LoadCursor(string packUri, Cursor fallback)
        {
            if (_cursorCache.TryGetValue(packUri, out var cached))
            {
                return cached;
            }

            try
            {
                var streamInfo = Application.GetResourceStream(new Uri(packUri, UriKind.Absolute));
                if (streamInfo?.Stream != null)
                {
                    using var stream = streamInfo.Stream;
                    var cursor = new Cursor(stream);
                    _cursorCache[packUri] = cursor;
                    return cursor;
                }
            }
            catch
            {
                // Fallback to default system cursor if resource fails to load
            }

            return fallback;
        }

        /// <summary>
        /// Загружает 32-битный BGRA .cur-ресурс и перекрашивает его светлые пиксели (контур и подушечки лапки)
        /// в выбранный акцентный цвет, сохраняя тёмный латекс нетронутым.
        /// </summary>
        private static Cursor LoadTintedCursor(string packUri, Color accent, Cursor fallback)
        {
            string cacheKey = $"{packUri}|#{accent.R:X2}{accent.G:X2}{accent.B:X2}";
            if (_cursorCache.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            try
            {
                var streamInfo = Application.GetResourceStream(new Uri(packUri, UriKind.Absolute));
                if (streamInfo?.Stream != null)
                {
                    using var src = streamInfo.Stream;
                    using var ms = new System.IO.MemoryStream();
                    src.CopyTo(ms);
                    byte[] data = ms.ToArray();

                    // Проверка стандартного 32x32 32-bit BGRA CUR (6 + 16 + 40 = 62 байта заголовка, 4096 байт пикселей)
                    if (data.Length >= 62 + 4096 && data[2] == 2 && data[22] == 40 && data[36] == 32)
                    {
                        for (int i = 62; i < 62 + 4096; i += 4)
                        {
                            byte a = data[i + 3];
                            if (a == 0) continue;

                            int lum = (data[i] + data[i + 1] + data[i + 2]) / 3;
                            if (lum > 48)
                            {
                                double factor = lum / 255.0;
                                data[i] = (byte)Math.Clamp((int)(accent.B * factor), 0, 255);     // B
                                data[i + 1] = (byte)Math.Clamp((int)(accent.G * factor), 0, 255); // G
                                data[i + 2] = (byte)Math.Clamp((int)(accent.R * factor), 0, 255); // R
                            }
                        }
                    }

                    using var tintedStream = new System.IO.MemoryStream(data);
                    var cursor = new Cursor(tintedStream);
                    _cursorCache[cacheKey] = cursor;
                    return cursor;
                }
            }
            catch
            {
                // Fallback to untinted cursor
            }

            return LoadCursor(packUri, fallback);
        }
    }
}
