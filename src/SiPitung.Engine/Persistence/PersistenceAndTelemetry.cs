using System.Diagnostics;
using System.Diagnostics.Metrics;
using LiteDB;
using Serilog;
using SiPitung.Shared;

namespace SiPitung.Engine.Persistence;

public sealed class PendekarSaveProfile
{
    public int Id { get; set; } = 1;
    public string Callsign { get; set; } = "Si Pitung";
    public GameLanguage PreferredLanguage { get; set; } = GameLanguage.Indonesian;
    public int HighestArenaUnlocked { get; set; } = 5; // All 6 showcaseable, progresses campaign track
    public int CampaignStage { get; set; } = 0;
    public int GobogCoins { get; set; } = 350;
    public int SpiritCrystals { get; set; } = 6;
    public int TotalKills { get; set; }
    public int TotalGloryKills { get; set; }
    public int TotalSpiritsCaptured { get; set; }
    public int BestHordeWave { get; set; }
    public int HighScore { get; set; }
    public uint UnlockedWeaponsMask { get; set; } = 0x1FFu; // Full 9-weapon Pusaka arsenal accessible
    public uint SkillTreeMask { get; set; } = 0b000_000_001u;
    public uint CapturedBestiaryMask { get; set; } = 0b0000011u;
    public KhodamId PrimaryKhodam { get; set; } = KhodamId.JeritanKuntilanak;
    public KhodamId SecondaryKhodam { get; set; } = KhodamId.HantamanGenderuwo;
    public float MasterVolume { get; set; } = 0.85f;
    public float MusicVolume { get; set; } = 0.75f;
    public float MouseSensitivity { get; set; } = 0.0024f;
    public float FieldOfView { get; set; } = 78f;
    public bool PostProcessingEnabled { get; set; } = true;
    public DateTime LastSavedUtc { get; set; } = DateTime.UtcNow;
}

public sealed record QuestObjective(
    string Id,
    string TitleId,
    string TitleEn,
    int CurrentProgress,
    int TargetProgress,
    bool Completed);

public sealed class QuestTracker
{
    private readonly List<QuestObjective> _objectives = new(4);
    public IReadOnlyList<QuestObjective> Objectives => _objectives;

    public void SetupArenaQuest(ArenaId arena, int totemCount, int waveEnemies, BossKind boss)
    {
        _objectives.Clear();
        if (totemCount > 0)
        {
            _objectives.Add(new QuestObjective(
                "totems",
                "Hancurkan Segel Paku Bumi Nusantara Corp",
                "Destroy Nusantara Corp Dimensional Totems",
                0, totemCount, false));
        }
        _objectives.Add(new QuestObjective(
            "purge",
            "Tumpas Gelombang Pasukan Gaib",
            "Purge the Supernatural Invasion Forces",
            0, waveEnemies, false));
        _objectives.Add(new QuestObjective(
            "capture",
            "Tangkap Roh dengan Jimat Pusaka [E]",
            "Capture Weakened Spirits with Jimat Seal [E]",
            0, 2, false));
        if (boss != BossKind.None)
        {
            var prevLang = Localization.Loc.Current;
            Localization.Loc.Current = GameLanguage.Indonesian;
            string bossId = Localization.Loc.BossName(boss);
            Localization.Loc.Current = GameLanguage.English;
            string bossEn = Localization.Loc.BossName(boss);
            Localization.Loc.Current = prevLang;

            _objectives.Add(new QuestObjective(
                "boss",
                $"Kalahkan: {bossId}",
                $"Vanquish: {bossEn}",
                0, 1, false));
        }
    }

    public void Advance(string id, int delta = 1)
    {
        for (int i = 0; i < _objectives.Count; i++)
        {
            var o = _objectives[i];
            if (o.Id != id || o.Completed) continue;
            int next = Math.Min(o.TargetProgress, o.CurrentProgress + delta);
            _objectives[i] = o with { CurrentProgress = next, Completed = next >= o.TargetProgress };
        }
    }
}

