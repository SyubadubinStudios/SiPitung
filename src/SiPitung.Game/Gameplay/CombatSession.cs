using System.Collections.Concurrent;
using System.Numerics;
using Microsoft.AspNetCore.SignalR.Client;
using Raylib_cs;
using SiPitung.Engine.Ai;
using SiPitung.Engine.Ecs;
using SiPitung.Engine.Localization;
using SiPitung.Engine.Persistence;
using SiPitung.Engine.Physics;
using SiPitung.Game.Content;
using SiPitung.Game.Platform;
using SiPitung.Game.Rendering;
using SiPitung.Shared;

namespace SiPitung.Game.Gameplay;

public struct FloatingCombatText
{
    public Vector3 WorldPos;
    public string Text;
    public Color Color;
    public float Timer;
    public bool Active;
}

public struct ArenaHazardZone
{
    public Vector3 Position;
    public float Radius;
    public float Timer;
    public float Period;
    public bool Erupting;
    public Color Color;
}

public struct KillFeedItem
{
    public string Text;
    public Color Color;
    public float Timer;
}

public sealed class CombatSession : IDisposable
{
    public EcsWorld World { get; } = new(2048);
    public MythpunkPhysicsWorld Physics { get; } = new();
    public SpatialGrid2D SpatialGrid { get; } = new(110f);
    public MythpunkAiSystem AiSystem { get; } = new();
    public VfxSystem Vfx { get; } = new();
    public QuestTracker Quests { get; } = new();

    private readonly AssetBank _assets;
    private readonly SaveRepository _saveRepo;
    private readonly List<(Vector3 Origin, Vector3 Direction, float Speed, float Damage, Vector3 Color)> _enemyShotBuffer = new(64);
    private readonly FloatingCombatText[] _popups = new FloatingCombatText[48];
    private int _popupCursor;

    // Arena State
    public GameModeKind Mode { get; private set; } = GameModeKind.Campaign;
    public ArenaId CurrentArena { get; private set; } = ArenaId.JakartaNeraka;
    public ArenaTheme Theme { get; private set; }
    public Vector3 CandiGateNorth { get; private set; }
    public Vector3 CandiGateSouth { get; private set; }
    public readonly Vector3[] JumpPads =
    [
        new(-18f, 0f, 18f),
        new(18f, 0f, 18f),
        new(-18f, 0f, -18f),
        new(18f, 0f, -18f)
    ];
    private readonly ArenaHazardZone[] _hazards = new ArenaHazardZone[3];
    public ReadOnlySpan<ArenaHazardZone> Hazards => _hazards;
    private float _jumpPadCooldown;
    public int CurrentWave { get; private set; } = 1;
    public int TotalWavesInArena { get; private set; } = 3;
    public int AliveEnemiesCount { get; private set; }
    public int AliveTotemsCount { get; private set; }
    public bool ArenaCleared { get; private set; }
    public bool PlayerDefeated { get; private set; }
    public bool IsFinalCampaignVictory => ArenaCleared && Mode == GameModeKind.Campaign && CurrentArena == ArenaId.CandiBorobudur;
    public float MatchElapsedSec { get; private set; }
    public float MissionBriefingTimer { get; private set; }
    public int MatchKills { get; private set; }
    public int MatchGloryKills { get; private set; }
    public int MatchSpiritsCaptured { get; private set; }
    public int MatchGobogEarned { get; private set; }

    // Weapon Wheel Slow-Mo, Contextual Prompts, Hitmarker, Damage Arc & Kill Feed
    public bool WeaponWheelOpen { get; set; }
    public string AimPromptText { get; private set; } = "";
    public Color AimPromptColor { get; private set; } = Color.White;
    public float HitmarkerTimer { get; private set; }
    public bool HitmarkerIsKill { get; private set; }
    private float _hitBeepCooldown;
    public float LastDamageYawRad { get; private set; }
    public float DamageDirTimer { get; private set; }
    private readonly KillFeedItem[] _killFeed = new KillFeedItem[4];
    public ReadOnlySpan<KillFeedItem> KillFeed => _killFeed;
    private int _lastBossPhaseSeen = 1;

    // Player Silat Pendekar State
    public Vector3 PlayerPos;
    public Vector3 PlayerVel;
    public float Yaw;
    public float Pitch;
    public bool Grounded;
    public int JumpsRemaining = 2;

    public float Health = 100f;
    public float MaxHealth = 100f;
    public float Shield = 75f;
    public float MaxShield = 75f;

    // Langkah Kilat (Dash), Slide, Rantai Sabuk (Grapple), Tangkis Pusaka (Parry)
    public float DashCharges = 2f;
    public int MaxDashCharges = 2;
    public float DashActiveTimer;
    public Vector3 DashDirection;
    public float SlideTimer;
    public float ParryWindowTimer;
    public float ParryCooldown;
    public bool GrappleActive;
    public Vector3 GrappleTargetPos;
    public EntityId GrappleTargetEntity = EntityId.Invalid;
    public float GrappleTimer;

    // Arsenal & Roh Khodam State
    public WeaponId ActiveWeapon = WeaponId.KerisNagaApi;
    public readonly int[] Ammo = new int[9];
    public float FireTimer;
    public float AltFireTimer;
    public float WeaponKick;
    public float WeaponSlashAnim;
    public float KhodamCooldown1;
    public float KhodamCooldown2;

    // Amuk Jawara Style & Feedback State
    public int Score;
    public float StylePoints;
    public StyleRank CurrentRank => StylePoints switch
    {
        >= 90f => StyleRank.LegendaBatavia,
        >= 65f => StyleRank.Keramat,
        >= 40f => StyleRank.Pendekar,
        >= 18f => StyleRank.Jawara,
        _ => StyleRank.Warga
    };
    public float DamageFlash;
    public float ShieldFlash;
    public float GloryKillSlowMoTimer;
    public float ScreenShake;
    public string BannerAnnouncement = "";
    public float BannerTimer;

    // Co-op Squadmate ("Bang Ji'ih" AI Pendekar + Real SignalR Online Co-op Teammates)
    public bool CompanionActive;
    public Vector3 CompanionPos;
    public float CompanionYaw;
    public float CompanionFireTimer;
    public CharacterAnimClip CompanionAnimClip = CharacterAnimClip.Idle;
    public float CompanionAnimTime;
    private float _companionAttackAnimTimer;
    public ConcurrentDictionary<string, PlayerSyncState> RemotePlayers { get; } = new();
    private HubConnection? _hubConnection;
    private float _netSyncTimer;
    public string CoopStatusLabel { get; private set; } = "Squad AI: Bang Ji'ih Ready";

    public CombatSession(AssetBank assets, SaveRepository saveRepo)
    {
        _assets = assets;
        _saveRepo = saveRepo;
        Theme = MythpunkCatalog.GetArenaTheme(ArenaId.JakartaNeraka);
    }

    public ReadOnlySpan<FloatingCombatText> Popups => _popups;

    public void StartMatch(GameModeKind mode, ArenaId arena)
    {
        Serilog.Log.Information("StartMatch {Mode} {Arena}", mode, arena);
        Mode = mode;
        CurrentArena = arena;
        Theme = MythpunkCatalog.GetArenaTheme(arena);
        World.Clear();
        Vfx.Clear();
        Array.Clear(_popups);

        var obstacles = MythpunkCatalog.BuildArenaGeometry(arena, out var gateN, out var gateS, out var totemPositions);
        CandiGateNorth = gateN;
        CandiGateSouth = gateS;
        Physics.RebuildArenaGeometry(46f, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(obstacles));

        // Apply Pendekar Skill Tree bonuses from Profile!
        uint skills = _saveRepo.Profile.SkillTreeMask;
        MaxHealth = 100f + ((skills & (1u << 0)) != 0 ? 35f : 0f);
        MaxShield = 75f + ((skills & (1u << 6)) != 0 ? 40f : 0f);
        MaxDashCharges = (skills & (1u << 1)) != 0 ? 3 : 2;

        Health = MaxHealth;
        Shield = MaxShield;
        DashCharges = MaxDashCharges;
        PlayerPos = new Vector3(0f, 0.05f, 30f);
        PlayerVel = Vector3.Zero;
        Yaw = MathF.PI; // Facing North toward Central Altar & Candi Gate!
        Pitch = -0.04f;
        ArenaCleared = false;
        PlayerDefeated = false;
        WeaponWheelOpen = false;
        MatchElapsedSec = 0f;
        MissionBriefingTimer = 5.2f;
        MatchKills = 0;
        MatchGloryKills = 0;
        MatchSpiritsCaptured = 0;
        MatchGobogEarned = 0;
        HitmarkerTimer = 0f;
        DamageDirTimer = 0f;
        _lastBossPhaseSeen = 1;
        Array.Clear(_killFeed);
        Score = 0;
        StylePoints = 10f;
        CurrentWave = 1;
        TotalWavesInArena = mode == GameModeKind.BossRush ? 5 : (mode == GameModeKind.HordeCoop ? 99 : 3);
        ConfigureArenaHazards(arena);

        for (int i = 0; i < MythpunkCatalog.Weapons.Length; i++)
            Ammo[i] = MythpunkCatalog.Weapons[i].MaxAmmo;

        ActiveWeapon = WeaponId.KerisNagaApi;

        // Spawn Corrupt Nusantara Corp Totems in Campaign/Horde
        int totemCount = mode == GameModeKind.BossRush ? 0 : totemPositions.Length;
        for (int i = 0; i < totemCount; i++)
            SpawnTotem(totemPositions[i]);

        // Activate AI Co-op Squadmate in Horde Co-op Mode + try non-blocking SignalR link!
        CompanionActive = mode == GameModeKind.HordeCoop;
        CompanionPos = new Vector3(-4.5f, 0f, 28f);
        RemotePlayers.Clear();
        if (CompanionActive)
            _ = TryConnectCoopServerAsync();

        Quests.SetupArenaQuest(arena, totemCount, mode == GameModeKind.BossRush ? 5 : 14, Theme.GuardianBoss);
        SpawnWave(CurrentWave);

        Announce(Loc.ArenaName(arena) + " — " + Loc.Pick("SERBU!", "ENGAGE!"), 3.2f);
        _assets.PlayLocalizedVoice("vo_breach", 1.0f, 0.78f);
    }

    private void ConfigureArenaHazards(ArenaId arena)
    {
        Color hzCol = arena switch
        {
            ArenaId.GunungBromo or ArenaId.JakartaNeraka => new Color(255, 88, 28, 255),
            ArenaId.HutanKalimantan => new Color(44, 238, 128, 255),
            ArenaId.LautSelatan or ArenaId.KotaTuaBatavia => new Color(28, 229, 208, 255),
            _ => new Color(235, 182, 56, 255)
        };
        _hazards[0] = new ArenaHazardZone { Position = new Vector3(-13f, 0.05f, 0f), Radius = 4.2f, Timer = 1.5f, Period = 6.5f, Color = hzCol };
        _hazards[1] = new ArenaHazardZone { Position = new Vector3(13f, 0.05f, 0f), Radius = 4.2f, Timer = 3.8f, Period = 6.5f, Color = hzCol };
        _hazards[2] = new ArenaHazardZone { Position = new Vector3(0f, 0.05f, -15f), Radius = 4.6f, Timer = 5.2f, Period = 7.2f, Color = hzCol };
    }

