using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using LauncherC.Core;

namespace LauncherC;

/// <summary>
/// Точка входа приложения. Инициализирует тему оформления (Современная или Ретро) до отображения окон.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Загружаем сохранённую тему и звуки из настроек
        var settings = SettingsManager.LoadSettings();
        SoundEffectService.IsEnabled = settings.UiSoundsEnabled;
        var theme = ThemeManager.Parse(settings.Theme);
        ThemeManager.ApplyTheme(theme);

        // Глобальные звуки на нажатие каждой клавиши клавиатуры и каждой кнопки/чекбокса во всех окнах
        EventManager.RegisterClassHandler(
            typeof(Window),
            UIElement.PreviewKeyDownEvent,
            new KeyEventHandler((_, args) => SoundEffectService.PlayKeyPress(args.Key)));

        EventManager.RegisterClassHandler(
            typeof(ButtonBase),
            ButtonBase.ClickEvent,
            new RoutedEventHandler((_, _) => SoundEffectService.PlayThemeClick()));
    }
}
