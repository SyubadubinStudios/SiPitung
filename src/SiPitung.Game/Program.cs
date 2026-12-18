using System.Diagnostics;
using System.Numerics;
using Raylib_cs;
using Serilog;
using SiPitung.Engine.Localization;
using SiPitung.Engine.Persistence;
using SiPitung.Game.Gameplay;
using SiPitung.Game.Platform;
using SiPitung.Game.Rendering;
using SiPitung.Game.Ui;
using SiPitung.Shared;

namespace SiPitung.Game;

/// <summary>Host-supplied launch options (desktop uses defaults; Android passes storage paths, logical resolution and touch mode).</summary>
public sealed class GameLaunchOptions
{
    public string[] Args { get; init; } = [];
    public string? AssetRoot { get; init; }
    public string? DataRoot { get; init; }
    public int? LogicalWidth { get; init; }
    public int? LogicalHeight { get; init; }
    public bool TouchControls { get; init; }
    public int TargetFps { get; init; } = 120;
    /// <summary>Runs right after the window/GL context exists (e.g. Android first-run asset unpacking with a progress screen).</summary>
    public Func<bool>? PrepareAssetsWithWindow { get; init; }
    /// <summary>Optional boot-stage tracer (Android routes it to logcat).</summary>
    public Action<string>? Trace { get; init; }
}

public static class Program
{
    public static int Main(string[] args) => Run(new GameLaunchOptions { Args = args });

    private static Action<string>? s_trace;

    /// <summary>Mouse-look cursor capture (desktop only: on touch screens raylib would warp the pointer to the centre).</summary>
    private static void CursorLock(bool locked)
    {
        if (GameInput.TouchMode) return;
        if (locked) Raylib.DisableCursor();
        else if (Raylib.IsCursorHidden()) Raylib.EnableCursor();
    }

