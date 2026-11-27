using System.Runtime.CompilerServices;
using SiPitung.Shared;

namespace SiPitung.Engine.Localization;

/// <summary>
/// Zero-allocation Bilingual (Bahasa Indonesia &amp; English) localization catalog.
/// </summary>
public static class Loc
{
    public static GameLanguage Current { get; set; } = GameLanguage.Indonesian;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string Pick(string id, string en) => Current == GameLanguage.Indonesian ? id : en;

    public static string WeaponName(WeaponId w) => w switch
    {
        WeaponId.GolokPetir => Pick("Golok Petir", "Golok Petir (Thunder Cleaver)"),
        WeaponId.BedilPitung => Pick("Bedil Pitung", "Bedil Pitung (Jawara Super-Shotgun)"),
        WeaponId.KerisNagaApi => Pick("Keris Naga Api", "Keris Naga Api (Flame-Dragon Rifle)"),
        WeaponId.MeriamMajapahit => Pick("Meriam Majapahit", "Meriam Majapahit (Cetbang Cannon)"),
        WeaponId.SumpitDayak => Pick("Sumpit Dayak", "Sumpit Dayak (Spirit Blow-Sniper)"),
        WeaponId.CakramGaruda => Pick("Cakram Garuda", "Cakram Garuda (Solar Chakram)"),
        WeaponId.BambuRuncingMk2 => Pick("Bambu Runcing MK-II", "Bambu Runcing MK-II (Rail-Pike)"),
        WeaponId.AngklungSonicCannon => Pick("Angklung Sonic Cannon", "Angklung Sonic Cannon"),
        WeaponId.KerisNagaSasra => Pick("Keris Naga Sasra", "Keris Naga Sasra (Ultimate Relic)"),
        _ => w.ToString()
    };

    public static string WeaponDesc(WeaponId w) => w switch
    {
        WeaponId.GolokPetir => Pick(
            "Golok pusaka Rawa Belong bertegangan petir tinggi. Klik Kanan: Gelombang Tangkis Gamelan.",
            "High-voltage Rawa Belong silat cleaver. Alt-Fire: Gamelan Thunder-Wave & Projectile Parry."),
        WeaponId.BedilPitung => Pick(
            "Bedil laras ganda berukir kuningan Betawi. Klik Kanan: Rantai Sabuk penarik musuh!",
            "Engraved twin-barrel Betawi super-shotgun. Alt-Fire: Rantai Sabuk Meathook Grapple!"),
        WeaponId.KerisNagaApi => Pick(
            "Menembakkan rentetan bilah plasma luk-7. Klik Kanan: Semburan Naga Api pembakar.",
            "Fires rapid luk-7 plasma bolts. Alt-Fire: Serpentine Dragon-Fire torrent."),
        WeaponId.MeriamMajapahit => Pick(
            "Meriam perunggu Cetbang penghancur kepungan. Klik Kanan: Hujan Mortir Majapahit.",
            "Portable bronze Cetbang siege cannon. Alt-Fire: Tri-Cluster Mortar barrage."),
        WeaponId.SumpitDayak => Pick(
            "Sumpit presisi beracun neuro-gaib Kalimantan. Klik Kanan: Panah Roh Penembus.",
            "Hyper-velocity Borneo neuro-spirit sniper. Alt-Fire: Overcharged Piercing Dart."),
        WeaponId.CakramGaruda => Pick(
            "Cakram surya 8-sayap pemantul dinding & musuh. Klik Kanan: Pusaran Cakram Kembar.",
            "Ricocheting 8-wing solar chakram launcher. Alt-Fire: Dual Vortex Chakram burst."),
        WeaponId.BambuRuncingMk2 => Pick(
            "Pelontar tombak bambu elektromagnetik Mach-6. Klik Kanan: Tusukan Kinetik Meledak.",
            "Mach-6 electromagnetic bamboo rail-pike. Alt-Fire: Impaling Detonation Lance."),
        WeaponId.AngklungSonicCannon => Pick(
            "Meriam akustik harmonik Pelog penghancur perisai. Klik Kanan: Dentuman Gong Sonik.",
            "Pelog harmonic shockwave beam cannon. Alt-Fire: 360° Acoustic Gong Nova."),
        WeaponId.KerisNagaSasra => Pick(
            "Artefak pamungkas pembelah dimensi! Memanggil Naga Emas raksasa penyapu arena!",
            "Ultimate dimensional relic! Summons a colossal Golden Astral Naga across the arena!"),
        _ => ""
    };

