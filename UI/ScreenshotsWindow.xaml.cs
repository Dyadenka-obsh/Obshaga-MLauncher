using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LauncherC.Core;

namespace LauncherC.UI
{
    public partial class ScreenshotsWindow : Window
    {
        private readonly string _screenshotsDir;
        private string? _selectedPath;

        public ScreenshotsWindow(string minecraftDir)
        {
            InitializeComponent();
            _screenshotsDir = Path.Combine(minecraftDir, "screenshots");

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

            LoadScreenshots();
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

        private void LoadScreenshots()
        {
            ThumbsPanel.Children.Clear();
            _selectedPath = null;
            ImgPreview.Source = null;
            TxtPreviewInfo.Visibility = Visibility.Collapsed;

            if (!Directory.Exists(_screenshotsDir))
            {
                TxtCount.Text = "(0)";
                TxtEmpty.Visibility = Visibility.Visible;
                BtnCopyImage.IsEnabled = false;
                BtnDelete.IsEnabled = false;
                return;
            }

            var files = Directory.GetFiles(_screenshotsDir)
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                .Select(f => new FileInfo(f))
                .OrderByDescending(fi => fi.LastWriteTimeUtc)
                .Take(100)
                .ToList();

            TxtCount.Text = $"({files.Count})";
            TxtEmpty.Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnCopyImage.IsEnabled = files.Count > 0;
            BtnDelete.IsEnabled = files.Count > 0;

            foreach (var fi in files)
            {
                var rowBtn = new Button
                {
                    Tag = fi.FullName,
                    Margin = new Thickness(0, 0, 0, 6),
                    Padding = new Thickness(6),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Style = (Style)FindResource("GalleryBtn")
                };

                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                try
                {
                    var thumb = LoadBitmapNoLock(fi.FullName, decodeWidth: 72);
                    sp.Children.Add(new Image
                    {
                        Source = thumb,
                        Width = 58,
                        Height = 36,
                        Stretch = Stretch.UniformToFill,
                        Margin = new Thickness(0, 0, 8, 0)
                    });
                }
                catch { }

                var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                meta.Children.Add(new TextBlock
                {
                    Text = fi.Name.Length > 20 ? fi.Name[..20] + "…" : fi.Name,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                });
                meta.Children.Add(new TextBlock
                {
                    Text = fi.LastWriteTime.ToString("dd.MM.yyyy HH:mm"),
                    FontSize = 10,
                    Opacity = 0.65
                });
                sp.Children.Add(meta);
                rowBtn.Content = sp;

                rowBtn.Click += (_, _) =>
                {
                    SoundEffectService.PlayThemeClick();
                    SelectScreenshot(fi.FullName);
                };

                ThumbsPanel.Children.Add(rowBtn);
            }

            if (files.Count > 0)
            {
                SelectScreenshot(files[0].FullName);
            }
        }

        private void SelectScreenshot(string path)
        {
            _selectedPath = path;
            try
            {
                var bmp = LoadBitmapNoLock(path, decodeWidth: 900);
                ImgPreview.Source = bmp;
                var fi = new FileInfo(path);
                TxtPreviewInfo.Text = $"{fi.Name} • {fi.Length / 1024} KB • {fi.LastWriteTime:dd.MM.yyyy HH:mm}";
                TxtPreviewInfo.Visibility = Visibility.Visible;
                TxtFeedback.Text = "";
            }
            catch { }
        }

        private static BitmapImage LoadBitmapNoLock(string path, int decodeWidth)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private void BtnCopyImage_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_selectedPath) || !File.Exists(_selectedPath)) return;
            SoundEffectService.PlayThemeClick();
            try
            {
                var full = LoadBitmapNoLock(_selectedPath, decodeWidth: 0);
                Clipboard.SetImage(full);
                TxtFeedback.Text = "✓ Скопировано в буфер!";
            }
            catch (Exception ex)
            {
                TxtFeedback.Text = $"Ошибка: {ex.Message}";
            }
        }

        private void BtnOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            SoundEffectService.PlayThemeClick();
            if (!Directory.Exists(_screenshotsDir)) Directory.CreateDirectory(_screenshotsDir);
            Process.Start(new ProcessStartInfo("explorer.exe", _screenshotsDir) { UseShellExecute = true });
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_selectedPath) || !File.Exists(_selectedPath)) return;
            SoundEffectService.PlayThemeClick();

            var res = MessageBox.Show(this,
                $"Удалить скриншот {Path.GetFileName(_selectedPath)}?",
                "Удаление",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res == MessageBoxResult.Yes)
            {
                try
                {
                    File.Delete(_selectedPath);
                    LoadScreenshots();
                    TxtFeedback.Text = "🗑 Скриншот удалён";
                }
                catch (Exception ex)
                {
                    TxtFeedback.Text = $"Ошибка: {ex.Message}";
                }
            }
        }
    }
}
