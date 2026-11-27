# Panduan Optimasi Performa & Memori — Si Pitung: Legends of Batavia

> **Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios**  
> **English Version:** [Read Optimization Guide](../en/optimization-guide.md)

## 1. Arsitektur Zero-GC di Jalur Tempur Utama

Game FPS cepat menuntut waktu render frame yang konsisten tanpa jeda *Garbage Collector*:
- **Pool Komponen Kontigu (`ArrayPool<T>.Shared`)**: Seluruh komponen di `EcsWorld` dialokasikan di awal dalam bentuk `struct` padat (*Structure-of-Arrays*), sehingga peluru, ledakan, dan partikel tidak menciptakan sampah objek di *Managed Heap*.
- **`Span<T>` & `stackalloc`**: Pencarian radius tabrakan di `SpatialGrid2D` menggunakan buffer stack `stackalloc int[24]` dengan kompleksitas $O(1)$.
- **Ring-Buffer VFX & Serpihan Fisika**: `VfxSystem` (2.048 partikel, 48 gelombang Batik, 64 petir, 8 Naga energi) menggunakan indeks melingkar tanpa realokasi memori.

## 2. Optimasi Runtime .NET 10 & C# 14

- **Tiered Dynamic PGO (`<TieredPGO>true</TieredPGO>`)**: Mengoptimalkan kompilasi JIT pada loop fisika, AI, dan matriks kamera.
- **DATAS Adaptive GC**: Menjaga pemakaian RAM tetap hemat (~35–65 MB) sekaligus responsif.
- **Aggressive Inlining**: Diterapkan pada operasi kritis vektor, validasi generasi ECS, dan evaluasi taktik GOAP.

## 3. Efisiensi GPU & Shader GLSL 330

- **Cache Lokasi Uniform**: Seluruh indeks uniform shader dicari satu kali saat inisialisasi, bukan setiap frame.
- **Frustum Cone Culling**: Objek yang berada di belakang bidang pandang kamera dilewati sebelum pemanggilan GPU `DrawModelEx`.
- **Single-Pass Kawase HDR PostFX**: Menggabungkan *Bloom*, *ACES Filmic Tonemapping*, *Speed-Lines*, dan *Chromatic Aberration* dalam satu tahap *fragment shader* agar tetap ringan bahkan pada GPU terintegrasi.

## 4. Hasil Pengujian Microbenchmark (`BenchmarkDotNet v0.14.0` pada `.NET 10.0.12`)

Diukur pada `X64 RyuJIT AVX2` (`dotnet run --project tests/SiPitung.Benchmarks -c Release`):

| Pengujian | Mean | Error | StdDev | Alokasi Memori |
| :--- | ---: | ---: | ---: | ---: |
| **Zero-GC ECS + SpatialGrid + 256 Mythpunk AI Tick** | **33,72 μs** | 0,659 μs | 0,759 μs | **0 B (`-`)** |

> Dengan waktu **33,72 μs per tick penuh 256 entitas tempur** dan **0 byte alokasi heap**, inti simulasi hanya memakai kurang dari **0,4%** anggaran waktu frame 8,33 ms (120 FPS).

### Menjalankan Benchmark & Profiler

```powershell
dotnet run --project tests/SiPitung.Benchmarks -c Release
```

Tekan **`F3`** saat bermain untuk memantau grafik *Frame Time (ms)*, FPS, jumlah entitas ECS, dan penghitung `GC Gen0/1/2` secara langsung.
