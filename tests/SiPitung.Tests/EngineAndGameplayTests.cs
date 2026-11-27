using System.Numerics;
using SiPitung.Engine.Ai;
using SiPitung.Engine.Audio;
using SiPitung.Engine.Ecs;
using SiPitung.Engine.Localization;
using SiPitung.Engine.Persistence;
using SiPitung.Engine.Physics;
using SiPitung.Game.Content;
using SiPitung.Shared;
using Xunit;

namespace SiPitung.Tests;

public sealed class EngineAndGameplayTests
{
    [Fact]
    public void EcsWorld_SpawnDestroyRecycle_MaintainsZeroLeakAndGenerationSafety()
    {
        using var world = new EcsWorld(128);
        var e1 = world.Spawn(ComponentMask.Transform | ComponentMask.Health | ComponentMask.Enemy);
        Assert.True(world.IsAlive(e1));
        Assert.Equal(1, world.ActiveCount);

        world.Healths[e1.Index] = new HealthComponent { Current = 20f, Max = 100f };
        Assert.True(world.Healths[e1.Index].IsGloryKillable);
        Assert.True(world.Healths[e1.Index].IsCapturable);

        world.QueueDestroy(e1.Index);
        world.FlushDestroyed();

        Assert.False(world.IsAlive(e1));
        Assert.Equal(0, world.ActiveCount);

        // Recycled slot increments generation so stale EntityId handles never collide
        var e2 = world.Spawn(ComponentMask.Transform);
        Assert.Equal(e1.Index, e2.Index);
        Assert.NotEqual(e1.Generation, e2.Generation);
        Assert.True(world.IsAlive(e2));
        Assert.False(world.IsAlive(e1));
    }

    [Fact]
    public void PhysicsAndSpatialGrid_BroadphaseAndCharacterMove_ResolveAccurately()
    {
        using var physics = new MythpunkPhysicsWorld();
        var obstacles = MythpunkCatalog.BuildArenaGeometry(ArenaId.JakartaNeraka, out _, out _, out _);
        physics.RebuildArenaGeometry(46f, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(obstacles));
        Assert.True(physics.StaticCount > 5);

        Vector3 vel = new(0f, -5f, -15f);
        Vector3 next = physics.ResolveCharacterMove(new Vector3(0f, 0.1f, 30f), ref vel, 0.55f, 1.8f, 0.016f, out bool grounded);
        Assert.True(grounded);
        Assert.True(next.Z < 30f);

        var grid = new SpatialGrid2D(110f);
        grid.Insert(7, new Vector3(4f, 0f, -6f));
        grid.Insert(19, new Vector3(42f, 0f, 42f));

        Span<int> hits = stackalloc int[8];
        int count = grid.QueryRadius(new Vector3(5f, 0f, -5f), 4f, hits);
        Assert.Equal(1, count);
        Assert.Equal(7, hits[0]);
    }

    [Fact]
    public void GoapAndAiSystem_SelectsAppropriateMythologicalActions()
    {
        var actionBlink = GoapPlanner.ChooseTacticalPlan(
            EnemyKind.Kuntilanak, BossKind.None,
            GoapWorldFlags.HasLineOfSight | GoapWorldFlags.SpecialReady,
            utilityLeap: 0.2f, utilityRanged: 0.4f, utilityBlink: 0.85f);
        Assert.Equal(AiActionType.PhaseBlink, actionBlink);

        var actionShield = GoapPlanner.ChooseTacticalPlan(
            EnemyKind.WeweGombel, BossKind.None,
            GoapWorldFlags.AllyNeedsShield | GoapWorldFlags.SpecialReady,
            0.1f, 0.3f, 0.1f);
        Assert.Equal(AiActionType.ShieldAllies, actionShield);

        var actionBoss = GoapPlanner.ChooseTacticalPlan(
            EnemyKind.Genderuwo, BossKind.SangKalaNusantara,
            GoapWorldFlags.HasLineOfSight | GoapWorldFlags.SpecialReady,
            utilityLeap: 0.9f, utilityRanged: 0.5f, utilityBlink: 0.1f);
        Assert.Equal(AiActionType.LeapSlam, actionBoss);
    }

