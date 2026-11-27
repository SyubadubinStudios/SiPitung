# Si Pitung: Legends of Batavia — Master Development Plan (`PLAN.md`)

> **Created by / Dibuat oleh:** Ariana Mischa Fadhila — **Syubadubin Studios**  
> **Platform:** .NET 10 (`net10.0`) + C# 14 + Raylib-cs + BepuPhysics v2 + ASP.NET Core SignalR + LiteDB  
> **Genre:** Fast-Paced Mythpunk Arena FPS (DOOM Eternal × Indonesian Mythology & Pencak Silat)  
> **Status:** ✅ **Gold Master v1.1.0 — All Phases 1–7 Complete, Benchmarked & Visually Verified**

---

## 1. Executive Vision / Visi Utama

**English:**  
*Si Pitung: Legends of Batavia* reimagines Betawi's legendary martial hero in the year **2085**. When megacorporation **Nusantara Corp** shatters the astral dimensional seal using the sacred **Keris Naga Sasra**, legions of Indonesian mythological entities flood the archipelago. Reborn through cyber-spiritual fusion (*Pendekar Mythpunk*), Si Pitung wields ancestral Pusaka weapons, Pencak Silat Rawa Belong kinetics, Glory Kills, and Spirit Capture (*Jimat Roh Khodam*) across six iconic Indonesian realms.

**Bahasa Indonesia:**  
*Si Pitung: Legends of Batavia* menghadirkan kembali pendekar legendaris Betawi di tahun **2085**. Ketika korporasi raksasa **Nusantara Corp** membuka paksa segel dimensi gaib Nusantara melalui artefak **Keris Naga Sasra**, ribuan makhluk mitologi menyerbu Indonesia. Dibangkitkan kembali dengan perpaduan ilmu kanuragan silat dan teknologi siber masa depan, Si Pitung memburu para penguasa kegelapan melintasi enam wilayah ikonik Nusantara.

---

## 2. Roadmap & Development Phases / Tahapan Pengembangan

### Phase 1: Foundation, Architecture & Tooling (`✅ DONE`)
- [x] Multi-project `.NET 10` + `C# 14` solution architecture (`SiPitung.Engine`, `SiPitung.Shared`, `SiPitung.Server`, `SiPitung.Game`, `SiPitung.Tests`, `SiPitung.Benchmarks`).
- [x] Memory & CPU optimization baseline: `struct` SOA/Pool ECS, `Span<T>`, `ArrayPool<T>`, zero-allocation per-frame combat hot-paths, ServerGC/DATAS & TieredPGO configuration.
- [x] Observability & Persistence: `Serilog` structured logging, `OpenTelemetry` metrics/traces, `LiteDB` offline save profiles & codex persistence.
- [x] Bilingual localization system (`Bahasa Indonesia` & `English` hot-switchable in real time).

### Phase 2: AAA Mythpunk Art, 3D Pipeline & Audio Synthesis (`✅ DONE`)
- [x] **2D Art, Portraits & Multi-Realm Skyboxes (Rodin MCP — GPT Image Flare)**:
  - 13 high-resolution assets: Title Key Art (*Si Pitung 2085*), Syubadubin Studios / Gunungan emblem, **all 6 Hero & Boss portraits** (*Si Pitung*, *Raja Genderuwo*, *Leak Agung Bali*, *Panglima Laut Selatan*, *Gatotkaca Korup*, *Sang Kala Nusantara*), Batik Neon & Borobudur stone PBR tileable textures, and **3 panoramic Mythpunk skyboxes** (*Jakarta Neraka*, *Borobudur Cosmic Eclipse*, *Laut Selatan Emerald Dragons*).
- [x] **Bilingual Voiceovers (Bahasa Indonesia & English)**:
  - 10 localized Indonesian & English voice cues (`vo_breach`, `vo_glory`, `vo_boss`, `vo_capture`, `vo_victory` in `_id` & `_en`).
- [x] **3D Sculpting, Rigging & Skeletal Animation Playback (Blender 5.2)**:
  - 24 game-ready `.glb` 3D models with PBR materials, normalized vertex-group armatures, and live `LoadModelAnimations` / `UpdateModelAnimation` skeletal playback for all 9 Pusaka weapons, all 7 Nusantara horrors, **all 5 dedicated unique Bosses**, *Candi Bentar*, *Totem Nusantara*, and *Batu Loncat Kanuragan* Jump Pads.
