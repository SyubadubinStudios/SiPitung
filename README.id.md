# Si Pitung: Legends of Batavia (Dokumentasi Bahasa Indonesia)

> **Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios**  
> *Created by Ariana Mischa Fadhila from Syubadubin Studios*  
> **Teknologi:** `.NET 10` • `C# 14` • `Raylib-cs` • `BepuPhysics v2` • `ASP.NET Core SignalR` • `LiteDB` • `Blender 5.2`  
> 🇬🇧 **[Read Full Documentation in English (README.md)](./README.md)**

![Key Art Si Pitung: Legends of Batavia](assets/art/hero_keyart.png)

**Si Pitung: Legends of Batavia** adalah game **Mythpunk Arena FPS** berkecepatan tinggi bergaya DOOM yang mengangkat legenda, mitologi, dan seni bela diri Indonesia ke tahun **2085**. Ketika megakorporasi **Nusantara Corp** membuka paksa segel dimensi gaib melalui artefak keramat **Keris Naga Sasra**, ribuan makhluk legenda menyerbu Indonesia. **Si Pitung** dibangkitkan kembali dengan perpaduan kanuragan *Pencak Silat Rawa Belong* dan teknologi tempur modern untuk menghentikan invasi tersebut!

---

## Cuplikan Layar Asli (In-Game & 3D Pipeline)

### Menu Utama — Desain UI *"Kuningan Pusaka & Wayang Kaca"*
![Menu Utama](docs/screenshots/01_main_menu.png)

### Aksi Pertempuran Cepat — *Jakarta Neraka & Keris Naga Sasra*
![Pertempuran Jakarta Neraka](docs/screenshots/02_combat_jakarta_neraka.png)

### Pertarungan Boss Raksasa & Profiler Engine — *Sang Kala Nusantara di Candi Borobudur*
![Boss Sang Kala Nusantara](docs/screenshots/03_boss_sang_kala_borobudur.png)

### Pohon Jurus Pendekar & Sembilan Senjata Pusaka Nusantara
![Pohon Jurus dan Arsenal](docs/screenshots/04_skill_tree_and_arsenal.png)

### Peta Enam Wilayah Kampanye Nusantara
![Enam Wilayah Nusantara](docs/screenshots/05_campaign_realms.png)

### Kodeks 6 Potret Rodin, Bestiary 7 Makhluk Gaib, Papan Skor & Kredit Studio
![Kodeks dan Kredit](docs/screenshots/06_codex_and_credits.png)

### Pengaturan Audio, FOV, Sensitivitas, HDR PostFX & Panduan Kendali Silat
![Pengaturan dan Kendali](docs/screenshots/07_settings_and_controls.png)

### Roda Senjata Pusaka (Slow-Mo) & Samudra Laut Selatan (*Panglima Laut Selatan*)
![Roda Senjata Laut Selatan](docs/screenshots/08_weapon_wheel_laut_selatan.png)

### Kawah Gunung Bromo vs *Gatotkaca Korup* — Kompas Cakra Radar, Kill Feed, HP Bar & BepuPhysics Crates
![Gunung Bromo Gatotkaca](docs/screenshots/09_gunung_bromo_gatotkaca.png)

### Showcase 25 Model 3D PBR Rigged & Animated — Hero Si Pitung & 5 Boss Kolosal (Rodin 3D + Blender 5.2)
![Showcase Model 3D Rodin](docs/screenshots/blender_3d_showcase.png)

---

## Fitur Unggulan & Pengembangan Ide Gameplay

- **Manuver Silat Rawa Belong Berkecepatan Tinggi**:
  - Gerak strafe 360° responsif, Lompat Ganda, **Langkah Kilat** (*Air/Ground Dash* dengan kekebalan sesaat), **Sapu Tanah** (*Slide*), **Rantai Sabuk Betawi** (*Meathook Grapple* penarik iblis), serta **Tangkis Pusaka** (*Gamelan Parry* yang memantulkan bola api musuh hingga 4x lipat!).
- **Siklus Eksekusi Kembar (Glory Kill & Spirit Capture)**:
  - **Glory Kill (*Tebasan Jawara* — `G` / `V`)**: Tebas iblis yang terhuyung (berpendar emas/merah) dalam efek gerak lambat sinematik untuk memulihkan **Nyawa Jamu** & **Koin Gobog**.
  - **Spirit Capture & *Roh Khodam* (`E` + `Z` / `X`)**: Tangkap roh sekarat (<30% HP) menggunakan sinar *Jimat* untuk mengisi penuh **Amunisi**, membuka ensiklopedia gaib, dan melancarkan kesaktian **Roh Khodam** (*Jeritan Kuntilanak*, *Hantaman Genderuwo*, *Semburan Api Leak*, *Perisai Buto Ijo*).