    [Fact]
    public void CatalogAndLocalization_CoversAllNineWeaponsSixArenasAndAttribution()
    {
        Assert.Equal(9, MythpunkCatalog.Weapons.Length);
        Assert.Equal(9, MythpunkCatalog.SkillNodes.Length);
        Assert.Contains("Ariana Mischa Fadhila", StudioMetadata.AttributionId);
        Assert.Contains("Syubadubin Studios", StudioMetadata.AttributionEn);

        Loc.Current = GameLanguage.Indonesian;
        Assert.Equal("Jakarta Neraka (2085)", Loc.ArenaName(ArenaId.JakartaNeraka));
        Loc.Current = GameLanguage.English;
        Assert.Equal("Hellfire Jakarta (2085)", Loc.ArenaName(ArenaId.JakartaNeraka));
    }

    [Fact]
    public void SaveRepositoryAndAudioSynth_PersistAndGenerateCleanly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "sipitung_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            GamelanMetalSynth.EnsureAllAudioAssets(tempDir);
            Assert.True(File.Exists(Path.Combine(tempDir, "music", "stem_combat_metal.wav")));
            Assert.True(File.Exists(Path.Combine(tempDir, "sfx", "sfx_naga_ultimate.wav")));
            Assert.True(File.Exists(Path.Combine(tempDir, "sfx", "sfx_bambu_rail.wav")));
            Assert.True(File.Exists(Path.Combine(tempDir, "sfx", "sfx_explosion_heavy.wav")));
            Assert.True(File.Exists(Path.Combine(tempDir, "sfx", "sfx_hit_beep.wav")));
            // Verify stereo 44.1 kHz Quake-style mastered weapon WAV header (channels = 2)
            byte[] railHeader = File.ReadAllBytes(Path.Combine(tempDir, "sfx", "sfx_bambu_rail.wav"));
            Assert.Equal(2, BitConverter.ToInt16(railHeader, 22));
            Assert.Equal(44100, BitConverter.ToInt32(railHeader, 24));

            string dbPath = Path.Combine(tempDir, "test_save.db");
            using (var repo = new SaveRepository(dbPath))
            {
                repo.Profile.GobogCoins = 999;
                repo.SaveProfile();
            }
            using (var repo2 = new SaveRepository(dbPath))
            {
                Assert.Equal(999, repo2.Profile.GobogCoins);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void BossMultiPhaseAndSquadTokenDirector_ScaleAcrossPhasesAndCapMeleeStacking()
    {
        using var world = new EcsWorld(128);
        using var physics = new MythpunkPhysicsWorld();
        var ai = new MythpunkAiSystem();
        var shotBuf = new List<(Vector3, Vector3, float, float, Vector3)>(32);

        // Spawn Sang Kala Nusantara at 30% HP -> must transition directly into Phase 3!
        var boss = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy | ComponentMask.Boss);
        world.Transforms[boss.Index] = new TransformComponent { Position = new Vector3(0, 1, -12), Scale = Vector3.One, Radius = 1.8f, Height = 4.5f };
        world.Healths[boss.Index] = new HealthComponent { Current = 700f, Max = 2600f };
        world.Enemies[boss.Index] = new EnemyAiComponent { Kind = EnemyKind.Genderuwo, Boss = BossKind.SangKalaNusantara, StrafeSign = 1f, Phase = 1 };

        // Spawn 8 close-range enemies -> Squad Director caps simultaneous melee tokens at 5!
        for (int i = 0; i < 8; i++)
        {
            var e = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
            world.Transforms[e.Index] = new TransformComponent { Position = new Vector3(i - 4, 0, -4), Scale = Vector3.One, Radius = 0.7f, Height = 2.2f };
            world.Healths[e.Index] = new HealthComponent { Current = 150f, Max = 150f };
            world.Enemies[e.Index] = new EnemyAiComponent { Kind = EnemyKind.PocongBerserk, StrafeSign = 1f };
        }

        float dmg = 0f;
        Vector3 knock = Vector3.Zero;
        ai.Update(world, physics, Vector3.Zero, 50f, false, 0.016f, shotBuf, ref dmg, ref knock);

        Assert.Equal(3, world.Enemies[boss.Index].Phase);
        int tokenCount = 0;
        for (int i = 0; i < world.Masks.Length; i++)
        {
            if ((world.Masks[i] & ComponentMask.Enemy) != 0 && (world.Masks[i] & ComponentMask.Boss) == 0 && world.Enemies[i].HasAttackToken)
                tokenCount++;
        }
        Assert.Equal(MythpunkAiSystem.MaxSimultaneousMeleeAttackers, tokenCount);
    }

