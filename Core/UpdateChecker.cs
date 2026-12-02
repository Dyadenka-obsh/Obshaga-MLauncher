using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LauncherC.Core
{
    public record UpdateResult(
        bool HasUpdate,
        string? LatestVersion,
        string? ReleaseUrl,
        string? ReleaseNotes,
        string? DownloadUrl = null,
        string? AssetName = null,
        long AssetSize = 0);

    /// <summary>
    /// Сервис проверки обновлений через GitHub Releases API и скачивания архивов обновления.
    /// Выполняет корректное сравнение версий SemVer (например, 2.1.0 > 2.0.2).
    /// </summary>
    public static class UpdateChecker
    {
        private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly HttpClient DownloadClient = new() { Timeout = TimeSpan.FromMinutes(10) };

        static UpdateChecker()
        {
            HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"ApertureLauncher/{Config.CurrentVersion}");
            HttpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github.v3+json");

            DownloadClient.DefaultRequestHeaders.UserAgent.ParseAdd($"ApertureLauncher/{Config.CurrentVersion}");
        }

        public static async Task<UpdateResult> CheckForUpdatesAsync()
        {
            try
            {
                string url = $"https://api.github.com/repos/{Config.GitHubRepo}/releases/latest";
                string json = await HttpClient.GetStringAsync(url);

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string? tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
                string? htmlUrl = root.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : null;
                string? notes = root.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() : null;

                if (string.IsNullOrWhiteSpace(tagName))
                {
                    return new UpdateResult(false, null, null, null);
                }

                string latestClean = tagName.TrimStart('v', 'V');
                string currentClean = Config.CurrentVersion.TrimStart('v', 'V');

                bool hasUpdate = IsNewer(latestClean, currentClean);

                // Поиск zip-архива для автоматического обновления в assets релиза
                string? downloadUrl = null;
                string? assetName = null;
                long assetSize = 0;

                if (root.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assetsProp.EnumerateArray())
                    {
                        string? name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() : null;
                        string? dlUrl = asset.TryGetProperty("browser_download_url", out var dlProp) ? dlProp.GetString() : null;
                        long size = asset.TryGetProperty("size", out var sProp) && sProp.TryGetInt64(out var sVal) ? sVal : 0;

                        if (!string.IsNullOrWhiteSpace(name) &&
                            !string.IsNullOrWhiteSpace(dlUrl) &&
                            name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                        {
                            downloadUrl = dlUrl;
                            assetName = name;
                            assetSize = size;
                            break;
                        }
                    }
                }

                return new UpdateResult(hasUpdate, tagName, htmlUrl, notes, downloadUrl, assetName, assetSize);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[UPDATE CHECK ERROR] {ex.Message}");
                return new UpdateResult(false, null, null, null);
            }
        }

        /// <summary>
        /// Потоково скачивает архив обновления с отчётом о прогрессе (0..100%).
        /// </summary>
        public static async Task DownloadUpdateAsync(
            string downloadUrl,
            string destinationPath,
            IProgress<(double Percent, long DownloadedBytes, long TotalBytes)>? progress = null,
            CancellationToken cancellationToken = default)
        {
            using var response = await DownloadClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? 0;

            string? dir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            var buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
            {
                await fileStream.WriteAsync(buffer, 0, bytesRead, cancellationToken);
                totalRead += bytesRead;

                double percent = totalBytes > 0 ? Math.Min(100.0, (double)totalRead * 100.0 / totalBytes) : 0;
                progress?.Report((percent, totalRead, totalBytes));
            }
        }

        private static bool IsNewer(string latestStr, string currentStr)
        {
            if (Version.TryParse(latestStr, out var latest) && Version.TryParse(currentStr, out var current))
            {
                return latest > current;
            }

            return !string.Equals(latestStr, currentStr, StringComparison.OrdinalIgnoreCase);
        }
    }
}
