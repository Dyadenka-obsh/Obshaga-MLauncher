# Aperture Science Minecraft Launcher (LauncherC v2.1.1 - PART II)

[![.NET 10](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Version](https://img.shields.io/badge/Version-2.1.1%20PART%20II-38BDF8)](https://github.com/Dyadenka-obsh/Obshaga-MLauncher)
[![Minecraft](https://img.shields.io/badge/Minecraft-1.21.1%20%2B%20NeoForge-357A38?logo=minecraft)](https://neoforged.net/)
[![Project](https://img.shields.io/badge/Project-OBSHAGA-38BDF8)](https://discord.gg/obshagaf)

**[🇷🇺 Русская версия](#-русская-версия) | [🇬🇧 English version](#-english-version)**

---

## 🇷🇺 Русская версия

Современный кастомный лаунчер Minecraft для проекта **OBSHAGA**, написанный на **C# (.NET 10 WPF)**.

### ✨ Что нового в 2.1.1 — PART II

1. **Тема оформления `Changed` (Dark Latex Lab)**:
   - Глубокая угольно-чёрная палитра тёмного латекса (`#09090B`) с контрастными белыми акцентами.
   - Компактные латексные подтёки вдоль границ окна, не перекрывающие интерфейс и текст.
   - **Латексные кнопки**: все кнопки лаунчера (включая `ИГРАТЬ`) получили стекающие капли тёмного латекса.
   - Уникальный ползунок ОЗУ `ChangedSliderStyle` в стиле тёмного латекса с белой маской.
2. **Обновлённая тема `Modern 2.1 Blue` и выделенный баннер логотипа**:
   - Перекраска с оранжевых тонов на технологичный синий неон (`#38BDF8` / `#0EA5E9`).
   - Добавлено выделенное поле-баннер с фирменным логотипом `Assets/logo_m.png` в темах **Modern** и **Changed**.
   - Динамическая стилизация ползунков: `ModernSliderStyle` автоматически подхватывает цвет активной темы (синий в Modern, ледяной циан в Новогодней).
3. **Иконки для разных типов аккаунта**:
   - **Ely.by**: логотип Aperture Science.
   - **Пиратский (Офлайн UUID v3)**: пиксель-арт головы Стива.
   - **Microsoft (Лицензия)**: 4-цветный логотип Microsoft.
4. **Технические улучшения и установщик**:
   - Подключение к серверу переведено на полноценный DNS-домен **`obshaga.my-craft.cc.`** без явного указания порта (через SRV).
   - Фирменный тёмный дизайн установщика **Inno Setup 6** (`WizardStyle=modern dark`) с баннерами на базе `logo_m.png`.
   - Встроенное автообновление в 1 клик (`UpdateChecker` + `AppUpdaterService` + `UpdateDialog`).
   - Новогодняя тема с анимированным снегопадом (по умолчанию с 1 декабря по 10 января).

### 🎨 Доступные темы оформления
- **Modern 2.1 Blue**: тёмный hi-tech дизайн с синими акцентами и логотипом `logo_m.png`.
- **Retro 1973**: ретро-терминал v1.2 с золотыми акцентами, шрифтом `Consolas` и CRT-сканлайнами.
- **New Year Edition ❄**: зимняя тема с ледяными акцентами, золотыми деталями и снегопадом.
- **Changed**: тёмный латекс, контрастный белый, латексные кнопки и подтёки.

### 🛠 Технический стек
- **Язык / Платформа**: C# / .NET 10.0 (Windows Desktop WPF)
- **Пакеты NuGet**: `CmlLib.Core` (`4.1.0`), `CmlLib.Core.Auth.Microsoft` (`3.5.2`), `DiscordRichPresence` (`1.2.1.24`)
- **Установщик**: Inno Setup 6 (`Installer/ApertureLauncher.iss`)

### 🔨 Сборка и релиз
```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```

---

## 🇬🇧 English version

A modern custom Minecraft launcher for the **OBSHAGA** project, built with **C# (.NET 10 WPF)**.

### ✨ What's New in 2.1.1 — PART II

1. **`Changed` Theme (Dark Latex Lab)**:
   - Deep dark latex palette (`#09090B`) with crisp white contrast highlights.
   - Compact edge latex drips that frame the window without obscuring text or controls.
   - **Latex Buttons**: all launcher buttons (including `PLAY`) feature downward-dripping dark latex details.
   - Custom `ChangedSliderStyle` RAM slider inspired by the dark latex mask aesthetic.
2. **`Modern 2.1 Blue` Redesign & Dedicated Logo Banner**:
   - Shifted accent palette from amber orange to high-tech Aperture Blue (`#38BDF8` / `#0EA5E9`).
   - Added a dedicated logo banner displaying `Assets/logo_m.png` in both **Modern** and **Changed** themes.
   - Dynamic slider styling: `ModernSliderStyle` automatically adapts to the active theme's accent color (blue in Modern, ice cyan in New Year).
3. **Distinct Account Type Icons**:
   - **Ely.by**: Aperture Science logo.
   - **Offline / Pirate (UUID v3)**: pixel-art Steve head.
   - **Microsoft (Official)**: 4-color Microsoft logo.
4. **Technical Improvements & Installer**:
   - Server auto-connect switched to full DNS domain **`obshaga.my-craft.cc.`** without explicit port (SRV resolution).
   - Dark-themed **Inno Setup 6** installer (`WizardStyle=modern dark`) with auto-generated `logo_m.png` banners.
   - Built-in One-Click Auto-Updater (`UpdateChecker` + `AppUpdaterService` + `UpdateDialog`).
   - New Year theme with animated snowfall (enabled by default from December 1 to January 10).

### 🛠 Tech Stack
- **Language / Framework**: C# / .NET 10.0 (Windows Desktop WPF)
- **NuGet Packages**: `CmlLib.Core` (`4.1.0`), `CmlLib.Core.Auth.Microsoft` (`3.5.2`), `DiscordRichPresence` (`1.2.1.24`)
- **Installer**: Inno Setup 6 (`Installer/ApertureLauncher.iss`)

### 🔨 Build & Package
```powershell
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```

---

## 📄 License
Distributed under the [MIT License](LICENSE).
