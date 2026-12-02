# Aperture Science Minecraft Launcher (LauncherC v2.1.1 - "PART II")

[![.NET 10](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Version](https://img.shields.io/badge/Version-2.1.1%20PART%20II-38BDF8)](https://github.com/Dyadenka-obsh/Obshaga-MLauncher)
[![Minecraft](https://img.shields.io/badge/Minecraft-1.21.1%20%2B%20NeoForge-357A38?logo=minecraft)](https://neoforged.net/)
[![Project](https://img.shields.io/badge/Project-OBSHAGA-38BDF8)](https://discord.gg/obshagaf)

**[🇷🇺 Русская версия](#-русская-версия) | [🇬🇧 English version](#-english-version)**

---

## 🇷🇺 Русская версия

Современный кастомный лаунчер Minecraft для проекта **OBSHAGA**, написанный на **C# (.NET 10 WPF)**.

### 🚀 Что нового в версии 2.1.1 — "PART II"

1. **Тема в стиле игры Changed (`Dark Latex Lab`)**:
   - Глубокая тёмно-латексная палитра с контрастными белыми акцентами, компактными подтёками латекса вдоль рамок окна и **латексными кнопками** со стекающими каплями.
   - Уникальный стиль ползунка (`ChangedSliderStyle`) в стиле тёмного латекса и белой маски.
2. **Обновлённая синяя тема Modern 2.1**:
   - Палитра переведена с янтарно-оранжевого на технологичный синий неон **Aperture Blue** (`#38BDF8` / `#0EA5E9`).
   - Добавлено выделенное поле-баннер с логотипом `logo_m.png` (используется в темах **Modern** и **Changed**).
3. **Динамические ползунки и уникальные иконки аккаунтов**:
   - Ползунки в **Modern** и **Новогодней** теме динамически подхватывают акцентный цвет активной темы.
   - У каждого режима входа своя иконка: логотип **Aperture** (Ely.by), пиксель-арт голова **Стива** (Пиратский) и 4-цветный логотип **Microsoft** (Лицензия).
4. **Тёмный дизайн установщика Windows (Inno Setup 6)**:
   - Установщик переведён на тёмную тему (`WizardStyle=modern dark`) с фирменными тёмно-синими баннерами и логотипом `logo_m.png`.
5. **Подключение к серверу без порта**:
   - Прямое подключение при запуске переведено на полноценный DNS-домен `obshaga.my-craft.cc.` (через SRV-запись).

*(Включены также все возможности 2.1.0: встроенное автообновление в 1 клик, новогодняя тема со снегопадом с 1.12 по 10.01 и официальный вход через аккаунт Microsoft).*

### 🎨 Темы оформления
- **Modern 2.1**: тёмный hi-tech дизайн с синими неоновыми акцентами (`#38BDF8`) и логотипом `logo_m.png`.
- **Retro 1973**: ретро-терминал в стиле v1.2 с золотыми акцентами, моноширинным шрифтом `Consolas` и CRT-сканлайнами.
- **New Year Edition ❄**: зимняя сапфирово-ледяная тема со снегопадом (по умолчанию с 1.12 по 10.01).
- **Changed**: эстетика тёмного латекса с белой окантовкой, латексными кнопками и уникальным ползунком.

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
├── Assets/                         # Иконки и графика (icon.ico, logo_1973.png, logo_m.png)
├── Core/                           # Ядро и бизнес-логика
│   ├── AppUpdaterService.cs        # Распаковка и self-update перезапуск
│   ├── AuthService.cs              # Ely.by, оффлайн UUID v3 и Microsoft OAuth2
│   ├── Config.cs                   # Глобальные константы (v2.1.1, MC 1.21.1, сервер)
│   ├── DiscordRpcManager.cs        # Статус присутствия в Discord
│   ├── JavaManager.cs              # Поиск и автозагрузка Java 21
│   ├── LocalizationManager.cs      # Мультиязычность (ru, en, uk)
│   ├── MinecraftLauncherService.cs # Установка NeoForge и запуск Minecraft
│   ├── PackwizManager.cs           # Синхронизация сборки через Packwiz (SHA-256)
│   ├── SettingsManager.cs          # Настройки settings.json и миграция
│   ├── ThemeManager.cs             # Темы Modern, Retro, NewYear, Changed + авто-сезон
│   └── UpdateChecker.cs            # Проверка релизов GitHub и скачивание .zip
├── Installer/                      # Сборка установщика Windows
│   ├── ApertureLauncher.iss        # Скрипт Inno Setup 6 (тёмный стиль)
│   └── build_installer.ps1         # Автосборка баннеров, .zip и Setup.exe
├── UI/                             # Окна WPF
│   ├── MainWindow.xaml (.cs)       # Главное окно, консоль, профиль, снегопад, декор Changed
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

### 🚀 What's New in v2.1.1 — "PART II"

1. **Changed-Inspired Theme (`Dark Latex Lab`)**:
   - Deep dark latex palette with crisp white contrast accents, compact edge dripping decor, and **latex-dripping buttons**.
   - Custom `ChangedSliderStyle` thumb styled after dark latex and the white mask.
2. **Modern 2.1 Blue Redesign**:
   - Switched accent palette from amber orange to high-tech **Aperture Blue** (`#38BDF8` / `#0EA5E9`).
   - Added a dedicated theme logo banner area displaying `logo_m.png` in both **Modern** and **Changed** themes.
3. **Dynamic Sliders & Distinct Account Icons**:
   - `ModernSliderStyle` now follows active theme accent colors dynamically (blue in Modern, ice cyan in New Year).
   - Each auth mode has its own icon: **Aperture** logo (Ely.by), pixel-art **Steve** head (Offline/Pirate), and 4-color **Microsoft** logo (Official).
4. **Styled Dark Windows Installer (Inno Setup 6)**:
   - Switched installer to dark mode (`WizardStyle=modern dark`) with dark-blue Aperture branding and `logo_m.png` banners.
5. **Portless Domain Connection**:
   - Switched server auto-connect to the full DNS domain `obshaga.my-craft.cc.` (SRV resolution without explicit port).

*(Includes all v2.1.0 features: One-Click Auto-Updater, New Year Theme with snowfall from Dec 1 to Jan 10, and Official Microsoft Sign-In).*

### 🎨 Themes
- **Modern 2.1**: sleek dark hi-tech UI with Aperture Blue (`#38BDF8`) accents and `logo_m.png`.
- **Retro 1973**: vintage v1.2 terminal aesthetic with gold accents, `Consolas` font, and CRT scanlines.
- **New Year Edition ❄**: festive winter palette with snowfall animation (default Dec 1 – Jan 10).
- **Changed**: dark latex aesthetic with white highlights, dripping buttons, and custom latex slider.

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
