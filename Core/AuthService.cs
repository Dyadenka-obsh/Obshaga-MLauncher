using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;

namespace LauncherC.Core
{
    public enum AuthMode
    {
        ElyBy,
        Pirate,
        Microsoft
    }

    /// <summary>
    /// Данные профиля игрока Minecraft (ely.by, оффлайн/пиратский или официальный Microsoft).
    /// </summary>
    public class PlayerProfile
    {
        public string Nickname { get; set; } = "Player";
        public string Uuid { get; set; } = "";
        public string SkinUrl { get; set; } = "";
        public string AccessToken { get; set; } = "mock_token";
        public bool IsOffline { get; set; } = false;
        public AuthMode Mode { get; set; } = AuthMode.ElyBy;
    }

    /// <summary>
    /// Сервис аутентификации и профилей.
    /// Поддерживает:
    /// 1. Валидацию никнейма по стандартам Minecraft (3-16 символов).
    /// 2. Детерминированную генерацию стандартного Mojang UUID v3 для оффлайн-режима.
    /// 3. Работу с официальным REST API ely.by Skin System.
    /// 4. Официальную авторизацию через аккаунт Microsoft (OAuth2 / Xbox Live / Mojang).
    /// </summary>
    public static class AuthService
    {
        private static readonly Regex NicknameRegex = new(@"^[a-zA-Z0-9_]{3,16}$", RegexOptions.Compiled);
        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private static JELoginHandler? _msLoginHandler;

        static AuthService()
        {
            HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"ApertureLauncher/{Config.CurrentVersion}");
        }

        private static JELoginHandler GetMicrosoftLoginHandler()
        {
            _msLoginHandler ??= JELoginHandlerBuilder.BuildDefault();
            return _msLoginHandler;
        }

        /// <summary>
        /// Выполняет интерактивный вход через аккаунт Microsoft.
        /// </summary>
        public static async Task<PlayerProfile> LoginWithMicrosoftAsync()
        {
            var handler = GetMicrosoftLoginHandler();
            MSession session = await handler.Authenticate();

            return new PlayerProfile
            {
                Nickname = session.Username ?? "Player",
                Uuid = session.UUID ?? Guid.NewGuid().ToString("N"),
                AccessToken = session.AccessToken ?? "",
                SkinUrl = "",
                IsOffline = false,
                Mode = AuthMode.Microsoft
            };
        }

