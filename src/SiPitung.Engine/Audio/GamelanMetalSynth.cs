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
/// Synthesizes authentic high-definition 44.1 kHz 16-bit PCM WAV music stems and Quake III Arena-grade
/// punchy stereo Mythpunk weapon &amp; combat SFX (multi-layered transients, phase-integrated sub-kicks,
/// resonant Biquad filtering, mechanical foley, stereo arena reverb, and broadcast mastering limiter).
/// </summary>
public static class GamelanMetalSynth
{
    private const int SampleRate = 44100;
    public const string SfxPackVersion = "2.1-q3a-mythpunk";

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

    public static void EnsureAllAudioAssets(string audioRootDir, bool forceRegenerateSfx = false)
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

        GenerateIfMissing(Path.Combine(musicDir, "stem_ambient_gamelan.wav"), BuildAmbientGamelanStem, channels: 1, force: false);
        GenerateIfMissing(Path.Combine(musicDir, "stem_combat_metal.wav"), BuildCombatGamelanMetalStem, channels: 1, force: false);
        GenerateIfMissing(Path.Combine(musicDir, "stem_boss_kecak.wav"), BuildBossKecakOverdriveStem, channels: 1, force: false);

        string versionStampPath = Path.Combine(sfxDir, ".sfx_pack_version");
        bool sfxNeedsUpgrade = forceRegenerateSfx;
        if (!sfxNeedsUpgrade)
        {
            try
            {
                sfxNeedsUpgrade = !File.Exists(versionStampPath) ||
                    !string.Equals(File.ReadAllText(versionStampPath).Trim(), SfxPackVersion, StringComparison.Ordinal);
            }
            catch
            {
                sfxNeedsUpgrade = false;
            }
        }