    public static string ArenaName(ArenaId a) => a switch
    {
        ArenaId.JakartaNeraka => Pick("Jakarta Neraka (2085)", "Hellfire Jakarta (2085)"),
        ArenaId.KotaTuaBatavia => Pick("Kota Tua Batavia", "Old Town Batavia"),
        ArenaId.HutanKalimantan => Pick("Hutan Kalimantan", "Kalimantan Mist Jungle"),
        ArenaId.GunungBromo => Pick("Kawah Gunung Bromo", "Mount Bromo Caldera"),
        ArenaId.LautSelatan => Pick("Samudra Laut Selatan", "Abyssal South Sea"),
        ArenaId.CandiBorobudur => Pick("Puncak Candi Borobudur", "Borobudur Astral Summit"),
        _ => a.ToString()
    };

    public static string ArenaSubtitle(ArenaId a) => a switch
    {
        ArenaId.JakartaNeraka => Pick("Pencakar langit siber runtuh ditelan retakan Keris Naga Sasra.", "Cyberpunk skyscrapers swallowed by the Keris Naga Sasra dimensional rift."),
        ArenaId.KotaTuaBatavia => Pick("Benteng kolonial berdarah di bawah guyuran hujan badai neon.", "Blood-soaked colonial plaza beneath neon monsoon lightning."),
        ArenaId.HutanKalimantan => Pick("Rimba purba berkabut hijau tempat Leak & Palasik mengintai.", "Bioluminescent ancient rainforest stalked by Leak & Palasik."),
        ArenaId.GunungBromo => Pick("Lautan pasir vulkanik membara tempat Gatotkaca Korup bangkit.", "Molten volcanic sea of sand guarded by Corrupted Gatotkaca."),
        ArenaId.LautSelatan => Pick("Pelataran karang mistis diterjang gelombang naga samudra.", "Mystical abyssal reef battered by emerald dragon tides."),
        ArenaId.CandiBorobudur => Pick("Mandala batu kosmik di bawah gerhana Sang Kala Nusantara.", "Cosmic andesite mandala beneath Sang Kala Nusantara's eclipse."),
        _ => ""
    };

    public static string EnemyName(EnemyKind e) => e switch
    {
        EnemyKind.Kuntilanak => "Kuntilanak",
        EnemyKind.Genderuwo => "Genderuwo",
        EnemyKind.WeweGombel => "Wewe Gombel",
        EnemyKind.ButoIjo => "Buto Ijo",
        EnemyKind.LeakBali => "Leak Bali",
        EnemyKind.Palasik => "Palasik",
        EnemyKind.PocongBerserk => "Pocong Berserk",
        _ => e.ToString()
    };

    public static string BossName(BossKind b) => b switch
    {
        BossKind.RajaGenderuwoJakarta => Pick("Raja Genderuwo Jakarta", "Genderuwo King of Jakarta"),
        BossKind.LeakAgungBali => Pick("Leak Agung Bali", "High Leak Sovereign"),
        BossKind.PanglimaLautSelatan => Pick("Panglima Laut Selatan", "Warlord of the South Sea"),
        BossKind.GatotkacaKorup => Pick("Gatotkaca Korup (MK-VIII)", "Corrupted Gatotkaca (MK-VIII)"),
        BossKind.SangKalaNusantara => Pick("Sang Kala Nusantara", "Sang Kala Nusantara (God of Time)"),
        _ => ""
    };

    public static string KhodamName(KhodamId k) => k switch
    {
        KhodamId.JeritanKuntilanak => Pick("Jeritan Kuntilanak (Beku Gaib)", "Kuntilanak Shriek (Astral Freeze)"),
        KhodamId.HantamanGenderuwo => Pick("Hantaman Genderuwo (Gempa Bumi)", "Genderuwo Quake (Seismic Slam)"),
        KhodamId.ApiLeak => Pick("Semburan Api Leak (Bola Api)", "Leak Hellfire (Homing Orbs)"),
        KhodamId.PerisaiButoIjo => Pick("Kulit Giok Buto Ijo (Perisai)", "Buto Jade Carapace (Mega Shield)"),
        _ => k.ToString()
    };

    public static string RankLabel(StyleRank r) => r switch
    {
        StyleRank.Warga => "D — WARGA",
        StyleRank.Jawara => "C — JAWARA",
        StyleRank.Pendekar => "B — PENDEKAR",
        StyleRank.Keramat => "A — KERAMAT",
        StyleRank.LegendaBatavia => "S — LEGENDA BATAVIA!",
        _ => "WARGA"
    };
}
