using System.Numerics;
using Raylib_cs;
using SiPitung.Engine.Localization;
using SiPitung.Engine.Physics;
using SiPitung.Shared;

namespace SiPitung.Game.Content;

public readonly record struct WeaponSpec(
    WeaponId Id,
    float FireInterval,
    float AltFireCooldown,
    float Damage,
    int AmmoCost,
    int MaxAmmo,
    float ProjectileSpeed,
    int Pellets,
    float Spread,
    string SfxKey,
    Color AccentColor);

public readonly record struct ArenaTheme(
    ArenaId Id,
    Vector3 SunDir,
    Vector3 SunColor,
    Vector3 SkyAmbient,
    Vector3 GroundAmbient,
    Vector3 FogColor,
    float FogDensity,
    Color NeonTrimColor,
    BossKind GuardianBoss);

public readonly record struct SkillNodeDef(
    int BitIndex,
    int Branch, // 0=Kanuragan Raga, 1=Ilmu Pusaka, 2=Mata Batin Gaib
    int CostGobog,
    int CostCrystal,
    string NameId,
    string NameEn,
    string DescId,
    string DescEn);

public static class MythpunkCatalog
{
    public static readonly WeaponSpec[] Weapons =
    [
        new(WeaponId.GolokPetir,          0.32f, 2.2f,  68f, 0,   0,   0f,  1, 0.00f, "sfx_golok_slash",   new Color(28, 235, 218, 255)),
        new(WeaponId.BedilPitung,         0.68f, 3.0f,  22f, 2,  48,  95f, 10, 0.09f, "sfx_bedil_shot",    new Color(235, 168, 52, 255)),
        new(WeaponId.KerisNagaApi,        0.11f, 3.8f,  26f, 1, 180,  62f,  1, 0.02f, "sfx_keris_fire",    new Color(255, 92, 32, 255)),
        new(WeaponId.MeriamMajapahit,     0.92f, 4.5f, 135f, 1,  24,  42f,  1, 0.01f, "sfx_meriam_boom",   new Color(255, 135, 28, 255)),
        new(WeaponId.SumpitDayak,         0.58f, 3.2f, 145f, 1,  32, 135f,  1, 0.00f, "sfx_sumpit_dart",   new Color(44, 238, 128, 255)),
        new(WeaponId.CakramGaruda,        0.42f, 3.6f,  58f, 1,  45,  54f,  1, 0.01f, "sfx_cakram_spin",   new Color(255, 205, 55, 255)),
        new(WeaponId.BambuRuncingMk2,     0.85f, 4.2f, 185f, 1,  20, 150f,  1, 0.00f, "sfx_bambu_rail",    new Color(45, 230, 245, 255)),
        new(WeaponId.AngklungSonicCannon, 0.16f, 4.8f,  34f, 2, 120,  78f,  1, 0.00f, "sfx_angklung_beam", new Color(110, 245, 225, 255)),
        new(WeaponId.KerisNagaSasra,      1.45f, 6.0f, 420f, 1,   6,  40f,  1, 0.00f, "sfx_naga_ultimate", new Color(255, 212, 64, 255)),
    ];