- [x] **Dynamic Gamelan-Metal Audio Engine**:
  - Procedural high-definition 44.1 kHz multi-stem `.wav` synthesis combining Pelog/Slendro Gamelan metallophones, Tanjidor Betawi brass, Kendang Sunda percussion, Kecak Bali rhythmic chants, and drop-tuned Modern Metal riffs, reactive to the *Amuk Jawara* combat rank.

### Phase 3: Core Engine, PBR Rendering, VFX & Physics (`✅ DONE`)
- [x] Custom GLSL 330 Forward+ PBR Shader with World-Space Triplanar Tiling, 16x Anisotropic Filtering, Metallic/Roughness GGX specular, Fresnel rim, texture-driven animated Batik-Neon emissive veins, **8 dynamic point lights**, Hardware GPU Instancing (`mythpunk_instanced.vs`), and atmospheric fog.
- [x] HDR Render Pipeline & Post-Processing Stack (ACES Filmic Tonemapping, 8-tap Kawase Bloom, Chromatic Aberration, Dash Speed-Lines, Blood/Shield Vignette, Wayang Hologram scanlines).
- [x] GPU-friendly Arena Batching, Frustum Cone Culling & Cached Shader Uniforms.
- [x] Dynamic Zero-GC VFX System: Batik energy runes, sleek spectral Naga dragon trails, Kawi ancient script shockwaves, dual-strand lightning arcs, and pooled impact bursts.
- [x] `BepuPhysics v2` simulation integration + high-speed Swept FPS Character Controller with ground-snap stability, Projectile Physics, and Gib/Ragdoll impulse system.

### Phase 4: Gameplay Expansion, Weapons, AI & Bosses (`✅ DONE`)
- [x] **Jurus Silat Rawa Belong Movement**: Sprint, Double Jump, *Langkah Kilat* (Air/Ground Dash), Slide, *Rantai Sabuk Betawi* (Meathook Grapple), and *Tangkis Pusaka* (Gamelan Sonic Parry).
- [x] **9 Arsenal Senjata Nusantara** (each with Primary Fire + Tactical Alt-Fire + Unique Reticle):
  1. *Golok Petir* (Chain-lightning Silat cleaver + Thunder Wave parry)
  2. *Bedil Pitung* (Twin-barrel Jawara super-shotgun + Rantai Grapple hook)
  3. *Keris Naga Api* (Rapid plasma-flame keris bolts + Serpentine Fire-Dragon surge)
  4. *Meriam Majapahit* (Cetbang siege cannon + Cluster Mortar barrage)
  5. *Sumpit Dayak* (Hyper-velocity neuro-toxin blowdart sniper + Piercing Spirit Dart)
  6. *Cakram Garuda* (Ricocheting solar chakram launcher + Dual Vortex burst)
  7. *Bambu Runcing MK-II* (Railgun kinetic pike launcher + Impaling Overcharge)
  8. *Angklung Sonic Cannon* (Resonant harmonic shockwave beam + Pelog Acoustic Nova)
  9. *Keris Naga Sasra* (Ultimate Dimensional Cleaver — summons Golden Astral Naga clearing the arena)
- [x] **Signature Combat Loops**:
  - *Glory Kill System*: Staggered enemies glow gold/crimson; close-range execution restores Health, triggers cinematic zoom/slow-mo, and boosts Style Rank.
  - *Spirit Capture & Roh Khodam System*: Weaken & trap supernatural spirits with *Jimat Penangkap Roh* to equip active Khodam powers (*Jeritan Kuntilanak*, *Hantaman Genderuwo*, *Semburan Leak*, *Perisai Buto Ijo*) and refill ammo/energy.
  - *Amuk Jawara Style Meter*: `WARGA` -> `JAWARA` -> `PENDEKAR` -> `KERAMAT` -> `LEGENDA BATAVIA`!
  - *Pohon Jurus Pendekar (Skill Tree)*: 3 branches (*Kanuragan Raga*, *Ilmu Pusaka*, *Mata Batin Gaib*) unlocked via *Koin Gobog* & *Kristal Gaib*.
- [x] **7 Musuh Mitologi** with GOAP Planner + Utility AI + Squad Attack Tokens + NavGrid Steering:
  - *Kuntilanak*, *Genderuwo*, *Wewe Gombel*, *Buto Ijo*, *Leak Bali*, *Palasik*, and *Pocong Berserk*.