        /// <summary>
        /// Пытается восстановить сохранённую сессию Microsoft без показа окна входа.
        /// Возвращает null, если пользователь не авторизован или токен истёк.
        /// </summary>
        public static async Task<PlayerProfile?> TrySilentMicrosoftLoginAsync()
        {
            try
            {
                var handler = GetMicrosoftLoginHandler();
                MSession session = await handler.AuthenticateSilently();

                if (session == null || string.IsNullOrWhiteSpace(session.Username) || string.IsNullOrWhiteSpace(session.AccessToken))
                    return null;

                return new PlayerProfile
                {
                    Nickname = session.Username,
                    Uuid = session.UUID ?? Guid.NewGuid().ToString("N"),
                    AccessToken = session.AccessToken,
                    SkinUrl = "",
                    IsOffline = false,
                    Mode = AuthMode.Microsoft
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Выходит из сохранённого аккаунта Microsoft и очищает кеш токенов.
        /// </summary>
        public static async Task LogoutMicrosoftAsync()
        {
            try
            {
                var handler = GetMicrosoftLoginHandler();
                await handler.Signout();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MS LOGOUT ERROR] {ex.Message}");
            }
        }

        /// <summary>
        /// Проверяет валидность никнейма. Выбрасывает ArgumentException, если ник некорректен.
        /// </summary>
        public static string ValidateNickname(string? nickname)
        {
            if (string.IsNullOrWhiteSpace(nickname))
            {
                throw new ArgumentException("Никнейм не может быть пустым.");
            }

            string clean = nickname.Trim();
            if (!NicknameRegex.IsMatch(clean))
            {
                throw new ArgumentException("Никнейм должен содержать от 3 до 16 латинских символов, цифр или знаков подчеркивания (_).");
            }

            return clean;
        }

        /// <summary>
        /// Генерирует детерминированный UUID v3 для оффлайн/пиратского игрока.
        /// </summary>
        public static PlayerProfile GetOfflineProfile(string nickname)
        {
            string validNick = ValidateNickname(nickname);

            byte[] bytes = Encoding.UTF8.GetBytes("OfflinePlayer:" + validNick);
            byte[] hash = MD5.HashData(bytes);

            hash[6] = (byte)((hash[6] & 0x0f) | 0x30);
            hash[8] = (byte)((hash[8] & 0x3f) | 0x80);

            var guid = new Guid(hash);
            string uuidStr = guid.ToString("N");

            return new PlayerProfile
            {
                Nickname = validNick,
                Uuid = uuidStr,
                SkinUrl = "",
                AccessToken = "mock_token",
                IsOffline = true,
                Mode = AuthMode.Pirate
            };
        }

        /// <summary>
        /// Запрашивает профиль игрока из ely.by Skinsystem API.
        /// </summary>
        public static async Task<PlayerProfile> GetElyProfileAsync(string nickname)
        {
            string validNick = ValidateNickname(nickname);
            string encodedNick = Uri.EscapeDataString(validNick);
            string profileUrl = $"{Config.ElybySkinsystemBase}/profile/{encodedNick}";

            try
            {
                using var response = await HttpClient.GetAsync(profileUrl);

                if (response.StatusCode == System.Net.HttpStatusCode.NoContent ||
                    response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    throw new InvalidOperationException($"Игрок '{validNick}' не зарегистрирован на ely.by.");
                }

                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();
                if (string.IsNullOrWhiteSpace(json))
                {
                    throw new InvalidOperationException($"Игрок '{validNick}' не найден на ely.by.");
                }

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string? id = null;
                if (root.TryGetProperty("id", out var idProp))
                {
                    id = idProp.GetString();
                }

                if (string.IsNullOrEmpty(id))
                {
                    throw new InvalidOperationException($"ely.by не вернул UUID для '{validNick}'");
                }

                string cleanUuid = id.Replace("-", "");
                string skinUrl = $"{Config.ElybySkinsystemBase}/skins/{encodedNick}.png";

                return new PlayerProfile
                {
                    Nickname = validNick,
                    Uuid = cleanUuid,
                    SkinUrl = skinUrl,
                    AccessToken = "mock_token",
                    IsOffline = false,
                    Mode = AuthMode.ElyBy
                };
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException($"Ошибка подключения к ely.by: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Парсит строку режима авторизации с обратной совместимостью с флагом IsPirate.
        /// </summary>
        public static AuthMode ResolveAuthMode(LauncherSettings settings)
        {
            if (string.Equals(settings.AuthMode, "microsoft", StringComparison.OrdinalIgnoreCase))
                return AuthMode.Microsoft;
            if (string.Equals(settings.AuthMode, "pirate", StringComparison.OrdinalIgnoreCase))
                return AuthMode.Pirate;
            if (string.Equals(settings.AuthMode, "elyby", StringComparison.OrdinalIgnoreCase))
                return AuthMode.ElyBy;

            return settings.IsPirate ? AuthMode.Pirate : AuthMode.ElyBy;
        }

        /// <summary>
        /// Возвращает URL аватара (головы) игрока для предпросмотра.
        /// </summary>
        public static string GetAvatarUrl(string nickname, AuthMode mode)
        {
            if (mode == AuthMode.Pirate || string.IsNullOrWhiteSpace(nickname))
            {
                return "https://minotar.net/avatar/Steve/64.png";
            }

            string clean = Uri.EscapeDataString(nickname.Trim());
            if (mode == AuthMode.Microsoft)
            {
                return $"https://minotar.net/helm/{clean}/64.png";
            }

            return $"https://minotar.net/helm/{clean}/64.png";
        }
    }
}
