using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace LauncherC.Core
{
    /// <summary>
    /// Экспорт полного диагностического отчёта лаунчера (.log) для быстрой отправки в поддержку Discord.
    /// </summary>
    public static class LogExporterService
    {
        public static string ExportDiagnosticLog(LauncherSettings settings, string consoleLogText)
        {
            string mcDir = SettingsManager.GetActiveMinecraftPath(settings);
            string exportDir = Path.Combine(mcDir, "launcher_logs");
            if (!Directory.Exists(exportDir)) Directory.CreateDirectory(exportDir);

            string fileName = $"ApertureLauncher_v{Config.CurrentVersion}_{DateTime.Now:yyyyMMdd_HHmmss}.log";
            string filePath = Path.Combine(exportDir, fileName);

            var sb = new StringBuilder();
            sb.AppendLine("==========================================================");
            sb.AppendLine($"  APERTURE SCIENCE LAUNCHERC v{Config.CurrentVersion} DIAGNOSTIC REPORT");
            sb.AppendLine("==========================================================");
            sb.AppendLine($"Exported At : {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"OS          : {Environment.OSVersion}");
            sb.AppendLine($"CPU Cores   : {Environment.ProcessorCount}");
            sb.AppendLine($".NET Runtime: {Environment.Version}");
            sb.AppendLine($"Nickname    : {settings.LastNickname}");
            sb.AppendLine($"Auth Mode   : {AuthService.ResolveAuthMode(settings)}");
            sb.AppendLine($"Theme       : {ThemeManager.CurrentTheme} | Cursor: {ThemeManager.CurrentCursorStyle}");
            sb.AppendLine($"RAM Setting : {settings.RamMb} MB | EcoMode: {settings.EcoMode}");
            sb.AppendLine($"MinecraftDir: {mcDir}");
            sb.AppendLine();

            string modsDir = Path.Combine(mcDir, "mods");
            if (Directory.Exists(modsDir))
            {
                var mods = Directory.GetFiles(modsDir).Select(Path.GetFileName).OrderBy(n => n).ToList();
                sb.AppendLine($"--- INSTALLED MODS ({mods.Count}) ---");
                foreach (var m in mods) sb.AppendLine("  * " + m);
                sb.AppendLine();
            }

            sb.AppendLine("--- TERMINAL CONSOLE LOG ---");
            sb.AppendLine(consoleLogText);

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
            }
            catch { }

            return filePath;
        }
    }
}