    public static readonly SkillNodeDef[] SkillNodes =
    [
        // Branch 0: Kanuragan Raga (Silat Body Mastery)
        new(0, 0, 100, 1, "Darah Jawara Rawa Belong", "Rawa Belong Vitality", "+35 Nyawa Maksimum & regenerasi Glory Kill meningkat.", "+35 Max Health & amplified Glory Kill heal."),
        new(1, 0, 180, 2, "Langkah Kilat Tiga Bayang", "Triple Shadow Dash", "+1 muatan Langkah Kilat (3 Dash) & pendinginan 25% lebih cepat.", "+1 Air/Ground Dash charge (3 total) & 25% faster recharge."),
        new(2, 0, 280, 3, "Tangkis Gamelan Agung", "Grand Gamelan Parry", "Tangkis Pusaka memantulkan proyektil 4x lipat & membuat musuh pingsan.", "Parry reflects projectiles at 4x damage & staggers nearby demons."),

        // Branch 1: Ilmu Pusaka (Ancestral Arsenal)
        new(3, 1, 120, 1, "Pamor Besi Meteorit", "Meteoric Pamor Edge", "+18% kerusakan seluruh senjata Pusaka Nusantara.", "+18% damage across all 9 Nusantara Pusaka weapons."),
        new(4, 1, 200, 2, "Rantai Sabuk Petir", "Electrified Sabuk Hook", "Rantai Bedil menyetrum musuh di sekitar target & memberi Perisai Batik.", "Meathook grapple chains lightning on impact & grants +20 Batik Shield."),
        new(5, 1, 320, 3, "Murka Naga Sasra", "Wrath of Naga Sasra", "Glory Kill mengisi energi Keris Naga Sasra & memperbesar ledakan.", "Glory Kills recharge Keris Naga Sasra & widen blast radii by 30%."),

        // Branch 2: Mata Batin Gaib (Astral & Khodam Mastery)
        new(6, 2, 120, 1, "Tenun Perisai Batik", "Batik Neon Weave", "+40 Perisai Batik Maksimum & reduksi kerusakan elemen gaib.", "+40 Max Batik Shield & supernatural elemental resistance."),
        new(7, 2, 200, 2, "Jimat Penarik Roh Cepat", "Swift Jimat Seal", "Tangkap Roh bekerja dari jarak 22m & mengisi penuh amunisi.", "Spirit Capture reaches 22m & restores double weapon ammunition."),
        new(8, 2, 300, 3, "Khodam Kembar Nusantara", "Twin Khodam Awakening", "Cooldown jurus Roh Khodam berkurang 35% & daya hancur +40%.", "Active Roh Khodam cooldowns reduced by 35% & power increased +40%."),
    ];

    public static ArenaTheme GetArenaTheme(ArenaId arena) => arena switch
    {
        ArenaId.JakartaNeraka => new(
            arena,
            Vector3.Normalize(new Vector3(-0.45f, -0.78f, -0.42f)),
            new Vector3(1.45f, 0.68f, 0.42f),
            new Vector3(0.36f, 0.16f, 0.22f),
            new Vector3(0.18f, 0.08f, 0.06f),
            new Vector3(0.16f, 0.05f, 0.07f),
            0.0135f,
            new Color(255, 82, 38, 255),
            BossKind.RajaGenderuwoJakarta),

        ArenaId.KotaTuaBatavia => new(
            arena,
            Vector3.Normalize(new Vector3(0.35f, -0.82f, -0.45f)),
            new Vector3(0.75f, 1.05f, 1.35f),
            new Vector3(0.16f, 0.28f, 0.38f),
            new Vector3(0.10f, 0.10f, 0.14f),
            new Vector3(0.06f, 0.10f, 0.16f),
            0.0145f,
            new Color(28, 229, 208, 255),
            BossKind.RajaGenderuwoJakarta),

        ArenaId.HutanKalimantan => new(
            arena,
            Vector3.Normalize(new Vector3(-0.30f, -0.88f, 0.36f)),
            new Vector3(0.65f, 1.28f, 0.78f),
            new Vector3(0.12f, 0.34f, 0.22f),
            new Vector3(0.06f, 0.14f, 0.08f),
            new Vector3(0.04f, 0.13f, 0.09f),
            0.0165f,
            new Color(44, 238, 128, 255),
            BossKind.LeakAgungBali),

        ArenaId.GunungBromo => new(
            arena,
            Vector3.Normalize(new Vector3(0.52f, -0.72f, 0.45f)),
            new Vector3(1.65f, 0.85f, 0.35f),
            new Vector3(0.42f, 0.20f, 0.10f),
            new Vector3(0.26f, 0.09f, 0.04f),
            new Vector3(0.20f, 0.08f, 0.04f),
            0.0140f,
            new Color(255, 148, 32, 255),
            BossKind.GatotkacaKorup),

        ArenaId.LautSelatan => new(
            arena,
            Vector3.Normalize(new Vector3(-0.42f, -0.80f, -0.42f)),
            new Vector3(0.55f, 1.35f, 1.15f),
            new Vector3(0.10f, 0.38f, 0.36f),
            new Vector3(0.04f, 0.16f, 0.18f),
            new Vector3(0.03f, 0.14f, 0.16f),
            0.0150f,
            new Color(32, 242, 188, 255),
            BossKind.PanglimaLautSelatan),

        _ => new( // Candi Borobudur
            arena,
            Vector3.Normalize(new Vector3(0.25f, -0.85f, -0.46f)),
            new Vector3(1.55f, 1.18f, 0.52f),
            new Vector3(0.34f, 0.26f, 0.18f),
            new Vector3(0.14f, 0.11f, 0.16f),
            new Vector3(0.11f, 0.08f, 0.14f),
            0.0125f,
            new Color(235, 182, 56, 255),
            BossKind.SangKalaNusantara)
    };

