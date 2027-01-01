# Aperture Science Minecraft Launcher (LauncherC v3.1.0)

[![.NET 10](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Version](https://img.shields.io/badge/Version-3.1.0-38BDF8)](https://github.com/Dyadenka-obsh/Obshaga-MLauncher)
[![Minecraft](https://img.shields.io/badge/Minecraft-1.21.1%20%2B%20NeoForge-357A38?logo=minecraft)](https://neoforged.net/)
[![Project](https://img.shields.io/badge/Project-OBSHAGA-38BDF8)](https://discord.gg/obshagaf)

**[🇷🇺 Русская версия](#-русская-версия) | [🇬🇧 English version](#-english-version)**

---

## 🇷🇺 Русская версия

Современный кастомный лаунчер Minecraft для проекта **OBSHAGA**, написанный на **C# (.NET 10 WPF)** с живыми темами, встроенным менеджером модов, античитом, веб-установщиком в 1 клик и автообновлением с GitHub.

### 🚀 Ключевые возможности v3.1.0 — "APERTURE GUARD, LIVE SKINS & RETRO 1973"

1. **Автономный билд со встроенным .NET 10 + Веб-установщик (`ApertureSetup.exe`, 34 КБ)**:
   - В `LauncherC.exe` встроен `.NET 10 Desktop Runtime` (single-file win-x64), поэтому лаунчер работает без отдельной установки .NET; веб-установщик сам скачивает последний релиз с GitHub в `%LocalAppData%\ApertureLauncher`, создаёт ярлыки и запускает приложение.
2. **Живой предпросмотр скина игрока (`SkinPreviewService`)**:
   - Автоматически загружает голову скина со вторым слоем (шапка/волосы) и 10-минутным кэшем: `skinsystem.ely.by` для Ely.by, официальный Mojang API для Microsoft и локальный пиксель-арт Стива для пиратского режима (оффлайн).
3. **Защита сервера `ApertureGuard` + Античит (`🛡 Античит`)**:
   - 4-этапная предполётная проверка (JVM-агенты, байткод `.jar`, X-Ray ресурспаки, активные процессы) + генерация подписанного `HMAC-SHA256` отчёта (`-Daperture.acReport` с SHA-256 хэшем `mods/`) для проверки серверным модом `ApertureGuard` (NeoForge 1.21.1) на `newobshaga.my-craft.cc.`.
4. **Полное автообновление с GitHub и мультиязычность (RU / EN / UK)**:
   - Автоматическое скачивание и установка релизов (кнопка в Настройках + команда `update` в терминале `APERTURE>`), встроенные словари локализации для всего UI, меню, терминала и пасхалок.
5. **4 живые темы оформления и 12 курсоров**:
   - **Modern 2.1 Blue**, **Retro 1973 CRT** (с эксклюзивными пасхалками Кейва Джонсона, тревогой Black Mesa, горючим лимоном и шуточками про то, что это НЕ Python), **New Year Edition ❄** (3-слойный снегопад, сугробы, снегоуборочные машины, домик с дымом и гирлянда) и **Changed (`Dark Latex Lab`)** (7 акцентов, бесконечный коридор и бегущий персонаж).
6. **Менеджер модов, Aperture Toolbox (`🧰`), Галерея (`📸`) и Терминал `APERTURE>`**:
   - Вкладка `🧩 МОДЫ` (поиск, Drag & Drop `.jar`, контекстное меню ПКМ), бэкапы миров в 1 клик, шейдеры, ресурспаки, мультиаккаунты со статистикой, командная строка (`help`, `status`, `diag`, `ac`, `update`, `theme`, `cave`, `blackmesa`, `lemon`, `egg`, `mods`, `tools`, `shots`, `ram`, `eco`, `clear`) и телеметрия ОЗУ/диска.

### 📂 Структура проекта
```text
LauncherC/
├── Assets/                         # Иконки, фоны, курсоры, спрайты (logo_m.png, logo_1973.png, changed_runner*.png, Cursors/)
├── Core/                           # Ядро и бизнес-логика (v3.0.1)
│   ├── AntiCheatService.cs         # 4-этапный античит и сканер читов/агентов
│   ├── AppUpdaterService.cs        # Распаковка и self-update перезапуск
│   ├── AuthService.cs              # Ely.by, оффлайн UUID v3 и Microsoft OAuth2
│   ├── BackupManager.cs            # Бэкапы и восстановление миров (.zip)
│   ├── Config.cs                   # Глобальные константы (v3.0.1, MC 1.21.1, сервер)
│   ├── DiagnosticsService.cs       # Системная и сетевая диагностика
│   ├── DiscordRpcManager.cs        # Статус присутствия в Discord
│   ├── JavaManager.cs              # Поиск и автозагрузка Java 21
│   ├── LocalizationManager.cs      # Мультиязычность (ru, en, uk)
│   ├── LogExporterService.cs       # Экспорт диагностического отчёта
│   ├── MinecraftLauncherService.cs # Установка NeoForge и запуск Minecraft
│   ├── PackwizManager.cs           # Синхронизация сборки через Packwiz (SHA-256)
│   ├── ProfileManager.cs           # Мультиаккаунты и трекер времени игры
│   ├── ResourcePackManager.cs      # Менеджер шейдеров и ресурспаков
│   ├── ServerStatusService.cs      # Живой онлайн сервера newobshaga.my-craft.cc.
│   ├── SettingsManager.cs          # Настройки settings.json и миграция
│   ├── SkinPreviewService.cs       # Загрузка и обрезка головы скина (Ely.by / Mojang / Стив)
│   ├── SoundEffectService.cs       # Тематические звуки интерфейса и клавиш
│   ├── SystemTelemetryService.cs   # Телеметрия ОЗУ и свободного места на диске
│   ├── ThemeManager.cs             # Темы Modern, Retro, NewYear, Changed + авто-сезон
│   └── UpdateChecker.cs            # Проверка релизов GitHub и скачивание .zip
├── Installer/                      # Сборка Inno Setup 6 (.iss + .zip)
├── WebInstaller/                   # Компактный веб-установщик ApertureSetup.exe (34 КБ)
├── UI/                             # Окна WPF (MainWindow, SettingsWindow, UpdateDialog, AntiCheatWindow, ScreenshotsWindow, ToolboxWindow)
├── lang/                           # Файлы локализации (ru.json, en.json, uk.json)
├── changelog.txt                   # История изменений
└── LauncherC.csproj                # Проект .NET 10 WPF
```

### 🔨 Сборка проекта

```powershell
# Сборка лаунчера (Release)
dotnet build -c Release

# Публикация автономной сборки (win-x64)
dotnet publish -c Release -r win-x64 --self-contained true -o .\publish\ApertureLauncher

# Сборка компактного веб-установщика ApertureSetup.exe (34 КБ)
powershell -ExecutionPolicy Bypass -File .\WebInstaller\build_web_installer.ps1
```

---

## 🇬🇧 English version

A modern custom Minecraft launcher for the **OBSHAGA** project, built with **C# (.NET 10 WPF)** featuring living themes, built-in Mods Manager, Anti-Cheat scanner, 1-click Web Installer, and GitHub Auto-Update.

### 🚀 Highlights in v3.1.0 — "APERTURE GUARD, LIVE SKINS & RETRO 1973"

- **Self-Contained .NET 10 Build + 34 KB One-Click Web Installer (`ApertureSetup.exe`)**: full `.NET 10 Desktop Runtime` bundled directly inside `LauncherC.exe`, plus a zero-dependency GitHub bootstrapper that installs to `%LocalAppData%\ApertureLauncher` and creates Desktop & Start Menu shortcuts.
- **Live Skin Head Preview (`SkinPreviewService`)**: renders player heads with the 2nd hat/hair overlay and 10-minute cache directly from `skinsystem.ely.by` (Ely.by), official Mojang API (Microsoft), and a local pixel-art Steve fallback (Pirate/offline).
- **ApertureGuard Server Binding & 4-Stage Anti-Cheat**: pre-launch JVM/JAR/resourcepack/process scan + HMAC-SHA256 signed report (`-Daperture.acReport` with SHA-256 `mods/` hash) verified by the `ApertureGuard` NeoForge 1.21.1 mod on `newobshaga.my-craft.cc.`.
- **Full RU / EN / UK Localization & Retro 1973 Cave Johnson Easter Eggs**: completely localized UI, dialogs, terminal CLI, and Easter eggs — including exclusive Retro 1973 Cave Johnson Intercom Alerts (anti-Black Mesa), Combustible Lemon, and "NOT written in Python" archive quotes (`cave` / `blackmesa` / `lemon` in CLI).
- **4 Living Themes, 12 Cursors & Pro Tools**: Modern 2.1 Blue, Retro 1973 CRT, New Year Edition (parallax snow, snowdrifts, snowplows, cabin & garland), Changed (7 accents & runner), Built-in Mods tab (Drag & Drop `.jar`), Aperture Toolbox (Worlds/Backups, Shaders, Resourcepacks, Profiles), Screenshots Gallery, `APERTURE>` CLI, and live telemetry.

### 🔨 Build & Package

```powershell
# Build Release
dotnet build -c Release

# Publish self-contained win-x64 build
dotnet publish -c Release -r win-x64 --self-contained true -o .\publish\ApertureLauncher

# Build compact 34 KB Web Installer (ApertureSetup.exe)
powershell -ExecutionPolicy Bypass -File .\WebInstaller\build_web_installer.ps1
```

### 📄 License

Distributed under the **MIT License**. See [LICENSE](LICENSE) for more information.
