using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LauncherC.Core
{
    public sealed class PackFileItem
    {
        public string Name { get; init; } = "";
        public string FullPath { get; init; } = "";
        public bool IsDirectory { get; init; }
        public long SizeBytes { get; init; }
        public DateTime Modified { get; init; }
    }

    /// <summary>
    /// Менеджер ресурспаков (resourcepacks/) и шейдеров (shaderpacks/).
    /// </summary>
    public static class ResourcePackManager
    {
        public static string GetFolder(string minecraftDir, bool shaders)
        {
            string dir = Path.Combine(minecraftDir, shaders ? "shaderpacks" : "resourcepacks");
            if (!Directory.Exists(dir))
            {
                try { Directory.CreateDirectory(dir); } catch { }
            }
            return dir;
        }

        public static List<PackFileItem> ListPacks(string minecraftDir, bool shaders)
        {
            var items = new List<PackFileItem>();
            string dir = GetFolder(minecraftDir, shaders);
            if (!Directory.Exists(dir)) return items;

            try
            {
                foreach (var file in Directory.GetFiles(dir, "*.zip"))
                {
                    var fi = new FileInfo(file);
                    items.Add(new PackFileItem
                    {
                        Name = fi.Name,
                        FullPath = fi.FullName,
                        IsDirectory = false,
                        SizeBytes = fi.Length,
                        Modified = fi.LastWriteTime
                    });
                }

                foreach (var sub in Directory.GetDirectories(dir))
                {
                    var di = new DirectoryInfo(sub);
                    items.Add(new PackFileItem
                    {
                        Name = di.Name + "/",
                        FullPath = di.FullName,
                        IsDirectory = true,
                        SizeBytes = 0,
                        Modified = di.LastWriteTime
                    });
                }
            }
            catch { }

            return items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static int ImportZipFiles(string minecraftDir, bool shaders, IEnumerable<string> sourceFiles)
        {
            string dir = GetFolder(minecraftDir, shaders);
            int count = 0;
            foreach (var src in sourceFiles)
            {
                if (!src.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    File.Copy(src, Path.Combine(dir, Path.GetFileName(src)), overwrite: true);
                    count++;
                }
                catch { }
            }
            return count;
        }

        public static void DeletePack(PackFileItem item)
        {
            if (item.IsDirectory)
            {
                if (Directory.Exists(item.FullPath)) Directory.Delete(item.FullPath, true);
            }
            else
            {
                if (File.Exists(item.FullPath)) File.Delete(item.FullPath);
            }
        }
    }
}