    public static List<ArenaBoxObstacle> BuildArenaGeometry(ArenaId arena, out Vector3 candiGateNorth, out Vector3 candiGateSouth, out Vector3[] totemSpawns)
    {
        var list = new List<ArenaBoxObstacle>(48);
        candiGateNorth = new Vector3(0f, 0f, -38f);
        candiGateSouth = new Vector3(0f, 0f, 38f);
        totemSpawns =
        [
            new Vector3(-20f, 0f, -20f),
            new Vector3(20f, 0f, -20f)
        ];

        // Outer Fortress Perimeter Walls (MaterialKind 0 = Andesite, 1 = Cyber-Batik Tower)
        const float E = 46f;
        list.Add(new ArenaBoxObstacle(new Vector3(0f, 4.5f, -E), new Vector3(E, 4.5f, 1.2f), 0));
        list.Add(new ArenaBoxObstacle(new Vector3(0f, 4.5f, E), new Vector3(E, 4.5f, 1.2f), 0));
        list.Add(new ArenaBoxObstacle(new Vector3(-E, 4.5f, 0f), new Vector3(1.2f, 4.5f, E), 0));
        list.Add(new ArenaBoxObstacle(new Vector3(E, 4.5f, 0f), new Vector3(1.2f, 4.5f, E), 0));

        // Central Elevated Ritual Altar / Pendopo Platform (step-up ready for vertical DOOM combat!)
        list.Add(new ArenaBoxObstacle(new Vector3(0f, 0.45f, 0f), new Vector3(6.5f, 0.45f, 6.5f), 1));
        list.Add(new ArenaBoxObstacle(new Vector3(0f, 0.95f, 0f), new Vector3(3.4f, 0.45f, 3.4f), 1));

        // 4 Symmetrical Cyber-Pendopo Pillars around Center
        ReadOnlySpan<(float x, float z)> innerPillars = [(-11f, -11f), (11f, -11f), (-11f, 11f), (11f, 11f)];
        foreach (var (px, pz) in innerPillars)
        {
            list.Add(new ArenaBoxObstacle(new Vector3(px, 3.8f, pz), new Vector3(1.35f, 3.8f, 1.35f), 1));
        }

        // Arena-specific architectural silhouettes!
        switch (arena)
        {
            case ArenaId.JakartaNeraka:
            case ArenaId.KotaTuaBatavia:
                // Ruined Overpass Platforms & Colonial Bastion Columns
                list.Add(new ArenaBoxObstacle(new Vector3(-24f, 1.1f, 0f), new Vector3(4.5f, 1.1f, 9.0f), 0));
                list.Add(new ArenaBoxObstacle(new Vector3(24f, 1.1f, 0f), new Vector3(4.5f, 1.1f, 9.0f), 0));
                for (int i = -2; i <= 2; i++)
                {
                    if (i == 0) continue;
                    list.Add(new ArenaBoxObstacle(new Vector3(i * 14f, 6.5f, -34f), new Vector3(2.2f, 6.5f, 2.2f), 1));
                }
                break;

            case ArenaId.CandiBorobudur:
                // Stepped Mandala Stupa Terraces!
                list.Add(new ArenaBoxObstacle(new Vector3(-22f, 0.8f, 0f), new Vector3(5.0f, 0.8f, 5.0f), 0));
                list.Add(new ArenaBoxObstacle(new Vector3(22f, 0.8f, 0f), new Vector3(5.0f, 0.8f, 5.0f), 0));
                list.Add(new ArenaBoxObstacle(new Vector3(0f, 0.8f, -22f), new Vector3(5.0f, 0.8f, 5.0f), 0));
                list.Add(new ArenaBoxObstacle(new Vector3(0f, 0.8f, 22f), new Vector3(5.0f, 0.8f, 5.0f), 0));
                break;

            default:
                // Monoliths, Volcanic Crags & Coral Pillars
                for (int i = 0; i < 6; i++)
                {
                    float ang = (i / 6f) * MathF.Tau + 0.4f;
                    Vector3 c = new(MathF.Cos(ang) * 25f, 3.2f, MathF.Sin(ang) * 25f);
                    list.Add(new ArenaBoxObstacle(c, new Vector3(2.1f, 3.2f, 2.1f), i % 2));
                }
                break;
        }

        return list;
    }

