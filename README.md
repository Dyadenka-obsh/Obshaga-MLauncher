# Aperture Science Minecraft Launcher (LauncherC v2.1.1b)

[![.NET 10](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Version](https://img.shields.io/badge/Version-2.1.1b-38BDF8)](https://github.com/Dyadenka-obsh/Obshaga-MLauncher)
[![Minecraft](https://img.shields.io/badge/Minecraft-1.21.1%20%2B%20NeoForge-357A38?logo=minecraft)](https://neoforged.net/)
[![Project](https://img.shields.io/badge/Project-OBSHAGA-FF9A00)](https://discord.gg/obshagaf)

**[🇷🇺 Русская версия](#-русская-версия) | [🇬🇧 English version](#-english-version)**

---

## 🇷🇺 Русская версия

Современный кастомный лаунчер Minecraft для проекта **OBSHAGA**, написанный на **C# (.NET 10 WPF)**.

### 🚀 Что нового в версии 2.1.0

1. **Автоматическое обновление в один клик**:
   - Встроенный клиент обновлений (`UpdateChecker` + `AppUpdaterService`) проверяет релизы на GitHub, скачивает `.zip`-архив обновления с отображением прогресса и Changelog в окне `UpdateDialog`, затем безопасно заменяет файлы и перезапускает лаунчер.
2. **Полноценный установщик Windows (Inno Setup 6)**:
   - Скрипт сборки `Installer/build_installer.ps1` формирует установщик `ApertureLauncher_Setup_v2.1.0.exe` (поддержка RU/EN/UK, ярлыки на Рабочем столе и в меню Пуск, деинсталлятор).
   - Установка выполняется в `%LocalAppData%\Programs\ApertureLauncher` без требования прав администратора, что обеспечивает бесшовную работу автообновления.
3. **Новогодняя тема с анимированным снегопадом (`NewYear`)**:
   - Зимняя палитра с ледяными акцентами, золотыми деталями и лёгким снегопадом на фоне.
   - Автоматически включается по умолчанию в праздничный период **с 1 декабря по 10 января** (при настройке `auto`), а также доступна для ручного переключения.
4. **Официальный вход через аккаунт Microsoft (Лицензия)**:
   - Интегрирован `CmlLib.Core.Auth.Microsoft` (`JELoginHandler`) с поддержкой OAuth2, тихим восстановлением сессии при запуске и передачей реального `AccessToken` в игру.
   - Поддерживаются 3 режима входа: **Ely.by**, **Пиратский (оффлайн UUID v3)** и **Microsoft (Лицензия)**.

### 🎨 Темы оформления
- **Modern 2.0**: тёмный hi-tech дизайн с янтарными акцентами Aperture Amber (`#FF9A00`).
- **Retro 1973**: ретро-терминал в стиле v1.2 с золотыми акцентами, моноширинным шрифтом `Consolas` и CRT-сканлайнами.
- **New Year Edition ❄**: зимняя сапфирово-ледяная тема со снегопадом.

### 🛠 Технический стек
- **Язык / Платформа**: C# / .NET 10.0 (Windows Desktop WPF)
- **Пакеты NuGet**:
  - `CmlLib.Core` (`4.1.0`)
  - `CmlLib.Core.Auth.Microsoft` (`3.5.2`)
  - `DiscordRichPresence` (`1.2.1.24`)
- **Установщик**: Inno Setup 6 (`Installer/ApertureLauncher.iss`)

### 📂 Структура проекта
```text
LauncherC/
├── Assets/                         # Иконки и графика (icon.ico, logo_1973.png)
├── Core/                           # Ядро и бизнес-логика
│   ├── AppUpdaterService.cs        # Распаковка и self-update перезапуск
│   ├── AuthService.cs              # Ely.by, оффлайн UUID v3 и Microsoft OAuth2
│   ├── Config.cs                   # Глобальные константы (v2.1.0, MC 1.21.1, сервер)
│   ├── DiscordRpcManager.cs        # Статус присутствия в Discord
│   ├── JavaManager.cs              # Поиск и автозагрузка Java 21
│   ├── LocalizationManager.cs      # Мультиязычность (ru, en, uk)
│   ├── MinecraftLauncherService.cs # Установка NeoForge и запуск Minecraft
│   ├── PackwizManager.cs           # Синхронизация сборки через Packwiz (SHA-256)
│   ├── SettingsManager.cs          # Настройки settings.json и миграция
│   ├── ThemeManager.cs             # Темы Modern, Retro, NewYear + авто-сезон
│   └── UpdateChecker.cs            # Проверка релизов GitHub и скачивание .zip
├── Installer/                      # Сборка установщика Windows
│   ├── ApertureLauncher.iss        # Скрипт Inno Setup 6
│   └── build_installer.ps1         # Автосборка .zip и Setup.exe
├── UI/                             # Окна WPF
│   ├── MainWindow.xaml (.cs)       # Главное окно, консоль, профиль, снегопад
│   ├── SettingsWindow.xaml (.cs)   # Настройки (темы, путь игры, ОЗУ, JVM, моды)
│   └── UpdateDialog.xaml (.cs)     # Окно автообновления с прогресс-баром
├── lang/                           # Файлы локализации (ru.json, en.json, uk.json)
├── changelog.txt                   # История изменений
└── LauncherC.csproj                # Проект .NET 10 WPF
```

### 🔨 Сборка и релиз
```powershell
# Сборка проекта
dotnet build -c Release

# Сборка установщика Setup.exe и архива автообновления .zip
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```
Готовые файлы появятся в папке `release/`.

---

## 🇬🇧 English version

A modern custom Minecraft launcher for the **OBSHAGA** project, built with **C# (.NET 10 WPF)**.

### 🚀 What's New in v2.1.0

1. **One-Click Auto-Updater**:
   - Built-in updater (`UpdateChecker` + `AppUpdaterService`) checks GitHub Releases, downloads the release `.zip` archive with live progress and changelog preview in `UpdateDialog`, safely replaces files, and restarts the launcher automatically.
2. **Full Windows Installer (Inno Setup 6)**:
   - `Installer/build_installer.ps1` builds `ApertureLauncher_Setup_v2.1.0.exe` with Desktop/Start Menu shortcuts, RU/EN/UK wizard, and uninstaller.
   - Installs into `%LocalAppData%\Programs\ApertureLauncher` without admin rights, enabling seamless UAC-free auto-updates.
3. **New Year Theme with Animated Snowfall (`NewYear`)**:
   - Winter sapphire & ice palette with warm gold highlights and a lightweight animated snowfall overlay.
   - Enabled automatically by default from **December 1 to January 10** (`auto` mode), and available for manual switching anytime.
4. **Official Microsoft Account Sign-In**:
   - Powered by `CmlLib.Core.Auth.Microsoft` (`JELoginHandler`) with OAuth2 login, silent session restore at startup, sign-out, and real Mojang `AccessToken` launch support.
   - Supports 3 auth modes: **Ely.by**, **Offline / Pirate (UUID v3)**, and **Microsoft (Official)**.

### 🎨 Themes
- **Modern 2.0**: sleek dark hi-tech UI with Aperture Amber (`#FF9A00`) accents.
- **Retro 1973**: vintage v1.2 terminal aesthetic with gold accents, `Consolas` font, and CRT scanlines.
- **New Year Edition ❄**: festive winter palette with snowfall animation.

### 🛠 Tech Stack
- **Language / Framework**: C# / .NET 10.0 (Windows Desktop WPF)
- **NuGet Packages**:
  - `CmlLib.Core` (`4.1.0`)
  - `CmlLib.Core.Auth.Microsoft` (`3.5.2`)
  - `DiscordRichPresence` (`1.2.1.24`)
- **Installer**: Inno Setup 6 (`Installer/ApertureLauncher.iss`)

### 🔨 Build & Package
```powershell
# Build Release
dotnet build -c Release

# Build Setup.exe installer and auto-update .zip archive
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```
Output artifacts are placed in `release/`.

---

## 📄 License
Distributed under the [MIT License](LICENSE).
