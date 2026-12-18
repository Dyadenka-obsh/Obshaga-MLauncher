using System;
using System.IO;
using System.Runtime.InteropServices;

namespace LauncherC.Core
{
    public sealed class TelemetrySnapshot
    {
        public uint RamLoadPercent { get; init; }
        public double RamUsedGb { get; init; }
        public double RamTotalGb { get; init; }
        public double DiskFreeGb { get; init; }
        public string DiskRoot { get; init; } = "C:\\";
    }

    /// <summary>
    /// Лёгкий сервис системной телеметрии (загрузка ОЗУ и свободное место на диске Minecraft).
    /// </summary>
    public static class SystemTelemetryService
    {
        public static TelemetrySnapshot Capture(string minecraftDir)
        {
            uint load = 0;
            double usedGb = 0;
            double totalGb = 0;

            try
            {
                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref mem))
                {
                    load = mem.dwMemoryLoad;
                    totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                    double availGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                    usedGb = Math.Max(0, totalGb - availGb);
                }
            }
            catch { }

            double diskFreeGb = 0;
            string root = "C:\\";
            try
            {
                string? r = Path.GetPathRoot(Path.GetFullPath(minecraftDir));
                if (!string.IsNullOrEmpty(r))
                {
                    root = r;
                    var di = new DriveInfo(r);
                    diskFreeGb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                }
            }
            catch { }

            return new TelemetrySnapshot
            {
                RamLoadPercent = load,
                RamUsedGb = usedGb,
                RamTotalGb = totalGb,
                DiskFreeGb = diskFreeGb,
                DiskRoot = root
            };
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    }
}