/// <summary>
/// Offline-first LiteDB Persistence + Leaderboard store with automatic resilient fallback.
/// </summary>
public sealed class SaveRepository : IDisposable
{
    private readonly LiteDatabase? _db;
    private PendekarSaveProfile _cachedProfile = new();
    private readonly List<LeaderboardEntry> _fallbackBoard = new();

    public SaveRepository(string dbFilePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(dbFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            _db = new LiteDatabase($"Filename={dbFilePath};Connection=shared");
            var col = _db.GetCollection<PendekarSaveProfile>("profiles");
            var existing = col.FindById(1);
            if (existing is not null)
            {
                _cachedProfile = existing;
            }
            else
            {
                col.Upsert(_cachedProfile);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "LiteDB file locked or unavailable; operating with in-memory profile cache.");
        }
    }

    public PendekarSaveProfile Profile => _cachedProfile;

    public void SaveProfile()
    {
        _cachedProfile.LastSavedUtc = DateTime.UtcNow;
        try
        {
            _db?.GetCollection<PendekarSaveProfile>("profiles").Upsert(_cachedProfile);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Non-fatal profile save warning.");
        }
    }

    public void RecordLeaderboard(LeaderboardEntry entry)
    {
        _fallbackBoard.Add(entry);
        try
        {
            var col = _db?.GetCollection<LeaderboardEntry>("leaderboards");
            col?.Insert(entry);
        }
        catch { /* safe offline fallback */ }
    }

    public IReadOnlyList<LeaderboardEntry> GetTopScores(int limit = 10)
    {
        try
        {
            if (_db is not null)
            {
                return _db.GetCollection<LeaderboardEntry>("leaderboards")
                    .Query()
                    .OrderByDescending(x => x.Score)
                    .Limit(limit)
                    .ToList();
            }
        }
        catch { /* fallback */ }

        return _fallbackBoard.OrderByDescending(x => x.Score).Take(limit).ToList();
    }

    public void Dispose() => _db?.Dispose();
}

/// <summary>
/// OpenTelemetry + Serilog observability instrumentation for frame-time, Zero-GC memory tracking, and gameplay telemetry.
/// </summary>
/// <summary>Forwards rendered log lines to a host callback (Android logcat).</summary>
internal sealed class DelegateLogSink(Action<string> write) : Serilog.Core.ILogEventSink
{
    public void Emit(Serilog.Events.LogEvent logEvent)
    {
        string line = $"[{logEvent.Level}] {logEvent.RenderMessage()}";
        if (logEvent.Exception is not null) line += " " + logEvent.Exception;
        write(line);
    }
}

public static class EngineTelemetry
{
    public static readonly ActivitySource ActivitySource = new("SyubadubinStudios.SiPitung.Engine", "1.3.2");
    public static readonly Meter Meter = new("SyubadubinStudios.SiPitung.Metrics", "1.3.2");
    public static readonly Counter<long> KillsCounter = Meter.CreateCounter<long>("sipitung.combat.kills");
    public static readonly Counter<long> GloryKillsCounter = Meter.CreateCounter<long>("sipitung.combat.glory_kills");
    public static readonly Counter<long> SpiritsCapturedCounter = Meter.CreateCounter<long>("sipitung.combat.spirits_captured");
    public static readonly Histogram<double> FrameDurationMs = Meter.CreateHistogram<double>("sipitung.render.frame_ms");

    public static void InitializeLogging(string logDir, bool console = true, Action<string>? mirror = null)
    {
        Directory.CreateDirectory(logDir);
        var config = new LoggerConfiguration().MinimumLevel.Information();
        // Mobile builds have no attached console: log to the rolling file (+ optional platform mirror, e.g. logcat).
        if (console)
            config = config.WriteTo.Console();
        if (mirror is not null)
            config = config.WriteTo.Sink(new DelegateLogSink(mirror));
        Log.Logger = config
            .WriteTo.File(Path.Combine(logDir, "sipitung-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7)
            .CreateLogger();

        Log.Information("{Title} initialized — {Attribution}", StudioMetadata.GameTitle, StudioMetadata.AttributionId);
    }
}
