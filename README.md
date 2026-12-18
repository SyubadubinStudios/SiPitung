# Si Pitung: Legends of Batavia

> **Created by Ariana Mischa Fadhila from Syubadubin Studios**  
> *Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios*  
> ** Platform:** `.NET 10` • `C# 14` • `Raylib-cs` • `BepuPhysics v2` • `ASP.NET Core SignalR` • `LiteDB` • `Blender 5.2`  
> 🇮🇩 **[Baca Dokumentasi Lengkap dalam Bahasa Indonesia (README.id.md)](./README.id.md)**

![Si Pitung: Legends of Batavia Key Art](assets/art/hero_keyart.png)

**Si Pitung: Legends of Batavia** is a high-octane, DOOM-inspired **Indonesian Mythpunk Arena FPS** set in the year **2085**. When megacorporation **Nusantara Corp** breaches the astral realm using the sacred **Keris Naga Sasra**, legions of Indonesian mythological horrors flood the archipelago. Reborn through ancestral *Pencak Silat Rawa Belong* mastery and cyber-spiritual technology, **Si Pitung** rises to shatter the invasion across six iconic realms.

---

## Live In-Game & 3D Asset Screenshots

### Main Menu — *"Kuningan Pusaka & Wayang Kaca"* Studio UI
![Main Menu](docs/screenshots/01_main_menu.png)

### Fast-Paced FPS Combat — *Jakarta Neraka & Keris Naga Sasra*
![Jakarta Neraka Combat](docs/screenshots/02_combat_jakarta_neraka.png)

### Monumental Boss Fight & Zero-GC Engine Profiler — *Sang Kala Nusantara at Candi Borobudur*
![Boss Sang Kala Nusantara](docs/screenshots/03_boss_sang_kala_borobudur.png)

### Pendekar Skill Tree & Nine Nusantara Pusaka Arsenal
![Skill Tree and Arsenal](docs/screenshots/04_skill_tree_and_arsenal.png)

### Six Nusantara Realms Campaign Map
![Campaign Realms](docs/screenshots/05_campaign_realms.png)

### Mythological Bestiary (All 6 Portraits), Leaderboard & Syubadubin Studios Credits
![Codex and Credits](docs/screenshots/06_codex_and_credits.png)

### Studio Settings (Audio, FOV, Sensitivity, HDR PostFX) & Silat Controls
![Settings and Controls](docs/screenshots/07_settings_and_controls.png)

### Slow-Mo Radial Pusaka Weapon Wheel & Abyssal South Sea (*Panglima Laut Selatan*)
![Weapon Wheel Laut Selatan](docs/screenshots/08_weapon_wheel_laut_selatan.png)

### Mount Bromo Caldera vs *Gatotkaca Korup* — Cakra Radar, Kill Feed, Floating HP Bars & BepuPhysics Crates
![Gunung Bromo Gatotkaca](docs/screenshots/09_gunung_bromo_gatotkaca.png)

### Sculpted, Rigged & Animated 3D `.glb` Pipeline — Hero Si Pitung & All 5 Colossal Bosses (Rodin 3D + Blender 5.2)
![Rodin 3D Showcase](docs/screenshots/blender_3d_showcase.png)

---

## Key Features & Gameplay Innovations

- **Kinetic *Pencak Silat Rawa Belong* Movement**:
  - Ultra-responsive DOOM-speed strafing, Double Jump, **Langkah Kilat** (Air/Ground Dash with invulnerability frames), **Sapu Tanah** (Combat Slide), **Rantai Sabuk Betawi** (Electrified Meathook Grapple), and **Tangkis Pusaka** (Gamelan Sonic Parry that reflects enemy fireballs at up to 4x damage!).
- **Signature Dual Execution Loop**:
  - **Glory Kill (*Tebasan Jawara* — `G` / `V`)**: Staggered demons pulse molten gold/crimson; close-range execution triggers cinematic time-dilation and showers **Health Jamu** & **Gobog Coins**.
  - **Spirit Capture & *Roh Khodam* (`E` + `Z` / `X`)**: Trap weakened spirits (<30% HP) with an ancestral *Jimat* beam to refill weapon ammo, unlock Bestiary codex entries, and unleash active Khodam powers (*Jeritan Kuntilanak*, *Hantaman Genderuwo*, *Semburan Api Leak*, *Perisai Buto Ijo*).
