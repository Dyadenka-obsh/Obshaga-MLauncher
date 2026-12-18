using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace LauncherC.Core
{
    public sealed class WorldEntry
    {
        public string Name { get; init; } = "";
        public string FullPath { get; init; } = "";
        public long SizeBytes { get; init; }
        public DateTime LastModified { get; init; }
    }

    public sealed class BackupEntry
    {
        public string FileName { get; init; } = "";
        public string FullPath { get; init; } = "";
        public long SizeBytes { get; init; }
        public DateTime CreatedAt { get; init; }
    }

    /// <summary>
    /// Менеджер резервных копий одиночных миров (saves/) и настроек Minecraft (backups/).
    /// </summary>
    public static class BackupManager
    {
        public static string GetBackupsDir(string minecraftDir)
        {
            string dir = Path.Combine(minecraftDir, "backups");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        public static List<WorldEntry> ListWorlds(string minecraftDir)
        {
            var list = new List<WorldEntry>();
            string savesDir = Path.Combine(minecraftDir, "saves");
            if (!Directory.Exists(savesDir)) return list;

            foreach (var dir in Directory.GetDirectories(savesDir))
            {
                try
                {
                    var di = new DirectoryInfo(dir);
                    long size = ComputeDirectorySize(di);
                    list.Add(new WorldEntry
                    {
                        Name = di.Name,
                        FullPath = di.FullName,
                        SizeBytes = size,
                        LastModified = di.LastWriteTime
                    });
                }
                catch { }
            }

            return list.OrderByDescending(w => w.LastModified).ToList();
        }

        public static List<BackupEntry> ListBackups(string minecraftDir)
        {
            var list = new List<BackupEntry>();
            string dir = GetBackupsDir(minecraftDir);
            if (!Directory.Exists(dir)) return list;

            foreach (var file in Directory.GetFiles(dir, "*.zip"))
            {
                try
                {
                    var fi = new FileInfo(file);
                    list.Add(new BackupEntry
                    {
                        FileName = fi.Name,
                        FullPath = fi.FullName,
                        SizeBytes = fi.Length,
                        CreatedAt = fi.LastWriteTime
                    });
                }
                catch { }
            }

            return list.OrderByDescending(b => b.CreatedAt).ToList();
        }

        public static Task<string> CreateWorldBackupAsync(string minecraftDir, string worldPath)
        {
            return Task.Run(() =>
            {
                string worldName = Path.GetFileName(worldPath.TrimEnd('\\', '/'));
                string safeName = string.Concat(worldName.Split(Path.GetInvalidFileNameChars()));
                string zipName = $"world_{safeName}_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
                string destZip = Path.Combine(GetBackupsDir(minecraftDir), zipName);
                ZipFile.CreateFromDirectory(worldPath, destZip, CompressionLevel.Optimal, includeBaseDirectory: true);
                return destZip;
            });
        }

        public static Task<string> CreateConfigBackupAsync(string minecraftDir)
        {
            return Task.Run(() =>
            {
                string zipName = $"configs_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
                string destZip = Path.Combine(GetBackupsDir(minecraftDir), zipName);

                using var archive = ZipFile.Open(destZip, ZipArchiveMode.Create);
                string optionsFile = Path.Combine(minecraftDir, "options.txt");
                if (File.Exists(optionsFile))
                {
                    archive.CreateEntryFromFile(optionsFile, "options.txt", CompressionLevel.Optimal);
                }

                string configDir = Path.Combine(minecraftDir, "config");
                if (Directory.Exists(configDir))
                {
                    foreach (var file in Directory.GetFiles(configDir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            string rel = Path.GetRelativePath(minecraftDir, file);
                            archive.CreateEntryFromFile(file, rel, CompressionLevel.Optimal);
                        }
                        catch { }
                    }
                }

                return destZip;
            });
        }

        public static Task RestoreWorldBackupAsync(string minecraftDir, string backupZipPath)
        {
            return Task.Run(() =>
            {
                string savesDir = Path.Combine(minecraftDir, "saves");
                if (!Directory.Exists(savesDir)) Directory.CreateDirectory(savesDir);
                ZipFile.ExtractToDirectory(backupZipPath, savesDir, overwriteFiles: true);
            });
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
            if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):0.1} MB";
            return $"{Math.Max(1, bytes / 1024)} KB";
        }

        private static long ComputeDirectorySize(DirectoryInfo dir)
        {
            long total = 0;
            try
            {
                foreach (var f in dir.EnumerateFiles("*", SearchOption.AllDirectories))
                    total += f.Length;
            }
            catch { }
            return total;
        }
    }
}
