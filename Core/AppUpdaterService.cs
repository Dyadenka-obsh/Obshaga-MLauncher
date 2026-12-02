using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace LauncherC.Core
{
    /// <summary>
    /// Сервис безопасного применения обновления (Self-Update) в Windows.
    /// Распаковывает архив во временный каталог, генерирует скрипт замены файлов после завершения текущего процесса
    /// и автоматически перезапускает обновлённый лаунчер.
    /// </summary>
    public static class AppUpdaterService
    {
        public static string GetTempUpdateDirectory()
        {
            return Path.Combine(Path.GetTempPath(), "ApertureLauncherUpdate");
        }

        /// <summary>
        /// Распаковывает архив обновления и запускает фоновый скрипт замены файлов с последующим перезапуском.
        /// </summary>
        public static async Task ApplyUpdateAndRestartAsync(string zipFilePath)
        {
            string tempRoot = GetTempUpdateDirectory();
            string extractDir = Path.Combine(tempRoot, "extracted");

            if (Directory.Exists(extractDir))
            {
                Directory.Delete(extractDir, true);
            }
            Directory.CreateDirectory(extractDir);

            await Task.Run(() => ZipFile.ExtractToDirectory(zipFilePath, extractDir, overwriteFiles: true));

            // Определяем реальный корень распакованного обновления (если внутри архива есть папка ApertureLauncher/)
            string sourceDir = ResolveSourceDirectory(extractDir);

            string appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string? currentExePath = Environment.ProcessPath;
            string exeName = !string.IsNullOrEmpty(currentExePath)
                ? Path.GetFileName(currentExePath)
                : "LauncherC.exe";

            int currentPid = Environment.ProcessId;
            string batchPath = Path.Combine(Path.GetTempPath(), $"aperture_update_{currentPid}.bat");

            // Формируем bat-скрипт в кодировке UTF-8/ASCII (без кириллицы в командах, пути в кавычках с chcp 65001)
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("timeout /t 1 /nobreak >nul");
            sb.AppendLine(":wait_loop");
            sb.AppendLine($"tasklist /FI \"PID eq {currentPid}\" 2>NUL | find /I /N \"{currentPid}\" >NUL");
            sb.AppendLine("if \"%ERRORLEVEL%\"==\"0\" (");
            sb.AppendLine("    timeout /t 1 /nobreak >nul");
            sb.AppendLine("    goto wait_loop");
            sb.AppendLine(")");
            sb.AppendLine($"xcopy /E /Y /H /R /Q \"{sourceDir}\\*\" \"{appDir}\\\" >nul");
            sb.AppendLine($"start \"\" /D \"{appDir}\" \"{Path.Combine(appDir, exeName)}\"");
            sb.AppendLine($"rmdir /S /Q \"{tempRoot}\" >nul 2>nul");
            sb.AppendLine("del \"%~f0\" >nul 2>nul");

            await File.WriteAllTextAsync(batchPath, sb.ToString(), new UTF8Encoding(false));

            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/C \"{batchPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            Process.Start(psi);

            // Завершаем текущий экземпляр, чтобы освободить блокировку LauncherC.exe и DLL
            Application.Current.Dispatcher.Invoke(() => Application.Current.Shutdown());
        }

        private static string ResolveSourceDirectory(string extractDir)
        {
            string exeInRoot = Path.Combine(extractDir, "LauncherC.exe");
            if (File.Exists(exeInRoot))
            {
                return extractDir;
            }

            var subDirs = Directory.GetDirectories(extractDir);
            if (subDirs.Length == 1)
            {
                string nestedExe = Path.Combine(subDirs[0], "LauncherC.exe");
                if (File.Exists(nestedExe))
                {
                    return subDirs[0];
                }
            }

            // Поиск в глубину на случай другой вложенности
            var found = Directory.GetFiles(extractDir, "LauncherC.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(found))
            {
                return Path.GetDirectoryName(found)!;
            }

            return extractDir;
        }
    }
}