- **Amuk Jawara Style Rank Meter**:
  - Chain aerial kills, parries, grapples, and Glory Kills to ascend from **D — WARGA** to **S — LEGENDA BATAVIA!**, dynamically intensifying movement speed, score multipliers, and the adaptive Gamelan-Metal soundtrack.
- **9 Ancestral Nusantara Weapons** (each sculpted as a 3D `.glb` with Primary + Tactical Alt-Fire):
  - *Golok Petir*, *Bedil Pitung*, *Keris Naga Api*, *Meriam Majapahit*, *Sumpit Dayak*, *Cakram Garuda*, *Bambu Runcing MK-II*, *Angklung Sonic Cannon*, and Ultimate Relic *Keris Naga Sasra*.
- **6 Iconic Indonesian Realms, 7 Mythological Enemies & 5 Multi-Phase Bosses**:
  - Battle *Kuntilanak*, *Genderuwo*, *Wewe Gombel*, *Buto Ijo*, *Leak Bali*, *Palasik*, and *Pocong Berserk* across *Jakarta Neraka*, *Kota Tua Batavia*, *Hutan Kalimantan*, *Gunung Bromo*, *Laut Selatan*, and *Candi Borobudur*.
  - Face colossal bosses: *Raja Genderuwo Jakarta*, *Leak Agung Bali*, *Panglima Laut Selatan*, *Gatotkaca Korup*, and 6-armed *Sang Kala Nusantara*.
