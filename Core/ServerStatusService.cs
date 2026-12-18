using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace LauncherC.Core
{
    public sealed class ServerStatusInfo
    {
        public bool IsOnline { get; init; }
        public int PlayersOnline { get; init; }
        public int PlayersMax { get; init; }
    }

    /// <summary>
    /// Асинхронная проверка онлайн-статуса и количества игроков на сервере OBSHAGA.
    /// </summary>
    public static class ServerStatusService
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };

        static ServerStatusService()
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("ApertureLauncher/2.1.1");
        }

        public static async Task<ServerStatusInfo?> QueryAsync(string host)
        {
            string cleanHost = (host ?? "").Trim().TrimEnd('.');
            if (string.IsNullOrEmpty(cleanHost)) return null;

            try
            {
                string url = $"https://api.mcsrvstat.us/3/{Uri.EscapeDataString(cleanHost)}";
                string json = await Http.GetStringAsync(url);

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                bool online = root.TryGetProperty("online", out var onEl) && onEl.ValueKind == JsonValueKind.True;
                int playersOnline = 0;
                int playersMax = 0;

                if (online && root.TryGetProperty("players", out var plEl) && plEl.ValueKind == JsonValueKind.Object)
                {
                    if (plEl.TryGetProperty("online", out var po) && po.TryGetInt32(out int poVal))
                        playersOnline = poVal;
                    if (plEl.TryGetProperty("max", out var pm) && pm.TryGetInt32(out int pmVal))
                        playersMax = pmVal;
                }

                return new ServerStatusInfo
                {
                    IsOnline = online,
                    PlayersOnline = playersOnline,
                    PlayersMax = playersMax
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
