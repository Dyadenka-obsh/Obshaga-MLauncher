using System;
using System.Windows;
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
        /// Применяет тему (Modern, Retro, NewYear или Changed) ко всем ресурсам приложения на лету.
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
                res["ThemeBannerVisibility"] = Visibility.Visible;
                res["ChangedDecorVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "TERMINAL 1973 (v1.2)";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/logo_1973.png");
            }
            else if (theme == AppTheme.NewYear)
            {
                // ===== НОВОГОДНЯЯ ТЕМА (WINTER / NEW YEAR EDITION) =====
                res["BrushWindowBg"] = new SolidColorBrush(Color.FromRgb(0x0A, 0x15, 0x26));
                res["BrushCardBg"] = new SolidColorBrush(Color.FromRgb(0x11, 0x22, 0x3B));
                res["BrushConsoleBg"] = new SolidColorBrush(Color.FromRgb(0x07, 0x0F, 0x1C));
                res["BrushBorder"] = new SolidColorBrush(Color.FromRgb(0x25, 0x46, 0x70));
                res["BrushWindowBorder"] = new SolidColorBrush(Color.FromRgb(0x70, 0xD6, 0xFF));

                res["BrushAccent"] = new SolidColorBrush(Color.FromRgb(0x5C, 0xE1, 0xE6));
                res["BrushAccentHover"] = new SolidColorBrush(Color.FromRgb(0x8C, 0xEE, 0xF2));
                res["BrushAccentPressed"] = new SolidColorBrush(Color.FromRgb(0x35, 0xB8, 0xBE));
                res["BrushAccentText"] = new SolidColorBrush(Color.FromRgb(0x07, 0x12, 0x20));

                res["BrushTextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF1, 0xF8, 0xFF));
                res["BrushTextSecondary"] = new SolidColorBrush(Color.FromRgb(0x9A, 0xBA, 0xDC));
                res["BrushTextAccent"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x66));

                res["BrushBtnNormalBg"] = new SolidColorBrush(Color.FromRgb(0x16, 0x2D, 0x4C));
                res["BrushBtnNormalHover"] = new SolidColorBrush(Color.FromRgb(0x20, 0x3F, 0x69));
                res["BrushBtnNormalBorder"] = new SolidColorBrush(Color.FromRgb(0x32, 0x5A, 0x8C));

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
                res["ThemeBannerVisibility"] = Visibility.Collapsed;
                res["ChangedDecorVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "❄ NEW YEAR EDITION";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
            }
            else if (theme == AppTheme.Changed)
            {
                // ===== ТЕМА CHANGED (DARK LATEX LAB) =====
                res["BrushWindowBg"] = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B));     // Глубокий тёмный латекс
                res["BrushCardBg"] = new SolidColorBrush(Color.FromRgb(0x12, 0x12, 0x16));       // Матовые панели лаборатории
                res["BrushConsoleBg"] = new SolidColorBrush(Color.FromRgb(0x05, 0x05, 0x07));    // Угольный терминал
                res["BrushBorder"] = new SolidColorBrush(Color.FromRgb(0x27, 0x27, 0x2E));       // Графитовая окантовка
                res["BrushWindowBorder"] = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF5)); // Контрастный белый (маска)

                res["BrushAccent"] = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF5));       // Кристально-белый акцент
                res["BrushAccentHover"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                res["BrushAccentPressed"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xD8));
                res["BrushAccentText"] = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B));

                res["BrushTextPrimary"] = new SolidColorBrush(Color.FromRgb(0xFA, 0xFA, 0xFA));
                res["BrushTextSecondary"] = new SolidColorBrush(Color.FromRgb(0xA1, 0xA1, 0xAA));
                res["BrushTextAccent"] = new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE7));

                res["BrushBtnNormalBg"] = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1D));
                res["BrushBtnNormalHover"] = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x2E));
                res["BrushBtnNormalBorder"] = new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46));

                // Кнопка PLAY в стиле тёмного латекса с контрастной белой окантовкой
                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0x20, 0x20, 0x26),
                    Color.FromRgb(0x0B, 0x0B, 0x0E),
                    new Point(0, 0), new Point(1, 1));
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                res["BrushPlayBtnBorder"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = new SolidColorBrush(Color.FromRgb(0x05, 0x05, 0x07));
                res["BrushScrollThumb"] = new SolidColorBrush(Color.FromRgb(0x32, 0x32, 0x3A));
                res["BrushScrollThumbHover"] = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF5));

                if (Application.Current?.TryFindResource("ChangedSliderStyle") is Style changedSlider)
                {
                    res["ThemedSliderStyle"] = changedSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ThemeBannerVisibility"] = Visibility.Visible;
                res["ChangedDecorVisibility"] = Visibility.Visible;
                res["ThemeTitleBadge"] = "CHANGED // DARK LATEX";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/logo_m.png");
            }
            else
            {
                // ===== СОВРЕМЕННАЯ ТЕМА (MODERN HI-TECH APERTURE BLUE) =====
                res["BrushWindowBg"] = new SolidColorBrush(Color.FromRgb(0x0B, 0x10, 0x18));
                res["BrushCardBg"] = new SolidColorBrush(Color.FromRgb(0x12, 0x19, 0x26));
                res["BrushConsoleBg"] = new SolidColorBrush(Color.FromRgb(0x08, 0x0C, 0x13));
                res["BrushBorder"] = new SolidColorBrush(Color.FromRgb(0x1E, 0x2B, 0x40));
                res["BrushWindowBorder"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8)); // Aperture Blue

                res["BrushAccent"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
                res["BrushAccentHover"] = new SolidColorBrush(Color.FromRgb(0x60, 0xCD, 0xFA));
                res["BrushAccentPressed"] = new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));
                res["BrushAccentText"] = new SolidColorBrush(Color.FromRgb(0x08, 0x0E, 0x17));

                res["BrushTextPrimary"] = new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC));
                res["BrushTextSecondary"] = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
                res["BrushTextAccent"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));

                res["BrushBtnNormalBg"] = new SolidColorBrush(Color.FromRgb(0x16, 0x20, 0x30));
                res["BrushBtnNormalHover"] = new SolidColorBrush(Color.FromRgb(0x1F, 0x2D, 0x44));
                res["BrushBtnNormalBorder"] = new SolidColorBrush(Color.FromRgb(0x28, 0x3A, 0x56));

                // Кнопка PLAY в современном синем стиле с градиентом
                var playGrad = new LinearGradientBrush(
                    Color.FromRgb(0x0E, 0xA5, 0xE9),
                    Color.FromRgb(0x25, 0x63, 0xEB),
                    new Point(0, 0), new Point(1, 1));
                res["BrushPlayBtnBg"] = playGrad;
                res["BrushPlayBtnText"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                res["BrushPlayBtnBorder"] = new SolidColorBrush(Color.FromRgb(0x7D, 0xD3, 0xFC));

                res["FontFamilyMain"] = new FontFamily("Segoe UI");
                res["FontFamilyMono"] = new FontFamily("Consolas");

                res["CornerRadiusWindow"] = new CornerRadius(0);
                res["CornerRadiusCard"] = new CornerRadius(10);
                res["CornerRadiusButton"] = new CornerRadius(6);
                res["CornerRadiusThumb"] = new CornerRadius(4);

                res["BrushScrollTrack"] = new SolidColorBrush(Color.FromRgb(0x08, 0x0C, 0x13));
                res["BrushScrollThumb"] = new SolidColorBrush(Color.FromRgb(0x24, 0x36, 0x52));
                res["BrushScrollThumbHover"] = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));

                if (Application.Current?.TryFindResource("ModernSliderStyle") is Style modernSlider)
                {
                    res["ThemedSliderStyle"] = modernSlider;
                }

                res["ScanlinesVisibility"] = Visibility.Collapsed;
                res["RetroBannerVisibility"] = Visibility.Collapsed;
                res["ThemeBannerVisibility"] = Visibility.Visible;
                res["ChangedDecorVisibility"] = Visibility.Collapsed;
                res["ThemeTitleBadge"] = "MODERN 2.1 BLUE";
                res["LogoImageSource"] = LoadImageSource("pack://application:,,,/Assets/icon.ico");
                res["BannerLogoSource"] = LoadImageSource("pack://application:,,,/Assets/logo_m.png");
            }

            ThemeChanged?.Invoke(CurrentTheme);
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
    }
}