- **Multiple Game Modes**:
  - **Story Campaign**, **Co-op Horde Mode** (online via `ASP.NET Core 10 + SignalR` server + autonomous AI squadmate *Bang Ji'ih*), and **Nusantara Boss Rush**.

---

## Download & Installers (No .NET SDK Required)

Pre-built self-contained installers are available on the **[GitHub Releases](https://github.com/SyubadubinStudios/SiPitung/releases)** page:

| Platform | Native Installer | Portable / Scripted Installer |
| :--- | :--- | :--- |
| **Windows (x64)** | `SiPitung-v1.3.2-win-x64-Setup.exe` *(Inno Setup Wizard)* | `SiPitung-v1.3.2-win-x64-installer.zip` *(extract & run `Install-SiPitung.bat`)* |
| **Linux (Ubuntu/Debian x64)** | `sipitung_1.3.2_amd64.deb` *(`sudo apt install ./sipitung_1.3.2_amd64.deb`)* | `SiPitung-v1.3.2-linux-x64-installer.tar.gz` *(extract & run `./install.sh`)* |
| **macOS Apple Silicon (M1–M4)** | `SiPitung-v1.3.2-macos-arm64.dmg` *(drag `Si Pitung.app` to Applications)* | `SiPitung-v1.3.2-macos-arm64-installer.tar.gz` *(run `Install-SiPitung.command`)* |
| **macOS Intel (x64)** | `SiPitung-v1.3.2-macos-x64.dmg` *(drag `Si Pitung.app` to Applications)* | `SiPitung-v1.3.2-macos-x64-installer.tar.gz` *(run `Install-SiPitung.command`)* |
| **Android 7.0+ (arm64, OpenGL ES 3.0)** | Google Play: `SiPitung-v1.3.2-android-playstore.aab` | `SiPitung-v1.3.2-android-arm64.apk` *(sideload)* |
| **Dedicated Co-op Server** | `SiPitung-Server-v1.3.2-win-x64.zip` | `SiPitung-Server-v1.3.2-linux-x64.tar.gz` |

> To package all platform releases locally from source, run `./installer/build-releases.ps1 -Version 1.3.2`.

### Android build (touch controls, Google Play ready)

```powershell
./installer/android/build-android.ps1           # libraylib.so (NDK) + upload keystore + signed .aab/.apk -> dist/android/v1.3.2/
./installer/android/build-android.ps1 -Deploy   # also installs on a USB device, auto-approving install prompts
```

Requirements: .NET 10 SDK with the `android` workload, the Android SDK (platform 36, build-tools 36), NDK r29 and JDK 17+.
The Android host (`src/SiPitung.Android`) is a `NativeActivity` that runs the shared game code on raylib's native thread,
with GLES 3 shaders, a touch overlay (floating stick, drag-aim, action buttons, aim assist) and assets unpacked on first launch.
Always test **Release** builds: Debug builds can deadlock under the Mono debugger.
Play Store listing, screenshots, privacy policy and Console answers are in [`store/playstore/PLAY_CONSOLE_GUIDE.md`](store/playstore/PLAY_CONSOLE_GUIDE.md) and `fastlane/metadata/android/`.

---

## Quick Start (Build & Run from Source)

### Prerequisites
- **.NET 10 SDK** (`10.0.100` or newer)
- Windows / Linux / macOS with OpenGL 3.3+ graphics support

### 1. Build & Run the Game (or use `./run-game.ps1`)
```powershell
dotnet build SiPitung.sln -c Release
dotnet run --project src/SiPitung.Game -c Release
# Or one-click launcher:
./run-game.ps1            # Bahasa Indonesia (default)
./run-game.ps1 -English   # English
```
> Pass `--en` to boot directly in English, or press **`L`** at any time in-game to hot-swap between **Bahasa Indonesia** and **English**!

### 2. Optional: Launch Dedicated Co-op Horde Server (`SignalR` + `PostgreSQL` / `Redis` / `LiteDB`)
```powershell
./run-server.ps1
# Or full production stack (Server + PostgreSQL 16 + Redis 7):
docker compose -f deploy/docker-compose.yml up --build
```

### 3. Run Unit Tests & Performance Benchmarks
```powershell
dotnet test tests/SiPitung.Tests -c Release
dotnet run --project tests/SiPitung.Benchmarks -c Release
```

---

## Controls Summary

| Key / Mouse | Action |
| :--- | :--- |
| `W A S D` + `Mouse` | Move, Strafe & Aim |
| `Space` (x2) | Jump / Silat Double Jump |
| `Left Shift` / `Left Ctrl` | **Langkah Kilat** (Dash) / **Sapu Tanah** (Slide) |
| `Left Click` / `Right Click` | Primary Fire / Weapon Tactical Alt-Fire |
| `1` – `9` or `Mouse Wheel` | Select Pusaka Weapon |
| `TAB` / `Middle Mouse` | **Pusaka Weapon Wheel** (0.18x Slow-Mo Radial Selector) |
| `Q` | **Tangkis Pusaka** (Gamelan Projectile Parry & Stagger) |
| `F` | **Rantai Sabuk** (Meathook Grapple to Demon) |
| `G` or `V` | **Glory Kill** on glowing staggered enemy (+Health) |
| `E` | **Spirit Capture** on weakened enemy (+Ammo & Spirit Crystal) |
| `Z` / `X` | Cast Equipped **Roh Khodam** Superpowers |
| `L` | Toggle Language (**Bahasa Indonesia** / **English**) |
| `F3` / `F4` / `F12` | Engine Profiler (`F3`), Toggle HDR PostFX (`F4`), Screenshot (`F12`) |

---

## Bilingual Technical Documentation

| English Documentation | Dokumentasi Bahasa Indonesia |
| :--- | :--- |
| [Engine & System Architecture](docs/en/architecture.md) | [Arsitektur Engine & Sistem](docs/id/arsitektur.md) |
| [Gameplay, Arsenal & Lore Guide](docs/en/gameplay-and-lore.md) | [Panduan Bermain, Senjata & Cerita](docs/id/panduan-bermain-dan-cerita.md) |
| [Performance & Memory Optimization](docs/en/optimization-guide.md) | [Panduan Optimasi Performa & Memori](docs/id/panduan-optimasi.md) |
| [Master Roadmap (`PLAN.md`)](PLAN.md) | [Pelacakan Pengembangan (`Progress.md`)](Progress.md) |

---

## Credits & Attribution

**Si Pitung: Legends of Batavia**  
**Created by Ariana Mischa Fadhila from Syubadubin Studios**  
*Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios*
