# Performance & Memory Optimization Guide — Si Pitung: Legends of Batavia

> **Created by Ariana Mischa Fadhila from Syubadubin Studios**  
> **Bahasa Indonesia:** [Baca Panduan Optimasi](../id/panduan-optimasi.md)

## 1. Zero-GC Per-Frame Hot Path

Arena FPS games demand deterministic frame pacing without garbage collection spikes:
- **`ArrayPool<T>` Component Backing (`EcsWorld`)**: Entity masks, transforms, velocities, health, AI states, projectiles, and pickups live in pre-rented contiguous arrays. Zero `new` heap objects are allocated when spawning or destroying demons, bullets, or loot drops.
- **`stackalloc` & `Span<T>` Broadphase Queries**: `SpatialGrid2D.QueryRadius` writes directly into caller-provided `Span<int> nearby = stackalloc int[24]`.
- **Pre-Allocated VFX & Gib Ring Buffers**: `VfxSystem` (2,048 particles, 48 Batik shockwaves, 64 lightning bolts, 8 Naga splines) and `MythpunkPhysicsWorld` (256 ragdoll/spirit gibs) overwrite ring-buffer cursors in $O(1)$ constant memory.

## 2. CPU & .NET 10 Runtime Optimizations

- **Dynamic PGO (`<TieredPGO>true</TieredPGO>`)**: Enabled in `Directory.Build.props` so RyuJIT devirtualizes and unrolls hot math loops on `.NET 10`.
- **DATAS Adaptive GC (`<GarbageCollectionAdaptationMode>1</GarbageCollectionAdaptationMode>`)**: Keeps managed memory footprint compact (~35–65 MB) while sustaining high frame rates.
- **`[MethodImpl(MethodImplOptions.AggressiveInlining)]`**: Applied to ECS handle checks, spatial cell hashing, GOAP tactical evaluation, and localization lookups.

## 3. GPU & Shader Efficiency

- **Cached Uniform Locations**: All GLSL uniform indices are resolved once at startup in `MythpunkWorldRenderer`, eliminating per-frame string marshalling.
- **Fast Frustum Cone Culling**: Entities behind the camera plane (`dot < -0.35`) beyond 6 meters are skipped prior to `DrawModelEx`.
- **Single-Pass Kawase HDR + ACES PostFX**: Combines bloom extraction, chromatic aberration, dash speed-lines, shield shimmer, and filmic tonemapping in a single fragment pass to minimize VRAM bandwidth on both discrete GPUs and integrated GPUs (such as Intel UHD Graphics).

## 4. Verified Microbenchmark Results (`BenchmarkDotNet v0.14.0` on `.NET 10.0.12`)

Measured on `X64 RyuJIT AVX2` (`dotnet run --project tests/SiPitung.Benchmarks -c Release`):

| Benchmark | Mean | Error | StdDev | Allocated |
| :--- | ---: | ---: | ---: | ---: |
| **Zero-GC ECS + SpatialGrid + 256 Mythpunk AI Tick** | **33.72 μs** | 0.659 μs | 0.759 μs | **0 B (`-`)** |

> At **33.72 μs per full 256-entity combat tick** and **0 bytes of managed heap allocation**, the simulation core utilizes less than **0.4%** of an 8.33 ms (120 FPS) frame budget.

### Running Microbenchmarks

```powershell
dotnet run --project tests/SiPitung.Benchmarks -c Release
```

Press **`F3`** at any time during combat to inspect real-time FPS, frame-time sparkline, ECS counts, and `GC.CollectionCount(0/1/2)` live on screen.
