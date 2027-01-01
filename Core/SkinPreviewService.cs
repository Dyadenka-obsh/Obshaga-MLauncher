using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LauncherC.Core
{
    /// <summary>
    /// Сервис загрузки и обрезки головы скина игрока (с учётом второго слоя шапки/волос):
    /// - AuthMode.ElyBy: https://skinsystem.ely.by/skins/{nick}.png
    /// - AuthMode.Microsoft: Mojang API (api.mojang.com -> sessionserver.mojang.com -> textures.minecraft.net)
    /// - AuthMode.Pirate: локальный пиксель-арт головы Стива без сетевых запросов.
    /// Все возвращаемые ImageSource создаются в pure BGRA32-буфере и заморожены (Freeze),
    /// поэтому безопасны для передачи между фоновыми потоками и UI-потоком WPF.
    /// </summary>
    public static class SkinPreviewService
    {
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);

        private static readonly HttpClient Http = CreateHttpClient();

        private static readonly ConcurrentDictionary<string, (ImageSource Image, DateTime ExpiresUtc)> Cache =
            new(StringComparer.Ordinal);

        private static readonly Lazy<ImageSource> SteveFallback = new(CreateSteveAvatar);

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"ApertureLauncher/{Config.CurrentVersion}");
            return client;
        }

        /// <summary>
        /// Очищает кэш загруженных аватаров.
        /// </summary>
        public static void ClearCache() => Cache.Clear();

        /// <summary>
        /// Возвращает замороженный 64×64 ImageSource с головой игрока (базовый слой + наложенный слой шапки).
        /// </summary>
        public static async Task<ImageSource> GetAvatarAsync(
            string nickname,
            AuthMode mode,
            string? knownUuid = null,
            CancellationToken ct = default)
        {
            if (mode == AuthMode.Pirate || string.IsNullOrWhiteSpace(nickname))
            {
                return SteveFallback.Value;
            }

            string cleanNick = nickname.Trim();
            string cleanUuid = (knownUuid ?? string.Empty).Replace("-", string.Empty, StringComparison.Ordinal).Trim();
            string cacheKey = $"{mode}:{cleanNick.ToLowerInvariant()}:{cleanUuid.ToLowerInvariant()}";

            if (Cache.TryGetValue(cacheKey, out var entry) && entry.ExpiresUtc > DateTime.UtcNow)
            {
                return entry.Image;
            }

            try
            {
                byte[]? skinBytes = mode switch
                {
                    AuthMode.ElyBy => await DownloadElyBySkinAsync(cleanNick, ct).ConfigureAwait(false),
                    AuthMode.Microsoft => await DownloadMicrosoftSkinAsync(cleanNick, cleanUuid, ct).ConfigureAwait(false),
                    _ => null
                };

                ct.ThrowIfCancellationRequested();

                if (skinBytes == null || skinBytes.Length == 0)
                {
                    return SteveFallback.Value;
                }

                ImageSource avatar = CropAndCompositeHead(skinBytes);
                Cache[cacheKey] = (avatar, DateTime.UtcNow.Add(CacheTtl));
                return avatar;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return SteveFallback.Value;
            }
        }

        private static async Task<byte[]?> DownloadElyBySkinAsync(string nickname, CancellationToken ct)
        {
            string url = $"{Config.ElybySkinsystemBase}/skins/{Uri.EscapeDataString(nickname)}.png";
            using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NoContent)
            {
                return null;
            }

            return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        }

        private static async Task<byte[]?> DownloadMicrosoftSkinAsync(string nickname, string knownUuidNoDashes, CancellationToken ct)
        {
            string? uuid = !string.IsNullOrWhiteSpace(knownUuidNoDashes)
                ? knownUuidNoDashes
                : await ResolveMojangUuidAsync(nickname, ct).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(uuid))
            {
                return null;
            }

            string cleanUuid = uuid.Replace("-", string.Empty, StringComparison.Ordinal).Trim();
            string profileUrl = $"https://sessionserver.mojang.com/session/minecraft/profile/{Uri.EscapeDataString(cleanUuid)}";
            using var profileResponse = await Http.GetAsync(profileUrl, ct).ConfigureAwait(false);
            if (!profileResponse.IsSuccessStatusCode || profileResponse.StatusCode == System.Net.HttpStatusCode.NoContent)
            {
                return null;
            }

            string profileJson = await profileResponse.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            string? skinUrl = ExtractSkinUrlFromSessionProfile(profileJson);
            if (string.IsNullOrWhiteSpace(skinUrl))
            {
                return null;
            }

            using var skinResponse = await Http.GetAsync(skinUrl, ct).ConfigureAwait(false);
            if (!skinResponse.IsSuccessStatusCode)
            {
                return null;
            }

            return await skinResponse.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        }

        private static async Task<string?> ResolveMojangUuidAsync(string nickname, CancellationToken ct)
        {
            string url = $"https://api.mojang.com/users/profiles/minecraft/{Uri.EscapeDataString(nickname)}";
            using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NoContent)
            {
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
            {
                return idProp.GetString();
            }

            return null;
        }

        private static string? ExtractSkinUrlFromSessionProfile(string profileJson)
        {
            using var profileDoc = JsonDocument.Parse(profileJson);
            if (!profileDoc.RootElement.TryGetProperty("properties", out var props) || props.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            string? texturesB64 = null;
            foreach (var prop in props.EnumerateArray())
            {
                if (prop.TryGetProperty("name", out var nameEl) &&
                    string.Equals(nameEl.GetString(), "textures", StringComparison.Ordinal) &&
                    prop.TryGetProperty("value", out var valueEl) &&
                    valueEl.ValueKind == JsonValueKind.String)
                {
                    texturesB64 = valueEl.GetString();
                    break;
                }
            }

            if (string.IsNullOrWhiteSpace(texturesB64))
            {
                return null;
            }

            byte[] decodedBytes = Convert.FromBase64String(texturesB64);
            string texturesJson = Encoding.UTF8.GetString(decodedBytes);

            using var texturesDoc = JsonDocument.Parse(texturesJson);
            if (texturesDoc.RootElement.TryGetProperty("textures", out var texturesEl) &&
                texturesEl.ValueKind == JsonValueKind.Object &&
                texturesEl.TryGetProperty("SKIN", out var skinEl) &&
                skinEl.ValueKind == JsonValueKind.Object &&
                skinEl.TryGetProperty("url", out var urlEl) &&
                urlEl.ValueKind == JsonValueKind.String)
            {
                return urlEl.GetString();
            }

            return null;
        }

        /// <summary>
        /// Вырезает лицо (8×8 * scale) и второй слой шапки (40×8 * scale), выполняет альфа-композицию
        /// и масштабирует nearest-neighbor до 64×64 BGRA32. Работает в любом потоке без DrawingVisual.
        /// </summary>
        private static ImageSource CropAndCompositeHead(byte[] pngBytes)
        {
            using var ms = new MemoryStream(pngBytes);
            var decoder = BitmapDecoder.Create(
                ms,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            if (decoder.Frames.Count == 0)
            {
                throw new InvalidDataException("PNG skin contains no frames.");
            }

            var converted = new FormatConvertedBitmap(decoder.Frames[0], PixelFormats.Bgra32, null, 0);
            int width = converted.PixelWidth;
            int height = converted.PixelHeight;
            int scale = Math.Max(1, width / 64);
            int faceSize = 8 * scale;

            if (width < 16 * scale || height < 16 * scale)
            {
                throw new InvalidDataException($"Unexpected skin dimensions: {width}x{height}.");
            }

            int faceStride = faceSize * 4;
            byte[] basePixels = new byte[faceStride * faceSize];
            var baseCrop = new CroppedBitmap(converted, new Int32Rect(8 * scale, 8 * scale, faceSize, faceSize));
            baseCrop.CopyPixels(basePixels, faceStride, 0);

            if (width >= 48 * scale && height >= 16 * scale)
            {
                byte[] hatPixels = new byte[faceStride * faceSize];
                var hatCrop = new CroppedBitmap(converted, new Int32Rect(40 * scale, 8 * scale, faceSize, faceSize));
                hatCrop.CopyPixels(hatPixels, faceStride, 0);

                for (int i = 0; i < basePixels.Length; i += 4)
                {
                    byte hatA = hatPixels[i + 3];
                    if (hatA == 0) continue;

                    double a = hatA / 255.0;
                    double invA = 1.0 - a;

                    basePixels[i] = (byte)Math.Clamp(hatPixels[i] * a + basePixels[i] * invA, 0, 255);
                    basePixels[i + 1] = (byte)Math.Clamp(hatPixels[i + 1] * a + basePixels[i + 1] * invA, 0, 255);
                    basePixels[i + 2] = (byte)Math.Clamp(hatPixels[i + 2] * a + basePixels[i + 2] * invA, 0, 255);
                    basePixels[i + 3] = 255;
                }
            }

            return ScaleNearestNeighborTo64(basePixels, faceSize);
        }

        private static BitmapSource ScaleNearestNeighborTo64(byte[] srcPixels, int srcSize)
        {
            const int dstSize = 64;
            int dstStride = dstSize * 4;
            int srcStride = srcSize * 4;
            byte[] dstPixels = new byte[dstStride * dstSize];

            for (int y = 0; y < dstSize; y++)
            {
                int srcY = y * srcSize / dstSize;
                int dstRowOffset = y * dstStride;
                int srcRowOffset = srcY * srcStride;

                for (int x = 0; x < dstSize; x++)
                {
                    int srcX = x * srcSize / dstSize;
                    int srcOffset = srcRowOffset + srcX * 4;
                    int dstOffset = dstRowOffset + x * 4;

                    dstPixels[dstOffset] = srcPixels[srcOffset];
                    dstPixels[dstOffset + 1] = srcPixels[srcOffset + 1];
                    dstPixels[dstOffset + 2] = srcPixels[srcOffset + 2];
                    dstPixels[dstOffset + 3] = srcPixels[srcOffset + 3];
                }
            }

            var bitmap = BitmapSource.Create(
                dstSize,
                dstSize,
                96,
                96,
                PixelFormats.Bgra32,
                null,
                dstPixels,
                dstStride);
            bitmap.Freeze();
            return bitmap;
        }

        /// <summary>
        /// Локальная пиксель-арт голова Стива (8×8 → 64×64 nearest-neighbor), не требующая доступа к сети.
        /// </summary>
        private static ImageSource CreateSteveAvatar()
        {
            const int h = 0x2F2014; // волосы
            const int s = 0xB88766; // кожа
            const int d = 0x9C6B4E; // тень кожи / нос
            const int w = 0xFFFFFF; // белок глаза
            const int e = 0x4A3EA6; // зрачок
            const int m = 0x6B412E; // рот / бородка

            int[] face =
            {
                h, h, h, h, h, h, h, h,
                h, h, h, h, h, h, h, h,
                h, s, s, s, s, s, s, h,
                s, s, s, s, s, s, s, s,
                s, w, e, s, s, e, w, s,
                s, s, s, d, d, s, s, s,
                s, s, m, s, s, m, s, s,
                s, s, m, m, m, m, s, s
            };

            byte[] srcPixels = new byte[8 * 8 * 4];
            for (int i = 0; i < face.Length; i++)
            {
                int rgb = face[i];
                int offset = i * 4;
                srcPixels[offset] = (byte)(rgb & 0xFF);         // B
                srcPixels[offset + 1] = (byte)((rgb >> 8) & 0xFF);  // G
                srcPixels[offset + 2] = (byte)((rgb >> 16) & 0xFF); // R
                srcPixels[offset + 3] = 255;                        // A
            }

            return ScaleNearestNeighborTo64(srcPixels, 8);
        }
    }
}
