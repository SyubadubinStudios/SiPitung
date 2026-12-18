# Si Pitung: Legends of Batavia — Development Progress (`Progress.md`)

> **Author / Pembuat:** Ariana Mischa Fadhila — **Syubadubin Studios**  
> **Last Updated:** 2026-11-27  
> **Status:** ✅ **Gold Master v1.1.0 — All Milestones M1–M8 Complete & Verified**

## Overall Milestone Summary

| Milestone | Module | Status | Progress |
| :--- | :--- | :---: | :---: |
| **M1** | Architecture, `.NET 10` Solution Scaffold, `PLAN.md` & `Progress.md` | ✅ Done | 100% |
| **M2** | 2D Mythpunk Art (15 Assets, 5 Skyboxes, 6 Portraits) & 10 Bilingual Voice Cues | ✅ Done | 100% |
| **M3** | 3D Sculpting, UV Mapping, Rigging & Skeletal Animation (24 `.glb` Assets, Blender 5.2) | ✅ Done | 100% |
| **M4** | Core Engine, Zero-GC ECS, 8-Light PBR, GPU Instancing, BepuPhysics Dynamic Bodies & DSP | ✅ Done | 100% |
| **M5** | FPS Combat, 9 Weapons/Alt-Fires/Reticles, 7 Enemies, 5 Bosses, Hazards, Radar & SignalR | ✅ Done | 100% |
| **M6** | "Kuningan Pusaka" UI/UX, Weapon Wheel, Settings, 3D Armory, Tabbed Codex & `F3` Profiler | ✅ Done | 100% |
| **M7** | Automated xUnit Tests (9/9), BenchmarkDotNet (`33.72 μs / 0 B`), 9 Screenshots & Docs | ✅ Done | 100% |
| **M8** | Gold Master Production Packaging (`Docker Compose` PG/Redis, Launchers & Final Audit) | ✅ Done | 100% |

---

## Detailed Delivery & QA Verification Log

### [2026-11-27] Complete Solution Delivery & Full Phase 1–6 Studio Polish
1. **Multi-Project `.NET 10 + C# 14` Architecture**:
   - `SiPitung.Shared`, `SiPitung.Engine`, `SiPitung.Server`, `SiPitung.Game`, `SiPitung.Tests`, `SiPitung.Benchmarks` — **Release build verified with 0 Errors, 0 Warnings**.
2. **2D Art, Portraits, Multi-Realm Skyboxes & Bilingual Voiceovers (Rodin MCP + Voice Pipeline)**:
   - 13 high-resolution 2D assets in `assets/art/`: `hero_keyart.png`, `gunungan_emblem.png`, `batik_pamor_tex.png`, `stone_candi_tex.png`, **3 panoramic realm skyboxes** (`skybox_jakarta_neraka.png`, `skybox_borobudur_eclipse.png`, `skybox_laut_selatan.png`), and **6 character/boss portraits** (`portrait_pitung.png`, `boss_genderuwo.png`, `boss_leak_agung.png`, `boss_laut_selatan.png`, `boss_gatotkaca.png`, `boss_sangkala.png`).
   - 10 localized Bahasa Indonesia & English voice cues in `assets/audio/voice/` (`vo_breach`, `vo_glory`, `vo_boss`, `vo_capture`, `vo_victory` in `_id` & `_en`).
3. **24 Rigged & Animated 3D `.glb` Assets (Blender 5.2)**:
   - All 9 Pusaka weapons, all 7 rigged mythological enemies, **all 5 dedicated unique colossal Bosses** (`boss_raja_genderuwo.glb`, `boss_leak_agung.glb`, `boss_panglima_laut.glb`, `boss_gatotkaca_korup.glb`, `boss_sang_kala.glb`), and 3 architectural props (`env_candi_bentar.glb`, `env_totem_nusantara.glb`, `env_jump_pad.glb`) with live `LoadModelAnimations` / `UpdateModelAnimation` skeletal playback + 1920×1080 5-Boss `docs/screenshots/blender_3d_showcase.png`.
4. **AAA Rendering, VFX, Physics & Gameplay Depth**:
   - Custom GLSL 330 Forward+ PBR shader (`mythpunk_pbr.fs`) with **World-Space Triplanar Tiling**, **16x Anisotropic Filtering**, texture-driven animated Batik-Neon & carved Candi stone emissive veins, per-realm SkyDome switching, and Kawase HDR Bloom + ACES Filmic Tonemapping (`mythpunk_postfx.fs`).
   - All **9 bespoke Weapon Alt-Fires** & **9 unique Weapon Crosshair Reticles**, **Batu Loncat Kanuragan Jump Pads**, **3 periodic Arena Environmental Hazard Zones**, **Contextual Execution Prompts**, **Mission Lore Briefings**, **DOOM-style Slow-Mo Radial Weapon Wheel (`Tab` / `MMB`)**, **Remote SignalR Co-op Teammate Sync**, and **Victory/Defeat Summary + Franchise Epilogue**.