- **Meteran Gaya Tempur *"Amuk Jawara"***:
  - Rangkai kombo tanpa henti dari tingkat **D — WARGA** hingga **S — LEGENDA BATAVIA!** yang memacu kecepatan lari, pengganda skor, dan intensitas musik **Gamelan-Tanjidor-Kecak-Metal** secara dinamis.
- **9 Arsenal Senjata Pusaka Nusantara** (Model 3D `.glb` dengan Serangan Utama & Jurus Alternatif):
  - *Golok Petir*, *Bedil Pitung*, *Keris Naga Api*, *Meriam Majapahit*, *Sumpit Dayak*, *Cakram Garuda*, *Bambu Runcing MK-II*, *Angklung Sonic Cannon*, dan Senjata Pamungkas *Keris Naga Sasra*.
- **6 Lokasi Ikonik, 7 Musuh Mitologi & 5 Boss Multi-Fase**:
  - Bertarung melintasi *Jakarta Neraka*, *Kota Tua Batavia*, *Hutan Kalimantan*, *Gunung Bromo*, *Laut Selatan*, dan *Candi Borobudur* menghadapi *Kuntilanak*, *Genderuwo*, *Wewe Gombel*, *Buto Ijo*, *Leak Bali*, *Palasik*, *Pocong Berserk*, hingga Boss puncak **Sang Kala Nusantara**.
