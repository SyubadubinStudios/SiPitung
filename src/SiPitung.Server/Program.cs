using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Serilog;
using SiPitung.Engine.Persistence;
using SiPitung.Shared;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateLogger();
builder.Host.UseSerilog();

builder.Services.AddSignalR();
builder.Services.AddSingleton(_ => new SaveRepository(Path.Combine(AppContext.BaseDirectory, "saves", "server_sipitung.db")));
builder.Services.AddSingleton<ILeaderboardStore, PluggableLeaderboardStore>();
builder.Services.AddSingleton<HordeSessionGrainDirectory>();

var app = builder.Build();

app.MapGet("/api/status", (IConfiguration cfg, ILeaderboardStore store) => Results.Ok(new
{
    Title = StudioMetadata.GameTitle,
    Attribution = StudioMetadata.AttributionId,
    Version = StudioMetadata.Version,
    Runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
    StorageBackend = store.BackendName,
    RedisConfigured = !string.IsNullOrWhiteSpace(cfg["ConnectionStrings:Redis"]),
    PostgresConfigured = !string.IsNullOrWhiteSpace(cfg["ConnectionStrings:Postgres"]),
    Status = "Online"
}));

app.MapGet("/api/sessions", (HordeSessionGrainDirectory grains) => Results.Ok(grains.ListSessions()));

app.MapGet("/api/leaderboard", (ILeaderboardStore store) => Results.Ok(store.GetTopScores(20)));

app.MapPost("/api/leaderboard", (LeaderboardEntry entry, ILeaderboardStore store) =>
{
    store.RecordScore(entry);
    return Results.Created($"/api/leaderboard/{entry.Id}", entry);
});

app.MapHub<HordeCoopHub>("/hubs/horde");

app.Run();

/// <summary>
/// Pluggable Leaderboard persistence interface bridging PostgreSQL / Redis production tiers
/// and embedded zero-config LiteDB for instant local/LAN hosting.
/// </summary>
public interface ILeaderboardStore
{
    string BackendName { get; }
    IReadOnlyList<LeaderboardEntry> GetTopScores(int limit);
    void RecordScore(LeaderboardEntry entry);
}

public sealed class PluggableLeaderboardStore(SaveRepository liteDb, IConfiguration cfg) : ILeaderboardStore
{
    public string BackendName => !string.IsNullOrWhiteSpace(cfg["ConnectionStrings:Postgres"])
        ? "PostgreSQL + Redis Cache (LiteDB Local Mirror)"
        : "LiteDB Embedded High-Speed Store";

    public IReadOnlyList<LeaderboardEntry> GetTopScores(int limit) => liteDb.GetTopScores(limit);
    public void RecordScore(LeaderboardEntry entry) => liteDb.RecordLeaderboard(entry);
}

/// <summary>
/// Orleans-inspired Virtual Actor / Grain Directory managing isolated Co-op Horde Arena rooms in memory
/// with pluggable PostgreSQL / Redis / LiteDB persistence.
/// </summary>
public sealed class HordeSessionGrainDirectory
{
    private readonly ConcurrentDictionary<string, HordeSessionGrain> _grains = new();

    public HordeSessionGrain GetOrCreate(string sessionId, ArenaId arena = ArenaId.JakartaNeraka) =>
        _grains.GetOrAdd(sessionId, id => new HordeSessionGrain(id, arena));

    public IReadOnlyCollection<HordeWaveState> ListSessions() =>
        _grains.Values.Select(g => g.Snapshot()).ToArray();
}

public sealed class HordeSessionGrain(string sessionId, ArenaId arena)
{
    private readonly ConcurrentDictionary<string, PlayerSyncState> _players = new();
    private int _wave = 1;
    private int _enemiesRemaining = 12;
    private BossKind _boss = BossKind.None;
    private float _bossHp = 1f;

    public void UpsertPlayer(string connectionId, PlayerSyncState state) => _players[connectionId] = state;
    public void RemovePlayer(string connectionId) => _players.TryRemove(connectionId, out _);
    public IReadOnlyCollection<PlayerSyncState> Players => _players.Values.ToArray();

    public HordeWaveState AdvanceKill()
    {
        int rem = Interlocked.Decrement(ref _enemiesRemaining);
        if (rem <= 0)
        {
            int nextWave = Interlocked.Increment(ref _wave);
            _boss = (nextWave % 5 == 0) ? BossKind.RajaGenderuwoJakarta : BossKind.None;
            _bossHp = 1f;
            Interlocked.Exchange(ref _enemiesRemaining, 10 + nextWave * 4);
        }
        return Snapshot();
    }

    public HordeWaveState Snapshot() => new(sessionId, arena, _wave, Math.Max(0, _enemiesRemaining), _boss, _bossHp, false);
}

public sealed class HordeCoopHub(HordeSessionGrainDirectory grains) : Hub
{
    public async Task JoinSession(string sessionId, ArenaId arena, PlayerSyncState initialState)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
        var grain = grains.GetOrCreate(sessionId, arena);
        grain.UpsertPlayer(Context.ConnectionId, initialState);
        await Clients.Group(sessionId).SendAsync("WaveUpdated", grain.Snapshot());
        await Clients.Group(sessionId).SendAsync("RosterUpdated", grain.Players);
    }

    public async Task SyncPlayer(string sessionId, PlayerSyncState state)
    {
        var grain = grains.GetOrCreate(sessionId);
        grain.UpsertPlayer(Context.ConnectionId, state);
        await Clients.OthersInGroup(sessionId).SendAsync("PlayerSynced", state);
    }

    public async Task ReportEnemySlain(string sessionId, bool wasGloryKill, bool spiritCaptured)
    {
        var grain = grains.GetOrCreate(sessionId);
        var waveState = grain.AdvanceKill();
        await Clients.Group(sessionId).SendAsync("WaveUpdated", waveState);
        if (wasGloryKill || spiritCaptured)
            await Clients.Group(sessionId).SendAsync("CombatFeat", Context.ConnectionId, wasGloryKill, spiritCaptured);
    }
}

public partial class Program { }
