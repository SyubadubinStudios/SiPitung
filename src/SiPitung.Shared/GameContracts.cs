using System.Numerics;

namespace SiPitung.Shared;

public enum GameLanguage : byte
{
    Indonesian = 0,
    English = 1
}

public enum WeaponId : byte
{
    GolokPetir = 0,
    BedilPitung = 1,
    KerisNagaApi = 2,
    MeriamMajapahit = 3,
    SumpitDayak = 4,
    CakramGaruda = 5,
    BambuRuncingMk2 = 6,
    AngklungSonicCannon = 7,
    KerisNagaSasra = 8
}

public enum EnemyKind : byte
{
    Kuntilanak = 0,
    Genderuwo = 1,
    WeweGombel = 2,
    ButoIjo = 3,
    LeakBali = 4,
    Palasik = 5,
    PocongBerserk = 6
}

public enum BossKind : byte
{
    None = 0,
    RajaGenderuwoJakarta = 1,
    LeakAgungBali = 2,
    PanglimaLautSelatan = 3,
    GatotkacaKorup = 4,
    SangKalaNusantara = 5
}

public enum ArenaId : byte
{
    JakartaNeraka = 0,
    KotaTuaBatavia = 1,
    HutanKalimantan = 2,
    GunungBromo = 3,
    LautSelatan = 4,
    CandiBorobudur = 5
}

public enum KhodamId : byte
{
    JeritanKuntilanak = 0,
    HantamanGenderuwo = 1,
    ApiLeak = 2,
    PerisaiButoIjo = 3
}

public enum StyleRank : byte
{
    Warga = 0,
    Jawara = 1,
    Pendekar = 2,
    Keramat = 3,
    LegendaBatavia = 4
}

public enum GameModeKind : byte
{
    Campaign = 0,
    HordeCoop = 1,
    BossRush = 2
}

public enum CharacterAnimClip : byte
{
    Idle = 0,
    Walk = 1,
    Run = 2,
    Jump = 3,
    Attack = 4,
    Stagger = 5
}

public readonly record struct PlayerSyncState(
    string PlayerId,
    string Callsign,
    Vector3 Position,
    float YawRadians,
    WeaponId ActiveWeapon,
    float Health,
    float Shield,
    int Score,
    StyleRank Rank);

public readonly record struct HordeWaveState(
    string SessionId,
    ArenaId Arena,
    int WaveNumber,
    int EnemiesRemaining,
    BossKind ActiveBoss,
    float BossHealthNormalized,
    bool IsIntermission);

public sealed record LeaderboardEntry(
    string Id,
    string PlayerName,
    GameModeKind Mode,
    ArenaId Arena,
    int Score,
    int HighestWave,
    int GloryKills,
    int SpiritsCaptured,
    DateTime CompletedAtUtc);

public static class StudioMetadata
{
    public const string GameTitle = "Si Pitung: Legends of Batavia";
    public const string CreatorName = "Ariana Mischa Fadhila";
    public const string StudioName = "Syubadubin Studios";
    public const string AttributionId = "Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios";
    public const string AttributionEn = "Created by Ariana Mischa Fadhila from Syubadubin Studios";
    public const string Version = "1.3.2 (.NET 10 + Rodin 3D Pro-Rig)";
}