    public static string GetLoreBriefing(ArenaId arena) => arena switch
    {
        ArenaId.JakartaNeraka => Loc.Pick(
            "TAHUN 2085 — Menara pusat Nusantara Corp di jantung Jakarta meledak ketika eksperimen Keris Naga Sasra merobek batas alam gaib. Bangkitlah, Si Pitung!",
            "YEAR 2085 — Nusantara Corp's Jakarta spire ruptures as the Keris Naga Sasra shatters the veil between worlds. Rise once more, Si Pitung!"),
        ArenaId.KotaTuaBatavia => Loc.Pick(
            "KOTA TUA BATAVIA — Alun-alun sejarah tempat darah pendekar dulu tertumpah kini dikepung pasukan Pocong Berserk dan Genderuwo siber.",
            "OLD TOWN BATAVIA — The historic plaza where Pitung once defied tyranny now crawls with cyber-shackled Genderuwo and Pocong shocktroops."),
        ArenaId.HutanKalimantan => Loc.Pick(
            "HUTAN KALIMANTAN — Di balik kabut zamrud pohon Ulin raksasa, Leak Agung merajut mantra kematian bersama kawanan Palasik.",
            "KALIMANTAN JUNGLE — Beneath bioluminescent ironwood canopies, the High Leak Sovereign weaves blood hexes alongside swooping Palasik."),
        ArenaId.GunungBromo => Loc.Pick(
            "GUNUNG BROMO — Nusantara Corp membajak zirah purba Pringgodani, membangkitkan Gatotkaca Korup di tengah kawah berapi!",
            "MOUNT BROMO — Nusantara Corp hijacked ancient Pringgodani relics, unleashing Corrupted Mech-Knight Gatotkaca inside the molten caldera!"),
        ArenaId.LautSelatan => Loc.Pick(
            "LAUT SELATAN — Gelombang samudra mistis menjulang setinggi langit saat Panglima Laut Selatan menghadang langkah sang Jawara.",
            "ABYSSAL SOUTH SEA — Towering emerald tsunami walls rise as the Warlord of the South Sea challenges Batavia's champion."),
        _ => Loc.Pick(
            "CANDI BOROBUDUR — Pertarungan pamungkas di puncak mandala suci! Rebut kembali Keris Naga Sasra dan hentikan Sang Kala Nusantara!",
            "BOROBUDUR SUMMIT — The final reckoning atop the sacred mandala! Reclaim the Keris Naga Sasra and vanquish Sang Kala Nusantara!")
    };
}