    public static int Run(GameLaunchOptions options)
    {
        string[] args = options.Args;
        bool mobile = OperatingSystem.IsAndroid() || options.TouchControls;
        string assetRoot = options.AssetRoot ?? AssetBank.DiscoverAssetRoot();
        string projectRoot = Directory.GetParent(assetRoot)?.FullName ?? Directory.GetCurrentDirectory();
        string dataRoot = options.DataRoot ?? ResolveWritableDataRoot(projectRoot);
        Directory.CreateDirectory(dataRoot);
        options.Trace?.Invoke($"Boot: assets={assetRoot} data={dataRoot}");

        // Android: the UI thread blocks in onStart/onResume until raylib's native-activity thread pumps
        // lifecycle events, which first happens inside InitWindow(). Open the window before any other
        // heavy managed initialization so the two threads never wait on each other.
        if (!mobile)
            EngineTelemetry.InitializeLogging(Path.Combine(dataRoot, "logs"));

        bool captureScreenshots = args.Contains("--capture-screenshots", StringComparer.OrdinalIgnoreCase);
        bool smokeTest = args.Contains("--smoke-test", StringComparer.OrdinalIgnoreCase);
        if (args.Contains("--en", StringComparer.OrdinalIgnoreCase))
            Loc.Current = GameLanguage.English;

        int winW = options.LogicalWidth ?? 1280;
        int winH = options.LogicalHeight ?? 720;

        ConfigFlags flags = ConfigFlags.Msaa4xHint | ConfigFlags.VSyncHint;
        if (!mobile)
            flags |= ConfigFlags.ResizableWindow;
        if (captureScreenshots || smokeTest)
            flags |= ConfigFlags.HiddenWindow;
        Raylib.SetConfigFlags(flags);
        Raylib.InitWindow(winW, winH, $"{StudioMetadata.GameTitle} — {StudioMetadata.StudioName}");
        Raylib.SetExitKey(KeyboardKey.Null);
        Raylib.SetTargetFPS(options.TargetFps);
        GameInput.TouchMode = mobile;
        options.Trace?.Invoke($"Boot: window {Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()} ready");
        if (mobile)
        {
            EngineTelemetry.InitializeLogging(Path.Combine(dataRoot, "logs"), console: false, mirror: options.Trace);
            options.Trace?.Invoke("Boot: logging ready");
        }

        if (options.PrepareAssetsWithWindow is not null && !options.PrepareAssetsWithWindow())
        {
            Log.Error("Asset preparation failed; shutting down.");
            Raylib.CloseWindow();
            Log.CloseAndFlush();
            return 2;
        }

        if (!captureScreenshots && !smokeTest && !mobile)
        {
            string iconPath = Path.Combine(assetRoot, "art", "gunungan_emblem.png");
            if (File.Exists(iconPath))
            {
                Image iconImg = Raylib.LoadImage(iconPath);
                if (iconImg.Width > 0 && iconImg.Height > 0)
                {
                    Raylib.SetWindowIcon(iconImg);
                    Raylib.UnloadImage(iconImg);
                }
            }
        }

        try
        {
            using var saveRepo = new SaveRepository(Path.Combine(dataRoot, "saves", "sipitung_profile.db"));
            if (args.Contains("--en", StringComparer.OrdinalIgnoreCase))
                saveRepo.Profile.PreferredLanguage = GameLanguage.English;

            using var assets = new AssetBank(assetRoot, enableAudio: !smokeTest && !captureScreenshots);
            using var session = new CombatSession(assets, saveRepo);
            using var renderer = new MythpunkWorldRenderer(assets, captureScreenshots ? 1600 : winW, captureScreenshots ? 900 : winH);
            renderer.PostProcessingEnabled = saveRepo.Profile.PostProcessingEnabled;
            var ui = new MythpunkUiSystem(assets, saveRepo);
            options.Trace?.Invoke("Boot: assets, session, renderer & UI ready");
            if (mobile)
                GameInput.Touch = new TouchControls(assets);

            if (captureScreenshots)
            {
                RunAutomatedScreenshotSuite(projectRoot, session, renderer, ui);
                return 0;
            }

            if (smokeTest)
            {
                session.StartMatch(GameModeKind.Campaign, ArenaId.JakartaNeraka);
                for (int f = 0; f < 10; f++)
                {
                    session.HandlePlayerInputAndUpdate(1f / 60f, acceptInput: false);
                    Raylib.BeginDrawing();
                    renderer.RenderCombatFrame(session, session.BuildCamera(), Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
                    ui.DrawCombatHud(session, session.BuildCamera(), Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
                    Raylib.EndDrawing();
                }
                return 0;
            }

            s_trace = options.Trace;
            RunInteractiveGameLoop(dataRoot, saveRepo, assets, session, renderer, ui);
            saveRepo.SaveProfile();
            return 0;
        }
        finally
        {
            GameInput.Touch = null;
            // All GPU resources (FBOs, shaders, textures, meshes) are disposed BEFORE closing the OpenGL context!
            Raylib.CloseWindow();
            Log.CloseAndFlush();
        }
    }

    private static string ResolveWritableDataRoot(string projectRoot)
    {
        // Keep saves/logs inside repository checkouts when running from source.
        if (File.Exists(Path.Combine(projectRoot, "SiPitung.sln")))
            return projectRoot;

        // Installed builds (Program Files, /opt/sipitung, /Applications/Si Pitung.app) may not be writable;
        // use the OS standard per-user application data directory when not in a writable portable folder.
        try
        {
            string probe = Path.Combine(projectRoot, ".write_probe.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            // Even if writable (e.g. macOS .app bundle owned by user), never pollute inside .app/Contents!
            if (!projectRoot.Contains(".app", StringComparison.OrdinalIgnoreCase))
                return projectRoot;
        }
        catch
        {
            // Fall back to user local application data directory below.
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
            appData = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string userDir = Path.Combine(appData, "SyubadubinStudios", "SiPitung");
        Directory.CreateDirectory(userDir);
        return userDir;
    }

    private static void RunInteractiveGameLoop(
        string projectRoot,
        SaveRepository saveRepo,
        AssetBank assets,
        CombatSession session,
        MythpunkWorldRenderer renderer,
        MythpunkUiSystem ui)
    {
        void LaunchArena(GameModeKind mode, ArenaId arena)
        {
            session.StartMatch(mode, arena);
            ui.CurrentScreen = AppScreen.Playing;
            CursorLock(true);
        }

        var swTimer = Stopwatch.StartNew();
        bool quitRequested = false;
        double lastFrameAt = 0;
        double perfWindowStart = 0;
        int perfFrames = 0;
        TouchControls? touch = GameInput.Touch;

        while (!Raylib.WindowShouldClose() && !quitRequested)
        {
            float rawFrame = Raylib.GetFrameTime();
            float dt = Math.Clamp(rawFrame, 0.0005f, 0.05f);

            // Mobile: returning from the background (home button, notification shade, call) auto-pauses combat.
            double now = swTimer.Elapsed.TotalSeconds;
            if (touch is not null && lastFrameAt > 0 && now - lastFrameAt > 0.5 && ui.CurrentScreen == AppScreen.Playing
                && !session.PlayerDefeated && !session.ArenaCleared)
            {
                session.WeaponWheelOpen = false;
                ui.CurrentScreen = AppScreen.Paused;
                saveRepo.SaveProfile();
            }
            lastFrameAt = now;
            perfFrames++;

            if (s_trace is not null && now - perfWindowStart >= 10.0)
            {
                s_trace(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"Perf: {perfFrames / (now - perfWindowStart):F1} FPS, screen={ui.CurrentScreen}, managed={GC.GetTotalMemory(false) / (1024 * 1024)} MB"));
                if (ui.CurrentScreen == AppScreen.Playing)
                    s_trace("State: " + session.DebugSummary());
                perfFrames = 0;
                perfWindowStart = now;
            }
            touch?.Update(Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), ui.CurrentScreen == AppScreen.Playing);

            float elapsed = (float)swTimer.Elapsed.TotalSeconds;
            int sw = Raylib.GetScreenWidth();
            int sh = Raylib.GetScreenHeight();

            ui.RecordFrameTime(dt);
            EngineTelemetry.FrameDurationMs.Record(dt * 1000.0);

            if (Raylib.IsKeyPressed(KeyboardKey.F3))
                ui.ShowTacticalProfiler = !ui.ShowTacticalProfiler;
            if (Raylib.IsKeyPressed(KeyboardKey.F4))
                renderer.PostProcessingEnabled = !renderer.PostProcessingEnabled;
            if (Raylib.IsKeyPressed(KeyboardKey.F12))
            {
                string shotDir = Path.Combine(projectRoot, "docs", "screenshots");
                Directory.CreateDirectory(shotDir);
                Raylib.TakeScreenshot(Path.Combine(shotDir, $"capture_{DateTime.Now:yyyyMMdd_HHmmss}.png"));
            }

            if (ui.CurrentScreen == AppScreen.Playing)
            {
                bool matchEnded = session.PlayerDefeated || session.ArenaCleared;
                if (matchEnded)
                {
                    CursorLock(false);
                    if (Raylib.IsKeyPressed(KeyboardKey.R))
                    {
                        ArenaId nextArena = session.ArenaCleared
                            ? (ArenaId)(((int)session.CurrentArena + 1) % 6)
                            : session.CurrentArena;
                        LaunchArena(session.Mode, nextArena);
                    }
                }
                else if (GameInput.PausePressed)
                {
                    session.WeaponWheelOpen = false;
                    ui.CurrentScreen = AppScreen.Paused;
                    CursorLock(false);
                }
                else
                {
                    // DOOM-Style Hold [TAB] or Middle Mouse for Slow-Mo Radial Pusaka Weapon Wheel!
                    bool wantWheel = GameInput.WeaponWheelWanted;
                    if (wantWheel != session.WeaponWheelOpen)
                    {
                        session.WeaponWheelOpen = wantWheel;
                        if (wantWheel) CursorLock(false);
                        else CursorLock(true);
                    }
                    session.HandlePlayerInputAndUpdate(dt, acceptInput: true);
                }
            }
            else if (ui.CurrentScreen == AppScreen.Paused && GameInput.PausePressed)
            {
                ui.CurrentScreen = AppScreen.Playing;
                CursorLock(true);
            }
            else if (touch is not null && ui.CurrentScreen != AppScreen.MainMenu && Raylib.IsKeyPressed(KeyboardKey.Back))
            {
                // Android back button walks out of sub-menus to the main menu.
                ui.CurrentScreen = AppScreen.MainMenu;
            }

            // Render rotating 3D Armory weapon preview BEFORE BeginDrawing so FBO stays cleanly separated!
            Texture2D? previewTex = ui.CurrentScreen == AppScreen.ArsenalAndSkills
                ? renderer.RenderWeaponPreview(ui.InspectedWeapon, elapsed)
                : null;

            Raylib.BeginDrawing();
            Raylib.ClearBackground(MythpunkUiSystem.BesiPamor);

            switch (ui.CurrentScreen)
            {
                case AppScreen.MainMenu:
                    assets.SetCombatIntensity(0.15f, false, false);
                    renderer.RenderMenuDiorama(elapsed, sw, sh);
                    ui.DrawMainMenu(sw, sh, elapsed, LaunchArena, out quitRequested);
                    break;

                case AppScreen.ArenaSelect:
                    assets.SetCombatIntensity(0.25f, false, false);
                    renderer.RenderMenuDiorama(elapsed, sw, sh);
                    ui.DrawArenaSelect(sw, sh, LaunchArena);
                    break;

                case AppScreen.ArsenalAndSkills:
                    assets.SetCombatIntensity(0.20f, false, false);
                    renderer.RenderMenuDiorama(elapsed, sw, sh);
                    ui.DrawArsenalAndSkills(sw, sh, elapsed, previewTex);
                    break;

                case AppScreen.CodexAndCredits:
                    assets.SetCombatIntensity(0.20f, false, false);
                    renderer.RenderMenuDiorama(elapsed, sw, sh);
                    ui.DrawCodexAndCredits(sw, sh);
                    break;

                case AppScreen.Settings:
                    assets.SetCombatIntensity(0.18f, false, false);
                    renderer.RenderMenuDiorama(elapsed, sw, sh);
                    ui.DrawSettings(sw, sh, renderer);
                    break;

                case AppScreen.Playing:
                {
                    var cam = session.BuildCamera();
                    renderer.RenderCombatFrame(session, cam, sw, sh);
                    ui.DrawCombatHud(session, cam, sw, sh);
                    touch?.Draw(session);
                    touch?.AfterWheelDrawn();
                    ui.DrawProfilerOverlay(session, renderer, sw);
                    ui.DrawMatchEndOverlay(session, sw, sh, () =>
                    {
                        ArenaId nextArena = session.ArenaCleared
                            ? (ArenaId)(((int)session.CurrentArena + 1) % 6)
                            : session.CurrentArena;
                        LaunchArena(session.Mode, nextArena);
                    }, () =>
                    {
                        ui.CurrentScreen = AppScreen.MainMenu;
                        CursorLock(false);
                    });
                    break;
                }

                case AppScreen.Paused:
                {
                    var cam = session.BuildCamera();
                    renderer.RenderCombatFrame(session, cam, sw, sh);
                    ui.DrawCombatHud(session, cam, sw, sh);
                    DrawPauseModal(ui, sw, sh, () =>
                    {
                        ui.CurrentScreen = AppScreen.Playing;
                        CursorLock(true);
                    }, () =>
                    {
                        ui.CurrentScreen = AppScreen.Settings;
                        CursorLock(false);
                    }, () =>
                    {
                        ui.CurrentScreen = AppScreen.MainMenu;
                        CursorLock(false);
                    });
                    break;
                }
            }

            Raylib.EndDrawing();
        }
    }

    private static void DrawPauseModal(MythpunkUiSystem ui, int sw, int sh, Action onResume, Action onSettings, Action onMenu)
    {
        Raylib.DrawRectangle(0, 0, sw, sh, new Color(4, 5, 8, 175));
        Rectangle box = new(sw * 0.5f - 230f, sh * 0.5f - 175f, 460f, 350f);
        ui.DrawPusakaPanel(box, MythpunkUiSystem.KuninganPusaka, 0.96f);
        ui.DrawEyebrowBadge(new Vector2(box.X + 24f, box.Y + 22f), Loc.Pick("PERTEMPURAN DIJEDA", "COMBAT PAUSED"), MythpunkUiSystem.KuninganPusaka);

        if (ui.DrawIslandButton(new Rectangle(box.X + 24f, box.Y + 66f, box.Width - 48f, 52f),
            Loc.Pick("LANJUTKAN PERTARUNGAN", "RESUME COMBAT"), GameInput.Hint("[ESC]"), MythpunkUiSystem.KuninganPusaka, primary: true))
        {
            onResume();
        }
        if (ui.DrawIslandButton(new Rectangle(box.X + 24f, box.Y + 130f, box.Width - 48f, 52f),
            Loc.Pick("PENGATURAN (AUDIO / GRAFIS)", "SETTINGS (AUDIO / GRAPHICS)"), "", MythpunkUiSystem.SinarGaib))
        {
            onSettings();
        }
        if (ui.DrawIslandButton(new Rectangle(box.X + 24f, box.Y + 194f, box.Width - 48f, 52f),
            Loc.Pick("GANTI BAHASA (ID / EN)", "SWITCH LANGUAGE (ID / EN)"), GameInput.Hint("[L]"), MythpunkUiSystem.GiokSakti))
        {
            ui.ToggleLanguage();
        }
        if (ui.DrawIslandButton(new Rectangle(box.X + 24f, box.Y + 258f, box.Width - 48f, 52f),
            Loc.Pick("KEMBALI KE MENU UTAMA", "RETURN TO MAIN MENU"), "", MythpunkUiSystem.BaraNaga))
        {
            onMenu();
        }
    }

    /// <summary>
    /// Renders unclipped, pixel-accurate 1600x900 GPU FBO frames of all key screens and combat scenarios
    /// and exports crisp PNG screenshots to docs/screenshots/ regardless of host monitor resolution!
    /// </summary>
    private static void RunAutomatedScreenshotSuite(string projectRoot, CombatSession session, MythpunkWorldRenderer renderer, MythpunkUiSystem ui)
    {
        string outDir = Path.Combine(projectRoot, "docs", "screenshots");
        Directory.CreateDirectory(outDir);

        const int sw = 1600;
        const int sh = 900;
        RenderTexture2D captureFbo = Raylib.LoadRenderTexture(sw, sh);
        Raylib.SetTextureFilter(captureFbo.Texture, TextureFilter.Bilinear);

        void CaptureToFbo(Action<RenderTexture2D> renderPass, string filename)
        {
            renderPass(captureFbo);
            Raylib.EndTextureMode();

            Image img = Raylib.LoadImageFromTexture(captureFbo.Texture);
            Raylib.ImageFlipVertical(ref img);
            Raylib.ExportImage(img, Path.Combine(outDir, filename));
            Raylib.UnloadImage(img);
            Log.Information("Exported unclipped 1600x900 FBO screenshot: {File}", filename);
        }

        for (int i = 0; i < 90; i++)
        {
            float ms = 7.6f + MathF.Sin(i * 0.28f) * 0.9f + (i % 7 == 0 ? 0.65f : 0f);
            ui.RecordFrameTime(ms / 1000f);
        }

        // 1. Main Menu (Bahasa Indonesia)
        Loc.Current = GameLanguage.Indonesian;
        ui.CurrentScreen = AppScreen.MainMenu;
        CaptureToFbo(fbo =>
        {
            renderer.RenderMenuDiorama(3.2f, sw, sh, fbo);
            ui.DrawMainMenu(sw, sh, 3.2f, (_, _) => { }, out _);
        }, "01_main_menu.png");

        // 2. Jakarta Neraka Intense FPS Combat + Golden Astral Naga + Glory-Killable Demon + Jump Pads!
        session.StartMatch(GameModeKind.Campaign, ArenaId.JakartaNeraka);
        session.World.Clear();
        session.ActiveWeapon = WeaponId.KerisNagaSasra;
        session.PlayerPos = new Vector3(0f, 0.1f, 20.5f);
        session.Yaw = MathF.PI;
        session.Pitch = 0.01f;
        session.StylePoints = 94f;
        session.Score = 48750;
        var e1 = session.SpawnEnemy(EnemyKind.Genderuwo, new Vector3(-4.2f, 0.1f, 7.2f));
        session.SpawnEnemy(EnemyKind.Kuntilanak, new Vector3(4.5f, 1.5f, 8.0f));
        session.SpawnEnemy(EnemyKind.ButoIjo, new Vector3(0.4f, 0.9f, -1.5f));
        if (e1.IsValid)
        {
            session.World.Healths[e1.Index].Current = session.World.Healths[e1.Index].Max * 0.20f;
            session.World.Healths[e1.Index].StaggerTimer = 3.0f;
        }
        session.Vfx.SummonAstralNaga(new Vector3(3.2f, 1.2f, 12.5f), Vector3.Normalize(new Vector3(-0.22f, 0.04f, -1f)), isGoldenSasra: true);
        session.Vfx.SpawnBatikShockwave(new Vector3(0f, 0.95f, 0f), new Color(255, 195, 45, 255), 7.2f, 0.8f);
        session.Vfx.SpawnLightningArc(new Vector3(0.5f, 1.35f, 19.2f), new Vector3(-4.0f, 1.6f, 7.2f), new Color(28, 235, 218, 255), 0.5f);
        session.Vfx.EmitBurst(new Vector3(0.4f, 2.2f, -1.5f), new Color(255, 190, 45, 255), new Color(255, 65, 25, 255), 28, 8f, 0.14f, 0.8f);
        session.PushKillFeed("+350 GLORY KILL • Genderuwo", MythpunkUiSystem.KuninganPusaka);
        session.PushKillFeed("+400 ROH TERSEGEL • Kuntilanak", MythpunkUiSystem.SinarGaib);
        session.Announce("AMUK NAGA SASRA!", 2.4f);
        for (int i = 0; i < 4; i++) session.HandlePlayerInputAndUpdate(0.025f, acceptInput: false);

        CaptureToFbo(fbo =>
        {
            var cam = session.BuildCamera();
            renderer.RenderCombatFrame(session, cam, sw, sh, fbo);
            ui.DrawCombatHud(session, cam, sw, sh);
        }, "02_combat_jakarta_neraka.png");

        // 3. Monumental Boss Battle at Candi Borobudur under Cosmic Eclipse Skybox + Docked Profiler!
        Loc.Current = GameLanguage.English;
        session.StartMatch(GameModeKind.BossRush, ArenaId.CandiBorobudur);
        session.World.Clear();
        session.SpawnEnemy(EnemyKind.Genderuwo, new Vector3(0f, 1.35f, 0.0f), BossKind.SangKalaNusantara);
        session.SpawnEnemy(EnemyKind.LeakBali, new Vector3(-5.8f, 1.9f, 3.8f));
        session.SpawnEnemy(EnemyKind.Kuntilanak, new Vector3(5.8f, 1.9f, 3.8f));
        session.ActiveWeapon = WeaponId.GolokPetir;
        session.PlayerPos = new Vector3(0f, 0.1f, 13.8f);
        session.Yaw = MathF.PI;
        session.Pitch = 0.08f;
        session.StylePoints = 78f;
        session.Score = 112400;
        session.BannerTimer = 0f;
        session.Vfx.SpawnBatikShockwave(new Vector3(0f, 1.35f, 0f), new Color(255, 195, 45, 255), 8.2f, 0.9f);
        session.Vfx.SpawnLightningArc(new Vector3(0.45f, 1.35f, 12.6f), new Vector3(0f, 3.1f, 0.2f), new Color(28, 235, 218, 255), 0.5f);
        for (int i = 0; i < 4; i++) session.HandlePlayerInputAndUpdate(0.02f, acceptInput: false);

        ui.ShowTacticalProfiler = true;
        CaptureToFbo(fbo =>
        {
            var cam = session.BuildCamera();
            renderer.RenderCombatFrame(session, cam, sw, sh, fbo);
            ui.DrawCombatHud(session, cam, sw, sh);
            ui.DrawProfilerOverlay(session, renderer, sw);
        }, "03_boss_sang_kala_borobudur.png");
        ui.ShowTacticalProfiler = false;

        // 4. Pohon Jurus Pendekar + 9-Weapon Armory with LIVE 3D Rotating Keris Naga Sasra Preview!
        Loc.Current = GameLanguage.Indonesian;
        ui.CurrentScreen = AppScreen.ArsenalAndSkills;
        ui.InspectedWeapon = WeaponId.KerisNagaSasra;
        Texture2D wPreview = renderer.RenderWeaponPreview(WeaponId.KerisNagaSasra, 5.5f);
        CaptureToFbo(fbo =>
        {
            renderer.RenderMenuDiorama(5.5f, sw, sh, fbo);
            ui.DrawArsenalAndSkills(sw, sh, 5.5f, wPreview);
        }, "04_skill_tree_and_arsenal.png");

        // 5. Six Nusantara Realms Campaign Selector
        ui.CurrentScreen = AppScreen.ArenaSelect;
        CaptureToFbo(fbo =>
        {
            renderer.RenderMenuDiorama(7.0f, sw, sh, fbo);
            ui.DrawArenaSelect(sw, sh, (_, _) => { });
        }, "05_campaign_realms.png");

        // 6. Tabbed Lore Codex: All 6 Rodin Portraits + 7 Mythological Bestiary + Credits
        ui.CurrentScreen = AppScreen.CodexAndCredits;
        ui.CodexTab = 0;
        CaptureToFbo(fbo =>
        {
            renderer.RenderMenuDiorama(8.5f, sw, sh, fbo);
            ui.DrawCodexAndCredits(sw, sh);
        }, "06_codex_and_credits.png");

        // 7. Interactive Settings Screen (Audio, Graphics, FOV, Mouse Sensitivity, Controls)
        ui.CurrentScreen = AppScreen.Settings;
        CaptureToFbo(fbo =>
        {
            renderer.RenderMenuDiorama(10.0f, sw, sh, fbo);
            ui.DrawSettings(sw, sh, renderer);
        }, "07_settings_and_controls.png");

        // 8. DOOM-Style Slow-Mo Radial Pusaka Weapon Wheel in Laut Selatan (Emerald Dragon Skybox!)
        session.StartMatch(GameModeKind.HordeCoop, ArenaId.LautSelatan);
        session.World.Clear();
        session.SpawnEnemy(EnemyKind.Genderuwo, new Vector3(0f, 1.3f, -2f), BossKind.PanglimaLautSelatan);
        session.PlayerPos = new Vector3(0f, 0.1f, 15.5f);
        session.Yaw = MathF.PI;
        session.Pitch = 0.05f;
        session.ActiveWeapon = WeaponId.CakramGaruda;
        session.BannerTimer = 0f;
        session.WeaponWheelOpen = true;
        for (int i = 0; i < 3; i++) session.HandlePlayerInputAndUpdate(0.02f, acceptInput: false);
        CaptureToFbo(fbo =>
        {
            var cam = session.BuildCamera();
            renderer.RenderCombatFrame(session, cam, sw, sh, fbo);
            ui.DrawCombatHud(session, cam, sw, sh);
        }, "08_weapon_wheel_laut_selatan.png");
        session.WeaponWheelOpen = false;

        // 9. Mount Bromo Volcanic Caldera vs Gatotkaca Korup MK-VIII + Cakra Radar + Kill Feed + BepuPhysics Crates!
        Loc.Current = GameLanguage.Indonesian;
        session.StartMatch(GameModeKind.Campaign, ArenaId.GunungBromo);
        session.World.Clear();
        session.SpawnEnemy(EnemyKind.Genderuwo, new Vector3(0f, 1.35f, -2.5f), BossKind.GatotkacaKorup);
        var b1 = session.SpawnEnemy(EnemyKind.PocongBerserk, new Vector3(-5.0f, 0.1f, 5.2f));
        var b2 = session.SpawnEnemy(EnemyKind.ButoIjo, new Vector3(5.4f, 0.1f, 4.8f));
        if (b1.IsValid) session.World.Healths[b1.Index].Current = session.World.Healths[b1.Index].Max * 0.22f;
        if (b2.IsValid) session.World.Healths[b2.Index].Current = session.World.Healths[b2.Index].Max * 0.55f;
        session.ActiveWeapon = WeaponId.BedilPitung;
        session.PlayerPos = new Vector3(0f, 0.1f, 15.0f);
        session.Yaw = MathF.PI;
        session.Pitch = 0.06f;
        session.StylePoints = 82f;
        session.Score = 86400;
        session.BannerTimer = 0f;
        session.PushKillFeed("+350 GLORY KILL • Pocong Berserk", MythpunkUiSystem.KuninganPusaka);
        session.Vfx.SpawnBatikShockwave(new Vector3(0f, 1.35f, -2.5f), new Color(255, 130, 32, 255), 7.8f, 0.85f);
        session.Physics.ApplyRadialImpulse(new Vector3(0f, 0.5f, 4f), 14f, 45f);
        for (int i = 0; i < 6; i++) session.HandlePlayerInputAndUpdate(0.025f, acceptInput: false);

        CaptureToFbo(fbo =>
        {
            var cam = session.BuildCamera();
            renderer.RenderCombatFrame(session, cam, sw, sh, fbo);
            ui.DrawCombatHud(session, cam, sw, sh);
        }, "09_gunung_bromo_gatotkaca.png");

        Raylib.UnloadRenderTexture(captureFbo);
    }
}
