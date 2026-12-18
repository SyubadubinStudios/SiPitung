using System.Numerics;
using Raylib_cs;
using SiPitung.Engine.Localization;
using SiPitung.Engine.Persistence;
using SiPitung.Game.Content;
using SiPitung.Game.Gameplay;
using SiPitung.Game.Rendering;
using SiPitung.Shared;

namespace SiPitung.Game.Ui;

public enum AppScreen : byte
{
    MainMenu = 0,
    ArenaSelect = 1,
    ArsenalAndSkills = 2,
    CodexAndCredits = 3,
    Playing = 4,
    Paused = 5,
    Settings = 6
}

/// <summary>
/// "Kuningan Pusaka &amp; Wayang Kaca" Studio UI/UX &amp; Curved Cyber-Pendekar HUD System.
/// Features 9 unique weapon reticles, DOOM-style slow-mo Weapon Wheel, live 3D Armory preview,
/// Tabbed Codex (6 Rodin Portraits + 7 Bestiary + Leaderboard + Franchise), Interactive Settings,
/// Mission Briefings, Victory/Defeat Summary &amp; Live Engine Telemetry Profiler.
/// </summary>
public sealed class MythpunkUiSystem
{
    // Design Tokens ("Kuningan Pusaka & Wayang Kaca")
    public static readonly Color BesiPamor = new(8, 9, 13, 242);
    public static readonly Color KayuHitam = new(18, 21, 30, 226);
    public static readonly Color KuninganPusaka = new(226, 168, 62, 255);
    public static readonly Color BaraNaga = new(232, 53, 37, 255);
    public static readonly Color SinarGaib = new(28, 229, 208, 255);
    public static readonly Color GiokSakti = new(44, 232, 128, 255);
    public static readonly Color LontarPucat = new(243, 236, 224, 255);
    public static readonly Color AbuMerapi = new(155, 161, 176, 255);

    private readonly AssetBank _assets;
    private readonly SaveRepository _saveRepo;
    private readonly float[] _frameHistoryMs = new float[90];
    private int _frameHistoryIdx;
    private int _frameSamplesRecorded;

    public AppScreen CurrentScreen { get; set; } = AppScreen.MainMenu;
    public GameModeKind PendingMode { get; set; } = GameModeKind.Campaign;
    public WeaponId InspectedWeapon { get; set; } = WeaponId.KerisNagaSasra;
    public int CodexTab { get; set; } // 0=Bosses & Bestiary, 1=Leaderboard, 2=Franchise & Credits
    public bool ShowTacticalProfiler { get; set; }

    public MythpunkUiSystem(AssetBank assets, SaveRepository saveRepo)
    {
        _assets = assets;
        _saveRepo = saveRepo;
        Loc.Current = saveRepo.Profile.PreferredLanguage;
        _assets.MasterVolume = saveRepo.Profile.MasterVolume;
        _assets.MusicVolume = saveRepo.Profile.MusicVolume;
    }

    public void RecordFrameTime(float dtSec)
    {
        _frameHistoryMs[_frameHistoryIdx] = Math.Clamp(dtSec * 1000f, 0.5f, 100f);
        _frameHistoryIdx = (_frameHistoryIdx + 1) % _frameHistoryMs.Length;
        if (_frameSamplesRecorded < _frameHistoryMs.Length) _frameSamplesRecorded++;
    }

    public void ToggleLanguage()
    {
        Loc.Current = Loc.Current == GameLanguage.Indonesian ? GameLanguage.English : GameLanguage.Indonesian;
        _saveRepo.Profile.PreferredLanguage = Loc.Current;
        _saveRepo.SaveProfile();
        _assets.PlaySfx("sfx_ui_click", 1.1f, 0.7f);
    }

    private static void DrawTextureCover(Texture2D tex, Rectangle dst, Color tint, float biasY = 0.5f)
    {
        if (tex.Id == 0 || tex.Width <= 0 || tex.Height <= 0) return;
        float texAspect = tex.Width / (float)tex.Height;
        float dstAspect = dst.Width / MathF.Max(1f, dst.Height);
        Rectangle src;
        if (texAspect > dstAspect)
        {
            float cropW = tex.Height * dstAspect;
            src = new Rectangle((tex.Width - cropW) * 0.5f, 0f, cropW, tex.Height);
        }
        else
        {
            float cropH = tex.Width / dstAspect;
            src = new Rectangle(0f, (tex.Height - cropH) * biasY, tex.Width, cropH);
        }
        Raylib.DrawTexturePro(tex, src, dst, Vector2.Zero, 0f, tint);
    }

    // =========================================================================
    // HAPTIC DOUBLE-BEZEL PUSAKA CONTAINERS & KINETIC BUTTONS
    // =========================================================================
    public void DrawPusakaPanel(Rectangle outer, Color accent, float bgAlpha = 0.90f)
    {
        Color shellBg = new((byte)255, (byte)255, (byte)255, (byte)(18 * bgAlpha));
        Raylib.DrawRectangleRounded(outer, 0.07f, 8, shellBg);
        Raylib.DrawRectangleRoundedLinesEx(outer, 0.07f, 8, 1.5f, new Color(accent.R, accent.G, accent.B, (byte)145));

        Rectangle inner = new(outer.X + 5f, outer.Y + 5f, outer.Width - 10f, outer.Height - 10f);
        Raylib.DrawRectangleRounded(inner, 0.05f, 8, new Color(BesiPamor.R, BesiPamor.G, BesiPamor.B, (byte)(238 * bgAlpha)));
        Raylib.DrawRectangleRoundedLinesEx(inner, 0.05f, 8, 1.0f, new Color((byte)255, (byte)255, (byte)255, (byte)28));

        Raylib.DrawLineEx(new Vector2(inner.X + 14f, inner.Y + 1f), new Vector2(inner.X + inner.Width - 14f, inner.Y + 1f), 2f, new Color(accent.R, accent.G, accent.B, (byte)205));
        DrawDiamond(new Vector2(outer.X + 10f, outer.Y + 10f), 4f, accent);
        DrawDiamond(new Vector2(outer.X + outer.Width - 10f, outer.Y + 10f), 4f, accent);
    }

    private static void DrawDiamond(Vector2 c, float r, Color col) => Raylib.DrawPoly(c, 4, r, 45f, col);

    public void DrawEyebrowBadge(Vector2 pos, string text, Color accent)
    {
        Vector2 sz = Raylib.MeasureTextEx(_assets.FontDisplay, text, 14f, 2.0f);
        Rectangle pill = new(pos.X, pos.Y, sz.X + 24f, 24f);
        Raylib.DrawRectangleRounded(pill, 0.9f, 8, new Color(accent.R, accent.G, accent.B, (byte)36));
        Raylib.DrawRectangleRoundedLinesEx(pill, 0.9f, 8, 1f, new Color(accent.R, accent.G, accent.B, (byte)175));
        Raylib.DrawTextEx(_assets.FontDisplay, text, new Vector2(pos.X + 12f, pos.Y + 5f), 14f, 2.0f, accent);
    }

    public bool DrawIslandButton(Rectangle rect, string label, string subtag, Color accent, bool primary = false)
    {
        Vector2 mouse = Raylib.GetMousePosition();
        bool hover = Raylib.CheckCollisionPointRec(mouse, rect);
        bool clicked = hover && Raylib.IsMouseButtonPressed(MouseButton.Left);

        float lift = hover ? -2f : 0f;
        Rectangle r = new(rect.X, rect.Y + lift, rect.Width, rect.Height);

        Color fill = primary
            ? (hover ? new Color((byte)Math.Min(255, accent.R + 20), (byte)Math.Min(255, accent.G + 20), (byte)Math.Min(255, accent.B + 20), (byte)245) : new Color(accent.R, accent.G, accent.B, (byte)218))
            : (hover ? new Color((byte)34, (byte)39, (byte)54, (byte)240) : new Color((byte)18, (byte)22, (byte)32, (byte)224));

        Raylib.DrawRectangleRounded(r, 0.55f, 10, fill);
        Raylib.DrawRectangleRoundedLinesEx(r, 0.55f, 10, hover ? 2.0f : 1.2f, hover ? accent : new Color(accent.R, accent.G, accent.B, (byte)115));

        float badgeR = r.Height * 0.33f;
        float maxTextW = r.Width - (badgeR * 2f) - 42f;
        float fontSz = 19f;
        while (fontSz > 13f && Raylib.MeasureTextEx(_assets.FontDisplay, label, fontSz, 1.0f).X > maxTextW)
            fontSz -= 1f;

        Color txtCol = primary ? new Color(10, 10, 14, 255) : LontarPucat;
        float labelY = string.IsNullOrEmpty(subtag) ? r.Y + (r.Height - fontSz) * 0.5f : r.Y + 8f;
        Raylib.DrawTextEx(_assets.FontDisplay, label, new Vector2(r.X + 18f, labelY), fontSz, 1.0f, txtCol);
        if (!string.IsNullOrEmpty(subtag))
        {
            float subSz = 13f;
            while (subSz > 10.5f && Raylib.MeasureTextEx(_assets.FontDisplay, subtag, subSz, 0.8f).X > maxTextW)
                subSz -= 0.5f;
            Color subCol = primary ? new Color(25, 25, 32, 215) : AbuMerapi;
            Raylib.DrawTextEx(_assets.FontDisplay, subtag, new Vector2(r.X + 18f, r.Y + 30f), subSz, 0.8f, subCol);
        }

        Vector2 badgeCenter = new(r.X + r.Width - badgeR - 10f + (hover ? 3f : 0f), r.Y + r.Height * 0.5f);
        Raylib.DrawCircleV(badgeCenter, badgeR, primary ? new Color((byte)0, (byte)0, (byte)0, (byte)45) : new Color(accent.R, accent.G, accent.B, (byte)48));
        Raylib.DrawPoly(badgeCenter, 3, badgeR * 0.44f, 0f, primary ? new Color(12, 12, 16, 255) : accent);

        if (clicked)
            _assets.PlaySfx("sfx_ui_click", 1.0f, 0.8f);
        return clicked;
    }