- [x] **5 Boss Utama Berskala Besar** (Multi-phase mechanics + Arena hazards):
  1. *Raja Genderuwo Jakarta* (Jakarta Neraka & Kota Tua Batavia)
  2. *Leak Agung Bali* (Hutan Kalimantan)
  3. *Panglima Laut Selatan* (Laut Selatan)
  4. *Gatotkaca Korup (MK-VIII)* (Gunung Bromo)
  5. *Sang Kala Nusantara* (Candi Borobudur)
- [x] **6 Lokasi Kampanye** + **Horde Mode Co-op** (`ASP.NET Core 10` + `SignalR` Virtual Actor server + AI Pendekar companion *Bang Ji'ih*) + **Boss Rush** + **Franchise Lore Roadmap**.

### Phase 5: Mythpunk UI/UX ("Kuningan Pusaka & Wayang Kaca") (`✅ DONE`)
- [x] Designed with `frontend-design` studio principles: Obsidian Pamor (`#08090D`), Kuningan Pusaka Brass (`#E2A83E`), Bara Naga Crimson (`#E83525`), Sinar Gaib Cyan (`#1CE5D0`).
- [x] Interactive Main Menu with Gunungan Emblem, live 3D Mythpunk Diorama, and responsive aspect-cover Key Art.
- [x] Curved Cyber-Pendekar HUD with 9 Unique Weapon Reticles, Slow-Mo Radial Pusaka Arsenal Wheel (`Tab` / `MMB`), Live 3D Rotating Armory Preview & Pendekar Skill Tree, 6-Realm Campaign War Table, Tabbed Bestiary & LiteDB Leaderboard Codex, Interactive Settings Screen (Audio, FOV, Sensitivity, HDR PostFX, Language ID/EN), Mission Lore Briefings, Post-Match Victory/Defeat & Franchise Epilogue Screen, and Credits (*Ariana Mischa Fadhila — Syubadubin Studios*).
- [x] Tactical Engine Profiler Overlay (`F3`) docked cleanly at top-left displaying live FPS, rolling frame-time sparkline, ECS entity counts, Zero-GC counters, and BepuPhysics statics.

### Phase 6: Verification, Benchmarks, Screenshots & Bilingual Docs (`✅ DONE`)
- [x] Unit & Integration Tests (`xUnit` — 9/9 passing) + `SiPitung.Server` live REST/SignalR verification + `BenchmarkDotNet` Zero-GC microbenchmark (**33.72 μs**, **0 B allocated**).
- [x] Captured unclipped 1600×900 GPU FBO in-game screenshots (`01_main_menu.png` .. `09_gunung_bromo_gatotkaca.png`) + 5-Boss Blender 3D turntable showcase (`blender_3d_showcase.png`).
- [x] Complete `README.md` (English), `README.id.md` (Bahasa Indonesia), and `docs/en/*` + `docs/id/*` technical guides with embedded live screenshots and verified zero broken links.

### Phase 7: Gold Master Engineering, Combat Juice & Production Deployment (`✅ DONE`)
- [x] **5 Dedicated Panoramic Realm Skyboxes**: *Jakarta Neraka*, *Borobudur Cosmic Eclipse*, *Laut Selatan Emerald Dragons*, *Mount Bromo Volcanic Caldera*, and *Kalimantan Bioluminescent Rainforest* (15 Rodin 2D art assets total).
- [x] **8-Light Forward+ PBR & Hardware GPU Instancing**: Upgraded `mythpunk_pbr.fs` to 8 dynamic point lights (including live projectiles & erupting arena hazards), added `mythpunk_instanced.vs` for single-draw-call `DrawMeshInstanced` skyline monoliths, and added grounded contact shadows.
- [x] **BepuPhysics v2 Dynamic Rigid-Body Simulation**: Live interactive dynamic Pusaka supply crates stepping in `BepuPhysics.Simulation.Bodies` with radial explosion impulse physics (`ApplyRadialImpulse`).
- [x] **AAA Combat Juice & Tactical HUD**: *Kompas Cakra Nusantara* live 3D arena radar, floating 3D-projected Enemy HP & Stagger bars, dynamic Hitmarker X, directional crimson damage arc, 4-line Kill Feed, and Boss Phase 2/3 signature radial bullet-hell shockwave bursts.
- [x] **Production Server & Distribution**: Pluggable `ILeaderboardStore` supporting PostgreSQL/Redis production configs with zero-config LiteDB fallback, `appsettings.json`, `deploy/Dockerfile`, `deploy/docker-compose.yml` (Server + PostgreSQL 16 + Redis 7), and one-click `run-game.ps1` / `run-server.ps1` launchers.
