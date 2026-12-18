using System.Numerics;
using Raylib_cs;
using Serilog;
using SiPitung.Engine.Audio;
using SiPitung.Engine.Localization;
using SiPitung.Shared;

namespace SiPitung.Game.Rendering;

/// <summary>
/// Centralized GPU &amp; Audio Asset Streaming Manager for all 24 .glb 3D models (with skeletal animations),
/// Rodin 2D art/portraits/skyboxes, fonts, custom PBR/HDR shaders, and bilingual Gamelan-Metal audio + voiceovers.
/// </summary>
public sealed class AssetBank : IFmodAudioAdapter, IDisposable
{
    public string AssetRoot { get; }
    public string BackendName => "Mythpunk Gamelan-Metal Adaptive DSP (FMOD-Compatible)";

    // Shaders
    public Shader PbrShader { get; private set; }
    public Shader PbrInstancedShader { get; private set; }
    public Shader PostFxShader { get; private set; }

    // Hardware GPU Instancing Mesh + Material (single draw call for skyline monoliths!)
    public Mesh InstancedCubeMesh { get; private set; }
    public Material InstancedMonolithMat { get; private set; }

    // Fonts
    public Font FontDisplay { get; private set; }
    public Font FontSerif { get; private set; }
    public Font FontMono { get; private set; }

    // 2D Art, Portraits & Multi-Realm Skyboxes (Rodin GPT Image Flare)
    public Texture2D TexHeroKeyArt { get; private set; }
    public Texture2D TexGununganEmblem { get; private set; }
    public Texture2D TexBatikPamor { get; private set; }
    public Texture2D TexStoneCandi { get; private set; }
    public Texture2D TexSkyboxJakarta { get; private set; }
    public Texture2D TexSkyboxBorobudur { get; private set; }
    public Texture2D TexSkyboxLautSelatan { get; private set; }
    public Texture2D TexSkyboxBromo { get; private set; }
    public Texture2D TexSkyboxKalimantan { get; private set; }
    public Texture2D TexPortraitPitung { get; private set; }
    public Texture2D TexBossSangKala { get; private set; }
    public Texture2D TexBossGenderuwo { get; private set; }
    public Texture2D TexBossLautSelatan { get; private set; }
    public Texture2D TexBossGatotkaca { get; private set; }
    public Texture2D TexBossLeakAgung { get; private set; }
    public Texture2D TexWhitePixel { get; private set; }

    // 3D Rodin + Blender Models with Smooth Skeletal Animations
    private readonly Dictionary<WeaponId, Model> _weaponModels = new();
    private readonly Dictionary<EnemyKind, Model> _enemyModels = new();
    private readonly Dictionary<BossKind, Model> _bossModels = new();
    private readonly Dictionary<EnemyKind, IntPtr> _enemyAnimPtrs = new();
    private readonly Dictionary<EnemyKind, int> _enemyAnimCounts = new();
    private readonly Dictionary<BossKind, IntPtr> _bossAnimPtrs = new();
    private readonly Dictionary<BossKind, int> _bossAnimCounts = new();
    private IntPtr _siPitungAnimPtr;
    private int _siPitungAnimCount;

    public Model ModelSiPitung { get; private set; }
    public Model ModelCandiBentar { get; private set; }
    public Model ModelTotemNusantara { get; private set; }
    public Model ModelJumpPad { get; private set; }
    public Model ModelSkyDome { get; private set; }
    public Model ModelArenaCube { get; private set; }

    // Audio (Polyphonic 5-Voice Round-Robin Sound Alias Pools for zero-cutoff rapid-fire Quake-style SFX!)
    private const int SfxAliasVoices = 4;
    private bool _audioInitialized;
    private Music _musicAmbient;
    private Music _musicCombat;
    private Music _musicBoss;
    private readonly Dictionary<string, Sound> _sfx = new();
    private readonly Dictionary<string, Sound[]> _sfxPools = new();
    private readonly Dictionary<string, int> _sfxPoolCursor = new();
    private float _combatIntensity;
    private bool _bossActive;
    public float MasterVolume { get; set; } = 0.85f;
    public float MusicVolume { get; set; } = 0.72f;

