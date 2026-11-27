# Engine & System Architecture — Si Pitung: Legends of Batavia

> **Created by Ariana Mischa Fadhila from Syubadubin Studios**  
> **Bahasa Indonesia:** [Baca Arsitektur dalam Bahasa Indonesia](../id/arsitektur.md)

![Boss Battle & Engine Profiler](../screenshots/03_boss_sang_kala_borobudur.png)

## 1. High-Level Solution Topology

`Si Pitung: Legends of Batavia` is engineered on **.NET 10 (`net10.0`)** and **C# 14** using a clean, decoupled multi-project architecture:

```mermaid
flowchart TD
    Shared["SiPitung.Shared\n(Contracts, Enums, Network DTOs)"]
    Engine["SiPitung.Engine\n(Zero-GC ECS, BepuPhysics v2, GOAP/Utility AI, Gamelan DSP, LiteDB)"]
    Game["SiPitung.Game\n(Raylib-cs Forward+ PBR, HDR PostFX, Silat FPS, Kuningan Pusaka UI)"]
    Server["SiPitung.Server\n(ASP.NET Core 10 + SignalR Hub + Virtual Actor Session Grains)"]
    Tests["SiPitung.Tests & SiPitung.Benchmarks\n(xUnit Suite & BenchmarkDotNet MemoryDiagnoser)"]

    Shared --> Engine
    Shared --> Server
    Engine --> Game
    Engine --> Server
    Game --> Tests
    Engine --> Tests
```

---

## 2. Rendering Pipeline (Forward+ PBR + HDR Post-Processing)

To deliver AAA Mythpunk atmosphere while running at **60–240+ FPS** across both discrete and integrated GPUs:

1. **Custom GLSL 330 Forward+ PBR & GPU-Instanced Shaders (`mythpunk_pbr.vs`/`.fs`, `mythpunk_instanced.vs`)**:
   - **Cook-Torrance GGX Microfacet Specular** + **Schlick Fresnel** + **Smith Geometry Attenuation** + **World-Space Triplanar Tiling** with **16x Anisotropic Filtering**.
   - **Texture-Driven Animated Batik-Neon Veins**: Automatically extracts high-saturation cyan circuits & molten gold relief cracks inside *Batik Parang* and *Candi Borobudur* stonework for pulsing HDR emissive glow.
   - **8 Dynamic Point Lights + Hardware GPU Instancing**: Evaluates directional sun/moonlight, hemisphere ambient, Fresnel rim, 8 real-time combat point lights (weapon aura, central altar, north gate, boss/totem, plus 4 live projectiles & erupting hazards), and renders skyline monoliths in a single `DrawMeshInstanced` call.
   - **Glory Kill Stagger Shader State**: Weakened/staggered enemies pulse between molten gold and crimson directly in the fragment shader.
2. **Single-Pass HDR Composite Post-FX (`assets/shaders/mythpunk_postfx.fs`)**:
   - Scene renders into an off-screen `RenderTexture2D` target.
   - Applies **8-tap Kawase HDR Bloom**, **ACES Filmic Tonemapping**, radial **Langkah Kilat Speed-Lines**, **Chromatic Aberration** on kinetic impacts, **Batik Hex Shield Shimmer**, and subtle **Wayang Visor Scanlines**.
3. **3D Asset Pipeline & Skeletal Animation (`assets/models/*.glb`)**:
   - **24 game-ready `.glb` models** (all 9 Nusantara weapons, all 7 rigged enemies, **all 5 unique colossal Bosses**, *Candi Bentar*, *Totem Nusantara*, and *Batu Loncat Kanuragan* Jump Pads) sculpted, UV-mapped, rigged with normalized vertex groups in **Blender 5.2**, and animated live in-engine via `LoadModelAnimations` / `UpdateModelAnimation`.

![Blender 3D Asset Showcase](../screenshots/blender_3d_showcase.png)

---

## 3. Zero-GC Structure-of-Arrays (SoA) ECS

`SiPitung.Engine.Ecs.EcsWorld` eliminates garbage-collector pauses during frantic arena combat:
- **Pooled Contiguous Arrays**: All component stores (`TransformComponent`, `VelocityComponent`, `HealthComponent`, `EnemyAiComponent`, `ProjectileComponent`, `PickupComponent`) are rented once from `ArrayPool<T>.Shared`.
- **Generation-Safe `EntityId(Index, Generation)`**: Recycled entity slots increment their generation counter so stale references (such as a Meathook grapple target that just died) are invalidated in $O(1)$ time.
- **`Span<T>` Hot Loops**: Systems iterate directly over `Span<T>` slices with zero enumerator boxing or LINQ allocations.

---

## 4. Hybrid Physics & Spatial Broadphase

- **`BepuPhysics v2` (`MythpunkPhysicsWorld`)**: Registers static arena colliders AND steps live **dynamic rigid-body Pusaka supply crates** (`Simulation.Bodies` + radial explosion impulses via `ApplyRadialImpulse`) alongside a custom **Swept FPS Silat Character Controller** tuned for ground-snap stability, double-jumps, slides, and Jump Pad launches.
- **`SpatialGrid2D`**: Pre-allocated $32 \times 32$ cell hash grid accelerates projectile impact and explosion splash queries to $O(1)$ cell lookups using `stackalloc int[24]`.

---

## 5. Multi-Paradigm Mythological AI

`SiPitung.Engine.Ai.MythpunkAiSystem` combines:
1. **GOAP Tactical Planner (`GoapPlanner`)**: Evaluates bitmask world flags (`HasLineOfSight`, `InMeleeRange`, `SpecialReady`, `AllyNeedsShield`, `HasSquadToken`).
2. **Utility AI Response Curves**: Scores *LeapSlam*, *PhaseBlink*, and *RangedBarrage* dynamically by distance and line-of-sight.
3. **Squad Attack Token Director**: Caps simultaneous close-range melee attackers (`MaxSimultaneousMeleeAttackers = 5`) so remaining demons flank around Si Pitung rather than stacking.
4. **Dual-Feeler NavGrid Steering**: Smoothly routes enemies around *Candi* pillars and bastions.

---

## 6. Adaptive Gamelan-Metal Audio & Multiplayer Server

- **Procedural DSP Synthesizer (`GamelanMetalSynth`)**: Generates 44.1 kHz 16-bit PCM `.wav` stems blending Javanese Pelog metallophones (*Saron*, *Bonang*, *Gong Ageng*), *Tanjidor Betawi* brass, *Kendang Sunda* percussion, Balinese *Kecak* vocal formants, and drop-D modern metal riffs, crossfaded dynamically behind an `IFmodAudioAdapter` interface.
- **Dedicated Co-op Server (`SiPitung.Server`)**: Built on **ASP.NET Core 10 + SignalR** (`/hubs/horde`) using an Orleans-inspired **Virtual Actor / Session Grain Directory** (`HordeSessionGrainDirectory`) with **LiteDB** persistence and REST leaderboard endpoints.
