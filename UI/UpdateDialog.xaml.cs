using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using LauncherC.Core;

namespace LauncherC.UI
{
    public partial class UpdateDialog : Window
    {
        private readonly UpdateResult _updateInfo;
        private readonly LocalizationManager _loc = LocalizationManager.Instance;
        private CancellationTokenSource? _cts;
        private bool _isDownloading = false;

        public UpdateDialog(UpdateResult updateInfo, bool autoStart = false)
        {
            InitializeComponent();
            _updateInfo = updateInfo;
            ApplyLocalizationAndData();

            if (autoStart && !string.IsNullOrWhiteSpace(_updateInfo.DownloadUrl))
            {
                Loaded += (_, _) => BtnInstallUpdate_Click(this, new RoutedEventArgs());
            }
        }

        private void ApplyLocalizationAndData()
        {
            TxtTitle.Text = _loc["update_dialog_title"];
            Title = _loc["update_dialog_title"];

            string sizeInfo = _updateInfo.AssetSize > 0
                ? $" ({_updateInfo.AssetSize / (1024.0 * 1024.0):0.0} MB)"
                : "";
            TxtVersionInfo.Text = $"{_updateInfo.LatestVersion}{sizeInfo}  |  v{Config.CurrentVersion}";

            TxtChangelogLabel.Text = _loc["update_changelog_label"];
            TxtReleaseNotes.Text = string.IsNullOrWhiteSpace(_updateInfo.ReleaseNotes)
                ? "—"
                : _updateInfo.ReleaseNotes.Trim();

            BtnInstallUpdate.Content = _loc["update_btn_download"];
            BtnLater.Content = _loc["update_btn_later"];
            BtnManualDownload.Content = _loc["update_btn_manual"];

            if (string.IsNullOrWhiteSpace(_updateInfo.DownloadUrl))
            {
                BtnInstallUpdate.Visibility = Visibility.Collapsed;
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            CancelAndClose();
        }

        private void BtnLater_Click(object sender, RoutedEventArgs e)
        {
            CancelAndClose();
        }

        private void CancelAndClose()
        {
            if (_isDownloading)
            {
                _cts?.Cancel();
                return;
            }
            Close();
        }

        private void BtnManualDownload_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_updateInfo.ReleaseUrl))
            {
                Process.Start(new ProcessStartInfo(_updateInfo.ReleaseUrl) { UseShellExecute = true });
            }
        }

        private async void BtnInstallUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_updateInfo.DownloadUrl) || _isDownloading)
                return;

            _isDownloading = true;
            _cts = new CancellationTokenSource();

            BtnInstallUpdate.IsEnabled = false;
            BtnManualDownload.IsEnabled = false;
            BtnLater.Content = _loc["update_btn_cancel"];
            PanelProgress.Visibility = Visibility.Visible;
            ProgressDownload.Value = 0;

            string tempRoot = AppUpdaterService.GetTempUpdateDirectory();
            string zipPath = Path.Combine(tempRoot, _updateInfo.AssetName ?? "ApertureLauncher_Update.zip");

            try
            {
                var progress = new Progress<(double Percent, long DownloadedBytes, long TotalBytes)>(p =>
                {
                    ProgressDownload.Value = p.Percent;
                    double dlMb = p.DownloadedBytes / (1024.0 * 1024.0);
                    double totalMb = p.TotalBytes / (1024.0 * 1024.0);
                    TxtProgressStatus.Text = _loc.Get("update_downloading", (int)Math.Round(p.Percent), dlMb, totalMb);
                });

                await UpdateChecker.DownloadUpdateAsync(_updateInfo.DownloadUrl, zipPath, progress, _cts.Token);

                BtnLater.IsEnabled = false;
                BtnClose.IsEnabled = false;
                ProgressDownload.IsIndeterminate = true;
                TxtProgressStatus.Text = _loc["update_extracting"];

                await AppUpdaterService.ApplyUpdateAndRestartAsync(zipPath);
            }
            catch (OperationCanceledException)
            {
                ResetUiAfterAbort();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, _loc.Get("update_failed", ex.Message), _loc["title_warning"], MessageBoxButton.OK, MessageBoxImage.Error);
                ResetUiAfterAbort();
            }
        }

        private void ResetUiAfterAbort()
        {
            _isDownloading = false;
            BtnInstallUpdate.IsEnabled = true;
            BtnManualDownload.IsEnabled = true;
            BtnLater.IsEnabled = true;
            BtnClose.IsEnabled = true;
            BtnLater.Content = _loc["update_btn_later"];
            ProgressDownload.IsIndeterminate = false;
            ProgressDownload.Value = 0;
            PanelProgress.Visibility = Visibility.Collapsed;
        }
    }
}