    public AssetBank(string assetRoot, bool enableAudio = true)
    {
        AssetRoot = assetRoot;

        Image whiteImg = Raylib.GenImageColor(4, 4, Color.White);
        TexWhitePixel = Raylib.LoadTextureFromImage(whiteImg);
        Raylib.UnloadImage(whiteImg);

        PbrShader = LoadShaderPortable(
            Path.Combine(assetRoot, "shaders", "mythpunk_pbr.vs"),
            Path.Combine(assetRoot, "shaders", "mythpunk_pbr.fs"));
        unsafe
        {
            PbrShader.Locs[(int)ShaderLocationIndex.VectorView] = Raylib.GetShaderLocation(PbrShader, "uViewPos");
        }

        PbrInstancedShader = LoadShaderPortable(
            Path.Combine(assetRoot, "shaders", "mythpunk_instanced.vs"),
            Path.Combine(assetRoot, "shaders", "mythpunk_pbr.fs"));
        unsafe
        {
            PbrInstancedShader.Locs[(int)ShaderLocationIndex.MatrixMvp] = Raylib.GetShaderLocation(PbrInstancedShader, "mvp");
            PbrInstancedShader.Locs[(int)ShaderLocationIndex.MatrixModel] = Raylib.GetShaderLocationAttrib(PbrInstancedShader, "instanceTransform");
            PbrInstancedShader.Locs[(int)ShaderLocationIndex.VectorView] = Raylib.GetShaderLocation(PbrInstancedShader, "uViewPos");
        }

        PostFxShader = LoadShaderPortable(null, Path.Combine(assetRoot, "shaders", "mythpunk_postfx.fs"));

        FontDisplay = LoadFontSafe(Path.Combine(assetRoot, "fonts", "display_tactical.ttf"), 64);
        FontSerif = LoadFontSafe(Path.Combine(assetRoot, "fonts", "serif_pusaka.ttf"), 64);
        FontMono = LoadFontSafe(Path.Combine(assetRoot, "fonts", "mono_hud.ttf"), 40);

        // Load All 15 Rodin 2D Art, Portrait & Multi-Realm Skybox Textures
        TexHeroKeyArt = LoadTexSafe("art/hero_keyart.png", mipmaps: true);
        TexGununganEmblem = LoadTexSafe("art/gunungan_emblem.png", mipmaps: true);
        TexBatikPamor = LoadTexSafe("art/batik_pamor_tex.png", mipmaps: true, repeatWrap: true);
        TexStoneCandi = LoadTexSafe("art/stone_candi_tex.png", mipmaps: true, repeatWrap: true);
        TexSkyboxJakarta = LoadTexSafe("art/skybox_jakarta_neraka.png", mipmaps: false, repeatWrap: true);
        TexSkyboxBorobudur = LoadTexSafe("art/skybox_borobudur_eclipse.png", mipmaps: false, repeatWrap: true);
        TexSkyboxLautSelatan = LoadTexSafe("art/skybox_laut_selatan.png", mipmaps: false, repeatWrap: true);
        TexSkyboxBromo = LoadTexSafe("art/skybox_gunung_bromo.png", mipmaps: false, repeatWrap: true);
        TexSkyboxKalimantan = LoadTexSafe("art/skybox_hutan_kalimantan.png", mipmaps: false, repeatWrap: true);
        TexPortraitPitung = LoadTexSafe("art/portrait_pitung.png", mipmaps: true);
        TexBossSangKala = LoadTexSafe("art/boss_sangkala.png", mipmaps: true);
        TexBossGenderuwo = LoadTexSafe("art/boss_genderuwo.png", mipmaps: true);
        TexBossLautSelatan = LoadTexSafe("art/boss_laut_selatan.png", mipmaps: true);
        TexBossGatotkaca = LoadTexSafe("art/boss_gatotkaca.png", mipmaps: true);
        TexBossLeakAgung = LoadTexSafe("art/boss_leak_agung.png", mipmaps: true);

        // Load All 9 Nusantara Pusaka Weapons (.glb)
        _weaponModels[WeaponId.GolokPetir] = LoadGlbWithPbr("models/wpn_golok_petir.glb");
        _weaponModels[WeaponId.BedilPitung] = LoadGlbWithPbr("models/wpn_bedil_pitung.glb");
        _weaponModels[WeaponId.KerisNagaApi] = LoadGlbWithPbr("models/wpn_keris_naga_api.glb");
        _weaponModels[WeaponId.MeriamMajapahit] = LoadGlbWithPbr("models/wpn_meriam_majapahit.glb");
        _weaponModels[WeaponId.SumpitDayak] = LoadGlbWithPbr("models/wpn_sumpit_dayak.glb");
        _weaponModels[WeaponId.CakramGaruda] = LoadGlbWithPbr("models/wpn_cakram_garuda.glb");
        _weaponModels[WeaponId.BambuRuncingMk2] = LoadGlbWithPbr("models/wpn_bambu_runcing.glb");
        _weaponModels[WeaponId.AngklungSonicCannon] = LoadGlbWithPbr("models/wpn_angklung_sonic.glb");
        _weaponModels[WeaponId.KerisNagaSasra] = LoadGlbWithPbr("models/wpn_keris_naga_sasra.glb");

        // Load All 7 Rigged & Animated Mythological Enemies (.glb)
        LoadRiggedEnemy(EnemyKind.Kuntilanak, "models/chr_kuntilanak.glb");
        LoadRiggedEnemy(EnemyKind.Genderuwo, "models/chr_genderuwo.glb");
        LoadRiggedEnemy(EnemyKind.WeweGombel, "models/chr_wewe_gombel.glb");
        LoadRiggedEnemy(EnemyKind.ButoIjo, "models/chr_buto_ijo.glb");
        LoadRiggedEnemy(EnemyKind.LeakBali, "models/chr_leak_bali.glb");
        LoadRiggedEnemy(EnemyKind.Palasik, "models/chr_palasik.glb");
        LoadRiggedEnemy(EnemyKind.PocongBerserk, "models/chr_pocong_berserk.glb");

        // Load All 5 Dedicated Rigged & Animated Colossal Bosses (.glb)
        LoadRiggedBoss(BossKind.RajaGenderuwoJakarta, "models/boss_raja_genderuwo.glb");
        LoadRiggedBoss(BossKind.LeakAgungBali, "models/boss_leak_agung.glb");
        LoadRiggedBoss(BossKind.PanglimaLautSelatan, "models/boss_panglima_laut.glb");
        LoadRiggedBoss(BossKind.GatotkacaKorup, "models/boss_gatotkaca_korup.glb");
        LoadRiggedBoss(BossKind.SangKalaNusantara, "models/boss_sang_kala.glb");

        // Load Dedicated Hero / Co-op Companion Model (Si Pitung — Rodin 3D)
        LoadRiggedHero("models/chr_si_pitung.glb");

        // Load Architectural Landmarks & Interactive Arena Props (Rodin 3D PBR + Obelisk)
        ModelCandiBentar = LoadGlbWithPbr("models/env_candi_bentar.glb");
        ModelTotemNusantara = LoadGlbWithPbr("models/env_totem_nusantara.glb", TexBatikPamor);
        ModelJumpPad = LoadGlbWithPbr("models/env_jump_pad.glb");

        Mesh domeMesh = Raylib.GenMeshSphere(160f, 24, 24);
        ModelSkyDome = Raylib.LoadModelFromMesh(domeMesh);
        unsafe
        {
            ModelSkyDome.Materials[0].Maps[(int)MaterialMapIndex.Albedo].Texture = TexSkyboxJakarta;
        }

        Mesh cubeMesh = Raylib.GenMeshCube(1f, 1f, 1f);
        ModelArenaCube = Raylib.LoadModelFromMesh(cubeMesh);
        unsafe
        {
            ModelArenaCube.Materials[0].Shader = PbrShader;
            ModelArenaCube.Materials[0].Maps[(int)MaterialMapIndex.Albedo].Texture = TexStoneCandi;
        }

        InstancedCubeMesh = Raylib.GenMeshCube(1f, 1f, 1f);
        Material instMat = Raylib.LoadMaterialDefault();
        unsafe
        {
            instMat.Shader = PbrInstancedShader;
            instMat.Maps[(int)MaterialMapIndex.Albedo].Texture = TexBatikPamor;
            instMat.Maps[(int)MaterialMapIndex.Albedo].Color = new Color(92, 86, 114, 255);
        }
        InstancedMonolithMat = instMat;

        if (enableAudio)
        {
            TryInitAudio();
        }
    }