    [Fact]
    public void SettingsLeaderboardAndQuestLocalization_PersistAndFormatAccurately()
    {
        var quests = new QuestTracker();
        quests.SetupArenaQuest(ArenaId.CandiBorobudur, 2, 14, BossKind.SangKalaNusantara);
        var bossObj = quests.Objectives.Last();
        Assert.Contains("Sang Kala Nusantara", bossObj.TitleId);
        Assert.Contains("God of Time", bossObj.TitleEn);

        string tempDir = Path.Combine(Path.GetTempPath(), "sipitung_settings_" + Guid.NewGuid().ToString("N"));
        try
        {
            string dbPath = Path.Combine(tempDir, "settings_test.db");
            using (var repo = new SaveRepository(dbPath))
            {
                repo.Profile.FieldOfView = 92f;
                repo.Profile.MouseSensitivity = 0.0035f;
                repo.Profile.MasterVolume = 0.65f;
                repo.SaveProfile();
                repo.RecordLeaderboard(new LeaderboardEntry("r1", "Pitung", GameModeKind.Campaign, ArenaId.JakartaNeraka, 25000, 3, 8, 4, DateTime.UtcNow));
                repo.RecordLeaderboard(new LeaderboardEntry("r2", "Jawara", GameModeKind.BossRush, ArenaId.CandiBorobudur, 99500, 5, 19, 10, DateTime.UtcNow));
            }
            using (var repo2 = new SaveRepository(dbPath))
            {
                Assert.Equal(92f, repo2.Profile.FieldOfView);
                Assert.Equal(0.0035f, repo2.Profile.MouseSensitivity);
                var top = repo2.GetTopScores(2);
                Assert.Equal(2, top.Count);
                Assert.Equal("Jawara", top[0].PlayerName);
                Assert.Equal(99500, top[0].Score);
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AssetPipelineIntegrity_ContainsAll24GlbModels12ArtAssetsAnd10VoiceCues()
    {
        string assetRoot = SiPitung.Game.Rendering.AssetBank.DiscoverAssetRoot();
        Assert.True(Directory.Exists(assetRoot), $"Asset root missing: {assetRoot}");

        string[] requiredModels =
        [
            "wpn_golok_petir.glb", "wpn_bedil_pitung.glb", "wpn_keris_naga_api.glb",
            "wpn_meriam_majapahit.glb", "wpn_sumpit_dayak.glb", "wpn_cakram_garuda.glb",
            "wpn_bambu_runcing.glb", "wpn_angklung_sonic.glb", "wpn_keris_naga_sasra.glb",
            "chr_kuntilanak.glb", "chr_genderuwo.glb", "chr_wewe_gombel.glb", "chr_buto_ijo.glb",
            "chr_leak_bali.glb", "chr_palasik.glb", "chr_pocong_berserk.glb",
            "boss_raja_genderuwo.glb", "boss_leak_agung.glb", "boss_panglima_laut.glb",
            "boss_gatotkaca_korup.glb", "boss_sang_kala.glb",
            "env_candi_bentar.glb", "env_totem_nusantara.glb", "env_jump_pad.glb"
        ];
        foreach (string m in requiredModels)
            Assert.True(File.Exists(Path.Combine(assetRoot, "models", m)), $"Missing 3D GLB model: {m}");

        string[] requiredArt =
        [
            "hero_keyart.png", "gunungan_emblem.png", "batik_pamor_tex.png", "stone_candi_tex.png",
            "skybox_jakarta_neraka.png", "skybox_borobudur_eclipse.png", "skybox_laut_selatan.png",
            "skybox_gunung_bromo.png", "skybox_hutan_kalimantan.png",
            "portrait_pitung.png", "boss_sangkala.png", "boss_genderuwo.png",
            "boss_laut_selatan.png", "boss_gatotkaca.png", "boss_leak_agung.png"
        ];
        foreach (string a in requiredArt)
            Assert.True(File.Exists(Path.Combine(assetRoot, "art", a)), $"Missing 2D Art: {a}");

        string[] requiredVoices =
        [
            "vo_breach_id.wav", "vo_breach_en.wav", "vo_glory_id.wav", "vo_glory_en.wav",
            "vo_boss_id.wav", "vo_boss_en.wav", "vo_capture_id.wav", "vo_capture_en.wav",
            "vo_victory_id.wav", "vo_victory_en.wav"
        ];
        foreach (string v in requiredVoices)
            Assert.True(File.Exists(Path.Combine(assetRoot, "audio", "voice", v)), $"Missing Voice Cue: {v}");

        Assert.True(File.Exists(Path.Combine(assetRoot, "shaders", "mythpunk_pbr.vs")));
        Assert.True(File.Exists(Path.Combine(assetRoot, "shaders", "mythpunk_pbr.fs")));
        Assert.True(File.Exists(Path.Combine(assetRoot, "shaders", "mythpunk_instanced.vs")));
        Assert.True(File.Exists(Path.Combine(assetRoot, "shaders", "mythpunk_postfx.fs")));
    }

    [Fact]
    public void BepuDynamicRigidBodiesAndHordeSessionGrain_SimulateImpulseAndWaveEscalation()
    {
        using var physics = new MythpunkPhysicsWorld();
        var obstacles = MythpunkCatalog.BuildArenaGeometry(ArenaId.GunungBromo, out _, out _, out _);
        physics.RebuildArenaGeometry(46f, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(obstacles));
        Assert.True(physics.DynamicBodyCount >= 8);

        Span<DynamicDebrisVisual> before = stackalloc DynamicDebrisVisual[16];
        int count = physics.CopyDynamicBodyVisuals(before);
        Assert.Equal(physics.DynamicBodyCount, count);

        // Apply explosion radial impulse right next to first dynamic Pusaka crate and step BepuPhysics v2!
        physics.ApplyRadialImpulse(before[0].Position + new Vector3(0.5f, -0.3f, 0.2f), 12f, 95f);
        for (int step = 0; step < 15; step++)
            physics.Step(0.016f);

        Span<DynamicDebrisVisual> after = stackalloc DynamicDebrisVisual[16];
        physics.CopyDynamicBodyVisuals(after);
        Assert.True(Vector3.Distance(before[0].Position, after[0].Position) > 0.2f);

        // Verify Dedicated Server Virtual Actor HordeSessionGrain wave & boss escalation
        var dir = new HordeSessionGrainDirectory();
        var grain = dir.GetOrCreate("batavia-test", ArenaId.KotaTuaBatavia);
        grain.UpsertPlayer("conn-1", new PlayerSyncState("p1", "Si Pitung", Vector3.Zero, 0f, WeaponId.GolokPetir, 100f, 75f, 1200, StyleRank.Jawara));
        Assert.Single(grain.Players);

        HordeWaveState state = grain.Snapshot();
        for (int k = 0; k < 12; k++) state = grain.AdvanceKill();
        Assert.Equal(2, state.WaveNumber);
        Assert.Single(dir.ListSessions());
    }

    [Fact]
    public void AiSystem_DrivesDistinctAnimationClips_ForRunJumpAttackAndStagger()
    {
        using var world = new EcsWorld(64);
        using var physics = new MythpunkPhysicsWorld();
        physics.RebuildArenaGeometry(46f, ReadOnlySpan<ArenaBoxObstacle>.Empty);
        var ai = new MythpunkAiSystem();
        var projs = new List<(Vector3, Vector3, float, float, Vector3)>();

        // 1. Running / Advancing enemy at mid-range
        var runner = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[runner.Index] = new TransformComponent { Position = new Vector3(0, 0, -14f), Scale = Vector3.One, Radius = 0.9f, Height = 2.4f };
        world.Healths[runner.Index] = new HealthComponent { Current = 240f, Max = 240f };
        world.Enemies[runner.Index] = new EnemyAiComponent { Kind = EnemyKind.Genderuwo, CurrentAction = AiActionType.Advance, ActionTimer = 1.0f, SpecialCooldown = 5f, StrafeSign = 1f };

        // 2. Airborne leaping enemy (LeapSlam)
        var leaper = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[leaper.Index] = new TransformComponent { Position = new Vector3(4f, 0, -10f), Scale = Vector3.One, Radius = 0.9f, Height = 2.4f };
        world.Healths[leaper.Index] = new HealthComponent { Current = 240f, Max = 240f };
        world.Enemies[leaper.Index] = new EnemyAiComponent { Kind = EnemyKind.PocongBerserk, CurrentAction = AiActionType.LeapSlam, ActionTimer = 0.5f, StrafeSign = 1f };

        // 3. Melee attacking enemy at close range
        var attacker = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[attacker.Index] = new TransformComponent { Position = new Vector3(-1f, 0, -1.8f), Scale = Vector3.One, Radius = 0.9f, Height = 2.4f };
        world.Healths[attacker.Index] = new HealthComponent { Current = 240f, Max = 240f };
        world.Enemies[attacker.Index] = new EnemyAiComponent { Kind = EnemyKind.ButoIjo, CurrentAction = AiActionType.MeleeStrike, ActionTimer = 0.5f, StrafeSign = 1f };

        // 4. Staggered Glory-Killable enemy
        var staggered = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[staggered.Index] = new TransformComponent { Position = new Vector3(-6f, 0, -8f), Scale = Vector3.One, Radius = 0.9f, Height = 2.4f };
        world.Healths[staggered.Index] = new HealthComponent { Current = 40f, Max = 240f, StaggerTimer = 2.0f };
        world.Enemies[staggered.Index] = new EnemyAiComponent { Kind = EnemyKind.Genderuwo, StrafeSign = 1f };

        float dmg = 0f;
        Vector3 kb = Vector3.Zero;
        ai.Update(world, physics, Vector3.Zero, 50f, false, 0.016f, projs, ref dmg, ref kb);

        Assert.Equal(CharacterAnimClip.Run, world.Enemies[runner.Index].AnimClip);
        Assert.Equal(CharacterAnimClip.Jump, world.Enemies[leaper.Index].AnimClip);
        Assert.Equal(CharacterAnimClip.Attack, world.Enemies[attacker.Index].AnimClip);
        Assert.Equal(CharacterAnimClip.Stagger, world.Enemies[staggered.Index].AnimClip);
        Assert.True(File.Exists(Path.Combine(SiPitung.Game.Rendering.AssetBank.DiscoverAssetRoot(), "models", "chr_si_pitung.glb")));
    }

    [Fact]
    public void ArenaBounds_PhaseBlinkEscortSpawnBurnKillAndNanGuard_NeverTrapEnemiesOutsideArena()
    {
        using var world = new EcsWorld(64);
        using var physics = new MythpunkPhysicsWorld();
        var obstacles = MythpunkCatalog.BuildArenaGeometry(ArenaId.JakartaNeraka, out _, out _, out _);
        physics.RebuildArenaGeometry(46f, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(obstacles));
        var ai = new MythpunkAiSystem();
        var projs = new List<(Vector3, Vector3, float, float, Vector3)>();

        // 1. Boss escort spawn requested outside outer wall (-49, 0, -45) must resolve strictly inside playable arena!
        Vector3 safeEscort = physics.FindSafePosition(new Vector3(-49f, 0.2f, -45f), 0.7f, 2.2f);
        Assert.InRange(safeEscort.X, -44f, 44f);
        Assert.InRange(safeEscort.Z, -44f, 44f);

        // 2. Spawn requested inside a solid tall pillar (-28, 0.2, -34) must push cleanly outside!
        Vector3 safePillar = physics.FindSafePosition(new Vector3(-28f, 0.2f, -34f), 0.9f, 2.5f);
        Assert.True(MathF.Abs(safePillar.X - (-28f)) > 2.2f || MathF.Abs(safePillar.Z - (-34f)) > 2.2f);

        // 3. Kuntilanak PhaseBlink near perimeter wall must remain strictly inside arena!
        var kunti = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[kunti.Index] = new TransformComponent { Position = new Vector3(43.5f, 1.5f, 0f), Scale = Vector3.One, Radius = 0.65f, Height = 2.1f };
        world.Velocities[kunti.Index] = new VelocityComponent { Flying = true };
        world.Healths[kunti.Index] = new HealthComponent { Current = 100f, Max = 100f };
        world.Enemies[kunti.Index] = new EnemyAiComponent { Kind = EnemyKind.Kuntilanak, CurrentAction = AiActionType.PhaseBlink, ActionTimer = 1f, StrafeSign = 1f };

        // 4. Burning low-HP enemy must drop cleanly to 0 HP!
        var burning = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[burning.Index] = new TransformComponent { Position = new Vector3(0f, 0f, -8f), Scale = Vector3.One, Radius = 0.8f, Height = 2.2f };
        world.Healths[burning.Index] = new HealthComponent { Current = 1f, Max = 100f, BurnTimer = 1f };
        world.Enemies[burning.Index] = new EnemyAiComponent { Kind = EnemyKind.Genderuwo };

        float dmg = 0f;
        Vector3 kb = Vector3.Zero;
        ai.Update(world, physics, new Vector3(0f, 0f, 10f), 50f, false, 0.2f, projs, ref dmg, ref kb);

        Assert.InRange(world.Transforms[kunti.Index].Position.X, -44.5f, 44.5f);
        Assert.InRange(world.Transforms[kunti.Index].Position.Z, -44.5f, 44.5f);
        Assert.Equal(0f, world.Healths[burning.Index].Current);

        // 5. NaN position recovery guard
        Vector3 badVel = new(float.NaN, 0f, 0f);
        Vector3 recovered = physics.ResolveCharacterMove(new Vector3(float.NaN, 0f, 0f), ref badVel, 0.8f, 2.2f, 0.016f, out _);
        Assert.True(float.IsFinite(recovered.X) && float.IsFinite(recovered.Y) && float.IsFinite(recovered.Z));
    }

    [Fact]
    public void LeapSlam_LandsBackOnGroundAndNeverFliesIntoSky_AndOneShotActionsDoNotLoop()
    {
        using var world = new EcsWorld(64);
        using var physics = new MythpunkPhysicsWorld();
        physics.RebuildArenaGeometry(46f, ReadOnlySpan<ArenaBoxObstacle>.Empty);
        var ai = new MythpunkAiSystem();
        var projs = new List<(Vector3, Vector3, float, float, Vector3)>();

        // Spawn all 3 leaping grounded archetypes from Kota Tua Batavia Wave 1 (Genderuwo, ButoIjo, PocongBerserk)
        EnemyKind[] leapers = [EnemyKind.Genderuwo, EnemyKind.ButoIjo, EnemyKind.PocongBerserk];
        int[] leaperIndices = new int[leapers.Length];
        for (int i = 0; i < leapers.Length; i++)
        {
            var e = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
            leaperIndices[i] = e.Index;
            world.Transforms[e.Index] = new TransformComponent { Position = new Vector3((i - 1) * 6f, 0f, -11f), Scale = Vector3.One, Radius = 0.85f, Height = 2.4f };
            world.Velocities[e.Index] = new VelocityComponent { Grounded = true, Flying = false };
            world.Healths[e.Index] = new HealthComponent { Current = 240f, Max = 240f };
            world.Enemies[e.Index] = new EnemyAiComponent { Kind = leapers[i], CurrentAction = AiActionType.LeapSlam, ActionTimer = 0.5f, StrafeSign = 1f };
        }

        // Also spawn Wewe Gombel casting ShieldAllies to verify one-shot action transition (no per-frame shield spam!)
        var wewe = world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
        world.Transforms[wewe.Index] = new TransformComponent { Position = new Vector3(0f, 0f, -12f), Scale = Vector3.One, Radius = 0.72f, Height = 2.2f };
        world.Velocities[wewe.Index] = new VelocityComponent { Grounded = true, Flying = false };
        world.Healths[wewe.Index] = new HealthComponent { Current = 100f, Max = 165f };
        world.Enemies[wewe.Index] = new EnemyAiComponent { Kind = EnemyKind.WeweGombel, CurrentAction = AiActionType.ShieldAllies, ActionTimer = 0.5f, StrafeSign = 1f };

        float[] peakY = new float[leapers.Length];
        float dmg = 0f;
        Vector3 kb = Vector3.Zero;

        // Simulate 180 ticks (3 full seconds at 60 FPS) — leaping enemies MUST arc cleanly and land back on the floor!
        for (int tick = 0; tick < 180; tick++)
        {
            ai.Update(world, physics, new Vector3(0f, 0f, 20f), 50f, false, 1f / 60f, projs, ref dmg, ref kb);
            for (int i = 0; i < leapers.Length; i++)
            {
                float y = world.Transforms[leaperIndices[i]].Position.Y;
                if (y > peakY[i]) peakY[i] = y;
                Assert.True(y <= MythpunkPhysicsWorld.MaxArenaCeilingY, $"Enemy {leapers[i]} exceeded arena ceiling: Y={y}");
            }

            if (tick == 0)
            {
                // One-shot actions must immediately transition away so they never re-fire on subsequent frames!
                Assert.NotEqual(AiActionType.LeapSlam, world.Enemies[leaperIndices[0]].CurrentAction);
                Assert.NotEqual(AiActionType.ShieldAllies, world.Enemies[wewe.Index].CurrentAction);
                Assert.Equal(25f, world.Healths[wewe.Index].Shield);
            }
        }

        for (int i = 0; i < leapers.Length; i++)
        {
            Assert.InRange(peakY[i], 0.8f, 3.5f);
            Assert.True(world.Transforms[leaperIndices[i]].Position.Y <= 0.1f, $"Enemy {leapers[i]} failed to land back on ground: Y={world.Transforms[leaperIndices[i]].Position.Y}");
            Assert.True(world.Velocities[leaperIndices[i]].Grounded, $"Enemy {leapers[i]} was not grounded after leap completed.");
        }

        // Verify physics ceiling hard-cap even under extreme upward velocity
        Vector3 rocketVel = new(0f, 500f, 0f);
        Vector3 clamped = physics.ResolveCharacterMove(new Vector3(0f, 12f, 0f), ref rocketVel, 0.8f, 2.2f, 0.1f, out _);
        Assert.Equal(MythpunkPhysicsWorld.MaxArenaCeilingY, clamped.Y);
        Assert.Equal(0f, rocketVel.Y);
    }
}
