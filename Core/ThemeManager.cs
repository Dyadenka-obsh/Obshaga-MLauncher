using System;
using System.Windows;
using System.Windows.Media;

namespace LauncherC.Core
{
    public enum AppTheme
    {
        Modern,
        Retro,
        NewYear
    }

    /// <summary>
    /// Менеджер тем оформления для LauncherC.
    /// Поддерживает:
    /// 1. Тема №1 — «Современная» (Aperture Modern 2.0 hi-tech).
    /// 2. Тема №2 — «Ретро» (Aperture 1973 Terminal в стиле версии 1.2).
    /// 3. Тема №3 — «Новогодняя» (New Year Edition: зимняя палитра, ледяные акценты и снегопад; по умолчанию с 1.12 по 10.01).
    /// </summary>
    public static class ThemeManager
    {
        public static AppTheme CurrentTheme { get; private set; } = AppTheme.Modern;

        public static event Action<AppTheme>? ThemeChanged;

        /// <summary>
        /// Возвращает true, если текущая дата попадает в новогодний сезон (с 1 декабря по 10 января включительно).
        /// </summary>
        public static bool IsNewYearSeason(DateTime? now = null)
        {
            var date = now ?? DateTime.Now;
            return (date.Month == 12 && date.Day >= 1) || (date.Month == 1 && date.Day <= 10);
        }

        /// <summary>
        /// Применяет тему (Modern, Retro или NewYear) ко всем ресурсам приложения на лету.
        /// </summary>
        public static void ApplyTheme(AppTheme theme)
        {
            CurrentTheme = theme;
            var res = Application.Current.Resources;

            if (theme == AppTheme.Retro)
            {
                // ===== РЕТРО ТЕМА (1.2 / 1973 CRT TERMINAL) =====
                res["BrushWindowBg"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x10, 0x07));
                res["BrushCardBg"] = new SolidColorBrush(Color.FromRgb(0x2A, 0x19, 0x0C));
                res["BrushConsoleBg"] = new SolidColorBrush(Color.FromRgb(0x14, 0x0B, 0x04));
                res["BrushBorder"] = new SolidColorBrush(Color.FromRgb(0x4A, 0x2E, 0x14));
                res["BrushWindowBorder"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xAF, 0x37));

