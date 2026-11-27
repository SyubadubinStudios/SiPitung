using System.Buffers.Binary;

namespace SiPitung.Engine.Audio;

/// <summary>
/// FMOD Studio-compatible Dynamic Audio Engine abstraction so external FMOD banks or our built-in
/// Procedural Gamelan-Metal DSP Synthesizer operate seamlessly behind a unified zero-alloc interface.
/// </summary>
public interface IFmodAudioAdapter
{
    string BackendName { get; }
    void SetCombatIntensity(float intensity01, bool bossActive, bool gloryKillSlowMo);
}

/// <summary>
/// Synthesizes authentic high-definition 44.1 kHz 16-bit PCM WAV music stems and Mythpunk combat SFX:
/// Pelog/Slendro Javanese Gamelan metallophones + Tanjidor Betawi brass + Kendang Sunda drums +
/// Balinese Kecak vocal formants + Drop-D Modern Metal guitars!
/// </summary>
public static class GamelanMetalSynth
{
    private const int SampleRate = 44100;

    // Javanese Pelog Barang / Nem frequencies around D2/D3/D4 for dark cinematic DOOM-Mythpunk harmony
    private static readonly float[] PelogScaleHz =
    [
        146.83f, // D3 (Panunggul)
        155.56f, // Eb3 (Gulu - dark Phrygian/Pelog tension!)
        174.61f, // F3 (Dada)
        220.00f, // A3 (Lima)
        233.08f, // Bb3 (Nem)
        293.66f, // D4
        311.13f, // Eb4
        349.23f, // F4
        440.00f  // A4
    ];