        // All 9 Nusantara Pusaka Weapons + Quake III Arena Combat & Impact Feedback SFX (44.1 kHz Stereo!)
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_golok_slash.wav"), BuildGolokSlashSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_bedil_shot.wav"), BuildBedilShotgunSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_keris_fire.wav"), BuildKerisPlasmaSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_meriam_boom.wav"), BuildMeriamCannonSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_sumpit_dart.wav"), BuildSumpitDartSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_cakram_spin.wav"), BuildCakramSpinSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_bambu_rail.wav"), BuildBambuRailgunSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_angklung_beam.wav"), BuildAngklungSonicSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_naga_ultimate.wav"), BuildNagaSasraUltimateSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_explosion_heavy.wav"), BuildHeavyExplosionSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_hit_beep.wav"), BuildQuakeHitBeepSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_parry_gong.wav"), BuildParryGongSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_glory_kill.wav"), BuildGloryKillSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_spirit_capture.wav"), BuildSpiritCaptureSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_dash_silat.wav"), BuildDashWhooshSfx, channels: 2, force: sfxNeedsUpgrade);
        GenerateIfMissing(Path.Combine(sfxDir, "sfx_ui_click.wav"), BuildUiClickSfx, channels: 2, force: sfxNeedsUpgrade);

        if (sfxNeedsUpgrade)
        {
            try { File.WriteAllText(versionStampPath, SfxPackVersion); }
            catch { /* non-fatal on restricted filesystem */ }
        }
    }

    private static void GenerateIfMissing(string path, Func<short[]> generator, short channels, bool force)
    {
        if (!force && File.Exists(path) && new FileInfo(path).Length > 1024)
            return;
        try
        {
            short[] pcm = generator();
            WriteStereoOrMonoWav(path, pcm, channels);
        }
        catch (UnauthorizedAccessException)
        {
            // Installed in a read-only directory; keep pre-bundled assets intact.
        }
    }

    // =========================================================================
    //  STUDIO DSP BUILDING BLOCKS (SVF Filters, Saturation, Arena Reverb, Bus)
    // =========================================================================

    private struct SvfFilter
    {
        private float _low;
        private float _band;

        public void Reset() { _low = 0f; _band = 0f; }

        public (float Lp, float Hp, float Bp) Process(float input, float cutoffHz, float resonanceQ = 0.707f)
        {
            float f = Math.Clamp(2f * MathF.Sin(MathF.PI * Math.Clamp(cutoffHz, 24f, SampleRate * 0.42f) / SampleRate), 0.001f, 0.92f);
            float q = 1f / Math.Clamp(resonanceQ, 0.5f, 12f);
            _low += f * _band;
            float high = input - _low - q * _band;
            _band += f * high;
            return (_low, high, _band);
        }
    }

    private static float NextWhite(ref uint rng)
    {
        rng = rng * 1664525u + 1013904223u;
        return ((rng >> 8) * (1f / 8388608f)) - 1f;
    }

    private static float Saw(double phase01) => (float)((phase01 - Math.Floor(phase01)) * 2.0 - 1.0);
    private static float Square(double phase01) => (phase01 - Math.Floor(phase01)) < 0.5 ? 1f : -1f;
    private static float Tri(double phase01)
    {
        double f = phase01 - Math.Floor(phase01);
        return (float)(f < 0.5 ? (f * 4.0 - 1.0) : (3.0 - f * 4.0));
    }

    /// <summary>
    /// Warm asymmetric analog tube/console waveshaper (produces aggressive even + odd punch harmonics).
    /// </summary>
    private static float Drive(float x, float gain)
    {
        float g = x * gain;
        return g >= 0f ? MathF.Tanh(g * 1.12f) : MathF.Tanh(g * 0.94f);
    }

    /// <summary>
    /// Applies gothic stone/steel arena early reflections + stereo Schroeder reverb tail + DC block
    /// + Active-RMS Broadcast Mastering &amp; Analog Soft-Clip Limiter so every weapon punches cleanly through Metal music!
    /// </summary>
    private static short[] MasterStereoSfx(
        float[] left,
        float[] right,
        float reverbMix = 0.24f,
        float reverbDecay = 0.46f,
        float targetPeak = 0.955f,
        float targetActiveRms = 0.34f)
    {
        int n = left.Length;
        float[] wetL = new float[n];
        float[] wetR = new float[n];

        if (reverbMix > 0.001f)
        {
            // Early arena stone reflections (asymmetric L/R tap delays in samples for wide Q3DM17 space!)
            ReadOnlySpan<(int delay, float gainL, float gainR)> taps =
            [
                ((int)(0.011f * SampleRate), 0.42f, 0.22f),
                ((int)(0.019f * SampleRate), 0.18f, 0.40f),
                ((int)(0.031f * SampleRate), 0.30f, 0.16f),
                ((int)(0.047f * SampleRate), 0.14f, 0.28f),
                ((int)(0.069f * SampleRate), 0.20f, 0.15f),
                ((int)(0.097f * SampleRate), 0.12f, 0.18f)
            ];

            // 4-comb stereo reverb network with high-frequency stone damping
            int[] combDelaysL = [1187, 1453, 1747, 2069];
            int[] combDelaysR = [1229, 1511, 1811, 2131];
            float[][] bufL = new float[4][];
            float[][] bufR = new float[4][];
            float[] dampL = new float[4];
            float[] dampR = new float[4];
            int[] idxL = new int[4];
            int[] idxR = new int[4];
            for (int c = 0; c < 4; c++)
            {
                bufL[c] = new float[combDelaysL[c]];
                bufR[c] = new float[combDelaysR[c]];
            }

            for (int i = 0; i < n; i++)
            {
                float erL = 0f, erR = 0f;
                for (int t = 0; t < taps.Length; t++)
                {
                    int src = i - taps[t].delay;
                    if (src >= 0)
                    {
                        erL += left[src] * taps[t].gainL;
                        erR += right[src] * taps[t].gainR;
                    }
                }

                float monoIn = (left[i] + right[i]) * 0.5f;
                float tailL = 0f, tailR = 0f;
                for (int c = 0; c < 4; c++)
                {
                    float yL = bufL[c][idxL[c]];
                    dampL[c] = yL * 0.68f + dampL[c] * 0.32f;
                    bufL[c][idxL[c]] = monoIn + dampL[c] * reverbDecay;
                    idxL[c] = (idxL[c] + 1) % combDelaysL[c];
                    tailL += yL;

                    float yR = bufR[c][idxR[c]];
                    dampR[c] = yR * 0.68f + dampR[c] * 0.32f;
                    bufR[c][idxR[c]] = monoIn + dampR[c] * reverbDecay;
                    idxR[c] = (idxR[c] + 1) % combDelaysR[c];
                    tailR += yR;
                }

                wetL[i] = erL * 0.65f + tailL * 0.22f;
                wetR[i] = erR * 0.65f + tailR * 0.22f;
            }
        }

        // Mix dry + wet, apply 1-pole DC blocker, and compute raw peak
        float dcX1L = 0f, dcY1L = 0f, dcX1R = 0f, dcY1R = 0f;
        float peak = 0.0001f;
        int fadeSamples = Math.Min(n / 6, (int)(0.018f * SampleRate));

        for (int i = 0; i < n; i++)
        {
            float dryL = left[i] + wetL[i] * reverbMix;
            float dryR = right[i] + wetR[i] * reverbMix;

            float outL = dryL - dcX1L + 0.995f * dcY1L;
            dcX1L = dryL;
            dcY1L = outL;

            float outR = dryR - dcX1R + 0.995f * dcY1R;
            dcX1R = dryR;
            dcY1R = outR;

            if (i > n - fadeSamples)
            {
                float fade = (n - i) / (float)fadeSamples;
                outL *= fade;
                outR *= fade;
            }

            left[i] = outL;
            right[i] = outR;
            peak = MathF.Max(peak, MathF.Max(MathF.Abs(outL), MathF.Abs(outR)));
        }

        // Compute Active-Body RMS (samples above 6% of peak) so one micro-spike never makes a gun sound quiet!
        double activeSqSum = 0.0;
        int activeCount = 0;
        float gate = peak * 0.06f;
        for (int i = 0; i < n; i++)
        {
            float al = MathF.Abs(left[i]);
            float ar = MathF.Abs(right[i]);
            if (al > gate || ar > gate)
            {
                activeSqSum += (left[i] * left[i] + right[i] * right[i]) * 0.5;
                activeCount++;
            }
        }
        float activeRms = activeCount > 0 ? MathF.Sqrt((float)(activeSqSum / activeCount)) : peak * 0.25f;

        // Drive into warm studio console soft-clipper so gunshots hit with fat Quake III Arena punch!
        float driveGain = Math.Clamp(targetActiveRms / MathF.Max(activeRms, 0.0005f), 0.4f / peak, 3.8f / peak);
        float postPeak = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            float l = MathF.Tanh(left[i] * driveGain * 1.45f);
            float r = MathF.Tanh(right[i] * driveGain * 1.45f);
            left[i] = l;
            right[i] = r;
            postPeak = MathF.Max(postPeak, MathF.Max(MathF.Abs(l), MathF.Abs(r)));
        }

        // Final true-peak brickwall normalize to targetPeak (-0.4 dBFS)
        float finalScale = targetPeak / postPeak;
        short[] interleaved = new short[n * 2];
        for (int i = 0; i < n; i++)
        {
            float l = left[i] * finalScale;
            float r = right[i] * finalScale;
            interleaved[i * 2] = (short)Math.Clamp(l * 32700f, -32760f, 32760f);
            interleaved[i * 2 + 1] = (short)Math.Clamp(r * 32700f, -32760f, 32760f);
        }
        return interleaved;
    }

    // =========================================================================
    //  ADAPTIVE GAMELAN-METAL MUSIC STEMS (UNCHANGED PROVEN 150 BPM ENGINE)
    // =========================================================================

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
        int totalSamples = (int)(12.8f * SampleRate);
        short[] buf = new short[totalSamples];
        int[] melody = [0, 2, 4, 3, 1, 2, 0, 1, 5, 4, 3, 2, 1, 3, 2, 0];
        float stepDur = 12.8f / melody.Length;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)SampleRate;
            int step = (int)(t / stepDur) % melody.Length;
            float localT = t - step * stepDur;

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

            float riffFreq = pat switch { 2 => 77.78f, 3 => 87.31f, _ => 73.42f };
            float gate = pat > 0 ? MathF.Exp(-local16 * 14f) : 0.05f;
            float guitar = DistortedDjentGuitar(t, riffFreq, gate) * 0.42f;

            float beatLocal = t % 0.40f;
            float kick = KendangDrum(beatLocal, heavy: true) * 0.48f;
            float snare = ((sixteenth % 8 == 4) ? (MathF.Sin(local16 * 6800f) * MathF.Exp(-local16 * 28f) + KendangDrum(local16, false)) : 0f) * 0.36f;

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

    // =========================================================================
    //  QUAKE III ARENA-GRADE STEREO WEAPON & COMBAT SFX SUITE
    // =========================================================================

    /// <summary>
    /// 1. GOLOK PETIR — Quake III Gauntlet Chainsaw-Arc + Razor Damascus Steel Cleave + Tesla Crack!
    /// </summary>
    private static short[] BuildGolokSlashSfx()
    {
        int n = (int)(0.42f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x91A2B3C4;
        SvfFilter airSvf = default, sparkSvf = default;
        double subPh = 0, arcPh = 0, steelPh1 = 0, steelPh2 = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float n1 = NextWhite(ref rng);

            // Stereo left-to-right slash pan sweep!
            float pan = Math.Clamp(t / 0.22f, 0f, 1f);
            float gainL = MathF.Cos(pan * MathF.PI * 0.5f);
            float gainR = MathF.Sin(pan * MathF.PI * 0.5f);

            // Punchy sub air-tear whoosh
            float subFreq = 210f * MathF.Exp(-t * 14f) + 52f;
            subPh += subFreq * dt;
            float whooshEnv = MathF.Sin(Math.Clamp(t / 0.14f, 0f, 1f) * MathF.PI) * MathF.Exp(-t * 4.5f);
            var (_, _, airBp) = airSvf.Process(n1, 3200f * MathF.Exp(-t * 8f) + 280f, 2.2f);
            float subPunch = MathF.Sin((float)(subPh * Math.Tau)) * MathF.Exp(-t * 13f) * 0.95f;

            // High-voltage Tesla blade arc + Quake Gauntlet buzz
            arcPh += (115f + MathF.Sin(t * 95f) * 28f) * dt;
            float arcBuzz = Drive(Saw(arcPh) * 0.6f + Square(arcPh * 2.02) * 0.4f, 3.2f) * MathF.Exp(-t * 11f) * 0.42f;
            var (_, sparkHp, _) = sparkSvf.Process(n1, 3800f, 1.4f);
            float crackle = (MathF.Abs(n1) > 0.78f ? sparkHp * 2.2f : sparkHp * 0.35f) * MathF.Exp(-t * 14f);

            // Cold Damascus blade metallic "SHING!" partials
            steelPh1 += 1860f * dt;
            steelPh2 += 3120f * dt;
            float steelRing = (MathF.Sin((float)(steelPh1 * Math.Tau)) * 0.55f + MathF.Sin((float)(steelPh2 * Math.Tau)) * 0.45f)
                              * MathF.Exp(-t * 17f) * 0.38f;

            float slashCore = Drive(subPunch + airBp * whooshEnv * 2.2f + arcBuzz + crackle * 0.65f + steelRing, 1.85f);
            L[i] = slashCore * (0.45f + gainL * 0.65f);
            R[i] = slashCore * (0.45f + gainR * 0.65f);
        }
        return MasterStereoSfx(L, R, reverbMix: 0.24f, reverbDecay: 0.42f);
    }

    /// <summary>
    /// 2. BEDIL PITUNG — ICONIC Quake III Shotgun: Massive Chest-Rattling Dual-Barrel Blast + Mechanical "CHK-CHAK!" Pump Action!
    /// </summary>
    private static short[] BuildBedilShotgunSfx()
    {
        int n = (int)(0.72f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xB3D11507;
        SvfFilter crackSvf = default, bodySvf = default, tailSvf = default, mechSvf = default;
        double subPh = 0, punchPh = 0, mechPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nMono = (nL + nR) * 0.5f;

            // Layer 1: Blistering 14ms gunpowder muzzle CRACK (2.2 kHz punch + high snap)
            var (_, _, crackBp) = crackSvf.Process(nMono, 2100f * MathF.Exp(-t * 25f) + 650f, 1.5f);
            float muzzleCrack = Drive(crackBp, 4.5f) * MathF.Exp(-t * 38f) * 1.45f;

            // Layer 2: Colossal Quake III Shotgun Sub-Kick (195Hz -> 36Hz phase-integrated slam!)
            float subFreq = 195f * MathF.Exp(-t * 22f) + 36f;
            subPh += subFreq * dt;
            punchPh += (420f * MathF.Exp(-t * 32f) + 78f) * dt;
            float subBoom = (MathF.Sin((float)(subPh * Math.Tau)) * 1.25f + Tri(punchPh) * 0.65f) * MathF.Exp(-t * 9.5f);

            // Layer 3: Heavy roaring mid-bass shotgun bark + stereo hall roar
            var (bodyLp, _, _) = bodySvf.Process(nMono, 980f * MathF.Exp(-t * 7f) + 160f, 1.1f);
            var (tailLp, _, _) = tailSvf.Process(nL * 0.7f + nR * 0.3f, 520f * MathF.Exp(-t * 3.2f) + 120f, 0.9f);
            float blastBody = Drive(bodyLp * 2.4f * MathF.Exp(-t * 11f) + subBoom * 1.35f, 2.2f);
            float blastTail = tailLp * MathF.Exp(-t * 4.8f) * 0.75f;

            // Layer 4: Signature Q3A Mechanical Pump-Rack ("CHK" at 255ms, "CHAK!" at 395ms)
            float pump = 0f;
            float tBack = t - 0.255f;
            float tFwd = t - 0.395f;
            if (tBack >= 0f && tBack < 0.11f)
            {
                var (_, _, clack) = mechSvf.Process(nMono, 2400f, 4.2f);
                mechPh += 1480f * dt;
                float env = MathF.Exp(-tBack * 42f);
                pump += (clack * 1.6f + MathF.Sin((float)(mechPh * Math.Tau)) * 0.35f) * env * 0.72f;
            }
            if (tFwd >= 0f && tFwd < 0.13f)
            {
                var (_, _, clack2) = mechSvf.Process(nMono, 3350f, 4.8f);
                mechPh += 2240f * dt;
                float env2 = MathF.Exp(-tFwd * 36f);
                float latchClick = MathF.Sin(tFwd * 4200f) * MathF.Exp(-tFwd * 95f) * 0.45f;
                pump += (clack2 * 1.9f + MathF.Sin((float)(mechPh * Math.Tau)) * 0.4f + latchClick) * env2 * 0.85f;
            }

            float main = muzzleCrack + blastBody + blastTail;
            L[i] = main + (nL * MathF.Exp(-t * 18f) * 0.25f) + pump * 0.88f;
            R[i] = main + (nR * MathF.Exp(-t * 18f) * 0.25f) + pump * 1.05f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.30f, reverbDecay: 0.50f);
    }

    /// <summary>
    /// 3. KERIS NAGA API — Quake III Plasma Gun: Ultra-Tight, Dry, Aggressive "TCHK-THUMP!" Hyper-Blaster (Zero Cartoon Pew)!
    /// </summary>
    private static short[] BuildKerisPlasmaSfx()
    {
        int n = (int)(0.22f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xF1AE9911;
        SvfFilter snapSvf = default, crunchSvf = default, sizzleSvf = default;
        double subPh = 0, gritPh = 0, modPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Layer 1: Razor 8ms mechanical-plasma SNAP (Quake III Plasma Gun percussive pop!)
            var (_, _, snapBp) = snapSvf.Process(nM, 2600f, 1.8f);
            float snap = Drive(snapBp * 3.2f, 3.8f) * MathF.Exp(-t * 58f) * 1.45f;

            // Layer 2: Tight fast chest-thump (210Hz -> 56Hz in 18ms, zero cartoon pitch tail!)
            subPh += (210f * MathF.Exp(-t * 55f) + 56f) * dt;
            float thump = Drive(MathF.Sin((float)(subPh * Math.Tau)) * 1.4f, 2.2f) * MathF.Exp(-t * 24f);

            // Layer 3: Aggressive low-mid distorted plasma grit (steady 146Hz industrial buzz + filtered burst)
            modPh += 73.42f * dt;
            gritPh += (146.83f + Square(modPh) * 42f) * dt;
            var (_, _, crunchBp) = crunchSvf.Process(nM * 0.7f + Saw(gritPh) * 0.6f, 1150f * MathF.Exp(-t * 9f) + 340f, 1.6f);
            float plasmaCrunch = Drive(crunchBp * 2.4f, 2.8f) * MathF.Exp(-t * 17f) * 0.92f;

            // Layer 4: Hot electric sear sizzle
            var (_, sizzleHp, _) = sizzleSvf.Process(nM, 4200f, 1.3f);
            float sear = sizzleHp * MathF.Exp(-t * 26f) * 0.48f;

            float core = snap + thump + plasmaCrunch + sear;
            L[i] = core + nL * MathF.Exp(-t * 32f) * 0.16f;
            R[i] = core + nR * MathF.Exp(-t * 32f) * 0.16f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.16f, reverbDecay: 0.30f);
    }

    /// <summary>
    /// 4. MERIAM MAJAPAHIT — Quake III Rocket Launcher: Heavy Breech "THOOM!" + Pressurized Rocket Ignition Roar!
    /// </summary>
    private static short[] BuildMeriamCannonSfx()
    {
        int n = (int)(0.86f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x77AA11CC;
        SvfFilter jetSvf = default, rumbleSvf = default, tubeSvf = default;
        double subPh = 0, tubePh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Layer 1: Hollow Bronze/Steel Launcher Tube "THOOM!" (155Hz -> 30Hz titanic sub-punch)
            float subFreq = 155f * MathF.Exp(-t * 16f) + 30f;
            subPh += subFreq * dt;
            tubePh += (310f * MathF.Exp(-t * 26f) + 84f) * dt;
            float breechKick = Drive(MathF.Sin((float)(subPh * Math.Tau)) * 1.45f + Tri(tubePh) * 0.62f, 2.1f) * MathF.Exp(-t * 6.5f);

            // Layer 2: Mechanical breech metal clunk at 0-35ms
            var (_, _, tubeBp) = tubeSvf.Process(nM, 780f, 3.8f);
            float tubeClunk = tubeBp * MathF.Exp(-t * 34f) * 1.1f;

            // Layer 3: Pressurized Rocket Motor Ignition "FWWWOOOSH!" (12ms..650ms)
            float jetAttack = Math.Clamp(t / 0.025f, 0f, 1f);
            float jetEnv = jetAttack * MathF.Exp(-t * 3.8f);
            var (_, _, jetBp) = jetSvf.Process(nM, 2600f * MathF.Exp(-t * 4.2f) + 290f, 1.8f);
            var (rumbleLp, _, _) = rumbleSvf.Process(nM, 280f, 1.1f);
            float rocketRoar = Drive(jetBp * 2.1f + rumbleLp * 1.8f, 1.9f) * jetEnv * 0.95f;

            // Layer 4: Subtle Majapahit cannon bronze overtone punch
            float bronze = GamelanBell(t, 146.83f, 8.5f) * 0.25f;

            float core = breechKick + tubeClunk + rocketRoar + bronze;
            L[i] = core + nL * jetEnv * 0.24f;
            R[i] = core + nR * jetEnv * 0.24f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.34f, reverbDecay: 0.54f);
    }

    /// <summary>
    /// 5. SUMPIT DAYAK — High-Pressure Cyber-Pneumatic Sniper Crack + Supersonic Whip + Crisp Mechanical Bolt!
    /// </summary>
    private static short[] BuildSumpitDartSfx()
    {
        int n = (int)(0.48f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x50119177;
        SvfFilter whipSvf = default, airSvf = default, boltSvf = default;
        double subPh = 0, whipPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Layer 1: Supersonic ballistic N-wave SNAP + chest punch
            subPh += (290f * MathF.Exp(-t * 38f) + 54f) * dt;
            float punch = Drive(MathF.Sin((float)(subPh * Math.Tau)) * 1.3f, 2.4f) * MathF.Exp(-t * 17f);

            // Layer 2: Razor supersonic dart WHIP-CRACK
            whipPh += (3600f * MathF.Exp(-t * 48f) + 210f) * dt;
            var (_, _, whipBp) = whipSvf.Process(nM, 3400f * MathF.Exp(-t * 18f) + 750f, 1.9f);
            float crack = Drive(whipBp * 2.5f + Saw(whipPh) * 0.65f, 2.8f) * MathF.Exp(-t * 28f);

            // Layer 3: High-pressure pneumatic hiss discharge ("PSSSHHT!")
            var (_, airHp, _) = airSvf.Process(nM, 2600f + t * 5500f, 1.5f);
            float hiss = airHp * MathF.Exp(-t * 13f) * 0.58f;

            // Layer 4: Crisp sniper bolt-latch reset click at 190ms
            float bolt = 0f;
            float tb = t - 0.19f;
            if (tb >= 0f && tb < 0.08f)
            {
                var (_, _, bBp) = boltSvf.Process(nM, 3800f, 4.5f);
                bolt = bBp * MathF.Exp(-tb * 52f) * 0.85f;
            }

            float core = punch + crack + hiss;
            L[i] = core + bolt * 0.85f + nL * MathF.Exp(-t * 22f) * 0.16f;
            R[i] = core + bolt * 1.05f + nR * MathF.Exp(-t * 22f) * 0.16f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.26f, reverbDecay: 0.44f);
    }

    /// <summary>
    /// 6. CAKRAM GARUDA — Unreal/Quake Razor Sawblade Launcher: Heavy Pneumatic Ejection Slam + Industrial Steel Blade Spin!
    /// </summary>
    private static short[] BuildCakramSpinSfx()
    {
        int n = (int)(0.54f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xCA42A110;
        SvfFilter launchSvf = default, airSvf = default, scrapeSvf = default;
        double subPh = 0, b1 = 0, b2 = 0, b3 = 0, lfoPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Layer 1: Heavy pneumatic steel-rail KSHH-THUMP ejection!
            subPh += (220f * MathF.Exp(-t * 28f) + 52f) * dt;
            var (_, _, lBp) = launchSvf.Process(nM, 1750f, 2.0f);
            float launch = Drive(MathF.Sin((float)(subPh * Math.Tau)) * 1.35f + lBp * 2.2f, 2.6f) * MathF.Exp(-t * 19f);

            // Layer 2: Dark industrial spinning titanium sawblade (heavy mid-steel partials + aggressive AM chop!)
            float doppler = 1f - t * 0.32f;
            lfoPh += (36f - t * 20f) * dt;
            float spinChop = 0.52f + 0.48f * MathF.Sin((float)(lfoPh * Math.Tau));
            float stereoSwirl = MathF.Sin((float)(lfoPh * Math.Tau * 0.5));

            b1 += 520f * doppler * dt;
            b2 += 1085f * doppler * dt;
            b3 += 1890f * doppler * dt;
            float bladeSteel = Drive(Saw(b1) * 0.55f + Tri(b2) * 0.40f + MathF.Sin((float)(b3 * Math.Tau)) * 0.25f, 2.4f)
                               * spinChop * MathF.Exp(-t * 5.2f) * 0.72f;

            // Layer 3: Metallic rail scrape + slashing wind vortex
            var (_, _, scrapeBp) = scrapeSvf.Process(nM, 2400f * doppler, 3.6f);
            var (_, _, airBp) = airSvf.Process(nM, 3400f * doppler, 2.4f);
            float steelAir = (scrapeBp * 1.3f * MathF.Exp(-t * 14f) + airBp * spinChop * MathF.Exp(-t * 5.6f) * 0.75f);

            L[i] = launch + (bladeSteel + steelAir) * (0.78f + stereoSwirl * 0.26f);
            R[i] = launch + (bladeSteel + steelAir) * (0.78f - stereoSwirl * 0.26f);
        }
        return MasterStereoSfx(L, R, reverbMix: 0.26f, reverbDecay: 0.44f);
    }

    /// <summary>
    /// 7. BAMBU RUNCING MK-II — THE ICONIC QUAKE III RAILGUN: Brutal Magnetic Crack + Sub-Slam + Industrial Electromagnetic Hum &amp; Cooling Vent!
    /// </summary>
    private static short[] BuildBambuRailgunSfx()
    {
        int n = (int)(0.92f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x2A116011;
        SvfFilter crackSvf = default, thunderSvf = default, ventSvf = default, humSvf = default;
        double subPh = 0, railPh = 0, modPh = 0, humPhL = 0, humPhR = 0, fifthPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Layer 1: Instantaneous hyper-velocity magnetic CRACK (0-18ms)
            var (_, crackHp, _) = crackSvf.Process(nM, 3400f, 1.4f);
            float snap = Drive(crackHp * 3.0f, 4.4f) * MathF.Exp(-t * 48f) * 1.45f;

            // Layer 2: Colossal Railgun Electromagnetic Discharge (KRAK-BZZZ-BOOOOM!)
            float subFreq = 215f * MathF.Exp(-t * 18f) + 33f;
            subPh += subFreq * dt;
            float railFreq = 720f * MathF.Exp(-t * 16f) + 88f;
            modPh += 146.83f * dt;
            railPh += (railFreq + MathF.Sin((float)(modPh * Math.Tau)) * 210f * MathF.Exp(-t * 9f)) * dt;

            float subSlam = MathF.Sin((float)(subPh * Math.Tau)) * 1.50f * MathF.Exp(-t * 6.5f);
            float railBuzz = Drive(Saw(railPh) * 0.85f + Square(railPh * 0.5) * 0.55f, 3.6f) * MathF.Exp(-t * 8.5f) * 1.05f;
            var (_, _, thunderBp) = thunderSvf.Process(nM, 1500f * MathF.Exp(-t * 5f) + 210f, 1.4f);
            float plasmaThunder = Drive(thunderBp * 2.4f, 2.5f) * MathF.Exp(-t * 7.2f);

            // Layer 3: ICONIC QUAKE III RAILGUN INDUSTRIAL ELECTROMAGNETIC HUM & STEAM COOLING HISS (steady/falling, ZERO whistle!)
            float humEnv = Math.Clamp((t - 0.045f) / 0.06f, 0f, 1f) * MathF.Exp(-MathF.Max(0f, t - 0.045f) * 3.2f);
            float humBase = 165f + 55f * MathF.Exp(-MathF.Max(0f, t - 0.045f) * 3.8f); // Heavy metallic 220Hz -> 165Hz industrial drone!
            humPhL += humBase * dt;
            humPhR += (humBase * 1.011f) * dt;
            fifthPh += (humBase * 1.502f) * dt;
            float humRawL = Drive(Saw(humPhL) * 0.55f + Tri(fifthPh) * 0.45f, 2.4f);
            float humRawR = Drive(Saw(humPhR) * 0.55f + Tri(fifthPh) * 0.45f, 2.4f);
            var (humLpL, _, _) = humSvf.Process((humRawL + humRawR) * 0.5f, 1350f * MathF.Exp(-t * 1.8f) + 420f, 2.2f);

            // Pressurized railgun capacitor vent hiss (stereo)
            var (_, _, ventBp) = ventSvf.Process(nM, 2600f * MathF.Exp(-t * 1.4f) + 950f, 2.4f);
            float coolVent = ventBp * humEnv * 0.62f;

            float blast = snap + subSlam + railBuzz + plasmaThunder * 0.85f;
            L[i] = blast + (humRawL * 0.35f + humLpL * 0.50f) * humEnv * 0.55f + coolVent + nL * MathF.Exp(-t * 12f) * 0.24f;
            R[i] = blast + (humRawR * 0.35f + humLpL * 0.50f) * humEnv * 0.55f + coolVent + nR * MathF.Exp(-t * 12f) * 0.24f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.34f, reverbDecay: 0.55f);
    }

    /// <summary>
    /// 8. ANGKLUNG SONIC CANNON — Quake III Lightning Gun Tesla Shredder + Overdriven Acoustic Sub-Pulse!
    /// </summary>
    private static short[] BuildAngklungSonicSfx()
    {
        int n = (int)(0.34f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xA16C0116;
        SvfFilter arcSvf = default, subSvf = default;
        double subPh = 0, lgPh = 0, modPh = 0, harmPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Layer 1: Punchy acoustic shock-wave kick (so every pulse hits hard!)
            subPh += (240f * MathF.Exp(-t * 28f) + 73.42f) * dt; // Drop-D sub resonance!
            float pulseKick = MathF.Sin((float)(subPh * Math.Tau)) * MathF.Exp(-t * 14f) * 1.15f;

            // Layer 2: Quake III Lightning Gun high-voltage electric arc shred (harsh FM saw + random arc spikes)
            modPh += (62f + MathF.Sin(t * 130f) * 24f) * dt;
            lgPh += (146.83f + MathF.Sin((float)(modPh * Math.Tau)) * 68f) * dt;
            float lgCore = Drive(Saw(lgPh) * 0.72f + Square(lgPh * 1.5) * 0.48f, 3.3f) * MathF.Exp(-t * 8.5f);

            // High-voltage Tesla snap bursts
            var (_, _, arcBp) = arcSvf.Process(nM, 2800f + MathF.Sin(t * 210f) * 900f, 3.2f);
            float spike = MathF.Abs(nM) > 0.72f ? 2.4f : 0.45f;
            float teslaCrackle = Drive(arcBp * spike, 2.2f) * MathF.Exp(-t * 10f) * 0.72f;

            // Layer 3: Aggressive distorted bamboo-bronze Pelog octave edge (100% badass, 0% toy xylophone!)
            harmPh += 293.66f * dt;
            var (subLp, _, _) = subSvf.Process(Drive(Saw(harmPh) + Saw(harmPh * 1.498), 2.5f), 1100f, 1.4f);
            float mythicEdge = subLp * MathF.Exp(-t * 11f) * 0.42f;

            float core = pulseKick + lgCore * 0.85f + teslaCrackle + mythicEdge;
            L[i] = core + nL * MathF.Exp(-t * 16f) * 0.22f;
            R[i] = core + nR * MathF.Exp(-t * 16f) * 0.22f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.22f, reverbDecay: 0.40f);
    }

    /// <summary>
    /// 9. KERIS NAGA SASRA — Quake III BFG10K + DOOM BFG9000 Apocalyptic Plasma Charge, Sub-Drop &amp; Astral Dragon Roar!
    /// </summary>
    private static short[] BuildNagaSasraUltimateSfx()
    {
        int n = (int)(1.35f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xBF610000;
        SvfFilter blastSvf = default, roarSvf = default;
        double chargePh = 0, subPh = 0, growlL = 0, growlR = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Phase A (0..95ms): Blistering BFG10K plasma capacitor surge!
            float surge = 0f;
            if (t < 0.11f)
            {
                float u = t / 0.095f;
                chargePh += (180f + u * u * 1850f) * dt;
                surge = Drive(Saw(chargePh) + Square(chargePh * 0.5), 3.0f) * MathF.Sin(Math.Clamp(u, 0f, 1f) * MathF.PI) * 0.95f;
            }

            // Phase B (70ms..1350ms): NUCLEAR BFG SUB-DROP + ASTRAL DRAGON ROAR!
            float tb = t - 0.07f;
            float boom = 0f, dragonL = 0f, dragonR = 0f;
            if (tb >= 0f)
            {
                float subFreq = 240f * MathF.Exp(-tb * 9.5f) + 25f;
                subPh += subFreq * dt;
                float subDrop = MathF.Sin((float)(subPh * Math.Tau)) * MathF.Exp(-tb * 2.1f) * 1.65f;

                var (blastLp, _, _) = blastSvf.Process(nM, 2400f * MathF.Exp(-tb * 3.8f) + 180f, 1.3f);
                float plasmaWall = Drive(blastLp * 2.8f, 2.6f) * MathF.Exp(-tb * 3.4f);

                // Detuned colossal Drop-D dragon-horn power chord + roaring formant sweep
                float vib = MathF.Sin(tb * 26f) * 5.5f;
                growlL += (73.42f + vib) * dt;
                growlR += (74.35f - vib) * dt;
                float chordL = Drive(Saw(growlL) + Saw(growlL * 1.498) * 0.7f + Saw(growlL * 2.0) * 0.5f, 3.2f);
                float chordR = Drive(Saw(growlR) + Saw(growlR * 1.498) * 0.7f + Saw(growlR * 2.0) * 0.5f, 3.2f);
                var (_, _, roarBp) = roarSvf.Process(nM, 920f * MathF.Exp(-tb * 1.6f) + 240f, 2.8f);

                float gongSub = GamelanBell(tb, 146.83f, 1.9f) * 0.45f;
                float env = MathF.Exp(-tb * 1.85f);
                boom = Drive(subDrop + plasmaWall + gongSub, 1.9f);
                dragonL = (chordL * 0.58f + roarBp * 0.85f) * env;
                dragonR = (chordR * 0.58f + roarBp * 0.85f) * env;
            }

            L[i] = surge + boom + dragonL + nL * MathF.Exp(-MathF.Max(0f, tb) * 5f) * 0.25f;
            R[i] = surge + boom + dragonR + nR * MathF.Exp(-MathF.Max(0f, tb) * 5f) * 0.25f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.38f, reverbDecay: 0.62f);
    }

    /// <summary>
    /// 10. HEAVY EXPLOSION — Quake III Rocket Detonation KABOOM! (Meriam Majapahit / Alt-Fire Blasts)
    /// </summary>
    private static short[] BuildHeavyExplosionSfx()
    {
        int n = (int)(1.05f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xE8910510;
        SvfFilter crackSvf = default, boomSvf = default, debrisSvf = default;
        double subPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            float nM = (nL + nR) * 0.5f;

            // Shockwave crack
            var (_, _, crackBp) = crackSvf.Process(nM, 2600f * MathF.Exp(-t * 22f) + 420f, 1.2f);
            float crack = Drive(crackBp * 3.0f, 3.2f) * MathF.Exp(-t * 26f);

            // Earthquake sub-bass slam
            subPh += (175f * MathF.Exp(-t * 14f) + 27f) * dt;
            float sub = MathF.Sin((float)(subPh * Math.Tau)) * MathF.Exp(-t * 4.2f) * 1.55f;

            // Low-passed fiery detonation thunder
            var (boomLp, _, _) = boomSvf.Process(nM, 780f * MathF.Exp(-t * 3.5f) + 95f, 1.0f);
            float thunder = Drive(boomLp * 3.2f + sub, 2.2f) * MathF.Exp(-t * 2.9f);

            // Flying debris shrapnel crackle
            var (_, debrisHp, _) = debrisSvf.Process(nL - nR, 2800f, 1.5f);
            float debris = (MathF.Abs(nL) > 0.84f ? debrisHp * 1.8f : debrisHp * 0.25f) * MathF.Exp(-t * 4.5f);

            L[i] = crack + thunder + debris * 0.45f + nL * MathF.Exp(-t * 6f) * 0.28f;
            R[i] = crack + thunder - debris * 0.45f + nR * MathF.Exp(-t * 6f) * 0.28f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.36f, reverbDecay: 0.58f);
    }

    /// <summary>
    /// 11. QUAKE III ARENA HIT BEEP — Iconic Crisp Metallic Damage Confirmation Tick!
    /// </summary>
    private static short[] BuildQuakeHitBeepSfx()
    {
        int n = (int)(0.072f * SampleRate);
        float[] L = new float[n], R = new float[n];
        double p1 = 0, p2 = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            // Classic Q3A crisp metallic dual-harmonic ping (clean, immediate, zero harsh ear fatigue)
            p1 += 1046.5f * dt; // C6
            p2 += 1567.98f * dt; // G6 (crisp fifth!)
            float attack = Math.Clamp(t / 0.002f, 0f, 1f);
            float env = attack * MathF.Exp(-t * 54f);
            float tick = (MathF.Sin((float)(p1 * Math.Tau)) * 0.62f + MathF.Sin((float)(p2 * Math.Tau)) * 0.42f + Tri(p2 * 2.0) * 0.14f) * env;
            L[i] = tick;
            R[i] = tick;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.04f, reverbDecay: 0.20f, targetPeak: 0.88f);
    }

    /// <summary>
    /// 12. TANGKIS PUSAKA (PARRY) — Titan Gamelan Shock-Gong + Metal Deflect Ring!
    /// </summary>
    private static short[] BuildParryGongSfx()
    {
        int n = (int)(0.74f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x60116001;
        double subPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float n1 = NextWhite(ref rng);
            subPh += (240f * MathF.Exp(-t * 22f) + 55f) * dt;
            float clash = Drive(n1 * MathF.Exp(-t * 48f) * 1.4f + MathF.Sin((float)(subPh * Math.Tau)) * MathF.Exp(-t * 10f) * 1.1f, 2.3f);
            float gongL = GamelanBell(t, 220f, 3.0f) + GamelanBell(t, 440f, 3.8f) * 0.65f + GamelanBell(t, 882f, 6.2f) * 0.35f;
            float gongR = GamelanBell(t, 221.4f, 3.0f) + GamelanBell(t, 438.5f, 3.8f) * 0.65f + GamelanBell(t, 879f, 6.2f) * 0.35f;
            L[i] = clash + gongL * 0.82f;
            R[i] = clash + gongR * 0.82f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.34f, reverbDecay: 0.56f);
    }

    /// <summary>
    /// 13. GLORY KILL (TEBASAN JAWARA) — DOOM/Quake Visceral Crunch + Sub-Drop + Triumphant Steel Chime!
    /// </summary>
    private static short[] BuildGloryKillSfx()
    {
        int n = (int)(0.68f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x61027111;
        SvfFilter crunchSvf = default;
        double subPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            subPh += (210f * MathF.Exp(-t * 16f) + 38f) * dt;
            float subSlam = Drive(MathF.Sin((float)(subPh * Math.Tau)) * 1.5f, 2.3f) * MathF.Exp(-t * 6.2f);
            var (_, _, crunchBp) = crunchSvf.Process((nL + nR) * 0.5f, 1550f * MathF.Exp(-t * 8f) + 380f, 2.0f);
            float crunch = Drive(crunchBp * 2.8f, 3.0f) * MathF.Exp(-t * 16f);
            float gongHero = GamelanBell(t, 293.66f, 4.2f) * 0.55f + GamelanBell(MathF.Max(0f, t - 0.06f), 440f, 4.6f) * 0.45f;
            L[i] = subSlam + crunch + gongHero + nL * MathF.Exp(-t * 18f) * 0.25f;
            R[i] = subSlam + crunch + gongHero + nR * MathF.Exp(-t * 18f) * 0.25f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.30f, reverbDecay: 0.52f);
    }

    /// <summary>
    /// 14. SPIRIT CAPTURE (JIMAT SEAL) — Rising Astral Vortex Vacuum + Resonant Seal Lock!
    /// </summary>
    private static short[] BuildSpiritCaptureSfx()
    {
        int n = (int)(0.64f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0x59121700;
        SvfFilter windSvf = default;
        double pL = 0, pR = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float n1 = NextWhite(ref rng);
            float freq = 320f + t * 920f;
            pL += freq * dt;
            pR += (freq * 1.012f) * dt;
            var (_, _, windBp) = windSvf.Process(n1, 600f + t * 3400f, 3.5f);
            float sweep = MathF.Exp(-t * 3.8f);
            float chime = GamelanBell(MathF.Max(0f, t - 0.14f), 587.33f, 4.2f) * 0.65f + GamelanBell(MathF.Max(0f, t - 0.20f), 880f, 4.8f) * 0.55f;
            L[i] = MathF.Sin((float)(pL * Math.Tau)) * sweep * 0.55f + windBp * sweep * 0.75f + chime;
            R[i] = MathF.Sin((float)(pR * Math.Tau)) * sweep * 0.55f + windBp * sweep * 0.75f + chime;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.28f, reverbDecay: 0.48f);
    }

    /// <summary>
    /// 15. LANGKAH KILAT (DASH / JUMP PAD) — Quake III Jump-Pad Air-Burst + Kinetic Kinetic Boost!
    /// </summary>
    private static short[] BuildDashWhooshSfx()
    {
        int n = (int)(0.24f * SampleRate);
        float[] L = new float[n], R = new float[n];
        uint rng = 0xDA540001;
        SvfFilter whooshSvf = default;
        double subPh = 0;
        const double dt = 1.0 / SampleRate;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float nL = NextWhite(ref rng);
            float nR = NextWhite(ref rng);
            subPh += (190f + t * 620f) * dt;
            float env = MathF.Sin(Math.Clamp(t / 0.24f, 0f, 1f) * MathF.PI);
            var (_, _, bp) = whooshSvf.Process((nL + nR) * 0.5f, 420f + t * 3600f, 1.9f);
            float core = Drive(bp * 2.0f + MathF.Sin((float)(subPh * Math.Tau)) * 0.55f, 1.7f) * env;
            L[i] = core + nL * env * 0.15f;
            R[i] = core + nR * env * 0.15f;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.16f, reverbDecay: 0.30f);
    }

    /// <summary>
    /// 16. UI CLICK — Crisp Tactile Arena-Menu Brass Click!
    /// </summary>
    private static short[] BuildUiClickSfx()
    {
        int n = (int)(0.10f * SampleRate);
        float[] L = new float[n], R = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float s = GamelanBell(t, 740f, 34f) * 0.65f + MathF.Sin(MathF.Tau * 1480f * t) * MathF.Exp(-t * 68f) * 0.35f;
            L[i] = s;
            R[i] = s;
        }
        return MasterStereoSfx(L, R, reverbMix: 0.08f, reverbDecay: 0.22f, targetPeak: 0.78f);
    }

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