                res["BrushAccent"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xAF, 0x37));
                res["BrushAccentHover"] = new SolidColorBrush(Color.FromRgb(0xE5, 0xC4, 0x58));
                res["BrushAccentPressed"] = new SolidColorBrush(Color.FromRgb(0xB8, 0x93, 0x26));
                res["BrushAccentText"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x10, 0x07));

                res["BrushTextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF5, 0xEC, 0xDF));
                res["BrushTextSecondary"] = new SolidColorBrush(Color.FromRgb(0xC8, 0xB6, 0x9E));
                res["BrushTextAccent"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xAF, 0x37));

                res["BrushBtnNormalBg"] = new SolidColorBrush(Color.FromRgb(0x34, 0x1F, 0x0E));
                res["BrushBtnNormalHover"] = new SolidColorBrush(Color.FromRgb(0x48, 0x2C, 0x15));
                res["BrushBtnNormalBorder"] = new SolidColorBrush(Color.FromRgb(0x56, 0x37, 0x18));

                res["BrushPlayBtnBg"] = new SolidColorBrush(Color.FromRgb(0x3D, 0x25, 0x10));
                res["BrushPlayBtnText"] = new SolidColorBrush(Color.FromRgb(0xF5, 0xEC, 0xDF));
                res["BrushPlayBtnBorder"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xAF, 0x37));

                res["FontFamilyMain"] = new FontFamily("Consolas");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(0);
                res["CornerRadiusButton"] = new CornerRadius(0);
                res["CornerRadiusThumb"] = new CornerRadius(0);

                res["BrushScrollTrack"] = new SolidColorBrush(Color.FromRgb(0x14, 0x0B, 0x04));
                res["BrushScrollThumb"] = new SolidColorBrush(Color.FromRgb(0x8B, 0x5A, 0x2B));
                res["BrushScrollThumbHover"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xAF, 0x37));

                if (Application.Current?.TryFindResource("RetroSliderStyle") is Style retroSlider)
                {
                    res["ThemedSliderStyle"] = retroSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Visible;
                res["RetroBannerVisibility"] = Visibility.Visible;
                res["ThemeTitleBadge"] = "TERMINAL 1973 (v1.2)";
                res["LogoImageSource"] = "Assets/logo_1973.png";
            }
            else if (theme == AppTheme.NewYear)
            {
                // ===== НОВОГОДНЯЯ ТЕМА (WINTER / NEW YEAR EDITION) =====
                res["BrushWindowBg"] = new SolidColorBrush(Color.FromRgb(0x0A, 0x15, 0x26));     // Ночное зимнее небо
                res["BrushCardBg"] = new SolidColorBrush(Color.FromRgb(0x11, 0x22, 0x3B));       // Глубокий ледяной сапфир
                res["BrushConsoleBg"] = new SolidColorBrush(Color.FromRgb(0x07, 0x0F, 0x1C));    // Тёмный морозный фон
                res["BrushBorder"] = new SolidColorBrush(Color.FromRgb(0x25, 0x46, 0x70));       // Морозная рамка
                res["BrushWindowBorder"] = new SolidColorBrush(Color.FromRgb(0x70, 0xD6, 0xFF)); // Ледяное сияние

                res["BrushAccent"] = new SolidColorBrush(Color.FromRgb(0x5C, 0xE1, 0xE6));       // Морозный циан
                res["BrushAccentHover"] = new SolidColorBrush(Color.FromRgb(0x8C, 0xEE, 0xF2));
                res["BrushAccentPressed"] = new SolidColorBrush(Color.FromRgb(0x35, 0xB8, 0xBE));
                res["BrushAccentText"] = new SolidColorBrush(Color.FromRgb(0x07, 0x12, 0x20));

                res["BrushTextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF8, 0xFF));  // Снежно-белый
                res["BrushTextSecondary"] = new SolidColorBrush(Color.FromRgb(0x9A, 0xBA, 0xDC)); // Морозно-голубой
                res["BrushTextAccent"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66));   // Тёплое золото гирлянд

                res["BrushBtnNormalBg"] = new SolidColorBrush(Color.FromRgb(0x16, 0x2D, 0x4C));
                res["BrushBtnNormalHover"] = new SolidColorBrush(Color.FromRgb(0x20, 0x3F, 0x69));
                res["BrushBtnNormalBorder"] = new SolidColorBrush(Color.FromRgb(0x32, 0x5A, 0x8C));

                // Праздничная кнопка PLAY: рубиново-золотой градиент
                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0xD6, 0x28, 0x28),
                    Color.FromRgb(0xF7, 0x7F, 0x00),
                    new Point(0, 0), new Point(1, 1));
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                res["BrushPlayBtnBorder"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66));

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = new SolidColorBrush(Color.FromRgb(0x07, 0x0F, 0x1C));
                res["BrushScrollThumb"] = new SolidColorBrush(Color.FromRgb(0x28, 0x4E, 0x7A));
                res["BrushScrollThumbHover"] = new SolidColorBrush(Color.FromRgb(0x70, 0xD6, 0xFF));

                if (Application.Current?.TryFindResource("ModernSliderStyle") is Style modernSlider)
                {
                    res["ThemedSliderStyle"] = modernSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "❄ NEW YEAR EDITION";
                res["LogoImageSource"] = "Assets/icon.ico";
            }
            else
            {
                // ===== СОВРЕМЕННАЯ ТЕМА (MODERN HI-TECH APERTURE 2.0) =====
                res["BrushWindowBg"] = new SolidColorBrush(Color.FromRgb(0x10, 0x12, 0x16));
                res["BrushCardBg"] = new SolidColorBrush(Color.FromRgb(0x16, 0x18, 0x1F));
                res["BrushConsoleBg"] = new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x14));
                res["BrushBorder"] = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x36));
                res["BrushWindowBorder"] = new SolidColorBrush(Color.FromRgb(0xFF, 0x9A, 0x00));

                res["BrushAccent"] = new SolidColorBrush(Color.FromRgb(0xFF, 0x9A, 0x00));
                res["BrushAccentHover"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xAE, 0x33));
                res["BrushAccentPressed"] = new SolidColorBrush(Color.FromRgb(0xCC, 0x6E, 0x00));
                res["BrushAccentText"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x15));

                res["BrushTextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
                res["BrushTextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
                res["BrushTextAccent"] = new SolidColorBrush(Color.FromRgb(0xFF, 0x9A, 0x00));

                res["BrushBtnNormalBg"] = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x26));
                res["BrushBtnNormalHover"] = new SolidColorBrush(Color.FromRgb(0x26, 0x2D, 0x3B));
                res["BrushBtnNormalBorder"] = new SolidColorBrush(Color.FromRgb(0x2A, 0x30, 0x3D));

                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0xFF, 0x9A, 0x00),
                    Color.FromRgb(0xE6, 0x7E, 0x00),
                    new Point(0, 0), new Point(1, 1));
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x11, 0x15));
                res["BrushPlayBtnBorder"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xAE, 0x33));

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x14));
                res["BrushScrollThumb"] = new SolidColorBrush(Color.FromRgb(0x28, 0x30, 0x40));
                res["BrushScrollThumbHover"] = new SolidColorBrush(Color.FromRgb(0xFF, 0x9A, 0x00));

                if (Application.Current?.TryFindResource("ModernSliderStyle") is Style modernSlider)
                {
                    res["ThemedSliderStyle"] = modernSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "MODERN 2.0";
                res["LogoImageSource"] = "Assets/icon.ico";
            }

            ThemeChanged?.Invoke(CurrentTheme);
        }

        /// <summary>
        /// Циклически переключает тему (Modern -> Retro -> NewYear -> Modern).
        /// </summary>
        public static AppTheme ToggleTheme()
        {
            var target = CurrentTheme switch
            {
                AppTheme.Modern => AppTheme.Retro,
                AppTheme.Retro => AppTheme.NewYear,
                _ => AppTheme.Modern
            };
            ApplyTheme(target);
            return target;
        }

        /// <summary>
        /// Парсит строковое название темы ("modern", "retro", "newyear" или "auto").
        /// При "auto" или пустом значении в период с 1.12 по 10.01 выбирает новогоднюю тему.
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
            return AppTheme.Modern;
        }

        public static string ToStringName(AppTheme theme)
        {
            return theme switch
            {
                AppTheme.Retro => "retro",
                AppTheme.NewYear => "newyear",
                _ => "modern"
            };
        }
    }
}
