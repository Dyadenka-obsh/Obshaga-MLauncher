# Aperture Science Minecraft Launcher (LauncherC v3.0.1 — "APERTURE OMEGA")

[![.NET 10](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Version](https://img.shields.io/badge/Version-3.0.1%20OMEGA-38BDF8)](https://github.com/Dyadenka-obsh/Obshaga-MLauncher)
[![Minecraft](https://img.shields.io/badge/Minecraft-1.21.1%20%2B%20NeoForge-357A38?logo=minecraft)](https://neoforged.net/)
[![Project](https://img.shields.io/badge/Project-OBSHAGA-38BDF8)](https://discord.gg/obshagaf)

**[🇷🇺 Русская версия](#-русская-версия) | [🇬🇧 English version](#-english-version)**

---

## 🇷🇺 Русская версия

Современный кастомный лаунчер Minecraft для проекта **OBSHAGA**, написанный на **C# (.NET 10 WPF)** с живыми темами, встроенным менеджером модов, античитом, веб-установщиком в 1 клик и автообновлением с GitHub.

### 🚀 Ключевые возможности v3.0.1 — "APERTURE OMEGA"

1. **Веб-установщик в 1 клик (`ApertureSetup.exe`, 34 КБ)**:
   - Не требует установки .NET: сам находит последний релиз на GitHub, скачивает и распаковывает лаунчер в `%LocalAppData%\ApertureLauncher`, создаёт ярлыки на рабочем столе и в меню «Пуск» и сразу запускает приложение.
2. **Полное автообновление с GitHub**:
   - Автоматическая проверка, скачивание и установка обновлений при запуске (переключатель и кнопка «🔄 Проверить обновления» в Настройках + команда `update` в терминале `APERTURE>`).
3. **4 живые темы оформления**:
   - **Modern 2.1**: hi-tech дизайн Aperture Blue (`#38BDF8`), размытый фон с GPU-кэшированием и парящие голографические частицы.
   - **Retro 1973**: винтажный CRT-терминал, золотые акценты, `Consolas`, сканлайны и живой CRT-луч.
   - **New Year Edition ❄**: 3-слойный снегопад, сугробы с 25% шансом прилипания и реакцией на курсор, автономные снегоуборочные машины, домик с дымом из трубы, гирлянда и обратный отсчёт до Нового года.
   - **Changed (`Dark Latex Lab`)**: палитра из 7 акцентных цветов (меняет цвет темы и курсора-лапки), бесконечный коридор лаборатории и анимированный бегущий персонаж (прыгает по клику).
4. **12 курсоров с уникальными анимациями клика**:
   - Собственные нажимаемые курсоры для всех 4 тем + 8 кастомных наборов в Настройках (**Портал** с анимацией порталов, **Изумруд**, **Кримсон**, **Аметист**, **⚡ Молния**, **Киберпанк**, **Золотой**, **Матрица**).
5. **Встроенный менеджер модов (`🧩 МОДЫ`)**:
   - Поиск, счётчик активных модов, размеры файлов, массовое включение/отключение (`✓`/`✕`), Drag & Drop `.jar`, контекстное меню и быстрое открытие папки.
6. **Античит и сканер софта (`🛡 Античит`)**:
   - 4-этапная проверка: JVM-агенты (`-javaagent`), глубокий анализ `.jar` (байткод/манифесты), проверка X-Ray ресурспаков и активных процессов/инжекторов + блокировка запуска с читами.
7. **Aperture Toolbox (`🧰 Инструменты`) и Галерея (`📸 Скриншоты`)**:
   - Бэкапы миров в 1 клик, менеджер шейдеров и ресурспаков (с Drag & Drop), мультиаккаунты со счётчиком наигранного времени, просмотр и копирование скриншотов в буфер обмена.
8. **Терминал `APERTURE>`, телеметрия и пасхалки**:
   - Интерактивная командная строка (`help`, `status`, `diag`, `ac`, `update`, `theme`, `mods`, `tools`, `shots`, `egg`, `ram`, `eco`, `clear`), фильтры логов, экспорт диагностического отчёта, панель телеметрии ОЗУ/диска, тематические звуки клавиш и кликов и **8 случайных живых пасхалок** (раз в 1–2 минуты).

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
│   ├── ServerStatusService.cs      # Живой онлайн сервера obshaga.my-craft.cc.
│   ├── SettingsManager.cs          # Настройки settings.json и миграция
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

### 🚀 Highlights in v3.0.1 — "APERTURE OMEGA"

- **34 KB One-Click Web Installer (`ApertureSetup.exe`)**: zero-dependency bootstrapper that fetches the latest GitHub release, installs to `%LocalAppData%\ApertureLauncher`, creates Desktop & Start Menu shortcuts, and launches immediately.
- **Automatic Self-Updater**: auto-downloads and applies GitHub releases on startup, with manual check in Settings and `update` CLI command.
- **4 Living Themes**: Modern 2.1 Blue, Retro 1973 CRT, New Year Edition (parallax snow, interactive snowdrifts, snowplow trucks, cabin & chimney smoke), and Changed (7 accent colors, endless lab corridor & articulated runner).
- **12 Cursors with Unique Click Animations**: pressable cursors for all 4 themes + 8 custom packs (Portal, Emerald, Crimson, Amethyst, ⚡ Thunder, Cyber, Gold, Matrix).
- **Pro Tools**: Built-in Mods tab (Drag & Drop `.jar`), 4-stage Anti-Cheat scanner, Aperture Toolbox (Worlds/Backups, Shaders, Resourcepacks, Multi-Account Playtime), Screenshots Gallery, `APERTURE>` terminal CLI, live server status, telemetry footer, themed audio, and 8 random live Easter eggs.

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