    public static void EnsureAllAudioAssets(string audioRootDir)
    {
        string musicDir = Path.Combine(audioRootDir, "music");
        string sfxDir = Path.Combine(audioRootDir, "sfx");
        try
        {
            if (!Directory.Exists(musicDir)) Directory.CreateDirectory(musicDir);
            if (!Directory.Exists(sfxDir)) Directory.CreateDirectory(sfxDir);
        }
        catch (UnauthorizedAccessException)
        {
            // Installed in a read-only system directory with pre-bundled WAV assets.
            return;
        }

        GenerateIfMissing(Path.Combine(musicDir, "stem_ambient_gamelan.wav"), BuildAmbientGamelanStem);
        GenerateIfMissing(Path.Combine(musicDir, "stem_combat_metal.wav"), BuildCombatGamelanMetalStem);
        GenerateIfMissing(Path.Combine(musicDir, "stem_boss_kecak.wav"), BuildBossKecakOverdriveStem);

        GenerateIfMissing(Path.Combine(sfxDir, "sfx_golok_slash.wav"), () => BuildGolokSlashSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_bedil_shot.wav"), () => BuildBedilShotgunSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_keris_fire.wav"), () => BuildKerisPlasmaSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_meriam_boom.wav"), () => BuildMeriamCannonSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_sumpit_dart.wav"), () => BuildSumpitDartSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_cakram_spin.wav"), () => BuildCakramSpinSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_bambu_rail.wav"), () => BuildBambuRailgunSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_angklung_beam.wav"), () => BuildAngklungSonicSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_naga_ultimate.wav"), () => BuildNagaSasraUltimateSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_parry_gong.wav"), () => BuildParryGongSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_glory_kill.wav"), () => BuildGloryKillSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_spirit_capture.wav"), () => BuildSpiritCaptureSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_dash_silat.wav"), () => BuildDashWhooshSfx());
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_ui_click.wav"), () => BuildUiClickSfx());
    }

    private static void GenerateIfMissing(string path, Func<short[]> generator)
    {
        if (File.Exists(path) && new FileInfo(path).Length > 1024)
            return;
        short[] pcm = generator();
        WriteStereoOrMonoWav(path, pcm, channels: 1);
    }

    private static float GamelanBell(float phaseSec, float freq, float decay)
    {
        if (phaseSec < 0f) return 0f;
        float env = MathF.Exp(-phaseSec * decay);
        // Authentic bronze Bonang/Saron inharmonic partials (1.0, 1.52, 2.41, 3.88)
        float s = MathF.Sin(MathF.Tau * freq * phaseSec) * 0.62f
                + MathF.Sin(MathF.Tau * freq * 1.518f * phaseSec) * 0.22f * MathF.Exp(-phaseSec * decay * 1.6f)
                + MathF.Sin(MathF.Tau * freq * 2.412f * phaseSec) * 0.11f * MathF.Exp(-phaseSec * decay * 2.3f)
                + MathF.Sin(MathF.Tau * freq * 3.88f * phaseSec) * 0.05f * MathF.Exp(-phaseSec * decay * 3.5f);
        return s * env;
    }

    private static float DistortedDjentGuitar(float t, float freq, float gateEnv)
    {
        // Drop-D multi-saw power chord (Root + Fifth + Octave) pushed through hyperbolic tangent tube overdrive
        float raw = 0f;
        ReadOnlySpan<float> ratios = [1.0f, 1.4983f, 2.0f, 2.005f];
        for (int i = 0; i < ratios.Length; i++)
        {
            float p = (t * freq * ratios[i]) % 1.0f;
            raw += (p * 2f - 1f) * (i == 0 ? 0.55f : 0.25f);
        }
        return MathF.Tanh(raw * 3.8f) * gateEnv;
    }

    private static float KendangDrum(float localT, bool heavy)
    {
        if (localT < 0f || localT > 0.35f) return 0f;
        float pitch = (heavy ? 115f : 230f) * MathF.Exp(-localT * 18f) + (heavy ? 48f : 110f);
        float body = MathF.Sin(MathF.Tau * pitch * localT) * MathF.Exp(-localT * (heavy ? 11f : 19f));
        float slap = MathF.Sin(localT * 4900f) * MathF.Exp(-localT * 55f) * 0.35f;
        return body + slap;
    }

    private static short[] BuildAmbientGamelanStem()
    {
        // 12.8 seconds seamless loop at 150 BPM (32 beats = 8 bars)
        int totalSamples = (int)(12.8f * SampleRate);
        short[] buf = new short[totalSamples];
        int[] melody = [0, 2, 4, 3, 1, 2, 0, 1, 5, 4, 3, 2, 1, 3, 2, 0];
        float stepDur = 12.8f / melody.Length;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)SampleRate;
            int step = (int)(t / stepDur) % melody.Length;
            float localT = t - step * stepDur;

            // Deep Gong Ageng on bar 0 and bar 4 + Ombak (slow Javanese beating detune!)
            float gongT = t % 6.4f;
            float gong = (MathF.Sin(MathF.Tau * 36.71f * t) + MathF.Sin(MathF.Tau * 38.2f * t)) * 0.24f * MathF.Exp(-gongT * 0.45f);

            float noteFreq = PelogScaleHz[melody[step]];
            float saron = GamelanBell(localT, noteFreq * 2f, 3.2f) * 0.36f;
            float gender = GamelanBell(localT, noteFreq, 1.8f) * 0.24f;

            float sample = Math.Clamp(gong + saron + gender, -0.95f, 0.95f);
            buf[i] = (short)(sample * 30000);
        }
        return buf;
    }

    private static short[] BuildCombatGamelanMetalStem()
    {
        // 12.8s seamless 150 BPM DOOM-Gamelan-Tanjidor-Metal stem! (16th note = 0.10s)
        int totalSamples = (int)(12.8f * SampleRate);
        short[] buf = new short[totalSamples];
        int[] djentPattern = [1, 0, 1, 1, 0, 1, 0, 1, 1, 0, 1, 0, 2, 0, 3, 1];
        int[] leadPelog = [5, 6, 7, 5, 8, 7, 6, 5, 4, 5, 6, 4, 3, 2, 1, 0];

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)SampleRate;
            int sixteenth = (int)(t / 0.10f);
            float local16 = t - sixteenth * 0.10f;
            int pat = djentPattern[sixteenth % djentPattern.Length];

            float riffFreq = pat switch { 2 => 77.78f, 3 => 87.31f, _ => 73.42f }; // D2, Eb2, F2!
            float gate = pat > 0 ? MathF.Exp(-local16 * 14f) : 0.05f;
            float guitar = DistortedDjentGuitar(t, riffFreq, gate) * 0.42f;

            // Kendang Sunda + Metal Kick/Snare
            float beatLocal = t % 0.40f;
            float kick = KendangDrum(beatLocal, heavy: true) * 0.48f;
            float snare = ((sixteenth % 8 == 4) ? (MathF.Sin(local16 * 6800f) * MathF.Exp(-local16 * 28f) + KendangDrum(local16, false)) : 0f) * 0.36f;

            // Soaring Saron + Tanjidor Brass Stabs on accents
            float saronLead = GamelanBell(t % 0.20f, PelogScaleHz[leadPelog[(sixteenth / 2) % leadPelog.Length]] * 2f, 7.5f) * 0.28f;
            float tanjidorBrass = (sixteenth % 16 == 0 || sixteenth % 16 == 12)
                ? MathF.Tanh(MathF.Sin(MathF.Tau * 146.83f * t) * 2.2f + MathF.Sin(MathF.Tau * 220f * t) * 1.4f) * MathF.Exp(-(t % 0.40f) * 4.5f) * 0.22f
                : 0f;

            float mix = MathF.Tanh((guitar + kick + snare + saronLead + tanjidorBrass) * 1.15f);
            buf[i] = (short)(Math.Clamp(mix, -0.96f, 0.96f) * 31000);
        }
        return buf;
    }

    private static short[] BuildBossKecakOverdriveStem()
    {
        // High-octane Balinese Kecak "CAK-CAK-CAK!" interlocking 16th-note formant percussion + Sub-Drop + Gong!
        int totalSamples = (int)(12.8f * SampleRate);
        short[] buf = new short[totalSamples];
        int[] kecakMask = [1, 1, 0, 1, 0, 1, 1, 0, 1, 0, 1, 1, 1, 0, 1, 0];
        uint rng = 0xCAFEBABE;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)SampleRate;
            int s16 = (int)(t / 0.10f);
            float l16 = t - s16 * 0.10f;

            rng = rng * 1664525u + 1013904223u;
            float white = ((rng & 0xFFFF) / 32768f) - 1f;

            float kecak = 0f;
            if (kecakMask[s16 % kecakMask.Length] == 1 && l16 < 0.065f)
            {
                // Vocal "CAK!" formant (~850 Hz + 1450 Hz burst + consonant transient)
                float env = MathF.Exp(-l16 * 42f);
                kecak = (white * 0.45f + MathF.Sin(MathF.Tau * 860f * l16) * 0.45f + MathF.Sin(MathF.Tau * 1480f * l16) * 0.35f) * env * 0.45f;
            }

            float blastKick = KendangDrum(t % 0.20f, heavy: true) * 0.42f;
            float choirDrone = (MathF.Sin(MathF.Tau * 146.83f * t) + MathF.Sin(MathF.Tau * 155.56f * t) * 0.8f) * 0.20f;
            float mix = MathF.Tanh((kecak + blastKick + choirDrone) * 1.25f);
            buf[i] = (short)(Math.Clamp(mix, -0.96f, 0.96f) * 30500);
        }
        return buf;
    }

    private static short[] MakeSfx(float durationSec, Func<float, float, float> fn)
    {
        int n = (int)(durationSec * SampleRate);
        short[] pcm = new short[n];
        uint rng = 0x13579BDF;
        for (int i = 0; i < n; i++)
        {
            rng = rng * 1664525u + 1013904223u;
            float noise = ((rng & 0xFFFF) / 32768f) - 1f;
            float t = i / (float)SampleRate;
            float v = Math.Clamp(fn(t, noise), -0.98f, 0.98f);
            pcm[i] = (short)(v * 31500);
        }
        return pcm;
    }

    private static short[] BuildGolokSlashSfx() => MakeSfx(0.32f, (t, n) =>
        (n * MathF.Sin(MathF.Tau * (900f - t * 2100f) * t) * MathF.Exp(-t * 14f) * 0.7f) +
        (MathF.Sin(MathF.Tau * (1800f + MathF.Sin(t * 190f) * 600f) * t) * MathF.Exp(-t * 18f) * 0.45f));

    private static short[] BuildBedilShotgunSfx() => MakeSfx(0.52f, (t, n) =>
        MathF.Tanh((n * MathF.Exp(-t * 12f) * 1.4f + MathF.Sin(MathF.Tau * (130f * MathF.Exp(-t * 9f) + 38f) * t) * MathF.Exp(-t * 7f) * 1.6f) * 1.5f));

    private static short[] BuildKerisPlasmaSfx() => MakeSfx(0.24f, (t, n) =>
        (MathF.Sin(MathF.Tau * (980f * MathF.Exp(-t * 8f) + 220f) * t) * 0.65f + n * 0.25f) * MathF.Exp(-t * 13f));

    private static short[] BuildMeriamCannonSfx() => MakeSfx(0.78f, (t, n) =>
        MathF.Tanh((MathF.Sin(MathF.Tau * (95f * MathF.Exp(-t * 5f) + 28f) * t) * 1.8f + n * MathF.Exp(-t * 6f) * 1.2f) * MathF.Exp(-t * 3.5f) * 1.4f));

    private static short[] BuildSumpitDartSfx() => MakeSfx(0.22f, (t, n) =>
        (n * 0.6f + MathF.Sin(MathF.Tau * (2600f - t * 7500f) * t) * 0.55f) * MathF.Exp(-t * 22f));

    private static short[] BuildCakramSpinSfx() => MakeSfx(0.38f, (t, _) =>
        GamelanBell(t, 587.33f + MathF.Sin(t * 55f) * 80f, 5.5f) * 0.85f);

    private static short[] BuildBambuRailgunSfx() => MakeSfx(0.48f, (t, n) =>
        MathF.Tanh((MathF.Sin(MathF.Tau * (1600f * MathF.Exp(-t * 11f) + 85f) * t) * 1.3f + n * MathF.Exp(-t * 15f)) * 1.4f));

    private static short[] BuildAngklungSonicSfx() => MakeSfx(0.45f, (t, _) =>
        (GamelanBell(t, 293.66f, 4.0f) + GamelanBell(t, 440.0f, 4.5f) + GamelanBell(t, 587.33f, 5.0f)) * 0.52f);

    private static short[] BuildNagaSasraUltimateSfx() => MakeSfx(1.15f, (t, n) =>
        MathF.Tanh((GamelanBell(t, 146.83f, 2.0f) + GamelanBell(t, 293.66f, 2.2f) +
        MathF.Sin(MathF.Tau * (65f + MathF.Sin(t * 24f) * 18f) * t) * MathF.Exp(-t * 1.8f) +
        n * MathF.Exp(-t * 3.2f) * 0.6f) * 1.35f));

    private static short[] BuildParryGongSfx() => MakeSfx(0.68f, (t, _) =>
        MathF.Tanh((GamelanBell(t, 220f, 3.2f) + GamelanBell(t, 440f, 4.0f) + MathF.Sin(MathF.Tau * 110f * t) * MathF.Exp(-t * 4f) * 0.6f) * 1.3f));

    private static short[] BuildGloryKillSfx() => MakeSfx(0.58f, (t, n) =>
        MathF.Tanh((MathF.Sin(MathF.Tau * (160f * MathF.Exp(-t * 8f) + 42f) * t) * 1.5f + GamelanBell(t, 311.13f, 4.8f) * 0.8f + n * MathF.Exp(-t * 12f) * 0.8f) * 1.3f));

    private static short[] BuildSpiritCaptureSfx() => MakeSfx(0.62f, (t, _) =>
        (GamelanBell(t, 440f + t * 440f, 3.2f) + GamelanBell(MathF.Max(0f, t - 0.12f), 659.25f, 3.8f)) * 0.65f);

    private static short[] BuildDashWhooshSfx() => MakeSfx(0.20f, (t, n) =>
        (n * 0.55f + MathF.Sin(MathF.Tau * (420f + t * 800f) * t) * 0.35f) * MathF.Sin(Math.Clamp(t / 0.20f, 0f, 1f) * MathF.PI));

    private static short[] BuildUiClickSfx() => MakeSfx(0.11f, (t, _) =>
        GamelanBell(t, 880f, 26f) * 0.75f);

    private static void WriteStereoOrMonoWav(string path, short[] samples, short channels)
    {
        int dataSize = samples.Length * sizeof(short);
        byte[] header = new byte[44];
        "RIFF"u8.CopyTo(header.AsSpan(0, 4));
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4, 4), 36 + dataSize);
        "WAVE"u8.CopyTo(header.AsSpan(8, 4));
        "fmt "u8.CopyTo(header.AsSpan(12, 4));
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(16, 4), 16);
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(20, 2), 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(22, 2), channels);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(24, 4), SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(28, 4), SampleRate * channels * sizeof(short));
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(32, 2), (short)(channels * sizeof(short)));
        BinaryPrimitives.WriteInt16LittleEndian(header.AsSpan(34, 2), 16);
        "data"u8.CopyTo(header.AsSpan(36, 4));
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(40, 4), dataSize);

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        fs.Write(header);
        byte[] raw = new byte[dataSize];
        Buffer.BlockCopy(samples, 0, raw, 0, dataSize);
        fs.Write(raw);
    }
}