    private async Task TryConnectCoopServerAsync()
    {
        try
        {
            if (_hubConnection is not null) await _hubConnection.DisposeAsync();
            _hubConnection = new HubConnectionBuilder()
                .WithUrl("http://localhost:5077/hubs/horde")
                .Build();
            _hubConnection.On<PlayerSyncState>("PlayerSynced", state =>
            {
                if (!string.IsNullOrEmpty(state.PlayerId) && state.PlayerId != "pitung-local")
                    RemotePlayers[state.PlayerId] = state;
            });
            _hubConnection.On<HordeWaveState>("WaveUpdated", waveState =>
            {
                CoopStatusLabel = $"SignalR Wave {waveState.WaveNumber} • {RemotePlayers.Count + 1} Pendekar";
            });
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(600));
            await _hubConnection.StartAsync(cts.Token);
            await _hubConnection.InvokeAsync("JoinSession", "batavia-prime", CurrentArena,
                new PlayerSyncState("pitung-local", _saveRepo.Profile.Callsign, PlayerPos, Yaw, ActiveWeapon, Health, Shield, Score, CurrentRank), cts.Token);
            CoopStatusLabel = "SignalR Online + Bang Ji'ih Squad";
        }
        catch
        {
            CoopStatusLabel = Loc.Pick("Ko-op Lokal: Pendekar Bang Ji'ih Aktif", "Local Co-op: Squadmate Bang Ji'ih Active");
        }
    }

    private void SpawnTotem(Vector3 pos)
    {
        var id = World.Spawn(ComponentMask.Transform | ComponentMask.Health | ComponentMask.Totem);
        if (!id.IsValid) return;
        World.Transforms[id.Index] = new TransformComponent { Position = pos, Scale = Vector3.One, Radius = 1.25f, Height = 4.2f };
        World.Healths[id.Index] = new HealthComponent { Current = 220f, Max = 220f };
    }

    public EntityId SpawnEnemy(EnemyKind kind, Vector3 pos, BossKind boss = BossKind.None)
    {
        ComponentMask mask = ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy;
        if (boss != BossKind.None) mask |= ComponentMask.Boss;
        var id = World.Spawn(mask);
        if (!id.IsValid) return id;

        var (hp, radius, height, scale, flying) = boss != BossKind.None
            ? boss switch
            {
                BossKind.SangKalaNusantara => (2600f, 1.85f, 4.6f, 1.25f, true),
                BossKind.GatotkacaKorup => (2100f, 1.45f, 3.4f, 1.35f, false),
                BossKind.RajaGenderuwoJakarta => (1850f, 1.55f, 3.6f, 1.48f, false),
                BossKind.PanglimaLautSelatan => (1950f, 1.40f, 3.5f, 1.45f, true),
                _ => (1750f, 1.40f, 3.4f, 1.42f, true)
            }
            : kind switch
            {
                EnemyKind.ButoIjo => (360f, 1.15f, 3.1f, 1.0f, false),
                EnemyKind.Genderuwo => (240f, 0.95f, 2.5f, 1.0f, false),
                EnemyKind.WeweGombel => (165f, 0.72f, 2.2f, 1.0f, false),
                EnemyKind.LeakBali => (150f, 0.75f, 2.3f, 1.0f, true),
                EnemyKind.Kuntilanak => (135f, 0.65f, 2.1f, 1.0f, true),
                EnemyKind.PocongBerserk => (125f, 0.62f, 2.2f, 1.0f, false),
                _ => (95f, 0.55f, 1.7f, 1.0f, true) // Palasik
            };

        Vector3 safePos = Physics.FindSafePosition(pos, radius, height);
        if (flying && safePos.Y < 1.1f) safePos.Y = 1.35f;

        World.Transforms[id.Index] = new TransformComponent
        {
            Position = safePos,
            Scale = new Vector3(scale),
            Radius = radius,
            Height = height
        };
        World.Velocities[id.Index] = new VelocityComponent { Flying = flying, Drag = 4f };
        World.Healths[id.Index] = new HealthComponent { Current = hp, Max = hp, Shield = boss != BossKind.None ? 250f : 0f, MaxShield = boss != BossKind.None ? 250f : 0f };
        World.Enemies[id.Index] = new EnemyAiComponent
        {
            Kind = kind,
            Boss = boss,
            StrafeSign = (id.Index % 2 == 0) ? 1f : -1f,
            Phase = 1,
            SpecialCooldown = 1.5f + (id.Index % 3) * 0.8f
        };

        Vfx.SpawnBatikShockwave(pos, new Color(255, 72, 36, 255), boss != BossKind.None ? 6.5f : 2.8f, 0.65f);
        return id;
    }

    private void SpawnWave(int wave)
    {
        if (Mode == GameModeKind.BossRush)
        {
            BossKind boss = (BossKind)Math.Clamp(wave, 1, 5);
            SpawnEnemy(EnemyKind.Genderuwo, new Vector3(0f, 1.2f, -18f), boss);
            // Escort spirits
            SpawnEnemy(EnemyKind.Kuntilanak, new Vector3(-14f, 1.5f, -14f));
            SpawnEnemy(EnemyKind.PocongBerserk, new Vector3(14f, 0.1f, -14f));
            Announce(Loc.BossName(boss), 3.2f);
            _assets.PlayLocalizedVoice("vo_boss", 0.95f, 0.85f);
            return;
        }

        bool isBossWave = (Mode == GameModeKind.Campaign && wave == TotalWavesInArena) || (Mode == GameModeKind.HordeCoop && wave % 4 == 0);
        int count = 5 + wave * 2 + ((int)CurrentArena);
        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * MathF.Tau + wave * 0.7f;
            float dist = 19f + (i % 3) * 7f;
            Vector3 spawnPos = new(MathF.Cos(ang) * dist, 0.2f, MathF.Sin(ang) * dist - 6f);
            spawnPos.X = Math.Clamp(spawnPos.X, -38f, 38f);
            spawnPos.Z = Math.Clamp(spawnPos.Z, -38f, 34f);

            EnemyKind kind = (EnemyKind)((i + wave + (int)CurrentArena) % 7);
            SpawnEnemy(kind, spawnPos);
        }

        if (isBossWave)
        {
            SpawnEnemy(EnemyKind.Genderuwo, new Vector3(0f, 1.2f, -22f), Theme.GuardianBoss);
            Announce(Loc.Pick("PERINGATAN BOSS: ", "BOSS WARNING: ") + Loc.BossName(Theme.GuardianBoss), 3.8f);
            _assets.PlayLocalizedVoice("vo_boss", 0.94f, 0.9f);
        }

        // Update live counts immediately so HUD displays the newly spawned wave without 1-frame delay
        RecountActiveHostiles();
    }

    private void RecountActiveHostiles()
    {
        var masks = World.Masks;
        int e = 0, t = 0;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) != 0 && World.Healths[i].Current > 0f) e++;
            if ((masks[i] & ComponentMask.Totem) != 0 && World.Healths[i].Current > 0f) t++;
        }
        AliveEnemiesCount = e;
        AliveTotemsCount = t;
    }

    public Vector3 GetForwardVector() => Vector3.Normalize(new Vector3(
        MathF.Sin(Yaw) * MathF.Cos(Pitch),
        MathF.Sin(Pitch),
        MathF.Cos(Yaw) * MathF.Cos(Pitch)));

    public Vector3 GetFlatForward() => Vector3.Normalize(new Vector3(MathF.Sin(Yaw), 0f, MathF.Cos(Yaw)));
    public Vector3 GetFlatRight() => new(-MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));

    public Camera3D BuildCamera()
    {
        float bob = Grounded ? MathF.Sin(MatchElapsedSec * 11f) * MathF.Min(1f, new Vector2(PlayerVel.X, PlayerVel.Z).Length() / 14f) * 0.065f : 0f;
        float eyeHeight = SlideTimer > 0f ? 0.95f : 1.72f;
        Vector3 shakeOffset = ScreenShake > 0.005f
            ? new Vector3(MathF.Sin(MatchElapsedSec * 87f), MathF.Cos(MatchElapsedSec * 73f), 0f) * (ScreenShake * 0.14f)
            : Vector3.Zero;

        Vector3 eye = PlayerPos + new Vector3(0f, eyeHeight + bob, 0f) + shakeOffset;
        float speedRatio = Math.Clamp(new Vector2(PlayerVel.X, PlayerVel.Z).Length() / 22f, 0f, 1f);
        float baseFov = Math.Clamp(_saveRepo.Profile.FieldOfView, 65f, 105f);
        float fov = baseFov + speedRatio * 7f + (DashActiveTimer > 0f ? 9f : 0f) - (GloryKillSlowMoTimer > 0f ? 10f : 0f);

        return new Camera3D
        {
            Position = eye,
            Target = eye + GetForwardVector(),
            Up = Vector3.UnitY,
            FovY = fov,
            Projection = CameraProjection.Perspective
        };
    }

    public void HandlePlayerInputAndUpdate(float rawDt, bool acceptInput)
    {
        if (PlayerDefeated || ArenaCleared)
            return;

        // Glory Kill & DOOM Weapon Wheel Time-Dilation!
        if (GloryKillSlowMoTimer > 0f)
            GloryKillSlowMoTimer = MathF.Max(0f, GloryKillSlowMoTimer - rawDt);
        float timeScale = WeaponWheelOpen ? 0.18f : (GloryKillSlowMoTimer > 0f ? 0.38f : 1.0f);
        float dt = rawDt * timeScale;
        MatchElapsedSec += dt;

        // Decay feedback timers
        MissionBriefingTimer = MathF.Max(0f, MissionBriefingTimer - rawDt);
        _jumpPadCooldown = MathF.Max(0f, _jumpPadCooldown - rawDt);
        HitmarkerTimer = MathF.Max(0f, HitmarkerTimer - rawDt);
        _hitBeepCooldown = MathF.Max(0f, _hitBeepCooldown - rawDt);
        DamageDirTimer = MathF.Max(0f, DamageDirTimer - rawDt);
        for (int k = 0; k < _killFeed.Length; k++)
            if (_killFeed[k].Timer > 0f) _killFeed[k].Timer = MathF.Max(0f, _killFeed[k].Timer - rawDt);
        DamageFlash = MathF.Max(0f, DamageFlash - rawDt * 2.2f);
        ShieldFlash = MathF.Max(0f, ShieldFlash - rawDt * 2.5f);
        ScreenShake = MathF.Max(0f, ScreenShake - rawDt * 3.5f);
        WeaponKick = MathF.Max(0f, WeaponKick - rawDt * 7.5f);
        WeaponSlashAnim = MathF.Max(0f, WeaponSlashAnim - rawDt * 4.5f);
        FireTimer = MathF.Max(0f, FireTimer - rawDt);
        AltFireTimer = MathF.Max(0f, AltFireTimer - rawDt);
        ParryWindowTimer = MathF.Max(0f, ParryWindowTimer - rawDt);
        ParryCooldown = MathF.Max(0f, ParryCooldown - rawDt);
        KhodamCooldown1 = MathF.Max(0f, KhodamCooldown1 - rawDt);
        KhodamCooldown2 = MathF.Max(0f, KhodamCooldown2 - rawDt);
        BannerTimer = MathF.Max(0f, BannerTimer - rawDt);
        StylePoints = Math.Clamp(StylePoints - rawDt * 2.1f, 0f, 100f);

        float dashRechargeRate = (_saveRepo.Profile.SkillTreeMask & (1u << 1)) != 0 ? 0.72f : 0.55f;
        DashCharges = MathF.Min(MaxDashCharges, DashCharges + rawDt * dashRechargeRate);

        if (acceptInput && !WeaponWheelOpen)
        {
            ProcessControls(rawDt);
        }

        UpdatePlayerMovement(dt);
        StepJumpPadsAndHazards(dt);
        StepProjectilesAndPickups(dt);
        StepEnemiesAndTotems(dt);
        StepCompanionAi(dt);
        UpdateContextualAimPrompt();
        Physics.Step(dt);
        Vfx.Update(dt);
        UpdatePopups(rawDt);
        World.FlushDestroyed();

        // Update Adaptive Gamelan-Metal Audio Stems
        bool bossAlive = TryGetActiveBoss(out _, out _, out _);
        float combatIntensity = Math.Clamp(0.32f + StylePoints / 110f + (bossAlive ? 0.35f : 0f), 0f, 1f);
        _assets.SetCombatIntensity(combatIntensity, bossAlive, GloryKillSlowMoTimer > 0f || WeaponWheelOpen);

        // Online SignalR Co-op Periodic Sync
        _netSyncTimer += rawDt;
        if (_hubConnection?.State == HubConnectionState.Connected && _netSyncTimer >= 0.15f)
        {
            _netSyncTimer = 0f;
            _ = _hubConnection.SendAsync("SyncPlayer", "batavia-prime",
                new PlayerSyncState("pitung-local", _saveRepo.Profile.Callsign, PlayerPos, Yaw, ActiveWeapon, Health, Shield, Score, CurrentRank));
        }
    }

    private void StepJumpPadsAndHazards(float dt)
    {
        // Batu Loncat Kanuragan Jump Pads!
        if (_jumpPadCooldown <= 0f)
        {
            for (int i = 0; i < JumpPads.Length; i++)
            {
                Vector3 pad = JumpPads[i];
                float dx = PlayerPos.X - pad.X;
                float dz = PlayerPos.Z - pad.Z;
                if (dx * dx + dz * dz < 4.4f && PlayerPos.Y < 1.2f)
                {
                    PlayerVel.Y = 17.8f;
                    PlayerVel += GetFlatForward() * 6.5f;
                    Grounded = false;
                    JumpsRemaining = 1;
                    _jumpPadCooldown = 0.75f;
                    Vfx.SpawnBatikShockwave(pad, new Color(28, 235, 218, 255), 4.5f, 0.45f);
                    _assets.PlaySfx("sfx_dash_silat", 1.45f, 0.9f);
                    AddStyle(6f, Loc.Pick("LONCAT KANURAGAN!", "KANURAGAN LAUNCH!"));
                    break;
                }
            }
        }

        // Arena Environmental Hazards (Volcanic Geysers, Tidal Surges, Cosmic Eclipse Pillars)
        for (int i = 0; i < _hazards.Length; i++)
        {
            ref var hz = ref _hazards[i];
            hz.Timer += dt;
            if (hz.Timer >= hz.Period)
                hz.Timer -= hz.Period;

            bool wasErupting = hz.Erupting;
            hz.Erupting = hz.Timer >= hz.Period - 1.35f;
            if (hz.Erupting && !wasErupting)
            {
                Vfx.SpawnBatikShockwave(hz.Position, hz.Color, hz.Radius * 1.15f, 0.65f);
                Vfx.EmitBurst(hz.Position + Vector3.UnitY * 0.5f, hz.Color, Color.White, 16, 12f, 0.16f, 0.65f);
                // Hazards damage careless enemies inside too!
                DealAreaDamage(hz.Position, hz.Radius, 42f, stagger: 1.0f, hz.Color);
            }
            if (hz.Erupting)
            {
                float dx = PlayerPos.X - hz.Position.X;
                float dz = PlayerPos.Z - hz.Position.Z;
                if (dx * dx + dz * dz <= hz.Radius * hz.Radius && PlayerPos.Y < 2.2f && !wasErupting)
                {
                    HurtPlayer(12f, new Vector3(0f, 8f, 0f));
                }
            }
        }
    }

    private void UpdateContextualAimPrompt()
    {
        Vector3 eye = PlayerPos + Vector3.UnitY * 1.5f;
        Vector3 fwd = GetForwardVector();
        if (FindAimedEnemy(eye, fwd, 9.0f, 0.60f, requireGloryKillable: true).IsValid)
        {
            AimPromptText = GameInput.Hint(Loc.Pick("[G] TEBASAN JAWARA (GLORY KILL)!", "[G] GLORY KILL — EXECUTE!"));
            AimPromptColor = new Color(255, 198, 48, 255);
            return;
        }
        float capRange = (_saveRepo.Profile.SkillTreeMask & (1u << 7)) != 0 ? 22f : 14f;
        if (FindAimedEnemy(eye, fwd, capRange, 0.68f, requireCapturable: true).IsValid)
        {
            AimPromptText = GameInput.Hint(Loc.Pick("[E] TANGKAP ROH (+AMUNISI)!", "[E] CAPTURE SPIRIT (+AMMO)!"));
            AimPromptColor = new Color(28, 238, 215, 255);
            return;
        }
        AimPromptText = "";
    }

    /// <summary>
    /// Touch-only aim assist: while firing, gently rotates the view toward the closest visible enemy
    /// inside a ~20° cone (finger aiming cannot match a mouse). Never snaps, never acts on desktop.
    /// </summary>
    private void ApplyTouchAimAssist(float dt)
    {
        Vector3 eye = PlayerPos + new Vector3(0f, 1.55f, 0f);
        Vector3 fwd = GetForwardVector();
        float bestScore = 0.94f; // cos(~20°)
        Vector3 bestDir = Vector3.Zero;
        var masks = World.Masks;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) == 0 || World.Healths[i].Current <= 0f) continue;
            ref var tr = ref World.Transforms[i];
            Vector3 target = tr.Position + new Vector3(0f, tr.Height * 0.55f, 0f);
            Vector3 to = target - eye;
            float d = to.Length();
            if (d < 0.5f || d > 42f) continue;
            Vector3 dir = to / d;
            float score = Vector3.Dot(dir, fwd) + (1f - d / 42f) * 0.02f; // prefer near targets on ties
            if (score <= bestScore) continue;
            if (Physics.RayHitsObstacle(eye, dir, d - tr.Radius, out _)) continue;
            bestScore = score;
            bestDir = dir;
        }
        if (bestDir == Vector3.Zero) return;

        float targetYaw = MathF.Atan2(bestDir.X, bestDir.Z);
        float targetPitch = MathF.Asin(Math.Clamp(bestDir.Y, -1f, 1f));
        float dy = MathF.IEEERemainder(targetYaw - Yaw, MathF.Tau);
        float k = 1f - MathF.Exp(-6f * dt);
        Yaw += dy * k;
        Pitch = Math.Clamp(Pitch + (targetPitch - Pitch) * k, -1.42f, 1.42f);
    }

    private void ProcessControls(float rawDt)
    {
        Vector2 mouseDelta = GameInput.LookDelta;
        float sens = Math.Clamp(_saveRepo.Profile.MouseSensitivity, 0.0008f, 0.008f);
        Yaw -= mouseDelta.X * sens;
        Pitch = Math.Clamp(Pitch - mouseDelta.Y * sens, -1.42f, 1.42f);
        if (GameInput.TouchMode && (GameInput.FireHeld || GameInput.AltFirePressed))
            ApplyTouchAimAssist(rawDt);

        // Weapon Switching (1..9 + Mouse Wheel)
        int slotPressed = GameInput.WeaponSlotPressed();
        if (slotPressed < 0 && GameInput.Touch is not null) slotPressed = GameInput.Touch.WeaponSlotTapped;
        if (slotPressed >= 0)
            ActiveWeapon = (WeaponId)slotPressed;
        float wheel = GameInput.WeaponScroll;
        if (MathF.Abs(wheel) > 0.01f)
        {
            int next = ((int)ActiveWeapon + (wheel > 0 ? 1 : 8)) % 9;
            ActiveWeapon = (WeaponId)next;
        }

        // Jump & Silat Double-Jump
        if (GameInput.JumpPressed && JumpsRemaining > 0)
        {
            PlayerVel.Y = JumpsRemaining == 2 ? 10.6f : 9.8f;
            JumpsRemaining--;
            Grounded = false;
            GrappleActive = false;
            _assets.PlaySfx("sfx_dash_silat", 1.25f, 0.5f);
        }

        // Langkah Kilat (Dash — Left Shift)
        if (GameInput.DashPressed && DashCharges >= 1f && DashActiveTimer <= 0f)
        {
            DashCharges -= 1f;
            DashActiveTimer = 0.19f;
            Vector3 moveDir = ReadMoveWishDir();
            DashDirection = moveDir.LengthSquared() > 0.01f ? Vector3.Normalize(moveDir) : GetFlatForward();
            _assets.PlaySfx("sfx_dash_silat", 1.0f, 0.85f);
            Vfx.SpawnBatikShockwave(PlayerPos, new Color(28, 235, 218, 255), 2.5f, 0.30f);
        }

        // Silat Ground Slide (Left Ctrl / C)
        if (GameInput.SlidePressed && Grounded && SlideTimer <= 0f)
        {
            SlideTimer = 0.45f;
            PlayerVel += GetFlatForward() * 12f;
        }

        // Tangkis Pusaka (Gamelan Parry — Q)
        if (GameInput.ParryPressed && ParryCooldown <= 0f)
        {
            TriggerSilatParry();
        }

        // Rantai Sabuk Meathook Grapple (F)
        if (GameInput.GrapplePressed)
        {
            TryLaunchRantaiGrapple();
        }

        // GLORY KILL! (G or V)
        if (GameInput.GloryPressed)
        {
            TryPerformGloryKill();
        }

        // SPIRIT CAPTURE! (E)
        if (GameInput.CapturePressed)
        {
            TryPerformSpiritCapture();
        }

        // Active Roh Khodam Superpowers! (Z / X)
        if (GameInput.Khodam1Pressed && KhodamCooldown1 <= 0f)
            ActivateKhodam(_saveRepo.Profile.PrimaryKhodam, isSlot1: true);
        if (GameInput.Khodam2Pressed && KhodamCooldown2 <= 0f)
            ActivateKhodam(_saveRepo.Profile.SecondaryKhodam, isSlot1: false);

        // Primary Fire (Left Mouse Button)
        if (GameInput.FireHeld && FireTimer <= 0f)
        {
            FirePrimaryWeapon();
        }

        // Tactical Alt-Fire (Right Mouse Button)
        if (GameInput.AltFirePressed && AltFireTimer <= 0f)
        {
            FireAltWeapon();
        }
    }

    private Vector3 ReadMoveWishDir()
    {
        Vector3 wish = Vector3.Zero;
        Vector3 fwd = GetFlatForward();
        Vector3 right = GetFlatRight();
        Vector2 axis = GameInput.MoveAxis;
        wish += fwd * axis.Y + right * axis.X;
        float len = wish.Length();
        if (len < 0.03f) return Vector3.Zero;
        // Analog joystick keeps partial-tilt walking speed; keyboard diagonals are normalized.
        return len > 1f ? wish / len : (GameInput.TouchMode ? wish : wish / len);
    }

    private void UpdatePlayerMovement(float dt)
    {
        if (SlideTimer > 0f) SlideTimer -= dt;

        if (GrappleActive)
        {
            GrappleTimer -= dt;
            if (World.IsAlive(GrappleTargetEntity))
                GrappleTargetPos = World.Transforms[GrappleTargetEntity.Index].Position + new Vector3(0f, 1.1f, 0f);

            Vector3 toHook = GrappleTargetPos - (PlayerPos + new Vector3(0f, 1.2f, 0f));
            float dist = toHook.Length();
            if (dist < 2.8f || GrappleTimer <= 0f)
            {
                GrappleActive = false;
                PlayerVel.Y = 5.5f;
                if ((_saveRepo.Profile.SkillTreeMask & (1u << 4)) != 0)
                {
                    Shield = MathF.Min(MaxShield, Shield + 20f);
                    DealAreaDamage(PlayerPos, 5.5f, 48f, stagger: 1.5f, new Color(28, 235, 218, 255));
                }
            }
            else
            {
                PlayerVel = (toHook / dist) * 34f;
                Vfx.SpawnLightningArc(PlayerPos + new Vector3(0f, 1.1f, 0f) + GetFlatRight() * 0.35f, GrappleTargetPos, new Color(235, 185, 55, 255), 0.05f);
            }
        }
        else if (DashActiveTimer > 0f)
        {
            DashActiveTimer -= dt;
            PlayerVel.X = DashDirection.X * 32f;
            PlayerVel.Z = DashDirection.Z * 32f;
            PlayerVel.Y = MathF.Max(0f, PlayerVel.Y);
        }
        else
        {
            Vector3 wish = ReadMoveWishDir();
            float moveSpeed = 16.5f * (1f + (int)CurrentRank * 0.045f);
            float accel = Grounded ? 14f : 6.5f;
            Vector3 targetHoriz = wish * moveSpeed;
            PlayerVel.X = Single.Lerp(PlayerVel.X, targetHoriz.X, Math.Clamp(accel * dt, 0f, 1f));
            PlayerVel.Z = Single.Lerp(PlayerVel.Z, targetHoriz.Z, Math.Clamp(accel * dt, 0f, 1f));
            PlayerVel.Y -= 25.5f * dt;
        }

        PlayerPos = Physics.ResolveCharacterMove(PlayerPos, ref PlayerVel, 0.55f, 1.8f, dt, out bool onFloor);
        Grounded = onFloor;
        if (Grounded) JumpsRemaining = 2;
    }

    public void FirePrimaryWeapon()
    {
        var spec = MythpunkCatalog.Weapons[(int)ActiveWeapon];
        if (spec.AmmoCost > 0)
        {
            if (Ammo[(int)ActiveWeapon] < spec.AmmoCost)
            {
                // Auto-fallback to Golok Petir if dry so combat never stalls!
                ActiveWeapon = WeaponId.GolokPetir;
                spec = MythpunkCatalog.Weapons[0];
            }
            else
            {
                Ammo[(int)ActiveWeapon] -= spec.AmmoCost;
            }
        }

        float dmgBonus = ((_saveRepo.Profile.SkillTreeMask & (1u << 3)) != 0 ? 1.18f : 1.0f) * (1f + (int)CurrentRank * 0.06f);
        float dmg = spec.Damage * dmgBonus;

        FireTimer = spec.FireInterval;
        WeaponKick = 1.0f;
        float pitchJitter = 0.96f + ((MathF.Sin(MatchElapsedSec * 173.3f) * 0.5f + 0.5f) * 0.08f);
        _assets.PlaySfx(spec.SfxKey, pitchJitter, 0.96f);

        Vector3 eye = PlayerPos + new Vector3(0f, 1.55f, 0f);
        Vector3 fwd = GetForwardVector();
        Vector3 right = GetFlatRight();
        Vector3 muzzle = eye + fwd * 0.75f + right * 0.26f - Vector3.UnitY * 0.16f;

        switch (ActiveWeapon)
        {
            case WeaponId.GolokPetir:
                WeaponSlashAnim = 1.0f;
                // Wide Silat lightning cleave + chain arc!
                int hits = StrikeCone(eye, fwd, 4.8f, 0.52f, dmg, staggerAdd: 1.4f, spec.AccentColor);
                if (hits > 0) ScreenShake = 0.25f;
                Vfx.SpawnLightningArc(muzzle - right * 0.6f, muzzle + fwd * 3.2f + right * 0.6f, spec.AccentColor, 0.14f);
                break;

            case WeaponId.BedilPitung:
                ScreenShake = 0.35f;
                for (int p = 0; p < spec.Pellets; p++)
                {
                    float ox = ((p % 5) - 2f) * spec.Spread * 0.45f;
                    float oy = ((p / 5) - 0.5f) * spec.Spread * 0.45f;
                    Vector3 dir = Vector3.Normalize(fwd + right * ox + Vector3.UnitY * oy);
                    FireHitscanRay(muzzle, dir, 38f, dmg, staggerAdd: 0.32f, spec.AccentColor);
                }
                Vfx.EmitBurst(muzzle, new Color(255, 210, 90, 255), new Color(255, 80, 20, 255), 16, 12f, 0.12f, 0.22f);
                break;

            case WeaponId.KerisNagaApi:
                SpawnPlayerProjectile(muzzle, fwd, spec.ProjectileSpeed, dmg, ProjectileBehaviour.Standard, 0f, 0, 0, spec.AccentColor);
                break;

            case WeaponId.MeriamMajapahit:
                ScreenShake = 0.45f;
                SpawnPlayerProjectile(muzzle, fwd, spec.ProjectileSpeed, dmg, ProjectileBehaviour.Explosive, 6.2f, 0, 0, spec.AccentColor);
                break;

            case WeaponId.SumpitDayak:
                FireHitscanRay(muzzle, fwd, 95f, dmg, staggerAdd: 1.8f, spec.AccentColor, applyPoisonBurn: true);
                Vfx.SpawnLightningArc(muzzle, eye + fwd * 45f, spec.AccentColor, 0.12f);
                break;

            case WeaponId.CakramGaruda:
                SpawnPlayerProjectile(muzzle, fwd, spec.ProjectileSpeed, dmg, ProjectileBehaviour.Ricochet, 0f, bounces: 4, pierces: 2, spec.AccentColor);
                break;

            case WeaponId.BambuRuncingMk2:
                ScreenShake = 0.42f;
                SpawnPlayerProjectile(muzzle, fwd, spec.ProjectileSpeed, dmg, ProjectileBehaviour.Piercing, 3.8f, 0, pierces: 6, spec.AccentColor);
                Vfx.SpawnLightningArc(muzzle, eye + fwd * 36f, spec.AccentColor, 0.18f);
                break;

            case WeaponId.AngklungSonicCannon:
                SpawnPlayerProjectile(muzzle, fwd, spec.ProjectileSpeed, dmg, ProjectileBehaviour.SonicWave, 3.2f, 0, pierces: 3, spec.AccentColor);
                Vfx.SpawnBatikShockwave(muzzle + fwd * 2.5f, spec.AccentColor, 2.2f, 0.22f);
                break;

            case WeaponId.KerisNagaSasra:
                ScreenShake = 0.85f;
                WeaponSlashAnim = 1.0f;
                Vfx.SummonAstralNaga(PlayerPos + Vector3.UnitY * 0.6f, GetFlatForward(), isGoldenSasra: true);
                SpawnPlayerProjectile(muzzle, fwd, spec.ProjectileSpeed, dmg, ProjectileBehaviour.NagaDragon, 11.5f, 0, pierces: 99, spec.AccentColor);
                Announce(Loc.Pick("AMUK NAGA SASRA!", "NAGA SASRA UNLEASHED!"), 2.0f);
                break;
        }
    }

    public void FireAltWeapon()
    {
        var spec = MythpunkCatalog.Weapons[(int)ActiveWeapon];
        AltFireTimer = spec.AltFireCooldown;
        WeaponKick = 1.25f;
        Vector3 eye = PlayerPos + Vector3.UnitY * 1.55f;
        Vector3 fwd = GetForwardVector();
        Vector3 right = GetFlatRight();
        Vector3 muzzle = eye + fwd * 0.75f + right * 0.22f - Vector3.UnitY * 0.12f;

        switch (ActiveWeapon)
        {
            case WeaponId.GolokPetir:
                TriggerSilatParry();
                break;

            case WeaponId.BedilPitung:
                TryLaunchRantaiGrapple();
                break;

            case WeaponId.KerisNagaApi:
                Vfx.SummonAstralNaga(PlayerPos + Vector3.UnitY * 0.8f, GetFlatForward(), isGoldenSasra: false);
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 dir = Vector3.Normalize(fwd + right * (i * 0.10f));
                    SpawnPlayerProjectile(muzzle, dir, 48f, 58f, ProjectileBehaviour.Explosive, 4.2f, 0, 1, spec.AccentColor);
                }
                _assets.PlaySfx("sfx_naga_ultimate", 1.25f, 0.75f);
                break;

            case WeaponId.MeriamMajapahit:
                // Tri-Cluster Siege Mortar Barrage!
                ScreenShake = 0.58f;
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 dir = Vector3.Normalize(fwd + right * (i * 0.16f) + Vector3.UnitY * 0.14f);
                    SpawnPlayerProjectile(muzzle, dir, 38f, 115f, ProjectileBehaviour.Explosive, 7.2f, 0, 0, spec.AccentColor);
                }
                Vfx.SpawnBatikShockwave(PlayerPos + fwd * 1.8f, spec.AccentColor, 3.8f, 0.35f);
                _assets.PlaySfx("sfx_meriam_boom", 0.82f, 1.0f);
                break;

            case WeaponId.SumpitDayak:
                // Overcharged Piercing Spirit Dart (pierces every demon + applies 6s neuro-spirit burn!)
                SpawnPlayerProjectile(muzzle, fwd, 145f, 195f, ProjectileBehaviour.Piercing, 2.8f, 0, pierces: 8, spec.AccentColor);
                Vfx.SpawnLightningArc(muzzle, eye + fwd * 52f, spec.AccentColor, 0.22f);
                _assets.PlaySfx("sfx_sumpit_dart", 0.78f, 0.95f);
                break;

            case WeaponId.CakramGaruda:
                // Dual Vortex Solar Chakram Burst (6 bounces + piercing!)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 dir = Vector3.Normalize(fwd + right * (side * 0.12f));
                    SpawnPlayerProjectile(muzzle, dir, 62f, 74f, ProjectileBehaviour.Ricochet, 2.2f, bounces: 6, pierces: 4, spec.AccentColor);
                }
                _assets.PlaySfx("sfx_cakram_spin", 1.15f, 0.92f);
                break;

            case WeaponId.BambuRuncingMk2:
                // Impaling Detonation Lance (Mach-6 piercing kinetic pike with Batik detonation!)
                ScreenShake = 0.52f;
                SpawnPlayerProjectile(muzzle, fwd, 165f, 240f, ProjectileBehaviour.Piercing, 6.5f, 0, pierces: 8, spec.AccentColor);
                Vfx.SpawnLightningArc(muzzle, eye + fwd * 48f, spec.AccentColor, 0.24f);
                _assets.PlaySfx("sfx_bambu_rail", 0.85f, 1.0f);
                break;

            case WeaponId.AngklungSonicCannon:
                // 360° Pelog Acoustic Gong Nova!
                DealAreaDamage(PlayerPos, 12f, 105f, stagger: 3.0f, spec.AccentColor);
                Vfx.SpawnBatikShockwave(PlayerPos, spec.AccentColor, 12f, 0.65f);
                _assets.PlaySfx("sfx_parry_gong", 0.9f, 0.95f);
                break;

            case WeaponId.KerisNagaSasra:
                // Twin Astral Naga Cross-Slash + 360° Dimensional Purge!
                ScreenShake = 0.92f;
                WeaponSlashAnim = 1.0f;
                Vfx.SummonAstralNaga(PlayerPos + Vector3.UnitY * 0.8f, Vector3.Normalize(GetFlatForward() - right * 0.24f), isGoldenSasra: true);
                Vfx.SummonAstralNaga(PlayerPos + Vector3.UnitY * 0.8f, Vector3.Normalize(GetFlatForward() + right * 0.24f), isGoldenSasra: true);
                DealAreaDamage(PlayerPos, 14f, 180f, stagger: 3.5f, spec.AccentColor);
                Vfx.SpawnBatikShockwave(PlayerPos, spec.AccentColor, 14f, 0.78f);
                _assets.PlaySfx("sfx_naga_ultimate", 0.92f, 1.0f);
                Announce(Loc.Pick("NAGA KEMBAR NUSANTARA!", "TWIN ASTRAL NAGA!"), 2.2f);
                break;
        }
    }

    private void TriggerSilatParry()
    {
        ParryWindowTimer = 0.42f;
        ParryCooldown = 1.6f;
        WeaponSlashAnim = 1.0f;
        _assets.PlaySfx("sfx_parry_gong", 1.05f, 0.9f);
        Vfx.SpawnBatikShockwave(PlayerPos + Vector3.UnitY * 0.9f, new Color(255, 208, 64, 255), 5.8f, 0.40f);

        // Reflect nearby enemy projectiles & stagger close demons!
        float mult = (_saveRepo.Profile.SkillTreeMask & (1u << 2)) != 0 ? 4f : 2.5f;
        var masks = World.Masks;
        var transforms = World.Transforms;
        var velocities = World.Velocities;
        var projs = World.Projectiles;

        int reflected = 0;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Projectile) != 0 && !projs[i].FromPlayer)
            {
                if (Vector3.Distance(transforms[i].Position, PlayerPos + Vector3.UnitY * 1.2f) <= 6.2f)
                {
                    projs[i].FromPlayer = true;
                    projs[i].Damage *= mult;
                    projs[i].Behaviour = ProjectileBehaviour.Explosive;
                    projs[i].SplashRadius = 4.5f;
                    velocities[i].Linear = GetForwardVector() * 58f;
                    reflected++;
                }
            }
        }
        DealAreaDamage(PlayerPos, 5.2f, 35f, stagger: 2.4f, new Color(255, 208, 64, 255));
        if (reflected > 0)
        {
            AddStyle(18f, Loc.Pick("TANGKIS SEMPURNA!", "PERFECT PARRY!"));
        }
    }

    private void TryLaunchRantaiGrapple()
    {
        Vector3 eye = PlayerPos + Vector3.UnitY * 1.55f;
        Vector3 fwd = GetForwardVector();
        EntityId best = FindAimedEnemy(eye, fwd, maxRange: 34f, minDot: 0.86f);
        if (best.IsValid)
        {
            GrappleActive = true;
            GrappleTargetEntity = best;
            GrappleTargetPos = World.Transforms[best.Index].Position + Vector3.UnitY * 1.2f;
            GrappleTimer = 0.95f;
            AltFireTimer = 2.4f;
            _assets.PlaySfx("sfx_golok_slash", 1.35f, 0.85f);
            AddStyle(8f, Loc.Pick("RANTAI SABUK!", "SABUK HOOK!"));
        }
    }

    public bool TryPerformGloryKill()
    {
        Vector3 eye = PlayerPos + Vector3.UnitY * 1.5f;
        EntityId target = FindAimedEnemy(eye, GetForwardVector(), maxRange: 8.5f, minDot: 0.55f, requireGloryKillable: true);
        if (!target.IsValid)
            return false;

        Vector3 enemyPos = World.Transforms[target.Index].Position;
        Vector3 toEnemy = enemyPos - PlayerPos;
        toEnemy.Y = 0f;
        if (toEnemy.LengthSquared() > 0.1f)
            PlayerPos = enemyPos - Vector3.Normalize(toEnemy) * 1.65f;

        GloryKillSlowMoTimer = 0.45f;
        WeaponSlashAnim = 1.0f;
        ScreenShake = 0.65f;

        float healAmt = (_saveRepo.Profile.SkillTreeMask & (1u << 0)) != 0 ? 48f : 32f;
        Health = MathF.Min(MaxHealth, Health + healAmt);
        Shield = MathF.Min(MaxShield, Shield + 20f);
        if ((_saveRepo.Profile.SkillTreeMask & (1u << 5)) != 0)
            Ammo[(int)WeaponId.KerisNagaSasra] = Math.Min(6, Ammo[(int)WeaponId.KerisNagaSasra] + 1);

        _saveRepo.Profile.TotalGloryKills++;
        MatchGloryKills++;
        EngineTelemetry.GloryKillsCounter.Add(1);
        AddStyle(26f, Loc.Pick("TEBASAN JAWARA! +NYAWA", "GLORY KILL! +HEALTH"));
        _assets.PlaySfx("sfx_glory_kill", 1.0f, 1.0f);
        _assets.PlayLocalizedVoice("vo_glory", 1.04f, 0.85f);

        DamageEntity(target.Index, 9999f, staggerAdd: 0f, new Color(255, 195, 45, 255), wasGloryKill: true);
        return true;
    }

    public bool TryPerformSpiritCapture()
    {
        float range = (_saveRepo.Profile.SkillTreeMask & (1u << 7)) != 0 ? 22f : 14f;
        Vector3 eye = PlayerPos + Vector3.UnitY * 1.5f;
        EntityId target = FindAimedEnemy(eye, GetForwardVector(), maxRange: range, minDot: 0.65f, requireCapturable: true);
        if (!target.IsValid)
            return false;

        int idx = target.Index;
        Vector3 ePos = World.Transforms[idx].Position + Vector3.UnitY * 1.2f;
        EnemyKind kind = World.Enemies[idx].Kind;

        Vfx.SpawnLightningArc(eye + GetFlatRight() * 0.3f, ePos, new Color(28, 238, 215, 255), 0.45f);
        Vfx.SpawnBatikShockwave(ePos, new Color(28, 238, 215, 255), 5.5f, 0.55f);
        _assets.PlaySfx("sfx_spirit_capture", 1.0f, 1.0f);
        _assets.PlayLocalizedVoice("vo_capture", 1.02f, 0.85f);

        // Refill ammunition across all Pusaka weapons & grant Khodam Spirit Crystal!
        int ammoScale = (_saveRepo.Profile.SkillTreeMask & (1u << 7)) != 0 ? 2 : 1;
        for (int w = 1; w < 9; w++)
        {
            int add = Math.Max(1, MythpunkCatalog.Weapons[w].MaxAmmo / 5) * ammoScale;
            Ammo[w] = Math.Min(MythpunkCatalog.Weapons[w].MaxAmmo, Ammo[w] + add);
        }
        KhodamCooldown1 = 0f;
        KhodamCooldown2 = 0f;

        _saveRepo.Profile.TotalSpiritsCaptured++;
        MatchSpiritsCaptured++;
        _saveRepo.Profile.SpiritCrystals++;
        _saveRepo.Profile.CapturedBestiaryMask |= (1u << (int)kind);
        Quests.Advance("capture", 1);
        EngineTelemetry.SpiritsCapturedCounter.Add(1);

        AddStyle(28f, Loc.Pick($"ROH TERTANGKAP: {Loc.EnemyName(kind)}!", $"SPIRIT CAPTURED: {Loc.EnemyName(kind)}!"));
        DamageEntity(idx, 9999f, 0f, new Color(28, 238, 215, 255), wasSpiritCapture: true);
        return true;
    }

    private void ActivateKhodam(KhodamId khodam, bool isSlot1)
    {
        float cdMul = (_saveRepo.Profile.SkillTreeMask & (1u << 8)) != 0 ? 0.65f : 1.0f;
        float pwrMul = (_saveRepo.Profile.SkillTreeMask & (1u << 8)) != 0 ? 1.40f : 1.0f;
        if (isSlot1) KhodamCooldown1 = 9.0f * cdMul;
        else KhodamCooldown2 = 11.0f * cdMul;

        switch (khodam)
        {
            case KhodamId.JeritanKuntilanak:
                // Freeze all enemies within 16m!
                Vfx.SpawnBatikShockwave(PlayerPos, new Color(45, 240, 235, 255), 16f, 0.7f);
                var masks = World.Masks;
                for (int i = 0; i < masks.Length; i++)
                {
                    if ((masks[i] & ComponentMask.Enemy) != 0 && Vector3.Distance(World.Transforms[i].Position, PlayerPos) <= 16f)
                    {
                        World.Healths[i].FreezeTimer = 4.2f * pwrMul;
                        DamageEntity(i, 45f * pwrMul, 1.5f, new Color(45, 240, 235, 255));
                    }
                }
                _assets.PlaySfx("sfx_spirit_capture", 0.78f, 1.0f);
                Announce(Loc.KhodamName(khodam), 1.8f);
                break;

            case KhodamId.HantamanGenderuwo:
                ScreenShake = 0.8f;
                DealAreaDamage(PlayerPos, 12.5f, 155f * pwrMul, stagger: 3.2f, new Color(255, 95, 35, 255));
                Vfx.SpawnBatikShockwave(PlayerPos, new Color(255, 95, 35, 255), 12.5f, 0.65f);
                _assets.PlaySfx("sfx_meriam_boom", 0.85f, 1.0f);
                Announce(Loc.KhodamName(khodam), 1.8f);
                break;

            case KhodamId.ApiLeak:
                for (int i = -3; i <= 3; i++)
                {
                    Vector3 dir = Vector3.Normalize(GetForwardVector() + GetFlatRight() * (i * 0.14f) + Vector3.UnitY * 0.04f);
                    SpawnPlayerProjectile(PlayerPos + Vector3.UnitY * 1.5f, dir, 46f, 65f * pwrMul, ProjectileBehaviour.Explosive, 4.2f, 0, 0, new Color(255, 110, 28, 255));
                }
                _assets.PlaySfx("sfx_naga_ultimate", 1.15f, 0.9f);
                Announce(Loc.KhodamName(khodam), 1.8f);
                break;

            case KhodamId.PerisaiButoIjo:
                Shield = MathF.Min(MaxShield + 60f, Shield + 90f * pwrMul);
                Health = MathF.Min(MaxHealth, Health + 25f);
                ShieldFlash = 0.85f;
                Vfx.SpawnBatikShockwave(PlayerPos, new Color(44, 238, 128, 255), 6.5f, 0.5f);
                _assets.PlaySfx("sfx_parry_gong", 1.15f, 0.95f);
                Announce(Loc.KhodamName(khodam), 1.8f);
                break;
        }
    }

    private EntityId FindAimedEnemy(Vector3 eye, Vector3 fwd, float maxRange, float minDot, bool requireGloryKillable = false, bool requireCapturable = false)
    {
        var masks = World.Masks;
        var transforms = World.Transforms;
        var healths = World.Healths;
        float bestScore = -1f;
        EntityId best = EntityId.Invalid;

        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) == 0) continue;
            if (healths[i].Current <= 0f) continue;
            if (requireGloryKillable && !healths[i].IsGloryKillable) continue;
            if (requireCapturable && !healths[i].IsCapturable) continue;

            Vector3 center = transforms[i].Position + new Vector3(0f, transforms[i].Height * 0.55f, 0f);
            Vector3 to = center - eye;
            float dist = to.Length();
            if (dist > maxRange || dist < 0.1f) continue;
            float dot = Vector3.Dot(to / dist, fwd);
            if (dot < minDot) continue;

            float score = dot * 2f - (dist / maxRange);
            if (score > bestScore)
            {
                bestScore = score;
                best = World.GetIdAt(i);
            }
        }
        return best;
    }

    private int StrikeCone(Vector3 origin, Vector3 fwd, float range, float minDot, float damage, float staggerAdd, Color fxCol)
    {
        int hits = 0;
        var masks = World.Masks;
        var transforms = World.Transforms;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & (ComponentMask.Enemy | ComponentMask.Totem)) == 0) continue;
            Vector3 targetPos = transforms[i].Position + new Vector3(0f, transforms[i].Height * 0.5f, 0f);
            Vector3 delta = targetPos - origin;
            float d = delta.Length();
            if (d <= range + transforms[i].Radius && (d < 1.2f || Vector3.Dot(delta / d, fwd) >= minDot))
            {
                DamageEntity(i, damage, staggerAdd, fxCol);
                Vfx.SpawnLightningArc(origin + fwd * 0.8f, targetPos, fxCol, 0.16f);
                hits++;
            }
        }
        return hits;
    }

    private void FireHitscanRay(Vector3 origin, Vector3 dir, float maxDist, float damage, float staggerAdd, Color fxCol, bool applyPoisonBurn = false)
    {
        Physics.RayHitsObstacle(origin, dir, maxDist, out float wallDist);
        float closest = wallDist;
        int hitIdx = -1;

        var masks = World.Masks;
        var transforms = World.Transforms;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & (ComponentMask.Enemy | ComponentMask.Totem)) == 0) continue;
            Vector3 c = transforms[i].Position + new Vector3(0f, transforms[i].Height * 0.52f, 0f);
            Vector3 oc = c - origin;
            float proj = Vector3.Dot(oc, dir);
            if (proj < 0f || proj > closest) continue;
            float perpSq = oc.LengthSquared() - proj * proj;
            float rad = transforms[i].Radius * 1.18f;
            if (perpSq <= rad * rad)
            {
                closest = proj;
                hitIdx = i;
            }
        }

        Vector3 impact = origin + dir * closest;
        Vfx.EmitBurst(impact, fxCol, Color.White, 6, 8f, 0.09f, 0.22f);
        if (hitIdx >= 0)
        {
            if (applyPoisonBurn) World.Healths[hitIdx].BurnTimer = 4.0f;
            DamageEntity(hitIdx, damage, staggerAdd, fxCol);
        }
    }

    private void SpawnPlayerProjectile(Vector3 origin, Vector3 dir, float speed, float damage, ProjectileBehaviour behaviour, float splash, int bounces, int pierces, Color col)
    {
        var id = World.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Projectile);
        if (!id.IsValid) return;
        World.Transforms[id.Index] = new TransformComponent { Position = origin, Scale = Vector3.One, Radius = 0.28f, Height = 0.28f };
        World.Velocities[id.Index] = new VelocityComponent { Linear = Vector3.Normalize(dir) * speed, Flying = true };
        World.Projectiles[id.Index] = new ProjectileComponent
        {
            SourceWeapon = ActiveWeapon,
            Behaviour = behaviour,
            Damage = damage,
            Lifetime = 3.5f,
            SplashRadius = splash,
            BouncesRemaining = bounces,
            PiercesRemaining = pierces,
            FromPlayer = true,
            ColorRgb = new Vector3(col.R / 255f, col.G / 255f, col.B / 255f)
        };
    }

    private void StepProjectilesAndPickups(float dt)
    {
        // Rebuild broadphase spatial hash grid for active enemies/totems
        SpatialGrid.Clear();
        var masks = World.Masks;
        var transforms = World.Transforms;
        var velocities = World.Velocities;
        var projs = World.Projectiles;
        var pickups = World.Pickups;

        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & (ComponentMask.Enemy | ComponentMask.Totem)) != 0 && World.Healths[i].Current > 0f)
                SpatialGrid.Insert(i, transforms[i].Position);
        }

        Span<int> nearby = stackalloc int[24];

        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Projectile) != 0)
            {
                ref var tr = ref transforms[i];
                ref var vel = ref velocities[i];
                ref var pr = ref projs[i];

                pr.Lifetime -= dt;
                if (pr.Lifetime <= 0f)
                {
                    World.QueueDestroy(i);
                    continue;
                }

                Vector3 step = vel.Linear * dt;
                float stepLen = step.Length();
                Vector3 dir = stepLen > 1e-5f ? step / stepLen : Vector3.UnitZ;

                if (pr.Behaviour != ProjectileBehaviour.NagaDragon && Physics.RayHitsObstacle(tr.Position, dir, stepLen + 0.2f, out _))
                {
                    if (pr.BouncesRemaining > 0)
                    {
                        pr.BouncesRemaining--;
                        vel.Linear.X = -vel.Linear.X;
                        vel.Linear.Z = -vel.Linear.Z;
                    }
                    else
                    {
                        if (pr.SplashRadius > 0.1f && pr.FromPlayer)
                        {
                            Color c = new((byte)(pr.ColorRgb.X * 255), (byte)(pr.ColorRgb.Y * 255), (byte)(pr.ColorRgb.Z * 255), (byte)255);
                            DealAreaDamage(tr.Position, pr.SplashRadius, pr.Damage, stagger: 1.2f, c);
                            Vfx.SpawnBatikShockwave(tr.Position, c, pr.SplashRadius, 0.42f);
                            _assets.PlaySpatialSfx("sfx_explosion_heavy", PlayerPos, GetFlatForward(), tr.Position, 0.86f);
                        }
                        World.QueueDestroy(i);
                        continue;
                    }
                }

                tr.Position += step;
                if (tr.Position.Y <= 0.15f && pr.SplashRadius > 0.1f && pr.FromPlayer)
                {
                    Color c = new((byte)(pr.ColorRgb.X * 255), (byte)(pr.ColorRgb.Y * 255), (byte)(pr.ColorRgb.Z * 255), (byte)255);
                    DealAreaDamage(tr.Position, pr.SplashRadius, pr.Damage, stagger: 1.2f, c);
                    Vfx.SpawnBatikShockwave(tr.Position, c, pr.SplashRadius, 0.42f);
                    _assets.PlaySpatialSfx("sfx_explosion_heavy", PlayerPos, GetFlatForward(), tr.Position, 0.86f);
                    World.QueueDestroy(i);
                    continue;
                }

                if (pr.FromPlayer)
                {
                    int n = SpatialGrid.QueryRadius(tr.Position, pr.Behaviour == ProjectileBehaviour.NagaDragon ? 5.5f : 2.5f, nearby);
                    for (int k = 0; k < n; k++)
                    {
                        int eIdx = nearby[k];
                        if (World.Healths[eIdx].Current <= 0f) continue;
                        Vector3 eCenter = transforms[eIdx].Position + new Vector3(0f, transforms[eIdx].Height * 0.5f, 0f);
                        float hitRad = transforms[eIdx].Radius + (pr.Behaviour == ProjectileBehaviour.NagaDragon ? 3.2f : 0.55f);
                        if (Vector3.DistanceSquared(tr.Position, eCenter) <= hitRad * hitRad)
                        {
                            Color c = new((byte)(pr.ColorRgb.X * 255), (byte)(pr.ColorRgb.Y * 255), (byte)(pr.ColorRgb.Z * 255), (byte)255);
                            if (pr.SplashRadius > 0.1f && pr.Behaviour != ProjectileBehaviour.NagaDragon)
                            {
                                DealAreaDamage(tr.Position, pr.SplashRadius, pr.Damage, stagger: 1.3f, c);
                                Vfx.SpawnBatikShockwave(tr.Position, c, pr.SplashRadius, 0.42f);
                                _assets.PlaySpatialSfx("sfx_explosion_heavy", PlayerPos, GetFlatForward(), tr.Position, 0.88f);
                            }
                            else
                            {
                                DamageEntity(eIdx, pr.Damage, staggerAdd: 0.55f, c);
                            }

                            if (pr.PiercesRemaining > 0)
                            {
                                pr.PiercesRemaining--;
                            }
                            else
                            {
                                World.QueueDestroy(i);
                                break;
                            }
                        }
                    }
                }
                else
                {
                    // Enemy fireball vs Player
                    Vector3 pCenter = PlayerPos + new Vector3(0f, 1.1f, 0f);
                    if (Vector3.DistanceSquared(tr.Position, pCenter) <= 1.15f)
                    {
                        if (ParryWindowTimer > 0f)
                        {
                            pr.FromPlayer = true;
                            pr.Damage *= 3.5f;
                            vel.Linear = GetForwardVector() * 55f;
                            AddStyle(15f, Loc.Pick("PANTULAN SILAT!", "DEFLECTED!"));
                        }
                        else
                        {
                            Vector3 knock = vel.Linear.LengthSquared() > 0.001f ? Vector3.Normalize(vel.Linear) * 4f : Vector3.Zero;
                            HurtPlayer(pr.Damage, knock);
                            World.QueueDestroy(i);
                        }
                    }
                }
            }
            else if ((masks[i] & ComponentMask.Pickup) != 0)
            {
                ref var tr = ref transforms[i];
                ref var pk = ref pickups[i];
                pk.BobPhase += dt * 3.5f;

                // Magnetic pull toward Si Pitung within 6.5m!
                Vector3 toP = (PlayerPos + Vector3.UnitY * 0.9f) - tr.Position;
                float dist = toP.Length();
                if (dist < 6.5f && dist > 0.05f)
                    tr.Position += (toP / dist) * (18f * dt);

                if (dist < 1.65f)
                {
                    switch (pk.Kind)
                    {
                        case PickupKind.HealthJamu:
                            Health = MathF.Min(MaxHealth, Health + pk.Amount);
                            break;
                        case PickupKind.BatikShield:
                            Shield = MathF.Min(MaxShield, Shield + pk.Amount);
                            ShieldFlash = 0.35f;
                            break;
                        case PickupKind.AmmoPack:
                            for (int w = 1; w < 8; w++)
                                Ammo[w] = Math.Min(MythpunkCatalog.Weapons[w].MaxAmmo, Ammo[w] + Math.Max(2, MythpunkCatalog.Weapons[w].MaxAmmo / 6));
                            break;
                        case PickupKind.GobogCoin:
                            _saveRepo.Profile.GobogCoins += (int)pk.Amount;
                            Score += 150;
                            break;
                    }
                    _assets.PlaySfx("sfx_ui_click", 1.35f, 0.55f);
                    World.QueueDestroy(i);
                }
            }
        }
    }

    private void StepEnemiesAndTotems(float dt)
    {
        var masks = World.Masks;
        RecountActiveHostiles();

        _enemyShotBuffer.Clear();
        float meleeDmg = 0f;
        Vector3 meleeKnock = Vector3.Zero;

        AiSystem.Update(World, Physics, PlayerPos, Shield, AliveTotemsCount > 0, dt, _enemyShotBuffer, ref meleeDmg, ref meleeKnock);

        // Properly finalize any enemy killed by Burn DOT inside AiSystem.Update (credits kill, quest, loot & destroys ECS slot!)
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) != 0 && World.Healths[i].Current <= 0f && !float.IsNegativeInfinity(World.Healths[i].Current))
            {
                FinalizeEntityDeath(i, new Color(255, 110, 32, 255), wasGloryKill: false, wasSpiritCapture: false);
            }
        }

        if (meleeDmg > 0f)
        {
            if (ParryWindowTimer > 0f)
            {
                DealAreaDamage(PlayerPos, 5.5f, 65f, stagger: 2.5f, new Color(255, 210, 60, 255));
                AddStyle(20f, Loc.Pick("TANGKIS SERANGAN!", "COUNTER PARRY!"));
            }
            else
            {
                HurtPlayer(meleeDmg, meleeKnock);
            }
        }

        // Boss Phase-2 & Phase-3 Signature Transition Burst (Radial Bullet-Hell Ring + Shockwave + Safe-Bounded Escorts!)
        if (TryGetActiveBoss(out BossKind activeBoss, out _, out int curPhase) && curPhase > _lastBossPhaseSeen)
        {
            _lastBossPhaseSeen = curPhase;
            Vector3 bossPos = Vector3.Zero;
            for (int i = 0; i < masks.Length; i++)
            {
                if ((masks[i] & ComponentMask.Boss) != 0 && World.Healths[i].Current > 0f)
                {
                    bossPos = World.Transforms[i].Position + Vector3.UnitY * 2.2f;
                    break;
                }
            }
            Vfx.SpawnBatikShockwave(bossPos, new Color(255, 72, 32, 255), 14f, 0.9f);
            Physics.ApplyRadialImpulse(bossPos, 16f, 80f);
            for (int r = 0; r < 12; r++)
            {
                float a = (r / 12f) * MathF.Tau;
                _enemyShotBuffer.Add((bossPos, new Vector3(MathF.Cos(a), -0.05f, MathF.Sin(a)), 22f + curPhase * 3f, 12f, new Vector3(1.0f, 0.25f, 0.12f)));
            }
            SpawnEnemy(EnemyKind.Kuntilanak, bossPos + new Vector3(-7f, 0f, 3f));
            SpawnEnemy(EnemyKind.PocongBerserk, bossPos + new Vector3(7f, 0f, 3f));
            _assets.PlaySfx("sfx_naga_ultimate", 0.78f, 0.95f);
            _assets.PlayLocalizedVoice("vo_boss", 0.9f, 0.95f);
            Announce(Loc.Pick($"FASE {curPhase} — {Loc.BossName(activeBoss)} MENGAMUK!", $"PHASE {curPhase} — {Loc.BossName(activeBoss)} ENRAGED!"), 3.2f);
        }

        for (int i = 0; i < _enemyShotBuffer.Count; i++)
        {
            var s = _enemyShotBuffer[i];
            var id = World.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Projectile);
            if (!id.IsValid) continue;
            World.Transforms[id.Index] = new TransformComponent { Position = s.Origin, Scale = Vector3.One, Radius = 0.28f, Height = 0.28f };
            World.Velocities[id.Index] = new VelocityComponent { Linear = s.Direction * s.Speed, Flying = true };
            World.Projectiles[id.Index] = new ProjectileComponent
            {
                Behaviour = ProjectileBehaviour.EnemyFireball,
                Damage = s.Damage,
                Lifetime = 4.2f,
                FromPlayer = false,
                ColorRgb = s.Color
            };
        }

        // Re-count AFTER AI updates, burn kills, and boss phase spawns for exact wave completion check!
        RecountActiveHostiles();

        // Check Wave Advancement / Arena Victory
        if (AliveEnemiesCount == 0 && !ArenaCleared)
        {
            if (CurrentWave < TotalWavesInArena)
            {
                CurrentWave++;
                if (Mode == GameModeKind.HordeCoop && CurrentWave > _saveRepo.Profile.BestHordeWave)
                    _saveRepo.Profile.BestHordeWave = CurrentWave;

                Announce(Loc.Pick($"GELOMBANG {CurrentWave}/{TotalWavesInArena} DATANG!", $"WAVE {CurrentWave}/{TotalWavesInArena} INCOMING!"), 2.8f);
                SpawnWave(CurrentWave);
            }
            else
            {
                // Auto-shatter any remaining dimensional totems cleanly upon arena liberation!
                for (int i = 0; i < masks.Length; i++)
                {
                    if ((masks[i] & ComponentMask.Totem) != 0 && World.Healths[i].Current > 0f)
                    {
                        World.Healths[i].Current = 0f;
                        FinalizeEntityDeath(i, new Color(255, 200, 50, 255), false, false);
                    }
                }
                RecountActiveHostiles();

                ArenaCleared = true;
                if (Mode == GameModeKind.Campaign)
                    _saveRepo.Profile.CampaignStage = Math.Max(_saveRepo.Profile.CampaignStage, (int)CurrentArena + 1);
                _saveRepo.Profile.GobogCoins += 250;
                MatchGobogEarned += 250;
                _saveRepo.Profile.SpiritCrystals += 2;
                if (Score > _saveRepo.Profile.HighScore) _saveRepo.Profile.HighScore = Score;
                _saveRepo.RecordLeaderboard(new LeaderboardEntry(
                    Guid.NewGuid().ToString("N"),
                    _saveRepo.Profile.Callsign,
                    Mode,
                    CurrentArena,
                    Score,
                    CurrentWave,
                    _saveRepo.Profile.TotalGloryKills,
                    _saveRepo.Profile.TotalSpiritsCaptured,
                    DateTime.UtcNow));
                _saveRepo.SaveProfile();
                _assets.PlayLocalizedVoice("vo_victory", 1.0f, 0.9f);
                Announce(Loc.Pick("WILAYAH DIBEBASKAN! KEMENANGAN PENDEKAR!", "REALM LIBERATED! VICTORY!"), 5.0f);
            }
        }
    }

    private void StepCompanionAi(float dt)
    {
        if (!CompanionActive) return;
        // Bang Ji'ih circles near Pitung & fires twin brass pistols at closest demon with state-driven animations!
        Vector3 prevPos = CompanionPos;
        Vector3 desired = PlayerPos + new Vector3(-4.5f, 0f, -3.5f);
        CompanionPos = Vector3.Lerp(CompanionPos, new Vector3(desired.X, 0f, desired.Z), dt * 2.5f);
        float moveSpeed = Vector3.Distance(CompanionPos, prevPos) / MathF.Max(dt, 0.001f);
        CompanionFireTimer -= dt;
        _companionAttackAnimTimer = MathF.Max(0f, _companionAttackAnimTimer - dt);

        var masks = World.Masks;
        int targetIdx = -1;
        float bestD = 30f;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) == 0 || World.Healths[i].Current <= 0f) continue;
            float d = Vector3.Distance(World.Transforms[i].Position, CompanionPos);
            if (d < bestD) { bestD = d; targetIdx = i; }
        }

        if (targetIdx >= 0)
        {
            Vector3 to = World.Transforms[targetIdx].Position - CompanionPos;
            CompanionYaw = MathF.Atan2(to.X, to.Z);
            if (CompanionFireTimer <= 0f)
            {
                CompanionFireTimer = 0.65f;
                _companionAttackAnimTimer = 0.55f;
                CompanionAnimTime = 0f;
                Vector3 muzzle = CompanionPos + Vector3.UnitY * 1.45f;
                Vector3 ePos = World.Transforms[targetIdx].Position + Vector3.UnitY * 1.2f;
                Vfx.SpawnLightningArc(muzzle, ePos, new Color(235, 185, 55, 255), 0.12f);
                DamageEntity(targetIdx, 24f, 0.25f, new Color(235, 185, 55, 255));
            }
        }

        CompanionAnimClip = _companionAttackAnimTimer > 0f
            ? CharacterAnimClip.Attack
            : (moveSpeed >= 5.5f ? CharacterAnimClip.Run : (moveSpeed >= 0.8f ? CharacterAnimClip.Walk : CharacterAnimClip.Idle));
        CompanionAnimTime += dt;
    }

    private void DealAreaDamage(Vector3 center, float radius, float maxDamage, float stagger, Color fxCol)
    {
        float expand = (_saveRepo.Profile.SkillTreeMask & (1u << 5)) != 0 ? 1.3f : 1.0f;
        radius *= expand;
        Physics.ApplyRadialImpulse(center, radius * 1.4f, 65f);
        var masks = World.Masks;
        var transforms = World.Transforms;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & (ComponentMask.Enemy | ComponentMask.Totem)) == 0) continue;
            float d = Vector3.Distance(transforms[i].Position, center);
            if (d <= radius)
            {
                float falloff = Math.Clamp(1f - (d / radius) * 0.55f, 0.35f, 1f);
                DamageEntity(i, maxDamage * falloff, stagger * falloff, fxCol);
            }
        }
    }

    private void DamageEntity(int idx, float damage, float staggerAdd, Color fxCol, bool wasGloryKill = false, bool wasSpiritCapture = false)
    {
        ref var hp = ref World.Healths[idx];
        if (hp.Current <= 0f) return;

        hp.HitFlashTimer = 0.11f;
        HitmarkerTimer = 0.16f;
        HitmarkerIsKill = false;
        float rawDamage = damage;
        if (hp.Shield > 0f)
        {
            float absorbed = MathF.Min(hp.Shield, damage);
            hp.Shield -= absorbed;
            damage -= absorbed * 0.7f;
        }
        hp.Current -= damage;

        // Quake III Arena signature damage-scaled hit confirmation beep (lower chunky pitch on heavy blasts, crisp high ping on frags!)
        if (_hitBeepCooldown <= 0f && !wasGloryKill && !wasSpiritCapture)
        {
            float beepPitch = hp.Current <= 0f ? 1.28f : (rawDamage >= 95f ? 0.76f : (rawDamage >= 45f ? 0.94f : 1.10f));
            _assets.PlaySfx("sfx_hit_beep", beepPitch, hp.Current <= 0f ? 0.62f : 0.48f);
            _hitBeepCooldown = 0.048f;
        }

        Vector3 pos = World.Transforms[idx].Position + new Vector3(0f, World.Transforms[idx].Height * 0.6f, 0f);
        Vfx.EmitBurst(pos, fxCol, new Color(220, 35, 25, 255), 8, 9f, 0.11f, 0.32f, gravity: true);
        SpawnPopup(pos + Vector3.UnitY * 0.6f, $"{(int)MathF.Max(1f, damage)}", fxCol);

        // Stagger window when crossing 28% HP threshold or heavy stagger weapon!
        if (hp.Current > 0f && (hp.Current <= hp.Max * 0.26f || staggerAdd >= 1.6f) && World.Enemies[idx].Boss == BossKind.None)
        {
            hp.StaggerTimer = MathF.Max(hp.StaggerTimer, 2.8f);
        }

        if (hp.Current <= 0f)
        {
            FinalizeEntityDeath(idx, fxCol, wasGloryKill, wasSpiritCapture);
        }
    }

    private void FinalizeEntityDeath(int idx, Color fxCol, bool wasGloryKill, bool wasSpiritCapture)
    {
        if (World.Masks[idx] == ComponentMask.None || float.IsNegativeInfinity(World.Healths[idx].Current)) return;
        World.Healths[idx].Current = float.NegativeInfinity;
        bool isTotem = (World.Masks[idx] & ComponentMask.Totem) != 0;
        bool isBoss = (World.Masks[idx] & ComponentMask.Boss) != 0;
        Vector3 pos = World.Transforms[idx].Position + new Vector3(0f, World.Transforms[idx].Height * 0.6f, 0f);

        Physics.SpawnGibBurst(pos, new Vector3(fxCol.R / 255f, fxCol.G / 255f, fxCol.B / 255f), isBoss ? 28 : 12, isBoss ? 22f : 13f);
        Vfx.SpawnBatikShockwave(World.Transforms[idx].Position, fxCol, isBoss ? 9f : 3.2f, 0.48f);

        if (isTotem)
        {
            Quests.Advance("totems", 1);
            AddStyle(22f, Loc.Pick("SEGEL KORUP HANCUR!", "TOTEM SHATTERED!"));
            Score += 500;
        }
        else
        {
            _saveRepo.Profile.TotalKills++;
            MatchKills++;
            int gobogReward = isBoss ? 120 : 12;
            _saveRepo.Profile.GobogCoins += gobogReward;
            MatchGobogEarned += gobogReward;
            EngineTelemetry.KillsCounter.Add(1);
            Quests.Advance("purge", 1);
            if (isBoss) Quests.Advance("boss", 1);

            int pts = isBoss ? 2500 : (wasGloryKill ? 350 : (wasSpiritCapture ? 400 : 150));
            Score += (int)(pts * (1f + (int)CurrentRank * 0.25f));
            AddStyle(isBoss ? 45f : 9f, isBoss ? Loc.Pick("PENGUASA GAIB TUMBANG!", "BOSS VANQUISHED!") : "");

            HitmarkerTimer = 0.26f;
            HitmarkerIsKill = true;
            string eLabel = isBoss ? Loc.BossName(World.Enemies[idx].Boss) : Loc.EnemyName(World.Enemies[idx].Kind);
            string tag = wasGloryKill ? "GLORY KILL" : (wasSpiritCapture ? Loc.Pick("ROH TERSEGEL", "CAPTURED") : Loc.Pick("TUMPAS", "SLAIN"));
            PushKillFeed($"+{pts} {tag} • {eLabel}", wasGloryKill ? new Color(255, 198, 48, 255) : (wasSpiritCapture ? new Color(28, 238, 215, 255) : new Color(243, 236, 224, 255)));

            // Spawn fountain of Jamu Health / Batik Shield / Gobog pickups!
            SpawnLootDrop(World.Transforms[idx].Position, wasGloryKill ? PickupKind.HealthJamu : (idx % 3 == 0 ? PickupKind.BatikShield : PickupKind.AmmoPack), wasGloryKill ? 25f : 18f);
            if (wasGloryKill)
                SpawnLootDrop(World.Transforms[idx].Position + new Vector3(0.6f, 0, 0.4f), PickupKind.GobogCoin, 25f);

            if (_hubConnection?.State == HubConnectionState.Connected)
                _ = _hubConnection.SendAsync("ReportEnemySlain", "batavia-prime", wasGloryKill, wasSpiritCapture);
        }

        World.QueueDestroy(idx);
    }

    private void SpawnLootDrop(Vector3 pos, PickupKind kind, float amount)
    {
        var id = World.Spawn(ComponentMask.Transform | ComponentMask.Pickup);
        if (!id.IsValid) return;
        World.Transforms[id.Index] = new TransformComponent { Position = new Vector3(pos.X, 0.55f, pos.Z), Scale = Vector3.One, Radius = 0.45f, Height = 0.6f };
        World.Pickups[id.Index] = new PickupComponent { Kind = kind, Amount = amount };
    }

    private void HurtPlayer(float damage, Vector3 knockback)
    {
        if (DashActiveTimer > 0f || GloryKillSlowMoTimer > 0f) return; // Silat i-frames!

        PlayerVel += knockback * 0.45f;
        ScreenShake = MathF.Max(ScreenShake, 0.45f);
        if (knockback.X * knockback.X + knockback.Z * knockback.Z > 0.05f)
        {
            LastDamageYawRad = MathF.Atan2(-knockback.X, -knockback.Z);
            DamageDirTimer = 0.75f;
        }

        if (Shield > 0f)
        {
            float absorbed = MathF.Min(Shield, damage * 0.8f);
            Shield -= absorbed;
            damage -= absorbed;
            ShieldFlash = 0.65f;
        }
        if (damage > 0f)
        {
            Health -= damage;
            DamageFlash = 0.78f;
            StylePoints = MathF.Max(0f, StylePoints - 10f);
        }

        if (Health <= 0f)
        {
            Health = 0f;
            PlayerDefeated = true;
            _saveRepo.SaveProfile();
            Announce(GameInput.TouchMode ? Loc.Pick("PENDEKAR GUGUR — KETUK COBA LAGI", "PENDEKAR FALLEN — TAP RETRY") : Loc.Pick("PENDEKAR GUGUR — TEKAN [R] UNTUK BANGKIT", "PENDEKAR FALLEN — PRESS [R] TO RISE AGAIN"), 8f);
        }
    }

    /// <summary>Compact live-state line for platform diagnostics (Android logcat perf trace).</summary>
    public string DebugSummary()
    {
        int alive = 0;
        float nearest = float.MaxValue;
        Vector3 nearestPos = Vector3.Zero;
        var masks = World.Masks;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) == 0 || World.Healths[i].Current <= 0f) continue;
            alive++;
            Vector3 p = World.Transforms[i].Position;
            float d = Vector3.Distance(p, PlayerPos);
            if (d < nearest) { nearest = d; nearestPos = p; }
        }
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"arena={CurrentArena} wave={CurrentWave} hp={Health:F0} shield={Shield:F0} player=({PlayerPos.X:F1},{PlayerPos.Y:F1},{PlayerPos.Z:F1}) enemies={alive} nearest={(alive > 0 ? nearest : -1f):F1}@({nearestPos.X:F1},{nearestPos.Y:F1},{nearestPos.Z:F1}) cleared={ArenaCleared} defeated={PlayerDefeated}");
    }

    public bool TryGetActiveBoss(out BossKind boss, out float hpRatio, out int phase)
    {
        var masks = World.Masks;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Boss) != 0 && World.Healths[i].Current > 0f)
            {
                boss = World.Enemies[i].Boss;
                hpRatio = Math.Clamp(World.Healths[i].Current / MathF.Max(1f, World.Healths[i].Max), 0f, 1f);
                phase = World.Enemies[i].Phase;
                return true;
            }
        }
        boss = BossKind.None;
        hpRatio = 0f;
        phase = 1;
        return false;
    }

    private void AddStyle(float amount, string featLabel)
    {
        StylePoints = Math.Clamp(StylePoints + amount, 0f, 100f);
        if (!string.IsNullOrEmpty(featLabel))
            Announce(featLabel, 1.65f);
    }

    public void Announce(string msg, float duration = 2.4f)
    {
        BannerAnnouncement = msg;
        BannerTimer = duration;
    }

    private void SpawnPopup(Vector3 pos, string text, Color col)
    {
        _popups[_popupCursor] = new FloatingCombatText { WorldPos = pos, Text = text, Color = col, Timer = 0.65f, Active = true };
        _popupCursor = (_popupCursor + 1) % _popups.Length;
    }

    public void PushKillFeed(string text, Color col)
    {
        for (int i = _killFeed.Length - 1; i > 0; i--)
            _killFeed[i] = _killFeed[i - 1];
        _killFeed[0] = new KillFeedItem { Text = text, Color = col, Timer = 4.2f };
    }

    private void UpdatePopups(float dt)
    {
        for (int i = 0; i < _popups.Length; i++)
        {
            if (!_popups[i].Active) continue;
            _popups[i].Timer -= dt;
            _popups[i].WorldPos.Y += 1.8f * dt;
            if (_popups[i].Timer <= 0f) _popups[i].Active = false;
        }
    }

    public void Dispose()
    {
        if (_hubConnection is not null)
        {
            try { _hubConnection.DisposeAsync().AsTask().Wait(250); }
            catch { /* safe shutdown */ }
            _hubConnection = null;
        }
        World.Dispose();
        Physics.Dispose();
    }
}