    private unsafe void LoadRiggedHero(string relPath)
    {
        ModelSiPitung = LoadGlbWithPbr(relPath);
        string full = Path.Combine(AssetRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return;
        int animCount = 0;
        ModelAnimation* anims = Raylib.LoadModelAnimations(full, ref animCount);
        if (anims != null && animCount > 0)
        {
            _siPitungAnimPtr = (IntPtr)anims;
            _siPitungAnimCount = animCount;
        }
    }

    public unsafe void ApplySiPitungSkeletalFrame(CharacterAnimClip clip, float animTime)
    {
        if (ModelSiPitung.BoneCount <= 0 || _siPitungAnimPtr == IntPtr.Zero) return;
        ApplyNamedClip(ModelSiPitung, (ModelAnimation*)_siPitungAnimPtr, _siPitungAnimCount, clip, animTime);
    }

    private unsafe void LoadRiggedEnemy(EnemyKind kind, string relPath)
    {
        _enemyModels[kind] = LoadGlbWithPbr(relPath);
        string full = Path.Combine(AssetRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return;
        int animCount = 0;
        ModelAnimation* anims = Raylib.LoadModelAnimations(full, ref animCount);
        if (anims != null && animCount > 0)
        {
            _enemyAnimPtrs[kind] = (IntPtr)anims;
            _enemyAnimCounts[kind] = animCount;
        }
    }

    private unsafe void LoadRiggedBoss(BossKind boss, string relPath)
    {
        _bossModels[boss] = LoadGlbWithPbr(relPath);
        string full = Path.Combine(AssetRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return;
        int animCount = 0;
        ModelAnimation* anims = Raylib.LoadModelAnimations(full, ref animCount);
        if (anims != null && animCount > 0)
        {
            _bossAnimPtrs[boss] = (IntPtr)anims;
            _bossAnimCounts[boss] = animCount;
        }
    }

    public unsafe void ApplyEnemySkeletalFrame(EnemyKind kind, Model model, CharacterAnimClip clip, float animTime)
    {
        if (model.BoneCount <= 0 || !_enemyAnimPtrs.TryGetValue(kind, out IntPtr ptr) || ptr == IntPtr.Zero) return;
        ApplyNamedClip(model, (ModelAnimation*)ptr, _enemyAnimCounts[kind], clip, animTime);
    }

    public unsafe void ApplyBossSkeletalFrame(BossKind boss, Model model, CharacterAnimClip clip, float animTime)
    {
        if (model.BoneCount <= 0 || !_bossAnimPtrs.TryGetValue(boss, out IntPtr ptr) || ptr == IntPtr.Zero) return;
        ApplyNamedClip(model, (ModelAnimation*)ptr, _bossAnimCounts[boss], clip, animTime);
    }

    private static unsafe void ApplyNamedClip(Model model, ModelAnimation* anims, int count, CharacterAnimClip clip, float animTime)
    {
        if (anims == null || count <= 0) return;
        int idx = FindClipIndex(anims, count, clip);
        ref ModelAnimation anim = ref anims[idx];
        if (anim.FrameCount <= 1 || anim.BoneCount != model.BoneCount) return;

        // Raylib 5.5 cgltf resamples glTF animation tracks to 60 samples/sec internally.
        float fps = clip switch
        {
            CharacterAnimClip.Idle => 52f,
            CharacterAnimClip.Walk => 62f,
            CharacterAnimClip.Run => 72f,
            CharacterAnimClip.Jump => 60f,
            CharacterAnimClip.Attack => 68f,
            CharacterAnimClip.Stagger => 56f,
            _ => 60f
        };

        int frame = Math.Abs((int)(animTime * fps)) % anim.FrameCount;
        Raylib.UpdateModelAnimation(model, anim, frame);
    }

    private static unsafe int FindClipIndex(ModelAnimation* anims, int count, CharacterAnimClip clip)
    {
        ReadOnlySpan<byte> needle = clip switch
        {
            CharacterAnimClip.Idle => "Idle"u8,
            CharacterAnimClip.Walk => "Walk"u8,
            CharacterAnimClip.Run => "Run"u8,
            CharacterAnimClip.Jump => "Jump"u8,
            CharacterAnimClip.Attack => "Attack"u8,
            CharacterAnimClip.Stagger => "Stagger"u8,
            _ => "Idle"u8
        };

        for (int i = 0; i < count; i++)
        {
            sbyte* raw = anims[i].Name;
            bool match = true;
            for (int c = 0; c < needle.Length; c++)
            {
                if (raw[c] != (sbyte)needle[c])
                {
                    match = false;
                    break;
                }
            }
            if (match && raw[needle.Length] == 0)
                return i;
        }
        int fallback = (int)clip;
        return fallback < count ? fallback : 0;
    }

    public Texture2D GetArenaSkybox(ArenaId arena) => arena switch
    {
        ArenaId.CandiBorobudur => TexSkyboxBorobudur.Id != 0 ? TexSkyboxBorobudur : TexSkyboxJakarta,
        ArenaId.LautSelatan => TexSkyboxLautSelatan.Id != 0 ? TexSkyboxLautSelatan : TexSkyboxJakarta,
        ArenaId.GunungBromo => TexSkyboxBromo.Id != 0 ? TexSkyboxBromo : TexSkyboxJakarta,
        ArenaId.HutanKalimantan => TexSkyboxKalimantan.Id != 0 ? TexSkyboxKalimantan : TexSkyboxLautSelatan,
        _ => TexSkyboxJakarta
    };

    public Texture2D GetBossPortrait(BossKind boss) => boss switch
    {
        BossKind.RajaGenderuwoJakarta => TexBossGenderuwo,
        BossKind.LeakAgungBali => TexBossLeakAgung,
        BossKind.PanglimaLautSelatan => TexBossLautSelatan,
        BossKind.GatotkacaKorup => TexBossGatotkaca,
        _ => TexBossSangKala
    };

    private void TryInitAudio()
    {
        try
        {
            string audioDir = Path.Combine(AssetRoot, "audio");
            GamelanMetalSynth.EnsureAllAudioAssets(audioDir);

            Raylib.InitAudioDevice();
            if (!Raylib.IsAudioDeviceReady()) return;
            _audioInitialized = true;

            _musicAmbient = Raylib.LoadMusicStream(Path.Combine(audioDir, "music", "stem_ambient_gamelan.wav"));
            _musicCombat = Raylib.LoadMusicStream(Path.Combine(audioDir, "music", "stem_combat_metal.wav"));
            _musicBoss = Raylib.LoadMusicStream(Path.Combine(audioDir, "music", "stem_boss_kecak.wav"));
            _musicAmbient.Looping = true;
            _musicCombat.Looping = true;
            _musicBoss.Looping = true;

            Raylib.PlayMusicStream(_musicAmbient);
            Raylib.PlayMusicStream(_musicCombat);
            Raylib.PlayMusicStream(_musicBoss);

            foreach (string file in Directory.GetFiles(Path.Combine(audioDir, "sfx"), "*.wav"))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                Sound master = Raylib.LoadSound(file);
                _sfx[key] = master;
                Sound[] pool = new Sound[1 + SfxAliasVoices];
                pool[0] = master;
                for (int v = 0; v < SfxAliasVoices; v++)
                    pool[1 + v] = Raylib.LoadSoundAlias(master);
                _sfxPools[key] = pool;
                _sfxPoolCursor[key] = 0;
            }
            string voiceDir = Path.Combine(audioDir, "voice");
            if (Directory.Exists(voiceDir))
            {
                foreach (string file in Directory.GetFiles(voiceDir, "*.wav"))
                {
                    string key = Path.GetFileNameWithoutExtension(file);
                    Sound master = Raylib.LoadSound(file);
                    _sfx[key] = master;
                    _sfxPools[key] = [master];
                    _sfxPoolCursor[key] = 0;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Audio device unavailable in current environment; continuing silently.");
        }
    }

    public Model GetWeaponModel(WeaponId id) => _weaponModels[id];
    public Model GetEnemyModel(EnemyKind kind) => _enemyModels[kind];
    public Model GetBossModel(BossKind kind) => _bossModels.TryGetValue(kind, out var m) ? m : _bossModels[BossKind.SangKalaNusantara];

    private bool TryAcquireSfxVoice(string key, out Sound voice)
    {
        if (!_audioInitialized || !_sfxPools.TryGetValue(key, out Sound[]? pool) || pool.Length == 0)
        {
            voice = default;
            return false;
        }
        int cursor = _sfxPoolCursor[key];
        voice = pool[cursor];
        _sfxPoolCursor[key] = (cursor + 1) % pool.Length;
        return true;
    }

    public void PlaySfx(string key, float pitch = 1.0f, float volumeScale = 0.85f)
    {
        if (!TryAcquireSfxVoice(key, out Sound snd)) return;
        Raylib.SetSoundPan(snd, 0.5f);
        Raylib.SetSoundPitch(snd, pitch);
        Raylib.SetSoundVolume(snd, Math.Clamp(MasterVolume * volumeScale, 0f, 1f));
        Raylib.PlaySound(snd);
    }

    public void PlayLocalizedVoice(string baseKey, float pitch = 1.0f, float volumeScale = 0.85f)
    {
        string suffix = Loc.Current == GameLanguage.Indonesian ? "_id" : "_en";
        if (_sfx.ContainsKey(baseKey + suffix))
            PlaySfx(baseKey + suffix, pitch, volumeScale);
        else
            PlaySfx(baseKey + "_en", pitch, volumeScale);
    }

    public void PlaySpatialSfx(string key, Vector3 listenerPos, Vector3 listenerForward, Vector3 sourcePos, float baseVol = 0.85f)
    {
        if (!TryAcquireSfxVoice(key, out Sound snd)) return;
        Vector3 delta = sourcePos - listenerPos;
        float dist = delta.Length();
        float atten = Math.Clamp(1f - dist / 52f, 0.05f, 1f);
        Vector3 right = Vector3.Normalize(Vector3.Cross(listenerForward, Vector3.UnitY));
        float pan = dist > 0.1f ? 0.5f - Vector3.Dot(delta / dist, right) * 0.42f : 0.5f;

        Raylib.SetSoundPitch(snd, 1.0f);
        Raylib.SetSoundPan(snd, Math.Clamp(pan, 0.05f, 0.95f));
        Raylib.SetSoundVolume(snd, Math.Clamp(MasterVolume * baseVol * atten, 0f, 1f));
        Raylib.PlaySound(snd);
    }

    public void SetCombatIntensity(float intensity01, bool bossActive, bool gloryKillSlowMo)
    {
        _combatIntensity = Math.Clamp(intensity01, 0f, 1f);
        _bossActive = bossActive;
        if (!_audioInitialized) return;

        float pitch = gloryKillSlowMo ? 0.82f : 1.0f;
        Raylib.SetMusicPitch(_musicAmbient, pitch);
        Raylib.SetMusicPitch(_musicCombat, pitch);
        Raylib.SetMusicPitch(_musicBoss, pitch);

        float baseMusic = MasterVolume * MusicVolume;
        Raylib.SetMusicVolume(_musicAmbient, baseMusic * (1f - _combatIntensity * 0.55f));
        Raylib.SetMusicVolume(_musicCombat, baseMusic * _combatIntensity);
        Raylib.SetMusicVolume(_musicBoss, baseMusic * (_bossActive ? 0.92f : MathF.Max(0f, _combatIntensity - 0.72f) * 2.2f));

        Raylib.UpdateMusicStream(_musicAmbient);
        Raylib.UpdateMusicStream(_musicCombat);
        Raylib.UpdateMusicStream(_musicBoss);
    }

    private Font LoadFontSafe(string path, int size)
    {
        if (!File.Exists(path)) return Raylib.GetFontDefault();
        int[] extra = [0x2013, 0x2014, 0x2022, 0x2192, 0x221E, 0x25C6, 0x25C7, 0x2605, 0x2713];
        int[] codepoints = new int[(256 - 32) + extra.Length];
        int idx = 0;
        for (int cp = 32; cp < 256; cp++) codepoints[idx++] = cp;
        foreach (int cp in extra) codepoints[idx++] = cp;
        Font f = Raylib.LoadFontEx(path, size, codepoints, codepoints.Length);
        Raylib.SetTextureFilter(f.Texture, TextureFilter.Bilinear);
        return f;
    }

    private Texture2D LoadTexSafe(string relPath, bool mipmaps, bool repeatWrap = false)
    {
        string full = Path.Combine(AssetRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return TexWhitePixel;
        Texture2D tex = Raylib.LoadTexture(full);
        if (mipmaps && tex.Id != 0)
        {
            Raylib.GenTextureMipmaps(ref tex);
            Raylib.SetTextureFilter(tex, TextureFilter.Anisotropic16X);
        }
        else
        {
            Raylib.SetTextureFilter(tex, TextureFilter.Bilinear);
        }
        Raylib.SetTextureWrap(tex, repeatWrap ? TextureWrap.Repeat : TextureWrap.Clamp);
        return tex;
    }

    private unsafe Model LoadGlbWithPbr(string relPath, Texture2D? overrideAlbedo = null)
    {
        string full = Path.Combine(AssetRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
        Model model = File.Exists(full) ? Raylib.LoadModel(full) : Raylib.LoadModelFromMesh(Raylib.GenMeshCube(0.6f, 1.6f, 0.6f));
        for (int i = 0; i < model.MaterialCount; i++)
        {
            model.Materials[i].Shader = PbrShader;
            if (overrideAlbedo.HasValue)
            {
                model.Materials[i].Maps[(int)MaterialMapIndex.Albedo].Texture = overrideAlbedo.Value;
            }
            else if (model.Materials[i].Maps[(int)MaterialMapIndex.Albedo].Texture.Id <= 1)
            {
                model.Materials[i].Maps[(int)MaterialMapIndex.Albedo].Texture = TexWhitePixel;
            }
            else
            {
                // Generate crisp mipmaps + 16x Anisotropic filtering for high-detail Rodin 3D PBR textures!
                Texture2D albedoTex = model.Materials[i].Maps[(int)MaterialMapIndex.Albedo].Texture;
                Raylib.GenTextureMipmaps(ref albedoTex);
                Raylib.SetTextureFilter(albedoTex, TextureFilter.Anisotropic16X);
                model.Materials[i].Maps[(int)MaterialMapIndex.Albedo].Texture = albedoTex;
            }
        }
        return model;
    }

    /// <summary>
    /// Loads a shader pair; on OpenGL ES 3 (Android) the desktop GLSL 330 sources are rewritten
    /// to GLSL ES 300 with explicit precision qualifiers so the same .vs/.fs files ship everywhere.
    /// </summary>
    private static unsafe Shader LoadShaderPortable(string? vsPath, string? fsPath)
    {
        if (!OperatingSystem.IsAndroid())
            return Raylib.LoadShader(vsPath, fsPath);

        byte[]? vs = vsPath is not null && File.Exists(vsPath) ? ToGlslEs(File.ReadAllText(vsPath)) : null;
        byte[]? fs = fsPath is not null && File.Exists(fsPath) ? ToGlslEs(File.ReadAllText(fsPath)) : null;
        fixed (byte* pVs = vs)
        fixed (byte* pFs = fs)
        {
            return Raylib.LoadShaderFromMemory((sbyte*)pVs, (sbyte*)pFs);
        }
    }

    private static byte[] ToGlslEs(string source)
    {
        string body = source.Replace("\r\n", "\n");
        int firstNl = body.IndexOf('\n');
        if (body.StartsWith("#version", StringComparison.Ordinal) && firstNl >= 0)
            body = body[(firstNl + 1)..];
        string es = "#version 300 es\nprecision highp float;\nprecision highp int;\nprecision highp sampler2D;\n" + body;
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(es);
        Array.Resize(ref utf8, utf8.Length + 1); // NUL terminator
        return utf8;
    }

    public static string DiscoverAssetRoot()
    {
        string dir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        // Native macOS .app bundle convention: Si Pitung.app/Contents/MacOS -> ../Resources/assets
        string macBundleAssets = Path.GetFullPath(Path.Combine(dir, "..", "Resources", "assets"));
        if (Directory.Exists(macBundleAssets))
            return macBundleAssets;

        for (int i = 0; i < 8; i++)
        {
            string candidate = Path.Combine(dir, "assets");
            if (Directory.Exists(candidate))
                return candidate;
            string? parent = Directory.GetParent(dir)?.FullName;
            if (parent is null) break;
            dir = parent;
        }
        return Path.GetFullPath("assets");
    }

    public unsafe void Dispose()
    {
        if (_siPitungAnimPtr != IntPtr.Zero)
            Raylib.UnloadModelAnimations((ModelAnimation*)_siPitungAnimPtr, _siPitungAnimCount);
        foreach (var kv in _enemyAnimPtrs)
        {
            if (kv.Value != IntPtr.Zero)
                Raylib.UnloadModelAnimations((ModelAnimation*)kv.Value, _enemyAnimCounts[kv.Key]);
        }
        foreach (var kv in _bossAnimPtrs)
        {
            if (kv.Value != IntPtr.Zero)
                Raylib.UnloadModelAnimations((ModelAnimation*)kv.Value, _bossAnimCounts[kv.Key]);
        }
        if (_audioInitialized)
        {
            foreach (var pool in _sfxPools.Values)
            {
                for (int v = 1; v < pool.Length; v++)
                    Raylib.UnloadSoundAlias(pool[v]);
            }
            foreach (var s in _sfx.Values) Raylib.UnloadSound(s);
            Raylib.UnloadMusicStream(_musicAmbient);
            Raylib.UnloadMusicStream(_musicCombat);
            Raylib.UnloadMusicStream(_musicBoss);
            Raylib.CloseAudioDevice();
        }
        if (InstancedCubeMesh.VertexCount > 0)
            Raylib.UnloadMesh(InstancedCubeMesh);
        Raylib.UnloadShader(PbrShader);
        Raylib.UnloadShader(PbrInstancedShader);
        Raylib.UnloadShader(PostFxShader);

        Texture2D[] textures =
        [
            TexHeroKeyArt, TexGununganEmblem, TexBatikPamor, TexStoneCandi,
            TexSkyboxJakarta, TexSkyboxBorobudur, TexSkyboxLautSelatan, TexSkyboxBromo, TexSkyboxKalimantan,
            TexPortraitPitung, TexBossSangKala, TexBossGenderuwo, TexBossLautSelatan, TexBossGatotkaca, TexBossLeakAgung
        ];
        foreach (var t in textures)
        {
            if (t.Id != 0 && t.Id != TexWhitePixel.Id)
                Raylib.UnloadTexture(t);
        }
        if (TexWhitePixel.Id != 0)
            Raylib.UnloadTexture(TexWhitePixel);
    }
}