    // =========================================================================
    // TOP FLOATING ISLAND NAVIGATION BAR (5 TABS + BRAND + LANGUAGE TOGGLE)
    // =========================================================================
    private void DrawTopFloatingNav(int sw, out bool requestQuit)
    {
        requestQuit = false;
        float navW = MathF.Min(1180f, sw - 48f);
        Rectangle nav = new((sw - navW) * 0.5f, 16f, navW, 48f);
        Raylib.DrawRectangleRounded(nav, 0.9f, 10, new Color(10, 12, 18, 228));
        Raylib.DrawRectangleRoundedLinesEx(nav, 0.9f, 10, 1.4f, new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)150));

        DrawDiamond(new Vector2(nav.X + 22f, nav.Y + 24f), 7f, KuninganPusaka);
        Raylib.DrawTextEx(_assets.FontSerif, "SYUBADUBIN STUDIOS", new Vector2(nav.X + 36f, nav.Y + 15f), 18f, 1.5f, KuninganPusaka);

        (string Label, AppScreen Target)[] tabs =
        [
            (Loc.Pick("BERANDA", "HOME"), AppScreen.MainMenu),
            (Loc.Pick("PETA", "REALMS"), AppScreen.ArenaSelect),
            (Loc.Pick("JURUS & SENJATA", "ARSENAL"), AppScreen.ArsenalAndSkills),
            (Loc.Pick("KODEKS & SKOR", "CODEX"), AppScreen.CodexAndCredits),
            (Loc.Pick("PENGATURAN", "SETTINGS"), AppScreen.Settings),
        ];

        float tx = nav.X + 244f;
        foreach (var (lbl, target) in tabs)
        {
            float w = Raylib.MeasureTextEx(_assets.FontDisplay, lbl, 14.5f, 1.1f).X + 22f;
            Rectangle tr = new(tx, nav.Y + 8f, w, 32f);
            bool active = CurrentScreen == target;
            bool hov = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), tr);
            if (active || hov)
            {
                Raylib.DrawRectangleRounded(tr, 0.8f, 8, active ? new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)55) : new Color(255, 255, 255, 22));
                if (active) Raylib.DrawRectangleRoundedLinesEx(tr, 0.8f, 8, 1.2f, KuninganPusaka);
            }
            Raylib.DrawTextEx(_assets.FontDisplay, lbl, new Vector2(tr.X + 11f, tr.Y + 9f), 14.5f, 1.1f, active ? KuninganPusaka : LontarPucat);
            if (hov && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                CurrentScreen = target;
                _assets.PlaySfx("sfx_ui_click", 1.05f, 0.75f);
            }
            tx += w + 6f;
        }

        Rectangle langBtn = new(nav.X + nav.Width - 150f, nav.Y + 8f, 138f, 32f);
        bool langHov = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), langBtn);
        Raylib.DrawRectangleRounded(langBtn, 0.85f, 8, new Color(SinarGaib.R, SinarGaib.G, SinarGaib.B, langHov ? (byte)65 : (byte)35));
        Raylib.DrawRectangleRoundedLinesEx(langBtn, 0.85f, 8, 1.2f, SinarGaib);
        string langTxt = Loc.Current == GameLanguage.Indonesian ? "ID | BAHASA [L]" : "EN | ENGLISH [L]";
        Raylib.DrawTextEx(_assets.FontDisplay, langTxt, new Vector2(langBtn.X + 11f, langBtn.Y + 9f), 13.5f, 1.1f, SinarGaib);
        if ((langHov && Raylib.IsMouseButtonPressed(MouseButton.Left)) || Raylib.IsKeyPressed(KeyboardKey.L))
        {
            ToggleLanguage();
        }
    }

    // =========================================================================
    // 1. MAIN MENU
    // =========================================================================
    public void DrawMainMenu(int sw, int sh, float timeSec, Action<GameModeKind, ArenaId> onLaunchMatch, out bool shouldQuit)
    {
        DrawTopFloatingNav(sw, out shouldQuit);

        float marginX = MathF.Max(36f, sw * 0.04f);
        float topY = 82f;
        float leftW = MathF.Min(540f, sw * 0.40f);
        float rightW = MathF.Min(610f, sw - marginX * 2f - leftW - 44f);
        float rightX = sw - marginX - rightW;

        DrawEyebrowBadge(new Vector2(marginX, topY), Loc.Pick("MYTHPUNK INDONESIA FPS • TAHUN 2085", "INDONESIAN MYTHPUNK FPS • YEAR 2085"), BaraNaga);

        Rectangle crestDst = new(marginX, topY + 34f, 94f, 94f);
        Raylib.DrawTexturePro(_assets.TexGununganEmblem, new Rectangle(0, 0, _assets.TexGununganEmblem.Width, _assets.TexGununganEmblem.Height), crestDst, Vector2.Zero, 0f, Color.White);

        Raylib.DrawTextEx(_assets.FontSerif, "SI PITUNG", new Vector2(marginX + 106f, topY + 34f), 60f, 2.5f, LontarPucat);
        Raylib.DrawTextEx(_assets.FontDisplay, "LEGENDS OF BATAVIA", new Vector2(marginX + 110f, topY + 94f), 25f, 4.2f, KuninganPusaka);

        string pitch = Loc.Pick(
            "Segel Keris Naga Sasra telah pecah. Padukan ilmu silat Rawa Belong, sembilan senjata Pusaka, Glory Kill, dan tangkapan Roh Khodam untuk menumpas invasi iblis Nusantara!",
            "The Keris Naga Sasra seal is shattered. Fuse Rawa Belong silat kinetics, nine ancestral Pusaka weapons, Glory Kills, and Spirit Capture to purge the supernatural invasion!");
        DrawWrappedText(_assets.FontDisplay, pitch, new Vector2(marginX, topY + 140f), leftW + 10f, 17f, 4f, LontarPucat);

        float deckY = topY + 214f;
        float deckH = MathF.Min(356f, sh - deckY - 62f);
        Rectangle cmdDeck = new(marginX, deckY, leftW, deckH);
        DrawPusakaPanel(cmdDeck, KuninganPusaka, 0.93f);

        float bx = cmdDeck.X + 20f;
        float bw = cmdDeck.Width - 40f;
        float by = cmdDeck.Y + 20f;

        if (DrawIslandButton(new Rectangle(bx, by, bw, 54f),
            Loc.Pick("MULAI KAMPANYE CERITA", "START STORY CAMPAIGN"),
            Loc.Pick("6 Wilayah Ikonik • Jakarta Neraka ke Borobudur", "6 Iconic Realms • Hellfire Jakarta to Borobudur"),
            KuninganPusaka, primary: true))
        {
            PendingMode = GameModeKind.Campaign;
            CurrentScreen = AppScreen.ArenaSelect;
        }

        if (DrawIslandButton(new Rectangle(bx, by + 64f, bw, 52f),
            Loc.Pick("MODE HORDE KO-OP (SIGNALR + AI)", "CO-OP HORDE (SIGNALR + SQUAD AI)"),
            Loc.Pick("Bertahan bersama Bang Ji'ih & Server SignalR", "Survive demon surges with Bang Ji'ih & SignalR Hub"),
            SinarGaib))
        {
            PendingMode = GameModeKind.HordeCoop;
            onLaunchMatch(GameModeKind.HordeCoop, ArenaId.KotaTuaBatavia);
        }

        if (DrawIslandButton(new Rectangle(bx, by + 126f, bw, 52f),
            Loc.Pick("BOSS RUSH NUSANTARA", "NUSANTARA BOSS RUSH"),
            Loc.Pick("Tantang beruntun 5 Boss Utama raksasa!", "Gauntlet against all 5 colossal Mythological Bosses!"),
            BaraNaga))
        {
            PendingMode = GameModeKind.BossRush;
            onLaunchMatch(GameModeKind.BossRush, ArenaId.CandiBorobudur);
        }

        if (DrawIslandButton(new Rectangle(bx, by + 188f, (bw - 12f) * 0.5f, 48f),
            Loc.Pick("POHON JURUS", "SKILL TREE"), "", KuninganPusaka))
        {
            CurrentScreen = AppScreen.ArsenalAndSkills;
        }

        if (DrawIslandButton(new Rectangle(bx + (bw + 12f) * 0.5f, by + 188f, (bw - 12f) * 0.5f, 48f),
            Loc.Pick("PENGATURAN", "SETTINGS"), "", SinarGaib))
        {
            CurrentScreen = AppScreen.Settings;
        }

        if (DrawIslandButton(new Rectangle(bx, by + 246f, bw, 44f),
            Loc.Pick("KELUAR DARI PERMAINAN", "EXIT TO DESKTOP"), "", AbuMerapi))
        {
            shouldQuit = true;
        }

        float artH = MathF.Min(398f, sh - topY - 224f);
        Rectangle artCard = new(rightX, topY + 14f, rightW, artH);
        DrawPusakaPanel(artCard, BaraNaga, 0.94f);
        Rectangle artInner = new(artCard.X + 12f, artCard.Y + 12f, artCard.Width - 24f, artCard.Height - 58f);
        DrawTextureCover(_assets.TexHeroKeyArt, artInner, Color.White, biasY: 0.25f);
        Raylib.DrawRectangleLinesEx(artInner, 1.5f, new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)170));
        Raylib.DrawTextEx(_assets.FontDisplay,
            Loc.Pick("PENDEKAR SI PITUNG • KERIS NAGA SASRA & GOLOK PETIR", "SI PITUNG • KERIS NAGA SASRA & GOLOK PETIR"),
            new Vector2(artCard.X + 18f, artCard.Y + artCard.Height - 34f), 15f, 1.4f, KuninganPusaka);

        Rectangle statCard = new(rightX, artCard.Y + artCard.Height + 14f, rightW, 146f);
        DrawPusakaPanel(statCard, SinarGaib, 0.92f);
        var prof = _saveRepo.Profile;
        Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick("REKAM JEJAK PENDEKAR (LITEDB OFFLINE SAVE)", "PENDEKAR DOSSIER (LITEDB OFFLINE SAVE)"),
            new Vector2(statCard.X + 20f, statCard.Y + 16f), 14f, 1.6f, SinarGaib);

        float pillGap = 10f;
        float pillW = (statCard.Width - 40f - pillGap * 3f) / 4f;
        DrawStatPill(new Rectangle(statCard.X + 20f, statCard.Y + 46f, pillW, 78f), Loc.Pick("KOIN GOBOG", "GOBOG COINS"), $"{prof.GobogCoins}", KuninganPusaka);
        DrawStatPill(new Rectangle(statCard.X + 20f + (pillW + pillGap), statCard.Y + 46f, pillW, 78f), Loc.Pick("KRISTAL ROH", "SPIRIT GEMS"), $"{prof.SpiritCrystals}", SinarGaib);
        DrawStatPill(new Rectangle(statCard.X + 20f + (pillW + pillGap) * 2f, statCard.Y + 46f, pillW, 78f), "GLORY KILLS", $"{prof.TotalGloryKills}", BaraNaga);
        DrawStatPill(new Rectangle(statCard.X + 20f + (pillW + pillGap) * 3f, statCard.Y + 46f, pillW, 78f), Loc.Pick("SKOR TERTINGGI", "HIGH SCORE"), $"{prof.HighScore}", GiokSakti);

        DrawStudioFooter(sw, sh);
    }

    private void DrawStatPill(Rectangle r, string label, string val, Color accent)
    {
        Raylib.DrawRectangleRounded(r, 0.2f, 6, new Color(255, 255, 255, 12));
        Raylib.DrawRectangleRoundedLinesEx(r, 0.2f, 6, 1f, new Color(accent.R, accent.G, accent.B, (byte)95));
        Raylib.DrawTextEx(_assets.FontDisplay, label, new Vector2(r.X + 10f, r.Y + 10f), 12.5f, 0.9f, AbuMerapi);
        Raylib.DrawTextEx(_assets.FontMono, val, new Vector2(r.X + 10f, r.Y + 34f), 26f, 1.0f, accent);
    }

    private void DrawStudioFooter(int sw, int sh)
    {
        float marginX = MathF.Max(36f, sw * 0.04f);
        Rectangle foot = new(marginX, sh - 46f, sw - marginX * 2f, 34f);
        Raylib.DrawRectangleRounded(foot, 0.8f, 8, new Color(8, 9, 13, 222));
        Raylib.DrawRectangleRoundedLinesEx(foot, 0.8f, 8, 1f, new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)110));

        DrawDiamond(new Vector2(foot.X + 18f, foot.Y + 17f), 5f, KuninganPusaka);
        string attr = Loc.Current == GameLanguage.Indonesian ? StudioMetadata.AttributionId : StudioMetadata.AttributionEn;
        Raylib.DrawTextEx(_assets.FontDisplay, $"{attr}  •  {StudioMetadata.Version}", new Vector2(foot.X + 32f, foot.Y + 9f), 15f, 1.1f, KuninganPusaka);

        string hint = Platform.GameInput.TouchMode ? Loc.Pick("Ketuk panel senjata = Roda Senjata", "Tap weapon panel = Weapon Wheel") : Loc.Pick("[TAB] Roda Senjata   [F3] Profiler   [L] ID/EN", "[TAB] Weapon Wheel   [F3] Profiler   [L] ID/EN");
        float hw = Raylib.MeasureTextEx(_assets.FontDisplay, hint, 14f, 1f).X;
        Raylib.DrawTextEx(_assets.FontDisplay, hint, new Vector2(foot.X + foot.Width - hw - 18f, foot.Y + 10f), 14f, 1f, AbuMerapi);
    }

    // =========================================================================
    // 2. CAMPAIGN REALM SELECTOR (ALL 6 INDONESIAN MYTHPUNK LOCATIONS)
    // =========================================================================
    public void DrawArenaSelect(int sw, int sh, Action<GameModeKind, ArenaId> onLaunchMatch)
    {
        DrawTopFloatingNav(sw, out _);
        float marginX = MathF.Max(36f, sw * 0.04f);
        DrawEyebrowBadge(new Vector2(marginX, 82f), Loc.Pick("PILIH WILAYAH OPERASI PENDEKAR", "SELECT NUSANTARA COMBAT REALM"), KuninganPusaka);
        Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("ENAM MEDAN PERTEMPURAN NUSANTARA", "SIX REALMS OF SHATTERED NUSANTARA"),
            new Vector2(marginX, 114f), 36f, 1.8f, LontarPucat);

        float startY = 168f;
        float cardW = (sw - marginX * 2f - 40f) / 3f;
        float cardH = (sh - 236f - 18f) * 0.5f;

        string[] threats = ["TINGGI / HIGH", "TINGGI / HIGH", "EKSTREM / EXTREME", "EKSTREM / EXTREME", "BAHAYA / CRITICAL", "PUNCAK / OMEGA"];

        for (int i = 0; i < 6; i++)
        {
            ArenaId arena = (ArenaId)i;
            var theme = MythpunkCatalog.GetArenaTheme(arena);
            int col = i % 3;
            int row = i / 3;
            Rectangle card = new(marginX + col * (cardW + 20f), startY + row * (cardH + 18f), cardW, cardH);

            DrawPusakaPanel(card, theme.NeonTrimColor, 0.94f);
            DrawEyebrowBadge(new Vector2(card.X + 18f, card.Y + 16f), $"{Loc.Pick("BABAK", "ACT")} 0{i + 1}", theme.NeonTrimColor);

            string threat = Loc.Pick(threats[i].Split('/')[0].Trim(), threats[i].Split('/')[1].Trim());
            string metaRight = $"{Loc.Pick("ANCAMAN", "THREAT")}: {threat}";
            float mw = Raylib.MeasureTextEx(_assets.FontMono, metaRight, 13f, 1f).X;
            Raylib.DrawTextEx(_assets.FontMono, metaRight, new Vector2(card.X + card.Width - mw - 18f, card.Y + 21f), 13f, 1f, AbuMerapi);

            Raylib.DrawTextEx(_assets.FontSerif, Loc.ArenaName(arena), new Vector2(card.X + 18f, card.Y + 50f), 25f, 1.2f, LontarPucat);
            DrawWrappedText(_assets.FontDisplay, Loc.ArenaSubtitle(arena), new Vector2(card.X + 18f, card.Y + 84f), card.Width - 36f, 16f, 3f, AbuMerapi);

            Rectangle bossStrip = new(card.X + 18f, card.Y + card.Height - 118f, card.Width - 36f, 44f);
            Raylib.DrawRectangleRounded(bossStrip, 0.25f, 6, new Color(theme.NeonTrimColor.R, theme.NeonTrimColor.G, theme.NeonTrimColor.B, (byte)22));
            Raylib.DrawRectangleRoundedLinesEx(bossStrip, 0.25f, 6, 1f, new Color(theme.NeonTrimColor.R, theme.NeonTrimColor.G, theme.NeonTrimColor.B, (byte)85));
            Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick("PENGUASA WILAYAH (BOSS):", "REALM GUARDIAN BOSS:"),
                new Vector2(bossStrip.X + 12f, bossStrip.Y + 5f), 12f, 1.1f, AbuMerapi);
            Raylib.DrawTextEx(_assets.FontDisplay, Loc.BossName(theme.GuardianBoss),
                new Vector2(bossStrip.X + 12f, bossStrip.Y + 21f), 15f, 1.1f, BaraNaga);

            if (DrawIslandButton(new Rectangle(card.X + 18f, card.Y + card.Height - 62f, card.Width - 36f, 44f),
                Loc.Pick("TERJUN KE ARENA", "DEPLOY TO REALM"), "", theme.NeonTrimColor, primary: true))
            {
                onLaunchMatch(PendingMode, arena);
                return; // the launch recenters the cursor; never let a second card see the same click
            }
        }

        DrawStudioFooter(sw, sh);
    }

    // =========================================================================
    // 3. POHON JURUS PENDEKAR & 9-WEAPON ARSENAL WITH LIVE 3D MODEL PREVIEW!
    // =========================================================================
    public void DrawArsenalAndSkills(int sw, int sh, float timeSec, Texture2D? weaponPreviewTex = null)
    {
        DrawTopFloatingNav(sw, out _);
        var prof = _saveRepo.Profile;
        float marginX = MathF.Max(36f, sw * 0.04f);

        float leftW = (sw - marginX * 2f - 18f) * 0.52f;
        Rectangle leftPanel = new(marginX, 82f, leftW, sh - 142f);
        DrawPusakaPanel(leftPanel, KuninganPusaka, 0.94f);

        Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("POHON JURUS PENDEKAR", "PENDEKAR SKILL TREE"), new Vector2(leftPanel.X + 22f, leftPanel.Y + 18f), 26f, 1.5f, KuninganPusaka);
        string currencyTxt = $"Gobog: {prof.GobogCoins}   |   {Loc.Pick("Kristal", "Crystals")}: {prof.SpiritCrystals}";
        float cw = Raylib.MeasureTextEx(_assets.FontMono, currencyTxt, 17f, 1f).X;
        Raylib.DrawTextEx(_assets.FontMono, currencyTxt, new Vector2(leftPanel.X + leftPanel.Width - cw - 22f, leftPanel.Y + 23f), 17f, 1.0f, SinarGaib);

        string[] branchTitles =
        [
            Loc.Pick("KANURAGAN RAGA", "SILAT BODY"),
            Loc.Pick("ILMU PUSAKA", "ANCESTRAL ARMS"),
            Loc.Pick("MATA BATIN GAIB", "ASTRAL SPIRIT")
        ];
        Color[] branchCols = [GiokSakti, KuninganPusaka, SinarGaib];

        float colW = (leftPanel.Width - 64f) / 3f;
        for (int b = 0; b < 3; b++)
        {
            float cx = leftPanel.X + 22f + b * (colW + 10f);
            Raylib.DrawTextEx(_assets.FontDisplay, branchTitles[b], new Vector2(cx, leftPanel.Y + 60f), 15f, 1.3f, branchCols[b]);
        }

        foreach (var node in MythpunkCatalog.SkillNodes)
        {
            int tier = node.BitIndex % 3;
            float nx = leftPanel.X + 22f + node.Branch * (colW + 10f);
            float ny = leftPanel.Y + 86f + tier * 116f;
            Rectangle nr = new(nx, ny, colW, 104f);

            bool unlocked = (prof.SkillTreeMask & (1u << node.BitIndex)) != 0;
            bool canAfford = prof.GobogCoins >= node.CostGobog && prof.SpiritCrystals >= node.CostCrystal;
            Color col = branchCols[node.Branch];

            Raylib.DrawRectangleRounded(nr, 0.14f, 6, unlocked ? new Color(col.R, col.G, col.B, (byte)42) : new Color(20, 24, 34, 228));
            Raylib.DrawRectangleRoundedLinesEx(nr, 0.14f, 6, unlocked ? 2.0f : 1.1f, unlocked ? col : new Color(col.R, col.G, col.B, (byte)95));

            Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick(node.NameId, node.NameEn), new Vector2(nr.X + 10f, nr.Y + 8f), 15f, 0.9f, unlocked ? col : LontarPucat);
            DrawWrappedText(_assets.FontDisplay, Loc.Pick(node.DescId, node.DescEn), new Vector2(nr.X + 10f, nr.Y + 29f), nr.Width - 20f, 12.5f, 2f, AbuMerapi);

            string status = unlocked
                ? Loc.Pick("[AKTIF]", "[UNLOCKED]")
                : $"{node.CostGobog}G + {node.CostCrystal}K [{Loc.Pick("TEMPA", "UNLOCK")}]";
            Raylib.DrawTextEx(_assets.FontMono, status, new Vector2(nr.X + 10f, nr.Y + nr.Height - 23f), 13.5f, 0.9f, unlocked ? GiokSakti : (canAfford ? KuninganPusaka : BaraNaga));

            if (!unlocked && canAfford && Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), nr) && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                prof.GobogCoins -= node.CostGobog;
                prof.SpiritCrystals -= node.CostCrystal;
                prof.SkillTreeMask |= (1u << node.BitIndex);
                _saveRepo.SaveProfile();
                _assets.PlaySfx("sfx_parry_gong", 1.2f, 0.85f);
            }
        }

        float ky = leftPanel.Y + leftPanel.Height - 104f;
        Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick("PASANG ROH KHODAM AKTIF (KLIK UNTUK GANTI):", "EQUIPPED ROH KHODAM SPIRITS (CLICK TO CYCLE):"),
            new Vector2(leftPanel.X + 22f, ky), 14f, 1.2f, SinarGaib);

        static (string main, string sub) SplitKhodam(KhodamId k)
        {
            string full = Loc.KhodamName(k);
            int p = full.IndexOf('(');
            return p > 0 ? (full[..p].Trim(), full[p..].Trim('(', ')')) : (full, "");
        }

        var (k1Main, k1Sub) = SplitKhodam(prof.PrimaryKhodam);
        var (k2Main, k2Sub) = SplitKhodam(prof.SecondaryKhodam);
        float kBtnW = (leftPanel.Width - 56f) * 0.5f;

        if (DrawIslandButton(new Rectangle(leftPanel.X + 22f, ky + 24f, kBtnW, 56f),
            $"[Z] {k1Main}", $"{k1Sub} • {Loc.Pick("Slot Utama", "Primary Slot")}", SinarGaib))
        {
            prof.PrimaryKhodam = (KhodamId)(((int)prof.PrimaryKhodam + 1) % 4);
            _saveRepo.SaveProfile();
        }
        if (DrawIslandButton(new Rectangle(leftPanel.X + 34f + kBtnW, ky + 24f, kBtnW, 56f),
            $"[X] {k2Main}", $"{k2Sub} • {Loc.Pick("Slot Kedua", "Secondary Slot")}", BaraNaga))
        {
            prof.SecondaryKhodam = (KhodamId)(((int)prof.SecondaryKhodam + 1) % 4);
            _saveRepo.SaveProfile();
        }

        // Right Panel: 9-Weapon Pusaka Arsenal Inspector + Live 3D Studio Turntable!
        float rightX = leftPanel.X + leftPanel.Width + 18f;
        float rightW = sw - marginX - rightX;
        Rectangle rightPanel = new(rightX, 82f, rightW, sh - 142f);
        DrawPusakaPanel(rightPanel, SinarGaib, 0.94f);
        Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("SEMBILAN PUSAKA NUSANTARA", "NINE NUSANTARA PUSAKA ARMS"), new Vector2(rightPanel.X + 22f, rightPanel.Y + 18f), 26f, 1.5f, LontarPucat);

        for (int i = 0; i < 9; i++)
        {
            WeaponId wid = (WeaponId)i;
            var spec = MythpunkCatalog.Weapons[i];
            int rCol = i % 3;
            int rRow = i / 3;
            float btnW = (rightPanel.Width - 64f) / 3f;
            Rectangle wr = new(rightPanel.X + 22f + rCol * (btnW + 10f), rightPanel.Y + 60f + rRow * 50f, btnW, 42f);
            bool sel = InspectedWeapon == wid;
            Raylib.DrawRectangleRounded(wr, 0.25f, 6, sel ? new Color(spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B, (byte)62) : new Color(22, 26, 36, 224));
            Raylib.DrawRectangleRoundedLinesEx(wr, 0.25f, 6, sel ? 2f : 1f, sel ? spec.AccentColor : new Color(255, 255, 255, 45));
            string shortName = wid switch
            {
                WeaponId.AngklungSonicCannon => "Angklung Sonic",
                WeaponId.BambuRuncingMk2 => "Bambu Runcing",
                _ => Loc.WeaponName(wid).Split('(')[0].Trim()
            };
            Raylib.DrawTextEx(_assets.FontDisplay, $"[{i + 1}] {shortName}",
                new Vector2(wr.X + 10f, wr.Y + 12f), 14.5f, 0.9f, sel ? spec.AccentColor : LontarPucat);

            if (Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), wr) && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                InspectedWeapon = wid;
                _assets.PlaySfx(spec.SfxKey, 1.0f, 0.65f);
            }
        }

        var selSpec = MythpunkCatalog.Weapons[(int)InspectedWeapon];
        Rectangle detailBox = new(rightPanel.X + 22f, rightPanel.Y + 220f, rightPanel.Width - 44f, rightPanel.Height - 242f);
        Raylib.DrawRectangleRounded(detailBox, 0.08f, 8, new Color(10, 12, 18, 238));
        Raylib.DrawRectangleRoundedLinesEx(detailBox, 0.08f, 8, 1.5f, selSpec.AccentColor);

        // Live 3D Rotating Weapon Turntable on top-right of Detail Card!
        bool has3D = weaponPreviewTex.HasValue && weaponPreviewTex.Value.Id != 0;
        float previewW = has3D ? MathF.Min(280f, detailBox.Width * 0.44f) : 0f;
        float infoW = detailBox.Width - 40f - (has3D ? previewW + 16f : 0f);

        if (has3D)
        {
            Rectangle pRect = new(detailBox.X + detailBox.Width - previewW - 18f, detailBox.Y + 16f, previewW, 152f);
            var tex = weaponPreviewTex!.Value;
            Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, -tex.Height), pRect, Vector2.Zero, 0f, Color.White);
            Raylib.DrawRectangleLinesEx(pRect, 1.2f, new Color(selSpec.AccentColor.R, selSpec.AccentColor.G, selSpec.AccentColor.B, (byte)160));
            Raylib.DrawTextEx(_assets.FontMono, "LIVE 3D PBR (.GLB)", new Vector2(pRect.X + 8f, pRect.Y + pRect.Height - 19f), 11.5f, 0.8f, selSpec.AccentColor);
        }

        Raylib.DrawTextEx(_assets.FontSerif, Loc.WeaponName(InspectedWeapon), new Vector2(detailBox.X + 20f, detailBox.Y + 16f), 24f, 1.3f, selSpec.AccentColor);
        DrawWrappedText(_assets.FontDisplay, Loc.WeaponDesc(InspectedWeapon), new Vector2(detailBox.X + 20f, detailBox.Y + 50f), infoW, 15.5f, 3.5f, LontarPucat);

        float barY = detailBox.Y + 190f;
        DrawTelemetryBar(new Rectangle(detailBox.X + 20f, barY, detailBox.Width - 40f, 18f),
            Loc.Pick("DAYA HANCUR (DAMAGE)", "DAMAGE OUTPUT"), Math.Clamp((selSpec.Damage * selSpec.Pellets) / 420f, 0.12f, 1f), BaraNaga);
        DrawTelemetryBar(new Rectangle(detailBox.X + 20f, barY + 40f, detailBox.Width - 40f, 18f),
            Loc.Pick("KECEPATAN SERANG (CADENCE)", "FIRE CADENCE"), Math.Clamp(1.1f - selSpec.FireInterval * 0.65f, 0.15f, 1f), SinarGaib);
        DrawTelemetryBar(new Rectangle(detailBox.X + 20f, barY + 80f, detailBox.Width - 40f, 18f),
            Loc.Pick("KAPASITAS ENERGI / AMUNISI", "AMMO / SPIRIT CAPACITY"), selSpec.MaxAmmo == 0 ? 1f : Math.Clamp(selSpec.MaxAmmo / 180f, 0.15f, 1f), KuninganPusaka);

        float specY = barY + 114f;
        if (specY + 62f < detailBox.Y + detailBox.Height)
        {
            float cellGap = 10f;
            float cellW = (detailBox.Width - 40f - cellGap * 2f) / 3f;
            float cellH = MathF.Min(72f, detailBox.Y + detailBox.Height - specY - 14f);
            DrawStatPill(new Rectangle(detailBox.X + 20f, specY, cellW, cellH),
                Loc.Pick("DAMAGE / HIT", "DMG / VOLLEY"),
                selSpec.Pellets > 1 ? $"{(int)selSpec.Damage}x{selSpec.Pellets}" : $"{(int)selSpec.Damage}", BaraNaga);
            DrawStatPill(new Rectangle(detailBox.X + 20f + (cellW + cellGap), specY, cellW, cellH),
                Loc.Pick("INTERVAL TEMBAK", "FIRE INTERVAL"),
                $"{selSpec.FireInterval:F2}s", SinarGaib);
            DrawStatPill(new Rectangle(detailBox.X + 20f + (cellW + cellGap) * 2f, specY, cellW, cellH),
                Loc.Pick("KAPASITAS MAX", "MAX CAPACITY"),
                selSpec.MaxAmmo == 0 ? "INF" : $"{selSpec.MaxAmmo}", KuninganPusaka);
        }

        DrawStudioFooter(sw, sh);
    }

    private void DrawTelemetryBar(Rectangle r, string label, float ratio01, Color col)
    {
        Raylib.DrawTextEx(_assets.FontDisplay, label, new Vector2(r.X, r.Y - 16f), 13f, 1.1f, AbuMerapi);
        Raylib.DrawRectangleRounded(r, 0.5f, 6, new Color(255, 255, 255, 18));
        Rectangle fill = new(r.X, r.Y, r.Width * Math.Clamp(ratio01, 0.04f, 1f), r.Height);
        Raylib.DrawRectangleRounded(fill, 0.5f, 6, col);
    }

    // =========================================================================
    // 4. TABBED CODEX: ALL 6 RODIN PORTRAITS + 7 BESTIARY + LEADERBOARD + CREDITS
    // =========================================================================
    public void DrawCodexAndCredits(int sw, int sh)
    {
        DrawTopFloatingNav(sw, out _);
        float marginX = MathF.Max(36f, sw * 0.04f);

        Rectangle main = new(marginX, 82f, sw - marginX * 2f, sh - 142f);
        DrawPusakaPanel(main, KuninganPusaka, 0.95f);

        // Sub-Tab Switcher Bar inside Codex
        string[] subTabs =
        [
            Loc.Pick("BOSS & BESTIARY GAIB", "BOSSES & BESTIARY"),
            Loc.Pick("PAPAN SKOR (LITEDB)", "LEADERBOARD (LITEDB)"),
            Loc.Pick("FRANCHISE & KREDIT STUDIO", "FRANCHISE & CREDITS")
        ];
        float tabX = main.X + 20f;
        for (int t = 0; t < subTabs.Length; t++)
        {
            float tw = Raylib.MeasureTextEx(_assets.FontDisplay, subTabs[t], 15f, 1.2f).X + 28f;
            Rectangle tr = new(tabX, main.Y + 16f, tw, 34f);
            bool act = CodexTab == t;
            bool hov = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), tr);
            Raylib.DrawRectangleRounded(tr, 0.8f, 8, act ? new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)60) : new Color((byte)255, (byte)255, (byte)255, hov ? (byte)28 : (byte)12));
            Raylib.DrawRectangleRoundedLinesEx(tr, 0.8f, 8, act ? 1.6f : 1f, act ? KuninganPusaka : new Color(255, 255, 255, 45));
            Raylib.DrawTextEx(_assets.FontDisplay, subTabs[t], new Vector2(tr.X + 14f, tr.Y + 9f), 15f, 1.2f, act ? KuninganPusaka : LontarPucat);
            if (hov && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                CodexTab = t;
                _assets.PlaySfx("sfx_ui_click", 1.05f, 0.7f);
            }
            tabX += tw + 10f;
        }

        float contentY = main.Y + 62f;
        float contentH = main.Height - 82f;

        if (CodexTab == 0)
        {
            // All 6 Rodin Masterpiece Portraits (Si Pitung + ALL 5 Colossal Bosses!)
            (Texture2D Tex, string Title, string Sub, Color Accent)[] cards =
            [
                (_assets.TexPortraitPitung, "SI PITUNG (2085)", Loc.Pick("Pendekar Batavia", "Batavia Hero"), KuninganPusaka),
                (_assets.TexBossGenderuwo, Loc.BossName(BossKind.RajaGenderuwoJakarta), Loc.Pick("Jakarta Neraka", "Hellfire Jakarta"), BaraNaga),
                (_assets.TexBossLeakAgung, Loc.BossName(BossKind.LeakAgungBali), Loc.Pick("Hutan Kalimantan", "Borneo Mist"), GiokSakti),
                (_assets.TexBossLautSelatan, Loc.BossName(BossKind.PanglimaLautSelatan), Loc.Pick("Laut Selatan", "South Sea"), SinarGaib),
                (_assets.TexBossGatotkaca, Loc.BossName(BossKind.GatotkacaKorup), Loc.Pick("Gunung Bromo", "Mount Bromo"), BaraNaga),
                (_assets.TexBossSangKala, Loc.BossName(BossKind.SangKalaNusantara), Loc.Pick("Candi Borobudur", "Borobudur"), KuninganPusaka),
            ];

            float cardGap = 10f;
            float cw = (main.Width - 40f - cardGap * 5f) / 6f;
            float cardH = MathF.Min(290f, contentH * 0.48f);
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                Rectangle cr = new(main.X + 20f + i * (cw + cardGap), contentY, cw, cardH);
                Raylib.DrawRectangleRounded(cr, 0.07f, 6, new Color(16, 18, 26, 242));
                Raylib.DrawRectangleRoundedLinesEx(cr, 0.07f, 6, 1.5f, c.Accent);

                Rectangle imgR = new(cr.X + 6f, cr.Y + 6f, cr.Width - 12f, cr.Height - 66f);
                DrawTextureCover(c.Tex, imgR, Color.White, biasY: 0.20f);
                Raylib.DrawRectangleLinesEx(imgR, 1f, new Color(c.Accent.R, c.Accent.G, c.Accent.B, (byte)110));
                Raylib.DrawTextEx(_assets.FontSerif, c.Title.Split('(')[0].Trim(), new Vector2(cr.X + 8f, imgR.Y + imgR.Height + 8f), 14.5f, 0.8f, c.Accent);
                Raylib.DrawTextEx(_assets.FontDisplay, c.Sub, new Vector2(cr.X + 8f, imgR.Y + imgR.Height + 30f), 13f, 0.8f, AbuMerapi);
            }

            // Bottom Split: 7 Mythological Spirits Bestiary + Studio Attribution Plaque
            float bottomY = contentY + cardH + 16f;
            float bottomH = contentY + contentH - bottomY;
            float halfW = (main.Width - 54f) * 0.5f;

            Rectangle bestiaryBox = new(main.X + 20f, bottomY, halfW, bottomH);
            Raylib.DrawRectangleRounded(bestiaryBox, 0.07f, 6, new Color(14, 18, 26, 232));
            Raylib.DrawRectangleRoundedLinesEx(bestiaryBox, 0.07f, 6, 1.2f, SinarGaib);
            Raylib.DrawTextEx(_assets.FontSerif, Platform.GameInput.Hint(Loc.Pick("BESTIARY 7 MAKHLUK MITOLOGI (TANGKAP ROH [E])", "7 MYTHOLOGICAL HORRORS (SPIRIT CAPTURE [E])")),
                new Vector2(bestiaryBox.X + 18f, bestiaryBox.Y + 14f), 19f, 1.1f, SinarGaib);

            uint capMask = _saveRepo.Profile.CapturedBestiaryMask;
            for (int e = 0; e < 7; e++)
            {
                EnemyKind ek = (EnemyKind)e;
                bool cap = (capMask & (1u << e)) != 0;
                int ec = e % 2;
                int er = e / 2;
                float ex = bestiaryBox.X + 18f + ec * ((bestiaryBox.Width - 36f) * 0.5f);
                float ey = bestiaryBox.Y + 48f + er * 46f;
                DrawDiamond(new Vector2(ex + 6f, ey + 10f), 4.5f, cap ? GiokSakti : AbuMerapi);
                Raylib.DrawTextEx(_assets.FontDisplay, Loc.EnemyName(ek), new Vector2(ex + 18f, ey + 2f), 16f, 1f, cap ? LontarPucat : AbuMerapi);
                Raylib.DrawTextEx(_assets.FontMono, cap ? Loc.Pick("[ROH TERSEGEL]", "[SEALED]") : Loc.Pick("[TERDETEKSI]", "[HOSTILE]"),
                    new Vector2(ex + 18f, ey + 21f), 12.5f, 0.8f, cap ? GiokSakti : BaraNaga);
            }

            Rectangle credBox = new(bestiaryBox.X + bestiaryBox.Width + 14f, bottomY, halfW, bottomH);
            Raylib.DrawRectangleRounded(credBox, 0.07f, 6, new Color(22, 18, 16, 238));
            Raylib.DrawRectangleRoundedLinesEx(credBox, 0.07f, 6, 1.8f, KuninganPusaka);

            Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("SYUBADUBIN STUDIOS — KREDIT & FRANCHISE", "SYUBADUBIN STUDIOS — CREDITS & FRANCHISE"), new Vector2(credBox.X + 20f, credBox.Y + 14f), 19f, 1.2f, KuninganPusaka);
            Raylib.DrawTextEx(_assets.FontDisplay, StudioMetadata.AttributionId, new Vector2(credBox.X + 20f, credBox.Y + 46f), 19f, 1.1f, LontarPucat);
            Raylib.DrawTextEx(_assets.FontDisplay, StudioMetadata.AttributionEn, new Vector2(credBox.X + 20f, credBox.Y + 72f), 16f, 1.0f, SinarGaib);
            DrawWrappedText(_assets.FontDisplay,
                "Franchise: I. Legends of Batavia (2085) • II. Wrath of the South Sea • III. Rise of Majapahit • IV. The Lost Kingdom of Sriwijaya • V. Borneo Darkness.",
                new Vector2(credBox.X + 20f, credBox.Y + 104f), credBox.Width - 40f, 14.5f, 3.5f, KuninganPusaka);
            DrawWrappedText(_assets.FontDisplay,
                Loc.Pick(
                    "Engine: .NET 10 + C# 14 + Raylib-cs + Zero-GC SoA ECS (33.7 us / 0 B) + BepuPhysics v2 + GLSL 330 Triplanar PBR/HDR + Blender 5.2 + Rodin MCP + SignalR + LiteDB.",
                    "Engine: .NET 10 + C# 14 + Raylib-cs + Zero-GC SoA ECS (33.7 us / 0 B) + BepuPhysics v2 + GLSL 330 Triplanar PBR/HDR + Blender 5.2 + Rodin MCP + SignalR + LiteDB."),
                new Vector2(credBox.X + 20f, credBox.Y + 162f), credBox.Width - 40f, 13.5f, 3f, AbuMerapi);
        }
        else if (CodexTab == 1)
        {
            // Live LiteDB Leaderboard Table!
            Rectangle lbBox = new(main.X + 20f, contentY, main.Width - 40f, contentH);
            Raylib.DrawRectangleRounded(lbBox, 0.06f, 6, new Color(12, 16, 24, 236));
            Raylib.DrawRectangleRoundedLinesEx(lbBox, 0.06f, 6, 1.4f, SinarGaib);
            Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("PAPAN SKOR JAWARA BATAVIA (LITEDB / SIGNALR)", "BATAVIA CHAMPION LEADERBOARD (LITEDB / SIGNALR)"),
                new Vector2(lbBox.X + 22f, lbBox.Y + 18f), 24f, 1.3f, KuninganPusaka);

            var rows = _saveRepo.GetTopScores(10).ToList();
            if (rows.Count == 0)
            {
                rows =
                [
                    new("seed1", "Si Pitung (Batavia)", GameModeKind.Campaign, ArenaId.CandiBorobudur, 148500, 3, 24, 14, DateTime.UtcNow),
                    new("seed2", "Bang Ji'ih (Rawa Belong)", GameModeKind.HordeCoop, ArenaId.KotaTuaBatavia, 112400, 8, 19, 11, DateTime.UtcNow),
                    new("seed3", "Ariana Mischa (Syubadubin)", GameModeKind.BossRush, ArenaId.CandiBorobudur, 98200, 5, 16, 9, DateTime.UtcNow),
                ];
            }

            Raylib.DrawTextEx(_assets.FontMono, "RANK   CALLSIGN                  MODE          REALM                     SCORE       GLORY   SPIRITS",
                new Vector2(lbBox.X + 22f, lbBox.Y + 62f), 14.5f, 1f, SinarGaib);
            Raylib.DrawLineEx(new Vector2(lbBox.X + 22f, lbBox.Y + 86f), new Vector2(lbBox.X + lbBox.Width - 22f, lbBox.Y + 86f), 1.2f, new Color(28, 229, 208, 110));

            for (int i = 0; i < Math.Min(10, rows.Count); i++)
            {
                var r = rows[i];
                float ry = lbBox.Y + 98f + i * 44f;
                if (i % 2 == 0)
                    Raylib.DrawRectangleRounded(new Rectangle(lbBox.X + 18f, ry - 4f, lbBox.Width - 36f, 36f), 0.25f, 4, new Color(255, 255, 255, 10));
                string line = $"#{i + 1,-5} {r.PlayerName,-25} {r.Mode,-13} {Loc.ArenaName(r.Arena),-25} {r.Score,9:N0}   {r.GloryKills,5}   {r.SpiritsCaptured,7}";
                Raylib.DrawTextEx(_assets.FontMono, line, new Vector2(lbBox.X + 22f, ry + 5f), 15f, 0.9f, i == 0 ? KuninganPusaka : LontarPucat);
            }
        }
        else
        {
            // Expanded Franchise Roadmap & Full Studio Credits
            float halfW = (main.Width - 54f) * 0.5f;
            Rectangle fBox = new(main.X + 20f, contentY, halfW, contentH);
            Raylib.DrawRectangleRounded(fBox, 0.06f, 6, new Color(14, 18, 26, 236));
            Raylib.DrawRectangleRoundedLinesEx(fBox, 0.06f, 6, 1.4f, SinarGaib);
            Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("SEMESTA FRANCHISE SI PITUNG (5 BABAK)", "SI PITUNG MYTHPUNK FRANCHISE (5 CHAPTERS)"),
                new Vector2(fBox.X + 22f, fBox.Y + 18f), 22f, 1.2f, SinarGaib);

            (string title, string desc)[] chapters =
            [
                ("I. Si Pitung: Legends of Batavia (2085)", Loc.Pick("Rilis Inti — Invasi Nusantara Corp di Jakarta hingga puncak Candi Borobudur.", "Core Release — Nusantara Corp breach from Hellfire Jakarta to Borobudur Summit.")),
                ("II. Si Pitung: Wrath of the South Sea", Loc.Pick("Ekspansi Samudra — Kerajaan bawah laut & armada naga giok Laut Selatan.", "Ocean Expansion — Sunken kingdoms and emerald dragon armadas of the South Sea.")),
                ("III. Si Pitung: Rise of Majapahit", Loc.Pick("Babak Lintas Waktu — Meriam Cetbang purba & kebangkitan ksatria Wilwatikta.", "Time-Rift Saga — Ancient Cetbang siege warfare and Wilwatikta cyber-paladins.")),
                ("IV. Si Pitung: The Lost Kingdom of Sriwijaya", Loc.Pick("Benteng Sungai Musi — Relik maritim emas & armada hantu Nusantara.", "Musi Fortress — Golden maritime relics and spectral archipelago armadas.")),
                ("V. Si Pitung: Borneo Darkness", Loc.Pick("Kegelapan Kalimantan — Sihir purba rimba & penguasa dimensi gelap.", "Borneo Darkness — Primordial rainforest sorcery and shadow realm overlords.")),
            ];
            for (int i = 0; i < chapters.Length; i++)
            {
                float cy = fBox.Y + 62f + i * 94f;
                Raylib.DrawTextEx(_assets.FontSerif, chapters[i].title, new Vector2(fBox.X + 22f, cy), 18f, 1f, i == 0 ? KuninganPusaka : LontarPucat);
                DrawWrappedText(_assets.FontDisplay, chapters[i].desc, new Vector2(fBox.X + 22f, cy + 26f), fBox.Width - 44f, 14.5f, 3f, AbuMerapi);
            }

            Rectangle cBox = new(fBox.X + fBox.Width + 14f, contentY, halfW, contentH);
            Raylib.DrawRectangleRounded(cBox, 0.06f, 6, new Color(22, 18, 16, 238));
            Raylib.DrawRectangleRoundedLinesEx(cBox, 0.06f, 6, 1.8f, KuninganPusaka);
            Raylib.DrawTextEx(_assets.FontSerif, "SYUBADUBIN STUDIOS", new Vector2(cBox.X + 24f, cBox.Y + 22f), 32f, 2f, KuninganPusaka);
            Raylib.DrawTextEx(_assets.FontDisplay, StudioMetadata.AttributionId, new Vector2(cBox.X + 24f, cBox.Y + 66f), 21f, 1.1f, LontarPucat);
            Raylib.DrawTextEx(_assets.FontDisplay, StudioMetadata.AttributionEn, new Vector2(cBox.X + 24f, cBox.Y + 96f), 18f, 1.0f, SinarGaib);
            DrawWrappedText(_assets.FontDisplay,
                Loc.Pick(
                    "Direkayasa dengan .NET 10, C# 14, Raylib-cs, BepuPhysics v2, Zero-GC SoA ECS (33,72 us / 0 B), Custom GLSL 330 Forward+ Triplanar PBR, 16x Anisotropic Filtering, Kawase HDR Bloom & ACES Filmic Tonemapping, Blender 5.2 MCP (24 model 3D .glb + skeletal rigging), Rodin GPT Image Flare (12 karya 2D), Gamelan-Metal 44.1 kHz Adaptive DSP, ASP.NET Core 10 SignalR Co-op Server, Serilog, OpenTelemetry, dan LiteDB.",
                    "Engineered with .NET 10, C# 14, Raylib-cs, BepuPhysics v2, Zero-GC SoA ECS (33.72 us / 0 B), Custom GLSL 330 Forward+ Triplanar PBR, 16x Anisotropic Filtering, Kawase HDR Bloom & ACES Filmic Tonemapping, Blender 5.2 MCP (24 3D .glb models + skeletal rigging), Rodin GPT Image Flare (12 2D artworks), Gamelan-Metal 44.1 kHz Adaptive DSP, ASP.NET Core 10 SignalR Co-op Server, Serilog, OpenTelemetry, and LiteDB."),
                new Vector2(cBox.X + 24f, cBox.Y + 144f), cBox.Width - 48f, 16f, 5f, AbuMerapi);
        }

        DrawStudioFooter(sw, sh);
    }

    // =========================================================================
    // 5. STUDIO SETTINGS SCREEN (AUDIO, GRAPHICS, FOV, SENSITIVITY, LANGUAGE)
    // =========================================================================
    public void DrawSettings(int sw, int sh, MythpunkWorldRenderer renderer)
    {
        DrawTopFloatingNav(sw, out _);
        float marginX = MathF.Max(36f, sw * 0.04f);
        var prof = _saveRepo.Profile;

        float leftW = (sw - marginX * 2f - 18f) * 0.55f;
        Rectangle left = new(marginX, 82f, leftW, sh - 142f);
        DrawPusakaPanel(left, KuninganPusaka, 0.94f);

        DrawEyebrowBadge(new Vector2(left.X + 22f, left.Y + 18f), Loc.Pick("KONFIGURASI SISTEM", "SYSTEM CONFIGURATION"), SinarGaib);
        Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("PENGATURAN AUDIO, GRAFIS & KENDALI", "AUDIO, GRAPHICS & CONTROLS"), new Vector2(left.X + 22f, left.Y + 50f), 26f, 1.3f, LontarPucat);

        float sy = left.Y + 106f;
        float rowW = left.Width - 44f;

        float masterVol = prof.MasterVolume;
        if (DrawSliderRow(new Rectangle(left.X + 22f, sy, rowW, 56f), Loc.Pick("VOLUME UTAMA (MASTER)", "MASTER VOLUME"),
            ref masterVol, 0f, 1f, $"{(int)(masterVol * 100)}%", KuninganPusaka))
        {
            prof.MasterVolume = masterVol;
            _assets.MasterVolume = masterVol;
            _saveRepo.SaveProfile();
        }
        float musicVol = prof.MusicVolume;
        if (DrawSliderRow(new Rectangle(left.X + 22f, sy + 68f, rowW, 56f), Loc.Pick("MUSIK GAMELAN-METAL", "GAMELAN-METAL MUSIC"),
            ref musicVol, 0f, 1f, $"{(int)(musicVol * 100)}%", SinarGaib))
        {
            prof.MusicVolume = musicVol;
            _assets.MusicVolume = musicVol;
            _saveRepo.SaveProfile();
        }
        float fovVal = prof.FieldOfView;
        if (DrawSliderRow(new Rectangle(left.X + 22f, sy + 136f, rowW, 56f), Loc.Pick("BIDANG PANDANG (FOV)", "CAMERA FIELD OF VIEW"),
            ref fovVal, 68f, 102f, $"{(int)fovVal} deg", GiokSakti))
        {
            prof.FieldOfView = fovVal;
            _saveRepo.SaveProfile();
        }
        float sensNorm = (prof.MouseSensitivity - 0.0008f) / (0.006f - 0.0008f);
        if (DrawSliderRow(new Rectangle(left.X + 22f, sy + 204f, rowW, 56f), Loc.Pick("SENSITIVITAS MOUSE", "MOUSE SENSITIVITY"),
            ref sensNorm, 0f, 1f, $"{(int)(sensNorm * 100)}%", BaraNaga))
        {
            prof.MouseSensitivity = 0.0008f + sensNorm * (0.006f - 0.0008f);
            _saveRepo.SaveProfile();
        }

        // Toggle Buttons Row
        float ty = sy + 282f;
        float halfBtn = (rowW - 14f) * 0.5f;
        if (DrawIslandButton(new Rectangle(left.X + 22f, ty, halfBtn, 54f),
            Loc.Pick("HDR BLOOM & POSTFX: ", "HDR BLOOM & POSTFX: ") + (renderer.PostProcessingEnabled ? "ON" : "OFF"),
            Loc.Pick("Kawase Bloom + ACES Filmic [F4]", "Kawase Bloom + ACES Filmic [F4]"), SinarGaib))
        {
            renderer.PostProcessingEnabled = !renderer.PostProcessingEnabled;
            prof.PostProcessingEnabled = renderer.PostProcessingEnabled;
            _saveRepo.SaveProfile();
        }
        if (DrawIslandButton(new Rectangle(left.X + 36f + halfBtn, ty, halfBtn, 54f),
            Loc.Pick("PROFILER ENGINE [F3]: ", "ENGINE PROFILER [F3]: ") + (ShowTacticalProfiler ? "ON" : "OFF"),
            Loc.Pick("Tampilkan FPS & Zero-GC HUD", "Display FPS & Zero-GC Telemetry"), KuninganPusaka))
        {
            ShowTacticalProfiler = !ShowTacticalProfiler;
        }

        if (DrawIslandButton(new Rectangle(left.X + 22f, ty + 68f, rowW, 52f),
            Loc.Pick("BAHASA APLIKASI: BAHASA INDONESIA", "APPLICATION LANGUAGE: ENGLISH"),
            Loc.Pick("Klik atau tekan [L] kapan saja untuk berganti ID / EN", "Click or press [L] anytime to hot-swap ID / EN"),
            KuninganPusaka, primary: true))
        {
            ToggleLanguage();
        }

        // Right Panel: Complete Tactical Controls Reference Card
        float rightX = left.X + left.Width + 18f;
        float rightW = sw - marginX - rightX;
        Rectangle right = new(rightX, 82f, rightW, sh - 142f);
        DrawPusakaPanel(right, SinarGaib, 0.94f);
        Raylib.DrawTextEx(_assets.FontSerif, Loc.Pick("PANDUAN KENDALI SILAT", "SILAT CONTROLS REFERENCE"), new Vector2(right.X + 22f, right.Y + 20f), 25f, 1.3f, SinarGaib);

        (string Key, string Act)[] binds = SiPitung.Game.Platform.GameInput.TouchMode ?
        [
            (Loc.Pick("JOYSTICK KIRI", "LEFT STICK"), Loc.Pick("Langkah Silat 360° (sentuh di mana saja, kiri)", "360° Silat movement (touch anywhere, left)")),
            (Loc.Pick("GESER KANAN", "RIGHT DRAG"), Loc.Pick("Membidik / Putar Kamera", "Aim / Turn Camera")),
            (Loc.Pick("TEMBAK", "FIRE"), Loc.Pick("Tahan untuk menembak, geser untuk membidik", "Hold to fire, drag to aim")),
            ("ALT", Loc.Pick("9 Jurus Alt-Fire Unik", "9 Unique Alt-Fires")),
            (Loc.Pick("LOMPAT", "JUMP"), Loc.Pick("Lompat & Lompat Ganda Udara (2x)", "Jump & Aerial Double-Jump (2x)")),
            (Loc.Pick("DASH / SAPU", "DASH / SLIDE"), Loc.Pick("Langkah Kilat / Sapu Tanah", "Lightning Dash / Combat Slide")),
            (Loc.Pick("PANEL SENJATA", "WEAPON PANEL"), Loc.Pick("Ketuk angka = ganti senjata, ketuk panel = Roda Senjata", "Tap a number to swap, tap panel = Weapon Wheel")),
            (Loc.Pick("TANGKIS", "PARRY"), Loc.Pick("Tangkis Pusaka (Pantul Bola Api 4x!)", "Gamelan Sonic Parry (Reflect 4x!)")),
            (Loc.Pick("RANTAI", "HOOK"), Loc.Pick("Rantai Sabuk Betawi (Meathook Grapple)", "Sabuk Chain Meathook Grapple")),
            ("GLORY", Loc.Pick("Glory Kill Musuh Terhuyung (+Nyawa)", "Glory Kill Staggered Demon (+HP)")),
            (Loc.Pick("ROH", "SPIRIT"), Loc.Pick("Tangkap Roh Sekarat (+Amunisi & Kristal)", "Spirit Capture Weakened Foe (+Ammo)")),
            ("K1 / K2 / II", Loc.Pick("Jurus Roh Khodam 1 & 2 / Jeda (Tombol Kembali)", "Roh Khodam 1 & 2 / Pause (Back button)")),
        ] :
        [
            ("W A S D + Mouse", Loc.Pick("Langkah Silat 360° & Membidik", "360° Silat Strafe & Aim")),
            ("Space (2x)", Loc.Pick("Lompat & Lompat Ganda Udara", "Jump & Aerial Double-Jump")),
            ("Shift / Ctrl", Loc.Pick("Langkah Kilat (Dash) / Sapu Tanah (Slide)", "Lightning Dash / Combat Slide")),
            ("LMB / RMB", Loc.Pick("Serangan Utama / 9 Jurus Alt-Fire Unik", "Primary Fire / 9 Unique Alt-Fires")),
            ("TAB / MMB", Loc.Pick("Buka Roda Senjata Pusaka (Gerak Lambat)", "Open Radial Weapon Wheel (Slow-Mo)")),
            ("1 - 9 / Wheel", Loc.Pick("Pilih Instan 9 Senjata Pusaka Nusantara", "Instant Hot-Swap 9 Pusaka Arms")),
            ("Q", Loc.Pick("Tangkis Pusaka (Pantul Bola Api 4x!)", "Gamelan Sonic Parry (Reflect 4x!)")),
            ("F", Loc.Pick("Rantai Sabuk Betawi (Meathook Grapple)", "Sabuk Chain Meathook Grapple")),
            ("G / V", Loc.Pick("Glory Kill Musuh Terhuyung (+Nyawa)", "Glory Kill Staggered Demon (+HP)")),
            ("E", Loc.Pick("Tangkap Roh Sekarat (+Amunisi & Kristal)", "Spirit Capture Weakened Foe (+Ammo)")),
            ("Z / X", Loc.Pick("Aktifkan Jurus Roh Khodam 1 & 2", "Unleash Equipped Roh Khodam 1 & 2")),
            ("F3 / F4 / F12", Loc.Pick("Profiler / Toggle HDR / Screenshot", "Profiler / Toggle HDR / Screenshot")),
        ];
        for (int i = 0; i < binds.Length; i++)
        {
            float by = right.Y + 66f + i * 44f;
            Rectangle badge = new(right.X + 22f, by, 148f, 32f);
            Raylib.DrawRectangleRounded(badge, 0.35f, 6, new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)32));
            Raylib.DrawRectangleRoundedLinesEx(badge, 0.35f, 6, 1f, new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)130));
            Raylib.DrawTextEx(_assets.FontMono, binds[i].Key, new Vector2(badge.X + 10f, badge.Y + 8f), 14f, 0.8f, KuninganPusaka);
            Raylib.DrawTextEx(_assets.FontDisplay, binds[i].Act, new Vector2(badge.X + badge.Width + 14f, by + 7f), 15.5f, 0.9f, LontarPucat);
        }

        DrawStudioFooter(sw, sh);
    }

    private bool DrawSliderRow(Rectangle r, string label, ref float value, float min, float max, string readout, Color accent)
    {
        bool changed = false;
        Raylib.DrawRectangleRounded(r, 0.2f, 6, new Color(255, 255, 255, 10));
        Raylib.DrawRectangleRoundedLinesEx(r, 0.2f, 6, 1f, new Color(accent.R, accent.G, accent.B, (byte)75));

        Raylib.DrawTextEx(_assets.FontDisplay, label, new Vector2(r.X + 14f, r.Y + 8f), 14.5f, 1.1f, LontarPucat);
        float rw = Raylib.MeasureTextEx(_assets.FontMono, readout, 16f, 1f).X;
        Raylib.DrawTextEx(_assets.FontMono, readout, new Vector2(r.X + r.Width - rw - 14f, r.Y + 8f), 16f, 1f, accent);

        Rectangle track = new(r.X + 14f, r.Y + 34f, r.Width - 28f, 12f);
        Raylib.DrawRectangleRounded(track, 0.8f, 6, new Color(255, 255, 255, 22));
        float ratio = Math.Clamp((value - min) / MathF.Max(0.0001f, max - min), 0f, 1f);
        Raylib.DrawRectangleRounded(new Rectangle(track.X, track.Y, MathF.Max(10f, track.Width * ratio), track.Height), 0.8f, 6, accent);
        Raylib.DrawCircleV(new Vector2(track.X + track.Width * ratio, track.Y + track.Height * 0.5f), 8f, LontarPucat);

        Vector2 m = Raylib.GetMousePosition();
        Rectangle hit = new(track.X - 6f, track.Y - 8f, track.Width + 12f, track.Height + 16f);
        if (Raylib.IsMouseButtonDown(MouseButton.Left) && Raylib.CheckCollisionPointRec(m, hit))
        {
            float nextRatio = Math.Clamp((m.X - track.X) / track.Width, 0f, 1f);
            float nextVal = min + nextRatio * (max - min);
            if (MathF.Abs(nextVal - value) > 0.0001f)
            {
                value = nextVal;
                changed = true;
            }
        }
        return changed;
    }

    // =========================================================================
    // 6. DIEGETIC COMBAT HUD + 9 UNIQUE RETICLES + WEAPON WHEEL + MATCH SUMMARY
    // =========================================================================
    public void DrawCombatHud(CombatSession session, Camera3D cam, int sw, int sh)
    {
        // 3D-Projected Floating Enemy Health & Stagger Bars (and final-straggler locator when <= 3 hostiles remain!)
        var eMasks = session.World.Masks;
        var eTransforms = session.World.Transforms;
        var eHealths = session.World.Healths;
        Vector3 camFwd = Vector3.Normalize(cam.Target - cam.Position);
        bool showLastHostileMarkers = session.AliveEnemiesCount is > 0 and <= 3;
        for (int i = 0; i < eMasks.Length; i++)
        {
            if ((eMasks[i] & SiPitung.Engine.Ecs.ComponentMask.Enemy) == 0 || (eMasks[i] & SiPitung.Engine.Ecs.ComponentMask.Boss) != 0)
                continue;
            ref readonly var hp = ref eHealths[i];
            if (hp.Current <= 0f || (!showLastHostileMarkers && hp.Current >= hp.Max * 0.99f && !hp.IsGloryKillable))
                continue;
            Vector3 headWorld = eTransforms[i].Position + new Vector3(0f, eTransforms[i].Height + 0.45f, 0f);
            Vector3 toHead = headWorld - cam.Position;
            if (Vector3.Dot(toHead, camFwd) <= 0.5f || (!showLastHostileMarkers && toHead.LengthSquared() > 1600f))
                continue;
            Vector2 sp = Raylib.GetWorldToScreen(headWorld, cam);
            if (sp.X < 40 || sp.X > sw - 40 || sp.Y < 40 || sp.Y > sh - 40)
                continue;

            float barW = 68f;
            Rectangle bg = new(sp.X - barW * 0.5f, sp.Y - 12f, barW, 8f);
            Raylib.DrawRectangleRounded(bg, 0.5f, 4, new Color(8, 10, 16, 210));
            Color fillCol = hp.IsGloryKillable ? KuninganPusaka : (hp.IsCapturable ? SinarGaib : BaraNaga);
            Raylib.DrawRectangleRounded(new Rectangle(bg.X + 1f, bg.Y + 1f, (bg.Width - 2f) * Math.Clamp(hp.Current / hp.Max, 0f, 1f), bg.Height - 2f), 0.5f, 4, fillCol);
            Raylib.DrawRectangleRoundedLinesEx(bg, 0.5f, 4, 1f, fillCol);
            if (showLastHostileMarkers)
                DrawDiamond(new Vector2(sp.X, sp.Y - 22f), 5.5f, KuninganPusaka);
        }

        var popups = session.Popups;
        for (int i = 0; i < popups.Length; i++)
        {
            if (!popups[i].Active) continue;
            Vector2 sp = Raylib.GetWorldToScreen(popups[i].WorldPos, cam);
            if (sp.X > 20 && sp.X < sw - 20 && sp.Y > 20 && sp.Y < sh - 20)
            {
                Raylib.DrawTextEx(_assets.FontMono, popups[i].Text, sp, 22f, 1f, popups[i].Color);
            }
        }

        // Top-Left: Quest Objectives, Arena Wave & Live Remaining Hostiles Counter
        float questH = 46f + session.Quests.Objectives.Count * 21f + (session.CompanionActive ? 24f : 4f);
        Rectangle questBox = new(24f, 20f, 405f, questH);
        DrawPusakaPanel(questBox, KuninganPusaka, 0.82f);
        string waveHdr = $"{Loc.ArenaName(session.CurrentArena)}  •  {Loc.Pick("GEL", "WAVE")} {session.CurrentWave}/{session.TotalWavesInArena}";
        Raylib.DrawTextEx(_assets.FontDisplay, waveHdr, new Vector2(questBox.X + 16f, questBox.Y + 12f), 14.5f, 1.0f, KuninganPusaka);

        string remBadge = $"{Loc.Pick("MUSUH", "FOES")}: {session.AliveEnemiesCount}";
        Color remCol = session.AliveEnemiesCount <= 2 ? GiokSakti : BaraNaga;
        float remW = Raylib.MeasureTextEx(_assets.FontMono, remBadge, 14f, 0.8f).X;
        Raylib.DrawTextEx(_assets.FontMono, remBadge, new Vector2(questBox.X + questBox.Width - remW - 14f, questBox.Y + 12f), 14f, 0.8f, remCol);

        float qy = questBox.Y + 38f;
        foreach (var q in session.Quests.Objectives)
        {
            Color qc = q.Completed ? GiokSakti : LontarPucat;
            DrawDiamond(new Vector2(questBox.X + 21f, qy + 7f), 4f, qc);
            Raylib.DrawTextEx(_assets.FontDisplay, $"{Loc.Pick(q.TitleId, q.TitleEn)} ({q.CurrentProgress}/{q.TargetProgress})",
                new Vector2(questBox.X + 32f, qy), 13.5f, 0.9f, qc);
            qy += 21f;
        }
        if (session.CompanionActive)
        {
            DrawDiamond(new Vector2(questBox.X + 21f, questBox.Y + questBox.Height - 15f), 4f, SinarGaib);
            Raylib.DrawTextEx(_assets.FontDisplay, session.CoopStatusLabel, new Vector2(questBox.X + 32f, questBox.Y + questBox.Height - 22f), 13f, 0.9f, SinarGaib);
        }

        // Top-Center: Monumental Multi-Phase Boss Health Bar
        if (session.TryGetActiveBoss(out BossKind activeBoss, out float bossHp, out int bossPhase))
        {
            float bossW = MathF.Min(600f, sw - 780f);
            Rectangle bossPanel = new((sw - bossW) * 0.5f, 20f, bossW, 68f);
            DrawPusakaPanel(bossPanel, BaraNaga, 0.90f);
            string bTitle = $"{Loc.BossName(activeBoss)}   —   {Loc.Pick("FASE", "PHASE")} {bossPhase}/3";
            Raylib.DrawTextEx(_assets.FontSerif, bTitle, new Vector2(bossPanel.X + 20f, bossPanel.Y + 10f), 19f, 1.3f, LontarPucat);

            Rectangle barBg = new(bossPanel.X + 20f, bossPanel.Y + 38f, bossPanel.Width - 40f, 16f);
            Raylib.DrawRectangleRounded(barBg, 0.5f, 6, new Color(40, 12, 12, 220));
            Raylib.DrawRectangleRounded(new Rectangle(barBg.X, barBg.Y, barBg.Width * bossHp, barBg.Height), 0.5f, 6, BaraNaga);
            Raylib.DrawLineEx(new Vector2(barBg.X + barBg.Width * 0.35f, barBg.Y - 2f), new Vector2(barBg.X + barBg.Width * 0.35f, barBg.Y + 18f), 2f, KuninganPusaka);
            Raylib.DrawLineEx(new Vector2(barBg.X + barBg.Width * 0.68f, barBg.Y - 2f), new Vector2(barBg.X + barBg.Width * 0.68f, barBg.Y + 18f), 2f, KuninganPusaka);
        }

        // Top-Right: AMUK JAWARA Style Rank & Score Module
        Rectangle styleBox = new(sw - 334f, 20f, 310f, 102f);
        Color rankCol = session.CurrentRank switch
        {
            StyleRank.LegendaBatavia => BaraNaga,
            StyleRank.Keramat => KuninganPusaka,
            StyleRank.Pendekar => SinarGaib,
            StyleRank.Jawara => GiokSakti,
            _ => AbuMerapi
        };
        DrawPusakaPanel(styleBox, rankCol, 0.86f);
        Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick("AMUK JAWARA", "SILAT STYLE RANK"), new Vector2(styleBox.X + 16f, styleBox.Y + 10f), 13f, 1.8f, AbuMerapi);
        Raylib.DrawTextEx(_assets.FontSerif, Loc.RankLabel(session.CurrentRank), new Vector2(styleBox.X + 16f, styleBox.Y + 26f), 22f, 1.2f, rankCol);
        Rectangle sBar = new(styleBox.X + 16f, styleBox.Y + 54f, styleBox.Width - 32f, 8f);
        Raylib.DrawRectangleRounded(sBar, 0.8f, 4, new Color(255, 255, 255, 25));
        Raylib.DrawRectangleRounded(new Rectangle(sBar.X, sBar.Y, sBar.Width * (session.StylePoints / 100f), sBar.Height), 0.8f, 4, rankCol);
        Raylib.DrawTextEx(_assets.FontMono, $"SCORE {session.Score:D7}  |  {_saveRepo.Profile.GobogCoins}G",
            new Vector2(styleBox.X + 16f, styleBox.Y + 70f), 16.5f, 1.0f, LontarPucat);

        // Center Announcement Banner
        if (session.BannerTimer > 0f && !string.IsNullOrEmpty(session.BannerAnnouncement))
        {
            Vector2 bSz = Raylib.MeasureTextEx(_assets.FontSerif, session.BannerAnnouncement, 28f, 1.6f);
            Rectangle bPill = new((sw - bSz.X) * 0.5f - 28f, 100f, bSz.X + 56f, 44f);
            Raylib.DrawRectangleRounded(bPill, 0.8f, 8, new Color(12, 10, 16, 222));
            Raylib.DrawRectangleRoundedLinesEx(bPill, 0.8f, 8, 1.6f, KuninganPusaka);
            Raylib.DrawTextEx(_assets.FontSerif, session.BannerAnnouncement, new Vector2(bPill.X + 28f, bPill.Y + 9f), 28f, 1.6f, KuninganPusaka);
        }

        // Top-Right below Style Rank: KOMPAS CAKRA NUSANTARA (Live 3D Arena Tactical Radar!)
        DrawKompasCakraRadar(session, sw - 92f, 198f, 64f);

        // Tactical Kill Feed below Radar (right-aligned with crisp vertical gap below CAKRA RADAR label)
        var kf = session.KillFeed;
        float kfy = 288f;
        for (int k = 0; k < kf.Length; k++)
        {
            if (kf[k].Timer <= 0f || string.IsNullOrEmpty(kf[k].Text)) continue;
            float kw = Raylib.MeasureTextEx(_assets.FontDisplay, kf[k].Text, 14f, 0.9f).X + 20f;
            Rectangle kr = new(sw - 24f - kw, kfy, kw, 24f);
            byte alpha = (byte)(Math.Clamp(kf[k].Timer, 0f, 1f) * 215f);
            Raylib.DrawRectangleRounded(kr, 0.6f, 6, new Color((byte)10, (byte)12, (byte)18, alpha));
            Raylib.DrawRectangleRoundedLinesEx(kr, 0.6f, 6, 1f, new Color(kf[k].Color.R, kf[k].Color.G, kf[k].Color.B, alpha));
            Raylib.DrawTextEx(_assets.FontDisplay, kf[k].Text, new Vector2(kr.X + 10f, kr.Y + 5f), 14f, 0.9f, new Color(kf[k].Color.R, kf[k].Color.G, kf[k].Color.B, (byte)Math.Min(255, alpha + 40)));
            kfy += 28f;
        }

        // Dynamic Per-Weapon Unique Reticle + Hitmarker X + Directional Damage Arc + Contextual Prompt!
        if (!session.WeaponWheelOpen)
        {
            DrawUniqueWeaponReticle(session, sw * 0.5f, sh * 0.5f);

            // Crisp Tactical Hitmarker X
            if (session.HitmarkerTimer > 0f)
            {
                Color hmCol = session.HitmarkerIsKill ? BaraNaga : LontarPucat;
                float cx = sw * 0.5f, cy = sh * 0.5f;
                float o1 = 5f, o2 = session.HitmarkerIsKill ? 15f : 12f;
                Raylib.DrawLineEx(new Vector2(cx - o2, cy - o2), new Vector2(cx - o1, cy - o1), 2.4f, hmCol);
                Raylib.DrawLineEx(new Vector2(cx + o1, cy - o1), new Vector2(cx + o2, cy - o2), 2.4f, hmCol);
                Raylib.DrawLineEx(new Vector2(cx - o2, cy + o2), new Vector2(cx - o1, cy + o1), 2.4f, hmCol);
                Raylib.DrawLineEx(new Vector2(cx + o1, cy + o1), new Vector2(cx + o2, cy + o2), 2.4f, hmCol);
            }

            // Directional Damage Indicator Arc around screen center!
            if (session.DamageDirTimer > 0f)
            {
                float rel = session.LastDamageYawRad - session.Yaw;
                float angDeg = rel * (180f / MathF.PI) - 90f;
                byte a = (byte)(Math.Clamp(session.DamageDirTimer / 0.75f, 0f, 1f) * 230f);
                Raylib.DrawRing(new Vector2(sw * 0.5f, sh * 0.5f), 58f, 68f, angDeg - 22f, angDeg + 22f, 10, new Color((byte)232, (byte)53, (byte)37, a));
            }

            if (!string.IsNullOrEmpty(session.AimPromptText))
            {
                Vector2 psz = Raylib.MeasureTextEx(_assets.FontDisplay, session.AimPromptText, 16f, 1.2f);
                Rectangle pr = new(sw * 0.5f - psz.X * 0.5f - 14f, sh * 0.5f + 36f, psz.X + 28f, 28f);
                Raylib.DrawRectangleRounded(pr, 0.8f, 6, new Color(10, 12, 18, 220));
                Raylib.DrawRectangleRoundedLinesEx(pr, 0.8f, 6, 1.4f, session.AimPromptColor);
                Raylib.DrawTextEx(_assets.FontDisplay, session.AimPromptText, new Vector2(pr.X + 14f, pr.Y + 6f), 16f, 1.2f, session.AimPromptColor);
            }
        }

        // Mission Lore Briefing Transmission Strip at start of realm
        if (session.MissionBriefingTimer > 0f && !session.ArenaCleared && !session.PlayerDefeated)
        {
            string lore = MythpunkCatalog.GetLoreBriefing(session.CurrentArena);
            float bw = MathF.Min(760f, sw - 920f);
            if (bw >= 340f)
            {
                Rectangle lb = new((sw - bw) * 0.5f, sh - 122f, bw, 86f);
                DrawPusakaPanel(lb, SinarGaib, 0.84f);
                DrawWrappedText(_assets.FontDisplay, lore, new Vector2(lb.X + 18f, lb.Y + 14f), lb.Width - 36f, 14.5f, 3f, LontarPucat);
            }
        }

        // Bottom-Left: Kanuragan Vitality, Batik Shield, Dash & Parry Visor Module
        Rectangle vitBox = new(24f, sh - 144f, 405f, 118f);
        DrawPusakaPanel(vitBox, GiokSakti, 0.88f);

        Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick("NYAWA PENDEKAR", "VITALITY"), new Vector2(vitBox.X + 18f, vitBox.Y + 14f), 14f, 1.4f, GiokSakti);
        Raylib.DrawTextEx(_assets.FontMono, $"{(int)MathF.Ceiling(session.Health)}", new Vector2(vitBox.X + 170f, vitBox.Y + 8f), 26f, 1f, LontarPucat);
        Rectangle hpRect = new(vitBox.X + 18f, vitBox.Y + 36f, 215f, 14f);
        Raylib.DrawRectangleRounded(hpRect, 0.5f, 6, new Color(255, 255, 255, 22));
        Raylib.DrawRectangleRounded(new Rectangle(hpRect.X, hpRect.Y, hpRect.Width * Math.Clamp(session.Health / session.MaxHealth, 0f, 1f), hpRect.Height), 0.5f, 6, GiokSakti);

        Raylib.DrawTextEx(_assets.FontDisplay, Loc.Pick("PERISAI BATIK", "BATIK SHIELD"), new Vector2(vitBox.X + 18f, vitBox.Y + 58f), 14f, 1.4f, SinarGaib);
        Raylib.DrawTextEx(_assets.FontMono, $"{(int)MathF.Ceiling(session.Shield)}", new Vector2(vitBox.X + 170f, vitBox.Y + 54f), 24f, 1f, SinarGaib);
        Rectangle shRect = new(vitBox.X + 18f, vitBox.Y + 80f, 215f, 12f);
        Raylib.DrawRectangleRounded(shRect, 0.5f, 6, new Color(255, 255, 255, 22));
        Raylib.DrawRectangleRounded(new Rectangle(shRect.X, shRect.Y, shRect.Width * Math.Clamp(session.Shield / session.MaxShield, 0f, 1f), shRect.Height), 0.5f, 6, SinarGaib);

        Raylib.DrawTextEx(_assets.FontDisplay, Platform.GameInput.Hint("DASH [SHIFT]"), new Vector2(vitBox.X + 252f, vitBox.Y + 16f), 14f, 1f, KuninganPusaka);
        for (int d = 0; d < session.MaxDashCharges; d++)
        {
            Rectangle pip = new(vitBox.X + 252f + d * 38f, vitBox.Y + 36f, 32f, 14f);
            bool ready = session.DashCharges >= d + 1;
            Raylib.DrawRectangleRounded(pip, 0.5f, 4, ready ? KuninganPusaka : new Color(255, 255, 255, 28));
        }

        bool parryReady = session.ParryCooldown <= 0f;
        Raylib.DrawTextEx(_assets.FontDisplay, Platform.GameInput.Hint(parryReady ? Loc.Pick("[Q] TANGKIS SIAP", "[Q] PARRY READY") : $"[Q] {session.ParryCooldown:F1}s"),
            new Vector2(vitBox.X + 252f, vitBox.Y + 64f), 14.5f, 1f, parryReady ? KuninganPusaka : AbuMerapi);
        Raylib.DrawTextEx(_assets.FontDisplay, Platform.GameInput.Hint(Loc.Pick("[G] Glory  [E] Roh", "[G] Glory  [E] Spirit")), new Vector2(vitBox.X + 252f, vitBox.Y + 88f), 14f, 1f, BaraNaga);

        // Bottom-Right: Pusaka Arsenal, Ammo & Dual Roh Khodam Visor Module
        var wSpec = MythpunkCatalog.Weapons[(int)session.ActiveWeapon];
        Rectangle wpnBox = new(sw - 452f, sh - 144f, 428f, 118f);
        DrawPusakaPanel(wpnBox, wSpec.AccentColor, 0.88f);

        Raylib.DrawTextEx(_assets.FontSerif, Loc.WeaponName(session.ActiveWeapon).Split('(')[0].Trim(),
            new Vector2(wpnBox.X + 18f, wpnBox.Y + 14f), 24f, 1.2f, wSpec.AccentColor);

        string ammoStr = wSpec.MaxAmmo == 0 ? "INF" : $"{session.Ammo[(int)session.ActiveWeapon]:D3}";
        Raylib.DrawTextEx(_assets.FontMono, ammoStr, new Vector2(wpnBox.X + wpnBox.Width - 110f, wpnBox.Y + 10f), 40f, 1.4f, LontarPucat);

        for (int w = 0; w < 9; w++)
        {
            Rectangle slot = new(wpnBox.X + 18f + w * 30f, wpnBox.Y + 48f, 26f, 22f);
            bool cur = (int)session.ActiveWeapon == w;
            Raylib.DrawRectangleRounded(slot, 0.3f, 4, cur ? MythpunkCatalog.Weapons[w].AccentColor : new Color(255, 255, 255, 20));
            Raylib.DrawTextEx(_assets.FontMono, $"{w + 1}", new Vector2(slot.X + 8f, slot.Y + 3f), 15f, 1f, cur ? new Color(10, 10, 14, 255) : AbuMerapi);
        }

        string k1 = session.KhodamCooldown1 <= 0f ? Loc.Pick("[Z] KHODAM 1 SIAP", "[Z] KHODAM 1 RDY") : $"[Z] {session.KhodamCooldown1:F1}s";
        if (Platform.GameInput.TouchMode) k1 = (session.KhodamCooldown1 <= 0f ? "K1 " + Loc.Pick("SIAP", "RDY") : $"K1 {session.KhodamCooldown1:F1}s");
        string k2 = session.KhodamCooldown2 <= 0f ? Loc.Pick("[X] KHODAM 2 SIAP", "[X] KHODAM 2 RDY") : $"[X] {session.KhodamCooldown2:F1}s";
        if (Platform.GameInput.TouchMode) k2 = (session.KhodamCooldown2 <= 0f ? "K2 " + Loc.Pick("SIAP", "RDY") : $"K2 {session.KhodamCooldown2:F1}s");
        Raylib.DrawTextEx(_assets.FontDisplay, k1, new Vector2(wpnBox.X + 18f, wpnBox.Y + 82f), 14f, 1f, session.KhodamCooldown1 <= 0f ? SinarGaib : AbuMerapi);
        Raylib.DrawTextEx(_assets.FontDisplay, k2, new Vector2(wpnBox.X + 176f, wpnBox.Y + 82f), 14f, 1f, session.KhodamCooldown2 <= 0f ? BaraNaga : AbuMerapi);
        Raylib.DrawTextEx(_assets.FontDisplay, Platform.GameInput.Hint(Loc.Pick("[TAB] Roda", "[TAB] Wheel")), new Vector2(wpnBox.X + 330f, wpnBox.Y + 82f), 14f, 1f, KuninganPusaka);

        // Studio Watermark Micro-Tag at Bottom Center
        string micro = "Syubadubin Studios • Ariana Mischa Fadhila";
        float mw = Raylib.MeasureTextEx(_assets.FontDisplay, micro, 13f, 1.2f).X;
        Raylib.DrawTextEx(_assets.FontDisplay, micro, new Vector2((sw - mw) * 0.5f, sh - 22f), 13f, 1.2f, new Color(226, 168, 62, 185));

        // DOOM-Style Slow-Mo Radial Pusaka Weapon Wheel!
        if (session.WeaponWheelOpen)
        {
            DrawWeaponWheel(session, sw, sh);
        }
    }

    public void DrawWeaponWheel(CombatSession session, int sw, int sh)
    {
        Vector2 center = new(sw * 0.5f, sh * 0.5f);
        Vector2 mouse = SiPitung.Game.Platform.GameInput.WheelPointer(center);
        Vector2 delta = mouse - center;
        float mDist = delta.Length();
        int hoveredIdx = (int)session.ActiveWeapon;
        if (mDist > 36f && mDist < 260f)
        {
            float ang = MathF.Atan2(delta.Y, delta.X) + MathF.PI * 0.5f;
            if (ang < 0f) ang += MathF.Tau;
            hoveredIdx = (int)(ang / (MathF.Tau / 9f)) % 9;
            session.ActiveWeapon = (WeaponId)hoveredIdx;
        }

        Raylib.DrawCircleV(center, 224f, new Color(8, 10, 16, 205));
        Raylib.DrawCircleLines((int)center.X, (int)center.Y, 224f, KuninganPusaka);
        Raylib.DrawCircleLines((int)center.X, (int)center.Y, 76f, new Color(28, 229, 208, 160));

        for (int i = 0; i < 9; i++)
        {
            float a = (i / 9f) * MathF.Tau - MathF.PI * 0.5f;
            Vector2 node = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 150f;
            var spec = MythpunkCatalog.Weapons[i];
            bool sel = i == hoveredIdx;

            Raylib.DrawCircleV(node, sel ? 42f : 33f, sel ? new Color(spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B, (byte)75) : new Color(18, 22, 32, 235));
            Raylib.DrawCircleLines((int)node.X, (int)node.Y, sel ? 42f : 33f, sel ? spec.AccentColor : new Color(255, 255, 255, 55));

            string num = $"{i + 1}";
            Raylib.DrawTextEx(_assets.FontMono, num, new Vector2(node.X - 6f, node.Y - 22f), 18f, 1f, spec.AccentColor);
            string ammo = spec.MaxAmmo == 0 ? "INF" : $"{session.Ammo[i]}";
            float aw = Raylib.MeasureTextEx(_assets.FontMono, ammo, 14f, 1f).X;
            Raylib.DrawTextEx(_assets.FontMono, ammo, new Vector2(node.X - aw * 0.5f, node.Y + 4f), 14f, 1f, LontarPucat);
        }

        var activeSpec = MythpunkCatalog.Weapons[hoveredIdx];
        string title = Loc.WeaponName((WeaponId)hoveredIdx).Split('(')[0].Trim();
        float tw = Raylib.MeasureTextEx(_assets.FontSerif, title, 18f, 1f).X;
        Raylib.DrawTextEx(_assets.FontSerif, title, new Vector2(center.X - tw * 0.5f, center.Y - 14f), 18f, 1f, activeSpec.AccentColor);
        string sub = Loc.Pick("RODA PUSAKA", "PUSAKA WHEEL");
        float subw = Raylib.MeasureTextEx(_assets.FontDisplay, sub, 12f, 1.5f).X;
        Raylib.DrawTextEx(_assets.FontDisplay, sub, new Vector2(center.X - subw * 0.5f, center.Y + 12f), 12f, 1.5f, AbuMerapi);
    }

    public void DrawMatchEndOverlay(CombatSession session, int sw, int sh, Action onNextOrRetry, Action onMainMenu)
    {
        if (!session.ArenaCleared && !session.PlayerDefeated) return;

        Raylib.DrawRectangle(0, 0, sw, sh, new Color(4, 5, 9, 195));
        Color accent = session.ArenaCleared ? KuninganPusaka : BaraNaga;
        Rectangle box = new(sw * 0.5f - 340f, sh * 0.5f - 220f, 680f, 440f);
        DrawPusakaPanel(box, accent, 0.96f);

        DrawEyebrowBadge(new Vector2(box.X + 26f, box.Y + 22f),
            session.ArenaCleared ? Loc.Pick("OPERASI BERHASIL", "REALM LIBERATED") : Loc.Pick("PENDEKAR GUGUR", "PENDEKAR FALLEN"), accent);
        Raylib.DrawTextEx(_assets.FontSerif,
            session.IsFinalCampaignVictory
                ? Loc.Pick("KEMENANGAN AGUNG NUSANTARA!", "SUPREME VICTORY OF NUSANTARA!")
                : (session.ArenaCleared ? Loc.ArenaName(session.CurrentArena) + " — " + Loc.Pick("BEBAS!", "CLEARED!") : Loc.Pick("BANGKIT KEMBALI, SI PITUNG!", "RISE AGAIN, SI PITUNG!")),
            new Vector2(box.X + 26f, box.Y + 56f), 30f, 1.4f, LontarPucat);

        float pw = (box.Width - 82f) / 4f;
        DrawStatPill(new Rectangle(box.X + 26f, box.Y + 108f, pw, 78f), "SCORE", $"{session.Score:N0}", KuninganPusaka);
        DrawStatPill(new Rectangle(box.X + 36f + pw, box.Y + 108f, pw, 78f), Loc.Pick("TERTUMPAS", "SLAIN"), $"{session.MatchKills}", BaraNaga);
        DrawStatPill(new Rectangle(box.X + 46f + pw * 2f, box.Y + 108f, pw, 78f), "GLORY KILLS", $"{session.MatchGloryKills}", GiokSakti);
        DrawStatPill(new Rectangle(box.X + 56f + pw * 3f, box.Y + 108f, pw, 78f), Loc.Pick("ROH / GOBOG", "SPIRITS / G"), $"{session.MatchSpiritsCaptured} / +{session.MatchGobogEarned}", SinarGaib);

        string epilogue = session.IsFinalCampaignVictory
            ? Loc.Pick(
                "EPILOG FRANCHISE: Keris Naga Sasra kembali tersegel di puncak Candi Borobudur. Namun dari cakrawala selatan, ombak giok mulai bergelora — kisah berlanjut dalam 'Si Pitung: Wrath of the South Sea'!",
                "FRANCHISE EPILOGUE: The Keris Naga Sasra is sealed atop Borobudur. Yet across the southern horizon, emerald tides awaken — the legend continues in 'Si Pitung: Wrath of the South Sea'!")
            : Loc.Pick(
                $"Peringkat Akhir: {Loc.RankLabel(session.CurrentRank)}  •  Rekor tersimpan otomatis ke LiteDB!",
                $"Final Style Rank: {Loc.RankLabel(session.CurrentRank)}  •  Record persisted automatically to LiteDB!");
        DrawWrappedText(_assets.FontDisplay, epilogue, new Vector2(box.X + 26f, box.Y + 206f), box.Width - 52f, 16f, 4f, LontarPucat);

        float btnW = (box.Width - 66f) * 0.5f;
        if (DrawIslandButton(new Rectangle(box.X + 26f, box.Y + box.Height - 82f, btnW, 56f),
            Platform.GameInput.Hint(session.ArenaCleared ? Loc.Pick("WILAYAH BERIKUTNYA [R]", "NEXT REALM [R]") : Loc.Pick("COBA LAGI [R]", "RETRY ARENA [R]")),
            "", accent, primary: true))
        {
            onNextOrRetry();
        }
        if (DrawIslandButton(new Rectangle(box.X + 40f + btnW, box.Y + box.Height - 82f, btnW, 56f),
            Loc.Pick("MENU UTAMA", "MAIN MENU"), "", SinarGaib))
        {
            onMainMenu();
        }
    }

    /// <summary>
    /// Draws 9 distinct, weapon-specific Mythpunk crosshairs tuned to each Pusaka's tactical role!
    /// </summary>
    private void DrawUniqueWeaponReticle(CombatSession session, float cx, float cy)
    {
        var spec = MythpunkCatalog.Weapons[(int)session.ActiveWeapon];
        float spread = 10f + session.WeaponKick * 12f;
        Color col = spec.AccentColor;
        Color soft = new(col.R, col.G, col.B, (byte)195);

        switch (session.ActiveWeapon)
        {
            case WeaponId.GolokPetir:
                // Twin curved lightning slash brackets + diamond core
                DrawDiamond(new Vector2(cx, cy), 4f, LontarPucat);
                Raylib.DrawLineEx(new Vector2(cx - 16f, cy - 10f), new Vector2(cx - 22f, cy), 2.5f, col);
                Raylib.DrawLineEx(new Vector2(cx - 22f, cy), new Vector2(cx - 16f, cy + 10f), 2.5f, col);
                Raylib.DrawLineEx(new Vector2(cx + 16f, cy - 10f), new Vector2(cx + 22f, cy), 2.5f, col);
                Raylib.DrawLineEx(new Vector2(cx + 22f, cy), new Vector2(cx + 16f, cy + 10f), 2.5f, col);
                break;

            case WeaponId.BedilPitung:
                // Wide twin-barrel shotgun spread brackets!
                float r = 18f + session.WeaponKick * 14f;
                Raylib.DrawCircleV(new Vector2(cx, cy), 2.2f, LontarPucat);
                Raylib.DrawLineEx(new Vector2(cx - r, cy - 10f), new Vector2(cx - r, cy + 10f), 2.4f, col);
                Raylib.DrawLineEx(new Vector2(cx - r, cy - 10f), new Vector2(cx - r + 6f, cy - 10f), 2.4f, col);
                Raylib.DrawLineEx(new Vector2(cx - r, cy + 10f), new Vector2(cx - r + 6f, cy + 10f), 2.4f, col);
                Raylib.DrawLineEx(new Vector2(cx + r, cy - 10f), new Vector2(cx + r, cy + 10f), 2.4f, col);
                Raylib.DrawLineEx(new Vector2(cx + r, cy - 10f), new Vector2(cx + r - 6f, cy - 10f), 2.4f, col);
                Raylib.DrawLineEx(new Vector2(cx + r, cy + 10f), new Vector2(cx + r - 6f, cy + 10f), 2.4f, col);
                break;

            case WeaponId.SumpitDayak:
                // Precision Borneo neuro-dart sniper cross + rangefinder hairlines!
                Raylib.DrawCircleV(new Vector2(cx, cy), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx - 24f, cy), new Vector2(cx - 5f, cy), 1.6f, soft);
                Raylib.DrawLineEx(new Vector2(cx + 5f, cy), new Vector2(cx + 24f, cy), 1.6f, soft);
                Raylib.DrawLineEx(new Vector2(cx, cy - 24f), new Vector2(cx, cy - 5f), 1.6f, soft);
                Raylib.DrawLineEx(new Vector2(cx, cy + 5f), new Vector2(cx, cy + 24f), 1.6f, soft);
                Raylib.DrawCircleLines((int)cx, (int)cy, 15f, new Color(col.R, col.G, col.B, (byte)110));
                break;

            case WeaponId.CakramGaruda:
                // Rotating 8-wing Solar Garuda Cakra!
                Raylib.DrawCircleV(new Vector2(cx, cy), 2.5f, LontarPucat);
                float rot = session.MatchElapsedSec * 3.5f;
                for (int k = 0; k < 4; k++)
                {
                    float a = rot + k * MathF.PI * 0.5f;
                    Vector2 p0 = new(cx + MathF.Cos(a) * 8f, cy + MathF.Sin(a) * 8f);
                    Vector2 p1 = new(cx + MathF.Cos(a) * (15f + session.WeaponKick * 8f), cy + MathF.Sin(a) * (15f + session.WeaponKick * 8f));
                    Raylib.DrawLineEx(p0, p1, 2.2f, col);
                }
                Raylib.DrawCircleLines((int)cx, (int)cy, 12f, soft);
                break;

            case WeaponId.BambuRuncingMk2:
                // Electromagnetic Mach-6 rail chevrons
                Raylib.DrawCircleV(new Vector2(cx, cy), 2.4f, LontarPucat);
                Raylib.DrawLineEx(new Vector2(cx - 22f, cy - 4f), new Vector2(cx - 8f, cy - 4f), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx - 22f, cy + 4f), new Vector2(cx - 8f, cy + 4f), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx + 8f, cy - 4f), new Vector2(cx + 22f, cy - 4f), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx + 8f, cy + 4f), new Vector2(cx + 22f, cy + 4f), 2f, col);
                break;

            case WeaponId.AngklungSonicCannon:
                // Concentric Pelog harmonic rings
                Raylib.DrawCircleLines((int)cx, (int)cy, 8f + session.WeaponKick * 5f, col);
                Raylib.DrawCircleLines((int)cx, (int)cy, 16f + session.WeaponKick * 10f, soft);
                Raylib.DrawCircleV(new Vector2(cx, cy), 2.5f, LontarPucat);
                break;

            case WeaponId.KerisNagaSasra:
                // Royal Golden Astral Naga Double Mandala!
                Raylib.DrawCircleLines((int)cx, (int)cy, spread + 4f, col);
                Raylib.DrawPolyLinesEx(new Vector2(cx, cy), 4, spread + 8f, 45f + session.MatchElapsedSec * 35f, 1.8f, KuninganPusaka);
                DrawDiamond(new Vector2(cx, cy), 3.5f, LontarPucat);
                break;

            default:
                // Keris Naga Api & Meriam Majapahit Cakra Reticle
                Raylib.DrawCircleLines((int)cx, (int)cy, spread, soft);
                Raylib.DrawCircleV(new Vector2(cx, cy), 2.5f, LontarPucat);
                Raylib.DrawLineEx(new Vector2(cx - spread - 7f, cy), new Vector2(cx - spread + 2f, cy), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx + spread - 2f, cy), new Vector2(cx + spread + 7f, cy), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx, cy - spread - 7f), new Vector2(cx, cy - spread + 2f), 2f, col);
                Raylib.DrawLineEx(new Vector2(cx, cy + spread - 2f), new Vector2(cx, cy + spread + 7f), 2f, col);
                break;
        }
    }

    private void DrawKompasCakraRadar(CombatSession session, float cx, float cy, float radius)
    {
        Vector2 c = new(cx, cy);
        Raylib.DrawCircleV(c, radius + 4f, new Color(10, 12, 18, 205));
        Raylib.DrawCircleLines((int)cx, (int)cy, radius + 4f, new Color(KuninganPusaka.R, KuninganPusaka.G, KuninganPusaka.B, (byte)170));
        Raylib.DrawCircleLines((int)cx, (int)cy, radius * 0.55f, new Color(28, 229, 208, 65));

        // Player FOV cone pointing UP (forward)
        Raylib.DrawLineEx(c, c + new Vector2(-radius * 0.45f, -radius * 0.80f), 1.2f, new Color(28, 229, 208, 95));
        Raylib.DrawLineEx(c, c + new Vector2(radius * 0.45f, -radius * 0.80f), 1.2f, new Color(28, 229, 208, 95));

        Vector3 fwd = session.GetFlatForward();
        Vector3 right = session.GetFlatRight();
        const float maxRange = 48f;

        // Jump Pads (Cyan rings)
        for (int p = 0; p < session.JumpPads.Length; p++)
        {
            Vector3 d = session.JumpPads[p] - session.PlayerPos;
            float rx = Vector3.Dot(d, right) / maxRange;
            float ry = -Vector3.Dot(d, fwd) / maxRange;
            Vector2 pt = new(rx, ry);
            if (pt.Length() > 0.92f) pt = Vector2.Normalize(pt) * 0.92f;
            Raylib.DrawCircleLines((int)(cx + pt.X * radius), (int)(cy + pt.Y * radius), 3.2f, SinarGaib);
        }

        // Enemies, Bosses & Totems
        var masks = session.World.Masks;
        var transforms = session.World.Transforms;
        var healths = session.World.Healths;
        for (int i = 0; i < masks.Length; i++)
        {
            var m = masks[i];
            if ((m & (SiPitung.Engine.Ecs.ComponentMask.Enemy | SiPitung.Engine.Ecs.ComponentMask.Totem)) == 0 || healths[i].Current <= 0f)
                continue;
            Vector3 d = transforms[i].Position - session.PlayerPos;
            float rx = Vector3.Dot(d, right) / maxRange;
            float ry = -Vector3.Dot(d, fwd) / maxRange;
            Vector2 pt = new(rx, ry);
            if (pt.Length() > 0.94f) pt = Vector2.Normalize(pt) * 0.94f;
            Vector2 screenPt = c + pt * radius;

            if ((m & SiPitung.Engine.Ecs.ComponentMask.Boss) != 0)
                DrawDiamond(screenPt, 6.0f, BaraNaga);
            else if ((m & SiPitung.Engine.Ecs.ComponentMask.Totem) != 0)
                Raylib.DrawRectangle((int)screenPt.X - 3, (int)screenPt.Y - 3, 6, 6, KuninganPusaka);
            else
                Raylib.DrawCircleV(screenPt, 3.0f, healths[i].IsGloryKillable ? KuninganPusaka : BaraNaga);
        }

        // Player Center Arrow
        Raylib.DrawPoly(c, 3, 5f, -90f, LontarPucat);
        Raylib.DrawTextEx(_assets.FontMono, "CAKRA RADAR", new Vector2(cx - 38f, cy + radius + 7f), 11f, 0.8f, KuninganPusaka);
    }

    // =========================================================================
    // 7. TACTICAL ENGINE PROFILER OVERLAY [F3] (DOCKED TOP-LEFT BELOW QUESTS!)
    // =========================================================================
    public void DrawProfilerOverlay(CombatSession session, MythpunkWorldRenderer renderer, int sw)
    {
        if (!ShowTacticalProfiler) return;

        Rectangle p = new(24f, 162f, 385f, 200f);
        DrawPusakaPanel(p, SinarGaib, 0.92f);

        Raylib.DrawTextEx(_assets.FontMono, "ENGINE PROFILER (.NET 10 / ZERO-GC ECS)", new Vector2(p.X + 14f, p.Y + 12f), 14f, 0.8f, SinarGaib);

        float avgMs = 8.33f;
        if (_frameSamplesRecorded > 0)
        {
            float sum = 0f;
            for (int i = 0; i < _frameSamplesRecorded; i++) sum += _frameHistoryMs[i];
            avgMs = sum / _frameSamplesRecorded;
        }
        int fps = (int)MathF.Round(1000f / MathF.Max(1f, avgMs));
        long memMb = Math.Max(1L, GC.GetTotalMemory(false) / (1024 * 1024));
        string stats =
            $"FPS: {fps,3}  |  Frame: {avgMs:F2} ms  |  HDR: {(renderer.PostProcessingEnabled ? "ON" : "OFF")}\n" +
            $"ECS Active: {session.World.ActiveCount}/{session.World.Capacity}  |  GPU Instanced: {renderer.LastInstancedCount}\n" +
            $"Bepu Statics/Dyn: {session.Physics.StaticCount}/{session.Physics.DynamicBodyCount}  |  VFX: {session.Vfx.ActiveParticleCount}\n" +
            $"Managed Heap: {memMb} MB  |  GC Gen0/1/2: {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}\n" +
            $"8-Light PBR  |  Pos: ({session.PlayerPos.X:F1}, {session.PlayerPos.Y:F1}, {session.PlayerPos.Z:F1})";

        Raylib.DrawTextEx(_assets.FontMono, stats, new Vector2(p.X + 14f, p.Y + 34f), 13f, 0.7f, LontarPucat);

        Rectangle gRect = new(p.X + 14f, p.Y + 138f, p.Width - 28f, 46f);
        Raylib.DrawRectangleRec(gRect, new Color(6, 8, 12, 224));
        Raylib.DrawRectangleLinesEx(gRect, 1f, new Color(28, 229, 208, 105));
        float stepX = gRect.Width / (_frameHistoryMs.Length - 1f);
        for (int i = 0; i < _frameHistoryMs.Length - 1; i++)
        {
            int idxA = (_frameHistoryIdx + i) % _frameHistoryMs.Length;
            int idxB = (_frameHistoryIdx + i + 1) % _frameHistoryMs.Length;
            float yA = gRect.Y + gRect.Height - Math.Clamp(_frameHistoryMs[idxA] / 24.0f, 0.06f, 0.95f) * gRect.Height;
            float yB = gRect.Y + gRect.Height - Math.Clamp(_frameHistoryMs[idxB] / 24.0f, 0.06f, 0.95f) * gRect.Height;
            Raylib.DrawLineEx(new Vector2(gRect.X + i * stepX, yA), new Vector2(gRect.X + (i + 1) * stepX, yB), 1.8f, GiokSakti);
        }
    }

    public static void DrawWrappedText(Font font, string text, Vector2 pos, float maxWidth, float fontSize, float lineGap, Color color)
    {
        string[] words = text.Split(' ');
        string currentLine = "";
        float y = pos.Y;

        for (int i = 0; i < words.Length; i++)
        {
            string test = string.IsNullOrEmpty(currentLine) ? words[i] : currentLine + " " + words[i];
            float w = Raylib.MeasureTextEx(font, test, fontSize, 1.0f).X;
            if (w > maxWidth && !string.IsNullOrEmpty(currentLine))
            {
                Raylib.DrawTextEx(font, currentLine, new Vector2(pos.X, y), fontSize, 1.0f, color);
                currentLine = words[i];
                y += fontSize + lineGap;
            }
            else
            {
                currentLine = test;
            }
        }
        if (!string.IsNullOrEmpty(currentLine))
        {
            Raylib.DrawTextEx(font, currentLine, new Vector2(pos.X, y), fontSize, 1.0f, color);
        }
    }
}