5. **Complete Bilingual Studio UI/UX ("Kuningan Pusaka & Wayang Kaca")**:
   - Interactive **Settings Screen** (Master/Music Volume, FOV, Mouse Sensitivity, HDR PostFX, Profiler, Bilingual Toggle + 12-row Controls Sheet).
   - **Live Rotating 3D `.glb` Armory Preview** inside the Skill Tree & Arsenal screen.
   - **Tabbed Lore Codex** (6 Rodin Portraits + 7 Spirit Capture Bestiary + LiteDB Leaderboard + 5-Chapter Franchise & Syubadubin Studios Credits).
   - Studio attribution integrated throughout: **Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios**.
6. **Final Gold Master Automated Verification**:
   - **xUnit Tests (`dotnet test -c Release`)**: ✅ **9/9 Passed** (ECS Zero-Leak, BepuPhysics Ground-Snap & Dynamic Rigid-Body Impulse, SpatialGrid, GOAP/Utility AI, Multi-Phase Boss & Squad Tokens, Virtual Actor `HordeSessionGrain`, Catalog & Localization, Audio Synth & Settings/Leaderboard Persistence, and full 24-GLB / 15-Art / 10-Voice / 4-Shader Asset Pipeline Integrity).
   - **BenchmarkDotNet (`SiPitung.Benchmarks`, `.NET 10.0.12 X64 RyuJIT AVX2`)**: ✅ **33.72 μs** mean per 256-entity ECS + SpatialGrid + AI tick, **0 B Allocated** (`GC Gen0/1/2 = 0/0/0`).
   - **Dedicated Co-op Server (`SiPitung.Server` + `deploy/docker-compose.yml`)**: ✅ Live REST & SignalR endpoints verified online with pluggable PostgreSQL/Redis/LiteDB storage backend.
   - **Live Unclipped 1600×900 GPU FBO Screenshots**: ✅ All 9 screenshots (`01_main_menu.png` .. `09_gunung_bromo_gatotkaca.png`) + `blender_3d_showcase.png` visually audited with 100% valid markdown links.

---

## Android Port & Google Play Package (v1.3.2, versionCode 10302) — 18 Dec 2026

1. **Native runtime:** raylib 5.5 built with NDK r29 for `arm64-v8a` (OpenGL ES 3, 16 KB page-aligned) by `installer/android/build-raylib-android.ps1`. It includes small patches for GLES3 contexts, absolute-path `fopen` and audio pause on focus loss. A C shim (`installer/android/native/sipitung_android_shim.c`) hands raylib's `main()` to managed code.
2. **Host app `src/SiPitung.Android`:** a `NativeActivity` (.NET 10 for Android, Mono full AOT in Release). It compiles the shared `SiPitung.Game` sources, unpacks `assets/` into private storage on first launch (with a progress screen), and runs in immersive landscape mode with adaptive launcher icons and ID/EN strings.
3. **Shared game changes (desktop behaviour unchanged):**
   - `GameLaunchOptions` boot path.
   - `Platform/GameInput` abstraction and a `Platform/TouchControls` overlay: floating stick, drag-aim, fire button that also aims, action buttons, tap-to-swap weapon panel, touch weapon wheel and Back-to-pause.
   - Runtime GLSL 330 → GLSL ES 300 shader rewrite.
   - Touch-only aim assist and touch-aware HUD hints.
   - Auto-pause on resume.
   - Logs are mirrored to logcat.
   - Enemy "personal space" so melee enemies no longer clip into the first-person camera.
4. **Fixed during device testing:** tapping an arena card launched the *next* arena. After launching, `DisableCursor` re-centred the touch pointer onto the neighbouring card in the same frame. Cursor capture is now desktop-only, and the card loop exits after a launch.
5. **Tooling:**
   - `installer/android/build-android.ps1`: upload keystore, signed `.aab` + `.apk`, SHA-256 sums.
   - `installer/android/deploy-device.ps1`: adb install that auto-approves vendor (Huawei/AppGallery) install prompts.
   - `installer/android/generate_android_art.py`: icons and feature graphic.
   - `installer/android/make_store_screenshots.py`: Play screenshot sets.
6. **Play Store package:** `fastlane/metadata/android/{id,en-US}` (title, short and full descriptions, changelog, icon, feature graphic, and 8 phone, 8 7-inch and 8 10-inch screenshots captured from a real Huawei MatePad running the release build). Also `store/playstore/PLAY_CONSOLE_GUIDE.md` (content rating, data safety, release checklist) and a bilingual privacy policy page.
7. **Verification:**
   - Release APK installs and runs on a Huawei MatePad (Android 10, Mali-G51): boot, menus, all 6 arenas, touch combat.
   - About 30–36 FPS on that GPU.
   - `apksigner verify` OK; `zipalign -c -P 16` OK; targetSdk 36.
   - Desktop Release build: 0 errors. `dotnet test`: 12/12 passed.
