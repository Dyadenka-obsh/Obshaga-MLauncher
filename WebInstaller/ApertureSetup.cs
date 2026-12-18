using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Aperture Launcher Web Installer")]
[assembly: AssemblyDescription("One-click installer for Aperture Science Minecraft Launcher (Project OBSHAGA)")]
[assembly: AssemblyProduct("Aperture Launcher")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ApertureWebInstaller
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerForm());
        }
    }

    internal sealed class ReleaseAssetInfo
    {
        public string TagName { get; set; }
        public string DownloadUrl { get; set; }
        public string AssetName { get; set; }
        public long AssetSize { get; set; }
        public bool IsZip { get; set; }
    }

    internal sealed class InstallerForm : Form
    {
        private const string GitHubRepo = "Dyadenka-obsh/Obshaga-MLauncher";
        private const string AppDisplayName = "Aperture Launcher";
        private const string ExeFileName = "LauncherC.exe";

        private static readonly string InstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ApertureLauncher");

        private static readonly Color BgDark = Color.FromArgb(12, 18, 30);
        private static readonly Color CardBg = Color.FromArgb(18, 28, 46);
        private static readonly Color BorderBlue = Color.FromArgb(40, 74, 118);
        private static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        private static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        private static readonly Color SuccessGreen = Color.FromArgb(52, 211, 153);
        private static readonly Color ErrorRed = Color.FromArgb(248, 113, 113);

        private readonly HttpClient _http;
        private CancellationTokenSource _cts;
        private ReleaseAssetInfo _release;

        private Label _lblVersion;
        private Label _lblStatus;
        private Label _lblDetail;
        private GlowProgressBar _progressBar;
        private ModernButton _btnAction;
        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;
        private CheckBox _chkAutoLaunch;

        private bool _isInstalling;
        private bool _isDone;
        private string _installedExePath;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wp, int lp);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        public InstallerForm()
        {
            _http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("ApertureWebInstaller/1.0");
            _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github.v3+json");

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(480, 340);
            BackColor = BgDark;
            DoubleBuffered = true;
            Text = "Установка Aperture Launcher";

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            BuildUi();
            Shown += async (s, e) => await LoadLatestReleaseAsync();
        }

        private void BuildUi()
        {
            // Close button
            var btnClose = new Label
            {
                Text = "✕",
                ForeColor = TextSecondary,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(34, 30),
                Location = new Point(ClientSize.Width - 40, 8),
                Cursor = Cursors.Hand
            };
            btnClose.MouseEnter += (s, e) => { btnClose.BackColor = Color.FromArgb(225, 29, 72); btnClose.ForeColor = Color.White; };
            btnClose.MouseLeave += (s, e) => { btnClose.BackColor = Color.Transparent; btnClose.ForeColor = TextSecondary; };
            btnClose.Click += (s, e) =>
            {
                if (_cts != null) _cts.Cancel();
                Close();
            };
            Controls.Add(btnClose);

            // Title & subtitle
            var lblBadge = new Label
            {
                Text = "APERTURE SCIENCE // PROJECT OBSHAGA",
                ForeColor = AccentCyan,
                BackColor = Color.Transparent,
                Font = new Font("Consolas", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(28, 24)
            };
            Controls.Add(lblBadge);

            var lblTitle = new Label
            {
                Text = "Aperture Launcher",
                ForeColor = TextPrimary,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(26, 44)
            };
            Controls.Add(lblTitle);

            _lblVersion = new Label
            {
                Text = "Проверка последней версии на GitHub...",
                ForeColor = TextSecondary,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(28, 84)
            };
            Controls.Add(_lblVersion);

            // Checkboxes panel
            _chkDesktop = CreateStyledCheckBox("Создать ярлык на рабочем столе", 28, 122, true);
            _chkStartMenu = CreateStyledCheckBox("Добавить в меню «Пуск»", 28, 148, true);
            _chkAutoLaunch = CreateStyledCheckBox("Запустить сразу после установки", 28, 174, true);
            Controls.Add(_chkDesktop);
            Controls.Add(_chkStartMenu);
            Controls.Add(_chkAutoLaunch);

            // Status & detail labels
            _lblStatus = new Label
            {
                Text = "Готово к установке в 1 клик",
                ForeColor = TextPrimary,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Size = new Size(424, 20),
                Location = new Point(28, 212)
            };
            Controls.Add(_lblStatus);

            _lblDetail = new Label
            {
                Text = "Папка установки: " + InstallDir,
                ForeColor = TextSecondary,
                BackColor = Color.Transparent,
                Font = new Font("Consolas", 8f),
                Size = new Size(424, 18),
                Location = new Point(28, 232),
                AutoEllipsis = true
            };
            Controls.Add(_lblDetail);

            // Progress bar
            _progressBar = new GlowProgressBar
            {
                Location = new Point(28, 256),
                Size = new Size(424, 10)
            };
            Controls.Add(_progressBar);

            // Main one-click action button
            _btnAction = new ModernButton
            {
                Text = "УСТАНОВИТЬ И ЗАПУСТИТЬ",
                Location = new Point(28, 280),
                Size = new Size(424, 42),
                Enabled = false
            };
            _btnAction.Click += async (s, e) => await OnActionClickedAsync();
            Controls.Add(_btnAction);

            // Drag window anywhere on background
            MouseDown += DragWindow_MouseDown;
            lblBadge.MouseDown += DragWindow_MouseDown;
            lblTitle.MouseDown += DragWindow_MouseDown;
            _lblVersion.MouseDown += DragWindow_MouseDown;
        }

        private CheckBox CreateStyledCheckBox(string text, int x, int y, bool isChecked)
        {
            return new CheckBox
            {
                Text = text,
                Checked = isChecked,
                ForeColor = TextPrimary,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Location = new Point(x, y),
                Cursor = Cursors.Hand
            };
        }

        private void DragWindow_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Subtle top gradient glow
            using (var grad = new LinearGradientBrush(
                new Rectangle(0, 0, ClientSize.Width, 120),
                Color.FromArgb(40, 56, 189, 248),
                Color.FromArgb(0, 12, 18, 30),
                90f))
            {
                g.FillRectangle(grad, 0, 0, ClientSize.Width, 120);
            }

            // Inner card behind options
            var cardRect = new Rectangle(18, 112, ClientSize.Width - 36, 90);
            using (var path = RoundedRect(cardRect, 8))
            using (var fill = new SolidBrush(CardBg))
            using (var pen = new Pen(BorderBlue, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            // Outer border
            using (var borderPen = new Pen(AccentCyan, 1.5f))
            {
                g.DrawRectangle(borderPen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private async Task LoadLatestReleaseAsync()
        {
            try
            {
                _lblVersion.Text = "Подключение к GitHub Releases...";
                _btnAction.Enabled = false;
                _btnAction.Text = "ПОИСК РЕЛИЗА...";

                string apiUrl = "https://api.github.com/repos/" + GitHubRepo + "/releases/latest";
                string json = await _http.GetStringAsync(apiUrl);

                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = serializer.Deserialize<Dictionary<string, object>>(json);

                string tag = root != null && root.ContainsKey("tag_name")
                    ? Convert.ToString(root["tag_name"])
                    : "latest";

                ReleaseAssetInfo zipAsset = null;
                ReleaseAssetInfo exeAsset = null;

                var assets = root != null && root.ContainsKey("assets") ? root["assets"] as IEnumerable : null;
                if (assets != null)
                {
                    foreach (var item in assets)
                    {
                        var dict = item as IDictionary<string, object>;
                        if (dict == null) continue;

                        string name = dict.ContainsKey("name") ? Convert.ToString(dict["name"]) : "";
                        string url = dict.ContainsKey("browser_download_url") ? Convert.ToString(dict["browser_download_url"]) : "";
                        long size = dict.ContainsKey("size") ? Convert.ToInt64(dict["size"]) : 0;

                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
                            continue;

                        if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && zipAsset == null)
                        {
                            zipAsset = new ReleaseAssetInfo
                            {
                                TagName = tag,
                                AssetName = name,
                                DownloadUrl = url,
                                AssetSize = size,
                                IsZip = true
                            };
                        }
                        else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                                 name.IndexOf("setup", StringComparison.OrdinalIgnoreCase) < 0 &&
                                 name.IndexOf("installer", StringComparison.OrdinalIgnoreCase) < 0 &&
                                 exeAsset == null)
                        {
                            exeAsset = new ReleaseAssetInfo
                            {
                                TagName = tag,
                                AssetName = name,
                                DownloadUrl = url,
                                AssetSize = size,
                                IsZip = false
                            };
                        }
                    }
                }

                _release = zipAsset ?? exeAsset;

                if (_release == null)
                {
                    _lblVersion.Text = "Версия " + tag + " найдена, но архив (.zip) не прикреплён к релизу.";
                    _lblStatus.ForeColor = ErrorRed;
                    _lblStatus.Text = "Не найден файл загрузки в последнем релизе GitHub.";
                    _btnAction.Text = "ПОВТОРИТЬ ПОИСК";
                    _btnAction.Enabled = true;
                    return;
                }

                double sizeMb = _release.AssetSize > 0 ? _release.AssetSize / (1024.0 * 1024.0) : 0;
                _lblVersion.Text = sizeMb > 0
                    ? string.Format("Последняя версия: {0}  •  {1} ({2:0.0} МБ)", _release.TagName, _release.AssetName, sizeMb)
                    : string.Format("Последняя версия: {0}  •  {1}", _release.TagName, _release.AssetName);

                _lblStatus.ForeColor = TextPrimary;
                _lblStatus.Text = "Нажмите кнопку ниже для автоматической установки";
                _btnAction.Text = "УСТАНОВИТЬ И ЗАПУСТИТЬ";
                _btnAction.Enabled = true;
            }
            catch (Exception ex)
            {
                _lblVersion.Text = "Не удалось получить данные с GitHub";
                _lblStatus.ForeColor = ErrorRed;
                _lblStatus.Text = "Ошибка сети: " + ex.Message;
                _btnAction.Text = "ПОВТОРИТЬ";
                _btnAction.Enabled = true;
            }
        }

        private async Task OnActionClickedAsync()
        {
            if (_isInstalling) return;

            if (_isDone && !string.IsNullOrEmpty(_installedExePath) && File.Exists(_installedExePath))
            {
                LaunchInstalledApp();
                Close();
                return;
            }

            if (_release == null)
            {
                await LoadLatestReleaseAsync();
                return;
            }

            await InstallAsync();
        }

        private async Task InstallAsync()
        {
            _isInstalling = true;
            _cts = new CancellationTokenSource();
            SetControlsEnabled(false);

            string tempRoot = Path.Combine(Path.GetTempPath(), "ApertureWebInstall_" + Guid.NewGuid().ToString("N").Substring(0, 8));

            try
            {
                Directory.CreateDirectory(tempRoot);
                string downloadPath = Path.Combine(tempRoot, _release.AssetName);

                // 1. Download from GitHub Releases
                _lblStatus.ForeColor = TextPrimary;
                _lblStatus.Text = "Загрузка " + _release.AssetName + "...";
                _progressBar.Progress = 0;

                await DownloadFileAsync(_release.DownloadUrl, downloadPath, _cts.Token);

                // 2. Close running LauncherC if open
                _lblStatus.Text = "Подготовка папки установки...";
                _lblDetail.Text = InstallDir;
                CloseRunningLauncher();

                Directory.CreateDirectory(InstallDir);

                // 3. Extract or copy
                if (_release.IsZip)
                {
                    _lblStatus.Text = "Распаковка файлов лаунчера...";
                    string extractDir = Path.Combine(tempRoot, "extracted");
                    Directory.CreateDirectory(extractDir);

                    await Task.Run(() => ZipFile.ExtractToDirectory(downloadPath, extractDir));

                    string sourceDir = ResolveSourceDirectory(extractDir);
                    await Task.Run(() => CopyDirectoryOverwrite(sourceDir, InstallDir));
                }
                else
                {
                    _lblStatus.Text = "Копирование исполняемого файла...";
                    string targetExe = Path.Combine(InstallDir, ExeFileName);
                    File.Copy(downloadPath, targetExe, true);
                }

                _installedExePath = FindInstalledExe(InstallDir);
                if (string.IsNullOrEmpty(_installedExePath) || !File.Exists(_installedExePath))
                {
                    throw new FileNotFoundException("После распаковки не найден " + ExeFileName);
                }

                // 4. Create Desktop & Start Menu shortcuts
                _lblStatus.Text = "Создание ярлыков...";
                if (_chkDesktop.Checked)
                {
                    string desktopLnk = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        AppDisplayName + ".lnk");
                    CreateShortcut(desktopLnk, _installedExePath, InstallDir, "Aperture Science Minecraft Launcher");
                }

                if (_chkStartMenu.Checked)
                {
                    string startMenuLnk = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                        AppDisplayName + ".lnk");
                    CreateShortcut(startMenuLnk, _installedExePath, InstallDir, "Aperture Science Minecraft Launcher");
                }

                _progressBar.Progress = 100;
                _lblStatus.ForeColor = SuccessGreen;
                _lblStatus.Text = "Установка успешно завершена!";
                _lblDetail.Text = "Ярлык добавлен на рабочий стол.";
                _isDone = true;
                _btnAction.Text = "ЗАПУСТИТЬ APERTURE LAUNCHER";
                _btnAction.Enabled = true;

                if (_chkAutoLaunch.Checked)
                {
                    await Task.Delay(700);
                    LaunchInstalledApp();
                    Close();
                }
            }
            catch (OperationCanceledException)
            {
                _lblStatus.ForeColor = TextSecondary;
                _lblStatus.Text = "Установка отменена.";
                _btnAction.Text = "УСТАНОВИТЬ И ЗАПУСТИТЬ";
                SetControlsEnabled(true);
            }
            catch (Exception ex)
            {
                _lblStatus.ForeColor = ErrorRed;
                _lblStatus.Text = "Ошибка установки: " + ex.Message;
                _btnAction.Text = "ПОВТОРИТЬ УСТАНОВКУ";
                SetControlsEnabled(true);
            }
            finally
            {
                _isInstalling = false;
                try
                {
                    if (Directory.Exists(tempRoot))
                        Directory.Delete(tempRoot, true);
                }
                catch { }
            }
        }

        private async Task DownloadFileAsync(string url, string destinationPath, CancellationToken ct)
        {
            using (var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                long totalBytes = response.Content.Headers.ContentLength ?? _release.AssetSize;

                using (var contentStream = await response.Content.ReadAsStreamAsync())
                using (var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    long totalRead = 0;
                    int bytesRead;
                    var sw = Stopwatch.StartNew();
                    long lastUiUpdateMs = 0;

                    while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
                    {
                        await fileStream.WriteAsync(buffer, 0, bytesRead, ct);
                        totalRead += bytesRead;

                        long elapsedMs = sw.ElapsedMilliseconds;
                        if (elapsedMs - lastUiUpdateMs >= 80 || totalRead == totalBytes)
                        {
                            lastUiUpdateMs = elapsedMs;
                            double percent = totalBytes > 0 ? Math.Min(100.0, totalRead * 100.0 / totalBytes) : 0;
                            double readMb = totalRead / (1024.0 * 1024.0);
                            double totalMb = totalBytes / (1024.0 * 1024.0);
                            double speedMb = elapsedMs > 200 ? readMb / (elapsedMs / 1000.0) : 0;

                            _progressBar.Progress = percent;
                            _lblDetail.Text = totalBytes > 0
                                ? string.Format("{0:0.0}%  •  {1:0.1} / {2:0.1} МБ  ({3:0.1} МБ/с)", percent, readMb, totalMb, speedMb)
                                : string.Format("Загружено {0:0.1} МБ ({1:0.1} МБ/с)", readMb, speedMb);
                        }
                    }
                }
            }
        }

        private void SetControlsEnabled(bool enabled)
        {
            _btnAction.Enabled = enabled;
            _chkDesktop.Enabled = enabled;
            _chkStartMenu.Enabled = enabled;
            _chkAutoLaunch.Enabled = enabled;
        }

        private static void CloseRunningLauncher()
        {
            try
            {
                foreach (var proc in Process.GetProcessesByName("LauncherC"))
                {
                    try
                    {
                        proc.Kill();
                        proc.WaitForExit(3000);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static string ResolveSourceDirectory(string extractDir)
        {
            if (File.Exists(Path.Combine(extractDir, ExeFileName)))
                return extractDir;

            var found = Directory.GetFiles(extractDir, ExeFileName, SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(found))
                return Path.GetDirectoryName(found);

            var anyExe = Directory.GetFiles(extractDir, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(anyExe))
                return Path.GetDirectoryName(anyExe);

            return extractDir;
        }

        private static string FindInstalledExe(string dir)
        {
            string direct = Path.Combine(dir, ExeFileName);
            if (File.Exists(direct)) return direct;
            return Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly).FirstOrDefault();
        }

        private static void CopyDirectoryOverwrite(string sourceDir, string targetDir)
        {
            Directory.CreateDirectory(targetDir);

            foreach (var file in Directory.GetFiles(sourceDir))
            {
                string dest = Path.Combine(targetDir, Path.GetFileName(file));
                File.Copy(file, dest, true);
            }

            foreach (var subDir in Directory.GetDirectories(sourceDir))
            {
                string destSub = Path.Combine(targetDir, Path.GetFileName(subDir));
                CopyDirectoryOverwrite(subDir, destSub);
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            string dir = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;

            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });

                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                Marshal.FinalReleaseComObject(shortcut);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        private void LaunchInstalledApp()
        {
            if (string.IsNullOrEmpty(_installedExePath) || !File.Exists(_installedExePath))
                return;

            Process.Start(new ProcessStartInfo
            {
                FileName = _installedExePath,
                WorkingDirectory = Path.GetDirectoryName(_installedExePath),
                UseShellExecute = true
            });
        }
    }

    internal sealed class GlowProgressBar : Control
    {
        private double _progress;

        public double Progress
        {
            get { return _progress; }
            set
            {
                _progress = Math.Max(0, Math.Min(100, value));
                Invalidate();
            }
        }

        public GlowProgressBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var bgRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bgBrush = new SolidBrush(Color.FromArgb(24, 36, 56)))
            using (var borderPen = new Pen(Color.FromArgb(45, 75, 115)))
            {
                g.FillRectangle(bgBrush, bgRect);
                g.DrawRectangle(borderPen, bgRect);
            }

            int fillW = (int)Math.Round((Width - 2) * (_progress / 100.0));
            if (fillW > 0)
            {
                var fillRect = new Rectangle(1, 1, fillW, Height - 2);
                using (var grad = new LinearGradientBrush(
                    fillRect,
                    Color.FromArgb(14, 165, 233),
                    Color.FromArgb(56, 189, 248),
                    0f))
                {
                    g.FillRectangle(grad, fillRect);
                }
            }
        }
    }

    internal sealed class ModernButton : Control
    {
        private bool _hover;
        private bool _pressed;

        public ModernButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            ForeColor = Color.White;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color c1, c2;
            if (!Enabled)
            {
                c1 = Color.FromArgb(30, 41, 59);
                c2 = Color.FromArgb(30, 41, 59);
            }
            else if (_pressed)
            {
                c1 = Color.FromArgb(2, 132, 199);
                c2 = Color.FromArgb(29, 78, 216);
            }
            else if (_hover)
            {
                c1 = Color.FromArgb(56, 189, 248);
                c2 = Color.FromArgb(59, 130, 246);
            }
            else
            {
                c1 = Color.FromArgb(14, 165, 233);
                c2 = Color.FromArgb(37, 99, 235);
            }

            using (var path = new GraphicsPath())
            {
                int d = 12;
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();

                using (var grad = new LinearGradientBrush(rect, c1, c2, 0f))
                    g.FillPath(grad, path);

                using (var pen = new Pen(Enabled ? Color.FromArgb(125, 211, 252) : Color.FromArgb(51, 65, 85)))
                    g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                rect,
                Enabled ? Color.White : Color.FromArgb(148, 163, 184),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
