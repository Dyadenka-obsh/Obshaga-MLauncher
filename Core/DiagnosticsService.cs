using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace LauncherC.Core
{
    /// <summary>
    /// Сервис предполётной диагностики системы/сети и автоматического анализа крашей Minecraft.
    /// </summary>
    public static class DiagnosticsService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

        public static async Task RunDiagnosticsAsync(LauncherSettings settings, Action<string> log)
        {
            log("========== [DIAGNOSTICS] ЗАПУСК ПРОВЕРКИ СИСТЕМЫ ==========");
            log($"[DIAG] ОС: {Environment.OSVersion} | Ядер CPU: {Environment.ProcessorCount} | .NET: {Environment.Version}");

            // 1. Папка игры и свободное место на диске
            string mcDir = SettingsManager.GetActiveMinecraftPath(settings);
            log($"[DIAG] Папка Minecraft: {mcDir}");
            try
            {
                string? root = Path.GetPathRoot(Path.GetFullPath(mcDir));
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    string diskStatus = freeGb >= 2.0 ? "OK" : "ВНИМАНИЕ (мало места!)";
                    log($"[DIAG] Диск {root}: свободно {freeGb:0.00} ГБ [{diskStatus}]");
                }
            }
            catch { }

            // 2. Проверка модов
            string modsDir = Path.Combine(mcDir, "mods");
            if (Directory.Exists(modsDir))
            {
                int activeMods = Directory.GetFiles(modsDir, "*.jar").Length;
                int disabledMods = Directory.GetFiles(modsDir, "*.jar.disabled").Length;
                log($"[DIAG] Моды: активных {activeMods}, отключённых {disabledMods}");
            }
            else
            {
                log("[DIAG] Папка mods пока не создана (будет создана при запуске).");
            }

            // 3. Проверка NeoForge
            string versionsDir = Path.Combine(mcDir, "versions");
            string? neoFound = Directory.Exists(versionsDir)
                ? Directory.GetDirectories(versionsDir).Select(Path.GetFileName)
                    .FirstOrDefault(n => !string.IsNullOrEmpty(n) && n.StartsWith("neoforge-", StringComparison.OrdinalIgnoreCase))
                : null;
            log(neoFound != null
                ? $"[DIAG] Загрузчик NeoForge: установлен ({neoFound}) [OK]"
                : "[DIAG] Загрузчик NeoForge: не установлен (скачается автоматически при запуске)");

            // 4. Проверка доступа к GitHub / Packwiz
            try
            {
                var sw = Stopwatch.StartNew();
                using var req = new HttpRequestMessage(HttpMethod.Head, Config.PackwizPackTomlUrl);
                using var resp = await Http.SendAsync(req);
                sw.Stop();
                log($"[DIAG] GitHub / Packwiz: {(int)resp.StatusCode} ({sw.ElapsedMilliseconds} мс) [{(resp.IsSuccessStatusCode ? "OK" : "ОШИБКА")}]");
            }
            catch (Exception ex)
            {
                log($"[DIAG] GitHub / Packwiz: НЕДОСТУПЕН ({ex.Message})");
            }

            // 5. Проверка сервера OBSHAGA
            var status = await ServerStatusService.QueryAsync(Config.ServerHost);
            if (status == null)
                log($"[DIAG] Сервер {Config.ServerHost.TrimEnd('.')}: не удалось опросить статус");
            else if (status.IsOnline)
                log($"[DIAG] Сервер {Config.ServerHost.TrimEnd('.')}: ОНЛАЙН ({status.PlayersOnline}/{status.PlayersMax} игроков) [OK]");
            else
                log($"[DIAG] Сервер {Config.ServerHost.TrimEnd('.')}: ОФФЛАЙН");

            log($"[DIAG] Выделено ОЗУ: {settings.RamMb} МБ | Режим входа: {AuthService.ResolveAuthMode(settings)}");
            log("========== [DIAGNOSTICS] ПРОВЕРКА ЗАВЕРШЕНА ==========");
        }

        /// <summary>
        /// Анализирует последний crash-report или latest.log после аварийного завершения Minecraft.
        /// </summary>
        public static void AnalyzeCrash(string minecraftDir, int exitCode, Action<string> log)
        {
            if (exitCode == 0) return;

            log($"[CRASH ANALYZER] Игра завершилась с кодом {exitCode}. Поиск причины...");

            string? reportText = null;
            string? reportPath = null;

            try
            {
                string crashDir = Path.Combine(minecraftDir, "crash-reports");
                if (Directory.Exists(crashDir))
                {
                    var latestCrash = Directory.GetFiles(crashDir, "*.txt")
                        .Select(f => new FileInfo(f))
                        .OrderByDescending(f => f.LastWriteTimeUtc)
                        .FirstOrDefault();

                    if (latestCrash != null && (DateTime.UtcNow - latestCrash.LastWriteTimeUtc).TotalMinutes <= 5)
                    {
                        reportPath = latestCrash.FullName;
                        reportText = File.ReadAllText(latestCrash.FullName);
                    }
                }

                if (reportText == null)
                {
                    string latestLog = Path.Combine(minecraftDir, "logs", "latest.log");
                    if (File.Exists(latestLog))
                    {
                        reportPath = latestLog;
                        var lines = File.ReadLines(latestLog).TakeLast(120);
                        reportText = string.Join("\n", lines);
                    }
                }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(reportText))
            {
                log("[CRASH ANALYZER] Подробный отчёт о краше не найден.");
                return;
            }

            if (reportText.Contains("OutOfMemoryError", StringComparison.OrdinalIgnoreCase))
            {
                log("[CRASH ANALYZER] ПРИЧИНА: Нехватка оперативной памяти (OutOfMemoryError).");
                log("[CRASH ANALYZER] РЕШЕНИЕ: Увеличьте ползунок «Выделение ОЗУ» в Настройках (рекомендуется 4096–6144 МБ).");
            }
            else if (reportText.Contains("UnsupportedClassVersionError", StringComparison.OrdinalIgnoreCase))
            {
                log("[CRASH ANALYZER] ПРИЧИНА: Неподходящая версия Java (требуется Java 21).");
                log("[CRASH ANALYZER] РЕШЕНИЕ: Очистите поле «Пользовательская Java» в Настройках для автоиспользования Java 21.");
            }
            else if (reportText.Contains("GLFW error", StringComparison.OrdinalIgnoreCase) ||
                     reportText.Contains("Pixel format not accelerated", StringComparison.OrdinalIgnoreCase) ||
                     reportText.Contains("OPENGL", StringComparison.OrdinalIgnoreCase))
            {
                log("[CRASH ANALYZER] ПРИЧИНА: Ошибка графического драйвера / OpenGL.");
                log("[CRASH ANALYZER] РЕШЕНИЕ: Обновите драйверы видеокарты (NVIDIA / AMD / Intel).");
            }
            else if (reportText.Contains("ModLoadingException", StringComparison.OrdinalIgnoreCase) ||
                     reportText.Contains("Missing or unsupported mandatory dependencies", StringComparison.OrdinalIgnoreCase))
            {
                log("[CRASH ANALYZER] ПРИЧИНА: Конфликт или нехватка зависимостей модов.");
                log("[CRASH ANALYZER] РЕШЕНИЕ: Отключите сторонние моды во вкладке «МОДЫ» или нажмите «Починить сборку» в Настройках.");
            }
            else
            {
                log("[CRASH ANALYZER] Обнаружено аварийное завершение. Проверьте подробности в файле отчёта.");
            }

            if (!string.IsNullOrEmpty(reportPath))
            {
                log($"[CRASH ANALYZER] Отчёт: {reportPath}");
            }
        }
    }
}
