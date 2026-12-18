using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LauncherC.Core
{
    public sealed class SavedAccountProfile
    {
        [JsonPropertyName("nickname")]
        public string Nickname { get; set; } = "";

        [JsonPropertyName("auth_mode")]
        public string AuthMode { get; set; } = "elyby";

        [JsonPropertyName("playtime_minutes")]
        public double PlaytimeMinutes { get; set; } = 0;

        [JsonPropertyName("launch_count")]
        public int LaunchCount { get; set; } = 0;

        [JsonPropertyName("last_played_utc")]
        public DateTime LastPlayedUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Менеджер сохранённых аккаунтов, быстрого переключения профилей и учёта игрового времени (profiles.json).
    /// </summary>
    public static class ProfileManager
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private static List<SavedAccountProfile>? _cache;
        private static readonly object _cacheLock = new();

        private static string GetProfilesPath()
        {
            string dir = SettingsManager.GetDefaultMinecraftPath();
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "profiles.json");
        }

        public static List<SavedAccountProfile> LoadProfiles()
        {
            lock (_cacheLock)
            {
                if (_cache != null) return new List<SavedAccountProfile>(_cache);
                try
                {
                    string path = GetProfilesPath();
                    if (!File.Exists(path))
                    {
                        _cache = new List<SavedAccountProfile>();
                        return new List<SavedAccountProfile>();
                    }
                    string json = File.ReadAllText(path);
                    _cache = JsonSerializer.Deserialize<List<SavedAccountProfile>>(json, JsonOptions) ?? new List<SavedAccountProfile>();
                    return new List<SavedAccountProfile>(_cache);
                }
                catch
                {
                    _cache = new List<SavedAccountProfile>();
                    return new List<SavedAccountProfile>();
                }
            }
        }

        public static void SaveProfiles(List<SavedAccountProfile> profiles)
        {
            lock (_cacheLock)
            {
                _cache = new List<SavedAccountProfile>(profiles);
                try
                {
                    string path = GetProfilesPath();
                    File.WriteAllText(path, JsonSerializer.Serialize(profiles, JsonOptions));
                }
                catch { }
            }
        }

        public static SavedAccountProfile TouchProfile(string nickname, string authMode)
        {
            if (string.IsNullOrWhiteSpace(nickname)) nickname = "Dyadenka";
            string cleanNick = nickname.Trim();
            string cleanMode = string.IsNullOrWhiteSpace(authMode) ? "elyby" : authMode.Trim().ToLowerInvariant();

            var list = LoadProfiles();
            var existing = list.FirstOrDefault(p =>
                string.Equals(p.Nickname, cleanNick, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.AuthMode, cleanMode, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                existing = new SavedAccountProfile
                {
                    Nickname = cleanNick,
                    AuthMode = cleanMode,
                    LastPlayedUtc = DateTime.UtcNow
                };
                list.Add(existing);
            }
            else
            {
                existing.Nickname = cleanNick;
                existing.LastPlayedUtc = DateTime.UtcNow;
            }

            SaveProfiles(list.OrderByDescending(p => p.LastPlayedUtc).ToList());
            return existing;
        }

        public static void RecordLaunch(string nickname, string authMode)
        {
            var list = LoadProfiles();
            string cleanNick = string.IsNullOrWhiteSpace(nickname) ? "Dyadenka" : nickname.Trim();
            string cleanMode = string.IsNullOrWhiteSpace(authMode) ? "elyby" : authMode.Trim().ToLowerInvariant();

            var p = list.FirstOrDefault(x =>
                string.Equals(x.Nickname, cleanNick, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.AuthMode, cleanMode, StringComparison.OrdinalIgnoreCase));

            if (p == null)
            {
                p = new SavedAccountProfile { Nickname = cleanNick, AuthMode = cleanMode };
                list.Add(p);
            }

            p.LaunchCount++;
            p.LastPlayedUtc = DateTime.UtcNow;
            SaveProfiles(list.OrderByDescending(x => x.LastPlayedUtc).ToList());
        }

        public static void RecordSessionMinutes(string nickname, string authMode, double minutes)
        {
            if (minutes <= 0.05) return;
            var list = LoadProfiles();
            string cleanNick = string.IsNullOrWhiteSpace(nickname) ? "Dyadenka" : nickname.Trim();
            string cleanMode = string.IsNullOrWhiteSpace(authMode) ? "elyby" : authMode.Trim().ToLowerInvariant();

            var p = list.FirstOrDefault(x =>
                string.Equals(x.Nickname, cleanNick, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.AuthMode, cleanMode, StringComparison.OrdinalIgnoreCase));

            if (p == null)
            {
                p = new SavedAccountProfile { Nickname = cleanNick, AuthMode = cleanMode };
                list.Add(p);
            }

            p.PlaytimeMinutes += minutes;
            p.LastPlayedUtc = DateTime.UtcNow;
            SaveProfiles(list.OrderByDescending(x => x.LastPlayedUtc).ToList());
        }

        public static void DeleteProfile(string nickname, string authMode)
        {
            var list = LoadProfiles();
            list.RemoveAll(p =>
                string.Equals(p.Nickname, nickname, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.AuthMode, authMode, StringComparison.OrdinalIgnoreCase));
            SaveProfiles(list);
        }

        public static string FormatPlaytime(double totalMinutes, string lang = "ru")
        {
            int mins = (int)Math.Round(totalMinutes);
            int hours = mins / 60;
            int rem = mins % 60;
            if (lang == "en") return hours > 0 ? $"{hours}h {rem}m" : $"{rem}m";
            if (lang == "uk") return hours > 0 ? $"{hours}г {rem}хв" : $"{rem}хв";
            return hours > 0 ? $"{hours}ч {rem}м" : $"{rem}м";
        }
    }
}
