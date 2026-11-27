# Arsitektur Engine & Sistem — Si Pitung: Legends of Batavia

> **Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios**  
> **English Version:** [Read Architecture in English](../en/architecture.md)

![Pertarungan Boss & Engine Profiler](../screenshots/03_boss_sang_kala_borobudur.png)

## 1. Topologi Solusi (.NET 10 + C# 14)

`Si Pitung: Legends of Batavia` dibangun di atas **.NET 10 (`net10.0`)** dan **C# 14** dengan arsitektur modular yang bersih, cepat, dan mudah dikembangkan:

```mermaid
flowchart TD
    Shared["SiPitung.Shared\n(Kontrak Jaringan, Enum, Model DTO)"]
    Engine["SiPitung.Engine\n(Zero-GC ECS, BepuPhysics v2, GOAP/Utility AI, Gamelan DSP, LiteDB)"]
    Game["SiPitung.Game\n(Raylib-cs Forward+ PBR, HDR PostFX, FPS Silat, UI Kuningan Pusaka)"]
    Server["SiPitung.Server\n(ASP.NET Core 10 + SignalR Hub + Virtual Actor Session Grains)"]
    Tests["SiPitung.Tests & SiPitung.Benchmarks\n(Pengujian xUnit & BenchmarkDotNet)"]

    Shared --> Engine
    Shared --> Server
    Engine --> Game
    Engine --> Server
    Game --> Tests
    Engine --> Tests
```

---

## 2. Pipeline Grafis Forward+ PBR & HDR Post-Processing

Dirancang untuk menghasilkan kualitas visual **Mythpunk Indonesia** berkelas AAA sekaligus menjaga performa mulus **60–240+ FPS**:

1. **Custom GLSL 330 Forward+ PBR & GPU-Instanced Shader (`mythpunk_pbr.vs`/`.fs`, `mythpunk_instanced.vs`)**:
   - **Cook-Torrance GGX Specular**, **Fresnel Rim Lighting**, **World-Space Triplanar Tiling**, dan **16x Anisotropic Filtering**.
   - **Ekstraksi Emissive Batik Neon Otomatis**: Mengaktifkan pendar neon cyan & retakan emas dari tekstur *Batik Parang* dan batu ukir *Candi Borobudur* secara real-time.
   - **8 Lampu Titik Dinamis + Hardware GPU Instancing**: Menerangi kilatan senjata, altar mandala, gerbang utara, inti Boss/Totem, hingga 4 proyektil/bahaya aktif sekaligus, serta merender 12 monolit langit dalam 1 *draw call* (`DrawMeshInstanced`).
   - **Highlight Glory Kill**: Musuh yang sempoyongan berpendar emas-merah membara sebagai penanda eksekusi silat.
2. **HDR Post-Processing Satu Tahap (`assets/shaders/mythpunk_postfx.fs`)**:
   - Menggabungkan **Kawase HDR Bloom**, **ACES Filmic Tonemapping**, **Chromatic Aberration**, **Garis Kecepatan Langkah Kilat**, **Perisai Heksagon Batik**, dan **Vignette Darah**.
3. **Pipeline 24 Model 3D Rigged & Animasi Skeletal (`Blender 5.2`)**:
   - Seluruh 9 senjata Pusaka, 7 makhluk mitologi, **5 Boss kolosal unik**, *Candi Bentar*, *Totem Nusantara*, dan *Batu Loncat Kanuragan* Jump Pad dimodelkan, diberi proyeksi UV, dipasang *Armature*, dan diputar animasi tulangnya secara real-time (`LoadModelAnimations` / `UpdateModelAnimation`).

![Showcase Model 3D Blender](../screenshots/blender_3d_showcase.png)

---

## 3. Zero-GC Entity Component System (SoA)

`SiPitung.Engine.Ecs.EcsWorld` menggunakan pola **Structure-of-Arrays (SoA)** berbasis `struct` di atas `ArrayPool<T>.Shared`:
- Tidak ada alokasi memori heap (`GC Alloc = 0 B`) saat ratusan proyektil, partikel, dan iblis bertempur bersamaan.
- Handle `EntityId(Index, Generation)` memastikan keamanan referensi ketika entitas dihancurkan dan slotnya dipakai ulang.

---

## 4. Fisika BepuPhysics v2, AI Mitologi & Server Ko-op

- **Fisika (`MythpunkPhysicsWorld` + `SpatialGrid2D`)**: Menggabungkan simulasi `BepuPhysics v2`, kontroler karakter FPS Silat berkecepatan tinggi, serpihan *Ragdoll/Gibs*, dan grid spasial $O(1)$.
- **AI Hibrida (`MythpunkAiSystem`)**: Memadukan **Behavior Tree** fase Boss, **Utility AI**, **GOAP Planner**, **NavGrid Steering**, dan **Squad Combat Token** agar musuh mengepung secara taktis.
- **Audio Gamelan-Metal (`GamelanMetalSynth`)**: Menyintesis musik adaptif 44.1 kHz yang memadukan laras *Pelog* Jawa, *Tanjidor Betawi*, *Kendang Sunda*, *Kecak Bali*, dan gitar *Djent Metal* modern.
- **Server Multiplayer (`SiPitung.Server`)**: Server **ASP.NET Core 10 + SignalR** dengan arsitektur **Virtual Actor Grain** dan database **LiteDB**.
