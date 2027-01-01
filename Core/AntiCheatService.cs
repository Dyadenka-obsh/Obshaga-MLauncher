using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace LauncherC.Core
{
    public enum CheatSeverity
    {
        Warning,
        Critical
    }

    public sealed class CheatFinding
    {
        public CheatSeverity Severity { get; init; }
        public string Category { get; init; } = "";
        public string Title { get; init; } = "";
        public string Details { get; init; } = "";
        public string? TargetPath { get; init; }
        public bool CanAutoRemove { get; init; }
    }

    public sealed class AntiCheatReport
    {
        public DateTime Timestamp { get; init; } = DateTime.Now;
        public string Nickname { get; init; } = "";
        public string MinecraftDir { get; init; } = "";
        public int ScannedMods { get; set; }
        public int ScannedResourcePacks { get; set; }
        public int ScannedProcesses { get; set; }
        public List<CheatFinding> Findings { get; } = new();
        public string VerificationHash { get; set; } = "";

        public bool HasCritical => Findings.Any(f => f.Severity == CheatSeverity.Critical);
        public bool HasWarnings => Findings.Any(f => f.Severity == CheatSeverity.Warning);
        public bool IsClean => Findings.Count == 0;
    }

    /// <summary>
    /// Встроенный античит-сканер LauncherC (проверка на софт, читы, аимбот, хитбоксы, X-Ray, автокликеры и инжекторы).
    /// Выполняет 4-этапную проверку:
    /// 1. Параметры JVM (инъекции -javaagent / -agentpath / -Xbootclasspath).
    /// 2. Глубокое сканирование JAR-модов и классов внутри архивов (читы, гост-клиенты, AimBot/AimAssist, KillAura, HitBox, ESP, X-Ray, Baritone).
    /// 3. Проверка ресурспаков на X-Ray и остаточных папок чит-клиентов в директории игры.
    /// 4. Сканирование запущенных процессов Windows на инжекторы, автокликеры и внешний софт.
    /// </summary>
    public static class AntiCheatService
    {
        // Shared HMAC-SHA256 secret for ApertureGuard (NeoForge 1.21.1 mod).
        // Must match the secret compiled into the server-side ApertureGuard mod.
        private const string ApertureGuardHmacSecret = "OBSHAGA_AG_39583ee9e61b7bcdb7c73baff9fe3adbfbeebd2c45196032ba1a82d4d9888549";

        // Белый список самых популярных легитимных модов с Modrinth и CurseForge (1.21.1 / NeoForge / Fabric)
        // и модов сборки OBSHAGA: для них отключаются эвристические проверки имён, но сохраняется проверка
        // на реальные пакеты чит-клиентов внутри .jar (защита от переименования чита под популярный мод).
        private static readonly string[] TrustedModPrefixes =
        {
            // Modrinth Top 100 & оптимизация / библиотеки
            "fabric-api", "forgified-fabric-api", "sodium", "iris", "oculus", "embeddium",
            "entityculling", "moreculling", "cloth-config", "ferritecore", "ferrite-core",
            "modmenu", "lithium", "immediatelyfast", "yet_another_config_lib", "yacl",
            "fabric-language-kotlin", "kotlinforforge", "kotlin-for-forge",
            "xaeros_minimap", "xaeros-minimap", "xaerosworldmap", "xaeros-world-map",
            "entity_texture_features", "entitytexturefeatures", "entity_model_features", "entity-model-features",
            "veinminer", "architectury", "appleskin", "notenoughanimations", "not-enough-animations",
            "reeses-sodium-options", "jei", "emi", "rei", "roughlyenoughitems",
            "skinlayers3d", "3dskinlayers", "modernfix", "continuity", "geckolib",
            "voicechat", "simple-voice-chat", "plasmovoice", "placeholder-api",
            "jade", "wthit", "theoneprobe", "zoomify", "dynamic-fps", "dynamicfps",
            "forgeconfigapiport", "collective", "fancymenu", "puzzleslib", "konkrete",
            "mousetweaks", "mouse-tweaks", "balm", "lambdynamiclights", "nochatreports", "no-chat-reports",
            "sound-physics", "sound_physics", "creativecore", "melody", "chat_heads", "chat-heads",
            "owo-lib", "badoptimizations", "essential", "bookshelf", "krypton", "fzzy_config",
            "indium", "languagereload", "terrablender", "moonlight", "clumps", "searchables",
            "controlling", "c2me", "inventoryprofilesnext", "shulkerboxtooltip", "ambientsounds",
            "presencefootsteps", "enchdesc", "enchantment-descriptions", "debugify", "malilib",
            "biomesoplenty", "biomes-o-plenty", "distanthorizons", "memoryleakfix", "iceberg",
            "resourcefullib", "patchouli", "yungsapi", "libipn", "cobblemon", "betterf3",
            "supermartijn642", "cherishedworlds", "curios", "modelfix", "tacz", "timeless-and-classics",
            "coroutil", "midnightlib", "packetfixer", "visuality", "cubes-without-borders",
            "morechathistory", "euphoriapatcher", "supplementaries", "rrls", "player-animation-lib",
            "playeranimator", "litematica", "waystones", "carryon", "carry-on",
            // CurseForge Top 1.21.1 / NeoForge & OBSHAGA
            "create", "railways", "steam_rails", "flywheel", "mekanism", "appliedenergistics2", "ae2",
            "sophisticatedcore", "sophisticatedbackpacks", "sophisticatedstorage",
            "ars_nouveau", "irons_spellbooks", "alexsmobs", "born_in_chaos", "farmersdelight",
            "quark", "zeta", "botania", "twilightforest", "iceandfire", "journeymap",
            "minecolonies", "domum_ornamentum", "structurize", "multipiston", "blockui",
            "changed", "superbwarfare", "botarium", "ad_astra", "thermal", "cofh_core",
            "immersiveengineering", "enderio", "mysticalagriculture", "cucumber", "lootr",
            "ftb-", "ftblibrary", "ftbchunks", "ftbteams", "ftbquests", "customskinloader",
            "spark", "canary", "radium", "starlight", "smoothboot", "lazydfu",
            "corpse", "gravestone", "comforts", "naturescompass", "explorerscompass",
            "travelersbackpack", "ironchest", "storagedrawers", "tconstruct", "mantle",
            "biomeswevegone", "terralith", "incendium", "nullscape", "dungeons_and_taverns",
            "cataclysm", "citadel", "lionfishapi", "azurelib", "framework", "mrcrayfish",
            "valkyrienskies", "eureka", "clockwork", "copycats", "sliceanddice", "apertureguard"
        };

        // Известные чит-клиенты, гост-софт и читерские моды (точные токены без ложных срабатываний)
        private static readonly string[] KnownCheatClients =
        {
            "wurst", "meteor-client", "meteorclient", "meteordev", "aristois",
            "liquidbounce", "ccbluex", "thunderhack", "catlean", "expensiveclient",
            "celestialclient", "celestialrecode", "nursultan", "akrien", "wexside", "deadcode",
            "doomsday", "vapeclient", "vapev4", "slinky", "rusherhack", "bozeclient",
            "bleachhack", "kamiblue", "salhack", "earthhack", "phobosclient",
            "baritone", "cabaletta", "seedcracker", "forgehax", "inertiaclient",
            "impactclient", "futureclient", "lambda-client", "konasclient",
            "wildclient", "eternityclient", "entropyclient", "karmaclient",
            "prestigehack", "flauncher-cheat", "cortexclient", "grimclient"
        };

        // Точные сигнатуры чит-модулей (аим, киллаура, хитбоксы, ВХ/ESP, X-Ray и т.д.) внутри классов/названий модов.
        // Подобраны так, чтобы исключить ложные срабатывания на легитимные моды (например, "claim" или оружейный "AimingHandler").
        private static readonly (string Token, string Label)[] CheatModuleSignatures =
        {
            ("aimbot", "AimBot (автонаводка)"),
            ("aimassist", "AimAssist (доводка прицела)"),
            ("silentaim", "SilentAim (скрытый аим)"),
            ("bowaimbot", "BowAimbot (автонаводка лука)"),
            ("killaura", "KillAura (автоатака)"),
            ("crystalaura", "CrystalAura"),
            ("triggerbot", "TriggerBot (автовыстрел/удар)"),
            ("hitboxexpander", "HitBox Expander (увеличение хитбоксов)"),
            ("expandedhitbox", "HitBox Expander (увеличение хитбоксов)"),
            ("reachhack", "Reach (увеличение дистанции удара)"),
            ("autoclicker", "AutoClicker (встроенный автокликер)"),
            ("autototemhack", "AutoTotem Cheat"),
            ("chestesp", "ChestESP (просвет сундуков)"),
            ("playeresp", "PlayerESP / WallHack (просвет игроков)"),
            ("entityesp", "EntityESP / WallHack"),
            ("blockesp", "BlockESP (просвет блоков)"),
            ("wallhack", "WallHack (ВХ)"),
            ("nametagshack", "NameTags Hack"),
            ("xray", "X-Ray (просвет руд/баз)"),
            ("advancedxray", "Advanced X-Ray"),
            ("cavefinder", "CaveFinder / X-Ray"),
            ("seedcracker", "SeedCracker (взлом сида мира)"),
            ("scaffoldwalk", "Scaffold Hack"),
            ("flyhack", "FlyHack"),
            ("speedhack", "SpeedHack"),
            ("nofallhack", "NoFall Hack"),
            ("freecam", "Freecam (свободная камера сквозь стены)")
        };

        // Подозрительные папки чит-клиентов внутри директории игры или %APPDATA%
        private static readonly string[] CheatDirectories =
        {
            "meteor-client", "wurst", "LiquidBounce", "ThunderHack", "Celestial",
            "Nursultan", "Expensive", "CatLean", "Akrien", "WexSide",
            "DeadCode", "Doomsday", "Vape", "RusherHack", "Aristois", "baritone"
        };

        // Внешний софт: инжекторы, чит-лоадеры, макросы и автокликеры в процессах Windows
        private static readonly (string ProcToken, string Label, CheatSeverity Severity)[] SuspiciousProcesses =
        {
            ("cheatengine", "Cheat Engine (редактор памяти / SpeedHack)", CheatSeverity.Critical),
            ("xenos", "Xenos DLL Injector (инжектор софта)", CheatSeverity.Critical),
            ("extremeinjector", "Extreme Injector (DLL-инжектор)", CheatSeverity.Critical),
            ("exloader", "ExLoader (загрузчик читов)", CheatSeverity.Critical),
            ("vape", "Vape Ghost Client (внешний гост-клиент)", CheatSeverity.Critical),
            ("slinky", "Slinky Ghost Client", CheatSeverity.Critical),
            ("doomsday", "Doomsday Ghost Client", CheatSeverity.Critical),
            ("entropy", "Entropy Ghost Client", CheatSeverity.Critical),
            ("nursultan", "Nursultan Client Loader", CheatSeverity.Critical),
            ("celestial", "Celestial Client Loader", CheatSeverity.Critical),
            ("catlean", "CatLean Client", CheatSeverity.Critical),
            ("akrien", "Akrien Client", CheatSeverity.Critical),
            ("wexside", "WexSide Loader", CheatSeverity.Critical),
            ("thunderhack", "ThunderHack Loader", CheatSeverity.Critical),
            ("opautoclicker", "OP Auto Clicker (автокликер)", CheatSeverity.Warning),
            ("autoclicker", "AutoClicker (сторонний автокликер)", CheatSeverity.Warning),
            ("gsautoclicker", "GS Auto Clicker", CheatSeverity.Warning),
            ("speedautoclicker", "Speed AutoClicker", CheatSeverity.Warning),
            ("tinytask", "TinyTask (макрос-рекордер)", CheatSeverity.Warning),
            ("processhacker", "Process Hacker (возможен инжект DLL в javaw.exe)", CheatSeverity.Warning),
            ("systeminformer", "System Informer (возможен инжект DLL в javaw.exe)", CheatSeverity.Warning)
        };

        public static Task<AntiCheatReport> ScanAsync(LauncherSettings settings, IProgress<(double Percent, string Stage)>? progress = null)
        {
            return Task.Run(() => ExecuteScan(settings, progress));
        }

        private static AntiCheatReport ExecuteScan(LauncherSettings settings, IProgress<(double Percent, string Stage)>? progress)
        {
            string mcDir = SettingsManager.GetActiveMinecraftPath(settings);
            var report = new AntiCheatReport
            {
                Timestamp = DateTime.Now,
                Nickname = string.IsNullOrWhiteSpace(settings.LastNickname) ? "Unknown" : settings.LastNickname.Trim(),
                MinecraftDir = mcDir
            };

            // ЭТАП 1: Проверка аргументов JVM на скрытые агенты (-javaagent / -agentpath)
            progress?.Report((10, "Этап 1/4: Проверка параметров JVM и Java-агентов..."));
            ScanJvmArguments(settings, report);

            // ЭТАП 2: Глубокое сканирование папки mods (имена, манифесты и классы внутри .jar)
            progress?.Report((35, "Этап 2/4: Глубокий анализ JAR-модов на читы, софт и аим..."));
            ScanModsDirectory(mcDir, report);

            // ЭТАП 3: Проверка ресурспаков (X-Ray) и остаточных папок чит-клиентов
            progress?.Report((70, "Этап 3/4: Проверка ресурспаков (X-Ray) и директорий клиента..."));
            ScanResourcePacksAndFolders(mcDir, report);

            // ЭТАП 4: Сканирование активных процессов Windows (инжекторы, гост-софт, автокликеры)
            progress?.Report((90, "Этап 4/4: Сканирование процессов памяти и инжекторов..."));
            ScanRunningProcesses(report);

            // Формирование контрольного хэша проверки (для скриншота/отчёта администрации)
            report.VerificationHash = ComputeReportHash(report);
            progress?.Report((100, "Проверка завершена."));

            return report;
        }

        private static void ScanJvmArguments(LauncherSettings settings, AntiCheatReport report)
        {
            string jvm = settings.JvmArguments ?? "";
            if (string.IsNullOrWhiteSpace(jvm)) return;

            string[] forbiddenFlags = { "-javaagent:", "-agentlib:", "-agentpath:", "-Xbootclasspath" };
            foreach (var flag in forbiddenFlags)
            {
                if (jvm.Contains(flag, StringComparison.OrdinalIgnoreCase))
                {
                    report.Findings.Add(new CheatFinding
                    {
                        Severity = CheatSeverity.Critical,
                        Category = "JVM Инъекция",
                        Title = $"Обнаружен запрещённый флаг запуска {flag.TrimEnd(':')}",
                        Details = "Используется для инжекта Ghost-клиентов и софта напрямую в виртуальную машину Java.",
                        CanAutoRemove = true
                    });
                }
            }
        }

        private static void ScanModsDirectory(string mcDir, AntiCheatReport report)
        {
            string modsDir = Path.Combine(mcDir, "mods");
            if (!Directory.Exists(modsDir)) return;

            string[] files;
            try
            {
                files = Directory.GetFiles(modsDir)
                    .Where(f => f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
            }
            catch
            {
                return;
            }

            report.ScannedMods = files.Length;

            foreach (var file in files)
            {
                bool isDisabled = file.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                string fileName = Path.GetFileName(file);
                string lowerName = fileName.ToLowerInvariant();
                string normalizedName = NormalizeAlphaNum(lowerName);
                bool isTrustedMod = IsTrustedLegitimateMod(lowerName);

                // 2.1 Проверка по названию файла (пропускаем для популярных модов из белого списка)
                string? matchedReason = isTrustedMod ? null : MatchCheatNameOrModule(lowerName, normalizedName);

                // 2.2 Проверка на моды увеличения хитбоксов (например, hitbox-1.21.jar, BushHitbox и т.п.)
                if (!isTrustedMod && matchedReason == null &&
                    (lowerName.StartsWith("hitbox", StringComparison.OrdinalIgnoreCase) ||
                     lowerName.Contains("hitbox_", StringComparison.OrdinalIgnoreCase) ||
                     lowerName.Contains("hitbox-", StringComparison.OrdinalIgnoreCase)))
                {
                    matchedReason = "HitBox Cheat (мод на изменение/расширение хитбоксов)";
                }

                // 2.3 Глубокое сканирование содержимого JAR-архива (для доверенных модов проверяются только строгие пакеты чит-клиентов)
                if (matchedReason == null)
                {
                    matchedReason = InspectJarArchive(file, strictPackagesOnly: isTrustedMod);
                }

                if (matchedReason != null)
                {
                    report.Findings.Add(new CheatFinding
                    {
                        Severity = isDisabled ? CheatSeverity.Warning : CheatSeverity.Critical,
                        Category = isDisabled ? "Отключённый мод" : "Мод / Софт",
                        Title = $"{fileName} — {matchedReason}",
                        Details = isDisabled
                            ? "Файл чита отключён (.disabled), но присутствует в папке mods. Рекомендуется удалить."
                            : $"Активный чит-модуль в папке mods: {file}",
                        TargetPath = file,
                        CanAutoRemove = true
                    });
                }
            }
        }

        private static string? MatchCheatNameOrModule(string rawLower, string normalizedAlphaNum)
        {
            foreach (var client in KnownCheatClients)
            {
                string cleanClient = NormalizeAlphaNum(client.ToLowerInvariant());
                if (!string.IsNullOrEmpty(cleanClient) && normalizedAlphaNum.Contains(cleanClient, StringComparison.Ordinal))
                {
                    return $"Чит-клиент / софт ({client.Trim()})";
                }
            }

            foreach (var (token, label) in CheatModuleSignatures)
            {
                if (normalizedAlphaNum.Contains(token, StringComparison.Ordinal))
                {
                    return label;
                }
            }

            return null;
        }

        private static bool IsTrustedLegitimateMod(string lowerFileName)
        {
            foreach (var prefix in TrustedModPrefixes)
            {
                if (lowerFileName.StartsWith(prefix, StringComparison.Ordinal))
                {
                    if (lowerFileName.Length == prefix.Length) return true;
                    char next = lowerFileName[prefix.Length];
                    if (next == '-' || next == '_' || next == '+' || next == '.' || char.IsDigit(next))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static string? InspectJarArchive(string jarPath, bool strictPackagesOnly = false)
        {
            try
            {
                using var archive = ZipFile.OpenRead(jarPath);
                int classChecked = 0;

                foreach (var entry in archive.Entries)
                {
                    string fullName = entry.FullName;
                    string lower = fullName.ToLowerInvariant();

                    // Проверяем пакеты классов (.class) и метаданные модов
                    if (lower.EndsWith(".class", StringComparison.Ordinal))
                    {
                        if (++classChecked > 4500) break; // Защита от гигантских легитимных библиотек

                        // Явные пакеты известных чит-клиентов и чит-модов (100% точность, без ложных срабатываний)
                        if (lower.StartsWith("meteordev/", StringComparison.Ordinal) ||
                            lower.StartsWith("net/wurstclient/", StringComparison.Ordinal) ||
                            lower.StartsWith("net/ccbluex/liquidbounce/", StringComparison.Ordinal) ||
                            lower.StartsWith("thunder/hack/", StringComparison.Ordinal) ||
                            lower.StartsWith("baritone/", StringComparison.Ordinal) ||
                            lower.StartsWith("cabaletta/", StringComparison.Ordinal) ||
                            lower.StartsWith("kaptainwutax/seedcracker", StringComparison.Ordinal) ||
                            lower.StartsWith("net/xolt/freecam/", StringComparison.Ordinal) ||
                            lower.StartsWith("me/earth/earthhack/", StringComparison.Ordinal) ||
                            lower.StartsWith("org/rusherhack/", StringComparison.Ordinal) ||
                            lower.StartsWith("net/futureclient/", StringComparison.Ordinal) ||
                            lower.StartsWith("me/deftware/aristois/", StringComparison.Ordinal) ||
                            lower.StartsWith("com/bozeclient/", StringComparison.Ordinal) ||
                            lower.StartsWith("org/bleachhack/", StringComparison.Ordinal) ||
                            lower.StartsWith("me/zeroeightsix/kami/", StringComparison.Ordinal) ||
                            lower.StartsWith("wtf/expensive/", StringComparison.Ordinal) ||
                            lower.StartsWith("im/expensive/", StringComparison.Ordinal) ||
                            lower.StartsWith("ru/nursultan/", StringComparison.Ordinal) ||
                            lower.StartsWith("org/celestial/", StringComparison.Ordinal) ||
                            lower.StartsWith("ru/catlean/", StringComparison.Ordinal) ||
                            lower.StartsWith("pro/mikey/xray/", StringComparison.Ordinal))
                        {
                            return $"Сигнатура чит-класса ({fullName})";
                        }

                        if (strictPackagesOnly) continue;

                        // Проверяем имя самого класса (без пути) на явные чит-модули (KillAura, AimBot, AimAssist, TriggerBot, ChestESP, XRay)
                        int slash = lower.LastIndexOf('/');
                        string shortClass = slash >= 0 ? lower[(slash + 1)..^6] : lower[..^6];
                        string normClass = NormalizeAlphaNum(shortClass);

                        foreach (var (token, label) in CheatModuleSignatures)
                        {
                            // Исключаем легитимные compat/mixin/config-классы интеграции (например, Create: Steam 'n' Rails, Simple Voice Chat)
                            if (token == "freecam" &&
                                (lower.Contains("/compat/", StringComparison.Ordinal) ||
                                 lower.Contains("/integration/", StringComparison.Ordinal) ||
                                 normClass.Contains("mixin", StringComparison.Ordinal) ||
                                 normClass.Contains("compat", StringComparison.Ordinal) ||
                                 normClass.Contains("mode", StringComparison.Ordinal) ||
                                 normClass.Contains("util", StringComparison.Ordinal)))
                            {
                                continue;
                            }

                            if (normClass.Equals(token, StringComparison.Ordinal) ||
                                normClass.EndsWith(token, StringComparison.Ordinal) ||
                                normClass.StartsWith(token, StringComparison.Ordinal))
                            {
                                return $"{label} (класс {shortClass})";
                            }
                        }
                    }
                    else if (lower.EndsWith("mods.toml", StringComparison.Ordinal) ||
                             lower.EndsWith("fabric.mod.json", StringComparison.Ordinal))
                    {
                        if (entry.Length > 0 && entry.Length < 65536)
                        {
                            using var sr = new StreamReader(entry.Open(), Encoding.UTF8);
                            string meta = sr.ReadToEnd().ToLowerInvariant();
                            foreach (var client in KnownCheatClients)
                            {
                                string c = client.Trim().ToLowerInvariant();
                                if (meta.Contains($"modid=\"{c}\"", StringComparison.Ordinal) ||
                                    meta.Contains($"modid = \"{c}\"", StringComparison.Ordinal) ||
                                    meta.Contains($"\"id\": \"{c}\"", StringComparison.Ordinal) ||
                                    meta.Contains($"\"id\":\"{c}\"", StringComparison.Ordinal))
                                {
                                    return $"Чит-мод в манифесте ({client.Trim()})";
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Повреждённый архив пропускаем
            }

            return null;
        }

        private static void ScanResourcePacksAndFolders(string mcDir, AntiCheatReport report)
        {
            // 3.1 Проверка resourcepacks на X-Ray текстуры
            string rpDir = Path.Combine(mcDir, "resourcepacks");
            if (Directory.Exists(rpDir))
            {
                try
                {
                    var rpEntries = Directory.GetFileSystemEntries(rpDir);
                    report.ScannedResourcePacks = rpEntries.Length;

                    string[] xrayKeywords = { "xray", "x-ray", "x_ray", "oreoutliner", "cavefinder", "wallhack" };
                    foreach (var path in rpEntries)
                    {
                        string name = Path.GetFileName(path);
                        string lower = name.ToLowerInvariant();
                        if (xrayKeywords.Any(k => lower.Contains(k, StringComparison.Ordinal)))
                        {
                            report.Findings.Add(new CheatFinding
                            {
                                Severity = CheatSeverity.Critical,
                                Category = "Ресурспак (X-Ray)",
                                Title = $"{name} — X-Ray текстурпак",
                                Details = $"Запрещённый прозрачный ресурспак в папке resourcepacks: {path}",
                                TargetPath = path,
                                CanAutoRemove = true
                            });
                        }
                    }
                }
                catch { }
            }

            // 3.2 Проверка остаточных папок чит-клиентов в директории игры
            foreach (var cheatFolder in CheatDirectories)
            {
                string candidate = Path.Combine(mcDir, cheatFolder);
                if (Directory.Exists(candidate))
                {
                    report.Findings.Add(new CheatFinding
                    {
                        Severity = CheatSeverity.Warning,
                        Category = "Следы софта",
                        Title = $"Обнаружена папка конфигураций чита «{cheatFolder}»",
                        Details = $"Путь: {candidate}",
                        TargetPath = candidate,
                        CanAutoRemove = true
                    });
                }
            }
        }

        private static void ScanRunningProcesses(AntiCheatReport report)
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcesses();
            }
            catch
            {
                return;
            }

            report.ScannedProcesses = processes.Length;
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var proc in processes)
            {
                try
                {
                    string pName = proc.ProcessName;
                    if (string.IsNullOrWhiteSpace(pName) || !seenNames.Add(pName)) continue;

                    string norm = NormalizeAlphaNum(pName.ToLowerInvariant());
                    foreach (var (token, label, severity) in SuspiciousProcesses)
                    {
                        if (norm.Contains(token, StringComparison.Ordinal))
                        {
                            report.Findings.Add(new CheatFinding
                            {
                                Severity = severity,
                                Category = "Активный процесс",
                                Title = $"{pName}.exe — {label}",
                                Details = severity == CheatSeverity.Critical
                                    ? "Обнаружен запущенный чит-софт / инжектор в оперативной памяти. Закройте программу!"
                                    : "Обнаружена сторонняя утилита (автокликер / макрос / отладчик процессов).",
                                CanAutoRemove = false
                            });
                            break;
                        }
                    }
                }
                catch { }
                finally
                {
                    try { proc.Dispose(); } catch { }
                }
            }
        }

        /// <summary>
        /// Автоматически удаляет найденные чит-файлы, X-Ray ресурспаки, папки читов и очищает запрещённые JVM-флаги.
        /// </summary>
        public static int CleanupFindings(AntiCheatReport report, LauncherSettings settings, Action<string>? log = null)
        {
            int cleaned = 0;

            foreach (var f in report.Findings.Where(x => x.CanAutoRemove))
            {
                try
                {
                    if (f.Category == "JVM Инъекция")
                    {
                        settings.JvmArguments = Config.DefaultJvmArguments;
                        SettingsManager.SaveSettings(settings);
                        cleaned++;
                        log?.Invoke("[ANTICHEAT] Сброшены подозрительные аргументы JVM.");
                    }
                    else if (!string.IsNullOrEmpty(f.TargetPath))
                    {
                        if (File.Exists(f.TargetPath))
                        {
                            File.Delete(f.TargetPath);
                            cleaned++;
                            log?.Invoke($"[ANTICHEAT] Удалён файл: {Path.GetFileName(f.TargetPath)}");
                        }
                        else if (Directory.Exists(f.TargetPath))
                        {
                            Directory.Delete(f.TargetPath, recursive: true);
                            cleaned++;
                            log?.Invoke($"[ANTICHEAT] Удалена папка: {Path.GetFileName(f.TargetPath)}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    log?.Invoke($"[ANTICHEAT ERROR] Не удалось удалить {f.Title}: {ex.Message}");
                }
            }

            return cleaned;
        }

        public static string FormatTextReport(AntiCheatReport report)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== APERTURE SCIENCE ANTICHEAT REPORT (OBSHAGA) ===");
            sb.AppendLine($"Дата проверки : {report.Timestamp:dd.MM.yyyy HH:mm:ss}");
            sb.AppendLine($"Игрок         : {report.Nickname}");
            sb.AppendLine($"Версия клиента: v{Config.CurrentVersion}");
            sb.AppendLine($"Папка игры    : {report.MinecraftDir}");
            sb.AppendLine($"Проверено     : модов {report.ScannedMods} | ресурспаков {report.ScannedResourcePacks} | процессов {report.ScannedProcesses}");

            string verdict = report.HasCritical
                ? "⛔ ОБНАРУЖЕН ЗАПРЕЩЁННЫЙ СОФТ / ЧИТЫ"
                : (report.HasWarnings ? "⚠ ОБНАРУЖЕНЫ ПОДОЗРИТЕЛЬНЫЕ ЭЛЕМЕНТЫ" : "✓ ЧИСТО (ЧИТЫ, СОФТ И АИМ НЕ НАЙДЕНЫ)");
            sb.AppendLine($"Вердикт       : {verdict}");

            if (report.Findings.Count > 0)
            {
                sb.AppendLine("--- Детали обнаружений ---");
                foreach (var f in report.Findings)
                {
                    string tag = f.Severity == CheatSeverity.Critical ? "[CRITICAL]" : "[WARNING]";
                    sb.AppendLine($"{tag} [{f.Category}] {f.Title}");
                }
            }

            sb.AppendLine($"Код верификации: {report.VerificationHash}");
            sb.AppendLine("===================================================");
            return sb.ToString();
        }

        /// <summary>
        /// Вычисляет детерминированный SHA-256 хэш содержимого папки mods (имя в нижнем регистре + размер каждого .jar).
        /// </summary>
        public static string ComputeModsDirectoryHash(string minecraftDir)
        {
            var sb = new StringBuilder();
            string modsDir = Path.Combine(minecraftDir, "mods");
            if (Directory.Exists(modsDir))
            {
                try
                {
                    var jars = Directory.GetFiles(modsDir, "*.jar", SearchOption.TopDirectoryOnly)
                        .Select(p => new FileInfo(p))
                        .OrderBy(fi => fi.Name.ToLowerInvariant(), StringComparer.Ordinal);

                    foreach (var fi in jars)
                    {
                        sb.Append(fi.Name.ToLowerInvariant())
                          .Append(':')
                          .Append(fi.Length)
                          .Append('\n');
                    }
                }
                catch
                {
                    // В случае ошибки чтения папки формируется хэш собранной части
                }
            }

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        /// <summary>
        /// Формирует подписанный HMAC-SHA256 отчёт античита в формате <base64urlJson>.<base64urlSig>
        /// для передачи в JVM через -Daperture.acReport и верификации модом ApertureGuard.
        /// </summary>
        public static string BuildSignedLauncherReport(AntiCheatReport report, string nickname, string uuid, string minecraftDir)
        {
            var payload = new
            {
                v = 1,
                nick = nickname,
                uuid = uuid,
                ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                lv = Config.CurrentVersion,
                acClean = !report.HasCritical,
                acHash = report.VerificationHash,
                mods = report.ScannedMods,
                rp = report.ScannedResourcePacks,
                proc = report.ScannedProcesses,
                modsHash = ComputeModsDirectoryHash(minecraftDir)
            };

            string json = JsonSerializer.Serialize(payload);
            string payloadB64 = ToBase64Url(Encoding.UTF8.GetBytes(json));

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(ApertureGuardHmacSecret));
            byte[] sig = hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64));
            string sigB64 = ToBase64Url(sig);

            return $"{payloadB64}.{sigB64}";
        }

        private static string ToBase64Url(byte[] data)
        {
            return Convert.ToBase64String(data)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static string ComputeReportHash(AntiCheatReport report)
        {
            string payload = $"{report.Timestamp:yyyyMMddHHmmss}|{report.Nickname}|{report.ScannedMods}|{report.Findings.Count}|OBSHAGA_AC_V22";
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(bytes)[..16];
        }

        private static string NormalizeAlphaNum(string input)
        {
            var sb = new StringBuilder(input.Length);
            foreach (char c in input)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