- **Beragam Mode Permainan**:
  - **Kampanye Cerita**, **Mode Horde Ko-op** (mendukung server `ASP.NET Core 10 + SignalR` maupun rekan skuad AI *Bang Ji'ih*), serta **Boss Rush Nusantara**.

---

## Unduh & Installer Siap Pakai (Tanpa Perlu .NET SDK)

Installer lintas platform (*self-contained*) tersedia langsung di halaman **[GitHub Releases](https://github.com/SyubadubinStudios/SiPitung/releases)**:

| Platform | Installer Native | Arsip Installer Portabel |
| :--- | :--- | :--- |
| **Windows (x64)** | `SiPitung-v1.3.2-win-x64-Setup.exe` *(Wizard Inno Setup)* | `SiPitung-v1.3.2-win-x64-installer.zip` *(ekstrak & jalankan `Install-SiPitung.bat`)* |
| **Linux (Ubuntu/Debian x64)** | `sipitung_1.3.2_amd64.deb` *(`sudo apt install ./sipitung_1.3.2_amd64.deb`)* | `SiPitung-v1.3.2-linux-x64-installer.tar.gz` *(ekstrak & jalankan `./install.sh`)* |
| **macOS Apple Silicon (M1–M4)** | `SiPitung-v1.3.2-macos-arm64.dmg` *(seret `Si Pitung.app` ke Applications)* | `SiPitung-v1.3.2-macos-arm64-installer.tar.gz` *(jalankan `Install-SiPitung.command`)* |
| **macOS Intel (x64)** | `SiPitung-v1.3.2-macos-x64.dmg` *(seret `Si Pitung.app` ke Applications)* | `SiPitung-v1.3.2-macos-x64-installer.tar.gz` *(jalankan `Install-SiPitung.command`)* |
| **Android 7.0+ (arm64, OpenGL ES 3.0)** | Google Play: `SiPitung-v1.3.2-android-playstore.aab` | `SiPitung-v1.3.2-android-arm64.apk` *(sideload)* |
| **Dedicated Co-op Server** | `SiPitung-Server-v1.3.2-win-x64.zip` | `SiPitung-Server-v1.3.2-linux-x64.tar.gz` |

> Untuk membangun ulang seluruh paket installer secara lokal dari kode sumber, jalankan `./installer/build-releases.ps1 -Version 1.3.2`.

### Build Android (kontrol sentuh, siap Google Play)

```powershell
./installer/android/build-android.ps1           # libraylib.so (NDK) + keystore upload + .aab/.apk bertanda tangan -> dist/android/v1.3.2/
./installer/android/build-android.ps1 -Deploy   # sekaligus memasang ke perangkat USB (popup instalasi disetujui otomatis)
```

Kebutuhan: .NET 10 SDK dengan workload `android`, Android SDK (platform 36, build-tools 36), NDK r29, dan JDK 17+.
Host Android (`src/SiPitung.Android`) adalah `NativeActivity` yang menjalankan kode game bersama di thread native raylib,
dengan shader GLES 3, overlay sentuh (joystick mengambang, geser-bidik, tombol aksi, bantuan bidik), dan aset yang diekstrak saat pertama kali dijalankan.
Selalu uji build **Release**: build Debug bisa macet (deadlock) di bawah debugger Mono.
Listing Play Store, screenshot, kebijakan privasi, dan jawaban Play Console ada di [`store/playstore/PLAY_CONSOLE_GUIDE.md`](store/playstore/PLAY_CONSOLE_GUIDE.md) dan `fastlane/metadata/android/`.

---

## Cara Membangun & Menjalankan Permainan dari Kode Sumber

### Prasyarat
- **.NET 10 SDK** (`10.0.100` atau lebih baru)
- Kartu grafis dengan dukungan OpenGL 3.3+

### 1. Build & Jalankan Game Utama (atau gunakan `./run-game.ps1`)
```powershell
dotnet build SiPitung.sln -c Release
dotnet run --project src/SiPitung.Game -c Release
# Atau peluncur instan:
./run-game.ps1            # Bahasa Indonesia (default)
./run-game.ps1 -English   # English
```
> Tekan tombol **`L`** kapan saja di dalam permainan untuk mengganti bahasa antara **Bahasa Indonesia** dan **English** secara langsung!

### 2. Opsional: Jalankan Dedicated Server Ko-op Horde (`SignalR` + `PostgreSQL` / `Redis` / `LiteDB`)
```powershell
./run-server.ps1
# Atau stack produksi penuh (Server + PostgreSQL 16 + Redis 7):
docker compose -f deploy/docker-compose.yml up --build
```

### 3. Jalankan Unit Test & Benchmark Performa
```powershell
dotnet test tests/SiPitung.Tests -c Release
dotnet run --project tests/SiPitung.Benchmarks -c Release
```

---

## Ringkasan Kontrol

| Tombol / Mouse | Aksi |
| :--- | :--- |
| `W A S D` + `Mouse` | Bergerak, Menghindar & Membidik |
| `Space` (2x) | Lompat / Lompat Ganda Silat |
| `Left Shift` / `Left Ctrl` | **Langkah Kilat** (Dash) / **Sapu Tanah** (Slide) |
| `Klik Kiri` / `Klik Kanan` | Serangan Utama / Jurus Alternatif Senjata |
| `1` – `9` atau `Scroll Mouse` | Pilih Senjata Pusaka (1–9) |
| `TAB` / `Klik Tengah` | **Roda Senjata Pusaka** (Selektor Radial Gerak Lambat 0,18x) |
| `Q` | **Tangkis Pusaka** (Pantulkan Proyektil & Guncang Musuh) |
| `F` | **Rantai Sabuk Betawi** (Tarik Diri ke Arah Musuh) |
| `G` atau `V` | **Glory Kill** pada musuh berpendar emas/merah (+Nyawa) |
| `E` | **Tangkap Roh** pada musuh sekarat (+Amunisi & Kristal Roh) |
| `Z` / `X` | Aktifkan Jurus **Roh Khodam** 1 & 2 |
| `L` | Ganti Bahasa (**Bahasa Indonesia** / **English**) |
| `F3` / `F4` / `F12` | Profiler Teknis (`F3`), Toggle HDR PostFX (`F4`), Screenshot (`F12`) |

---

## Indeks Dokumentasi Lengkap (Dua Bahasa)

| Dokumentasi Bahasa Indonesia | English Documentation |
| :--- | :--- |
| [Arsitektur Engine & Sistem](docs/id/arsitektur.md) | [Engine & System Architecture](docs/en/architecture.md) |
| [Panduan Bermain, Senjata & Cerita](docs/id/panduan-bermain-dan-cerita.md) | [Gameplay, Arsenal & Lore Guide](docs/en/gameplay-and-lore.md) |
| [Panduan Optimasi Performa & Memori](docs/id/panduan-optimasi.md) | [Performance & Memory Optimization](docs/en/optimization-guide.md) |
| [Peta Jalan Pengembangan (`PLAN.md`)](PLAN.md) | [Pelacakan Progres (`Progress.md`)](Progress.md) |

---

## Kredit & Pembuat

**Si Pitung: Legends of Batavia**  
**Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios**  
*Created by Ariana Mischa Fadhila from Syubadubin Studios*
