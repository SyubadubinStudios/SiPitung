using System.Numerics;
using Raylib_cs;

namespace SiPitung.Game.Rendering;

public struct VfxParticle
{
    public Vector3 Position;
    public Vector3 Velocity;
    public Color StartColor;
    public Color EndColor;
    public float Size;
    public float Age;
    public float Lifetime;
    public bool Gravity;
    public bool Active;
}

public struct ShockwaveRing
{
    public Vector3 Center;
    public Color Color;
    public float MaxRadius;
    public float Age;
    public float Duration;
    public bool Active;
}

public struct LightningBoltVfx
{
    public Vector3 Start;
    public Vector3 End;
    public Color Color;
    public float Timer;
    public bool Active;
}

public struct NagaDragonSpline
{
    public Vector3 Origin;
    public Vector3 Forward;
    public float TravelDist;
    public float Age;
    public float Duration;
    public bool IsGoldenSasra;
    public bool Active;
}

/// <summary>
/// Zero-GC Pooled Mythpunk Visual Effects System:
/// Dynamic Batik energy bursts, Giant Spectral Naga Dragons, Ancient Kawi Sigil Shockwaves, and Silat Lightning Arcs.
/// </summary>
public sealed class VfxSystem
{
    private readonly VfxParticle[] _particles = new VfxParticle[2048];
    private readonly ShockwaveRing[] _rings = new ShockwaveRing[48];
    private readonly LightningBoltVfx[] _bolts = new LightningBoltVfx[64];
    private readonly NagaDragonSpline[] _dragons = new NagaDragonSpline[8];
    private int _pCursor;
    private int _rCursor;
    private int _bCursor;
    private int _dCursor;
    private uint _rng = 0x9E3779B9u;

    public int ActiveParticleCount { get; private set; }

    private float NextFloat01()
    {
        _rng ^= _rng << 13;
        _rng ^= _rng >> 17;
        _rng ^= _rng << 5;
        return (_rng & 0xFFFF) / 65535f;
    }

    public void Clear()
    {
        Array.Clear(_particles);
        Array.Clear(_rings);
        Array.Clear(_bolts);
        Array.Clear(_dragons);
    }

    public void EmitBurst(Vector3 pos, Color startCol, Color endCol, int count, float speed, float size, float life, bool gravity = false)
    {
        for (int i = 0; i < count; i++)
        {
            float theta = NextFloat01() * MathF.Tau;
            float phi = (NextFloat01() * 2f - 1f) * 0.88f;
            float r = MathF.Sqrt(MathF.Max(0f, 1f - phi * phi));
            Vector3 dir = new(r * MathF.Cos(theta), MathF.Abs(phi) * 0.65f + 0.15f, r * MathF.Sin(theta));
            float spd = speed * (0.45f + NextFloat01() * 0.85f);

            _particles[_pCursor] = new VfxParticle
            {
                Position = pos + dir * 0.12f,
                Velocity = dir * spd,
                StartColor = startCol,
                EndColor = endCol,
                Size = size * (0.7f + NextFloat01() * 0.65f),
                Age = 0f,
                Lifetime = life * (0.7f + NextFloat01() * 0.5f),
                Gravity = gravity,
                Active = true
            };
            _pCursor = (_pCursor + 1) % _particles.Length;
        }
    }

    public void SpawnBatikShockwave(Vector3 center, Color color, float maxRadius, float duration = 0.55f)
    {
        _rings[_rCursor] = new ShockwaveRing
        {
            Center = center + new Vector3(0f, 0.12f, 0f),
            Color = color,
            MaxRadius = maxRadius,
            Age = 0f,
            Duration = duration,
            Active = true
        };
        _rCursor = (_rCursor + 1) % _rings.Length;
    }

    public void SpawnLightningArc(Vector3 start, Vector3 end, Color color, float duration = 0.18f)
    {
        _bolts[_bCursor] = new LightningBoltVfx
        {
            Start = start,
            End = end,
            Color = color,
            Timer = duration,
            Active = true
        };
        _bCursor = (_bCursor + 1) % _bolts.Length;
    }

    public void SummonAstralNaga(Vector3 origin, Vector3 forward, bool isGoldenSasra)
    {
        Vector3 dir = Vector3.Normalize(forward);
        _dragons[_dCursor] = new NagaDragonSpline
        {
            Origin = origin + dir * 2.8f,
            Forward = dir,
            TravelDist = isGoldenSasra ? 3.5f : 2.5f,
            Age = 0f,
            Duration = isGoldenSasra ? 2.4f : 1.3f,
            IsGoldenSasra = isGoldenSasra,
            Active = true
        };
        _dCursor = (_dCursor + 1) % _dragons.Length;
    }

    public void Update(float dt)
    {
        int active = 0;
        for (int i = 0; i < _particles.Length; i++)
        {
            ref var p = ref _particles[i];
            if (!p.Active) continue;
            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                p.Active = false;
                continue;
            }
            if (p.Gravity) p.Velocity.Y -= 16f * dt;
            p.Position += p.Velocity * dt;
            active++;
        }
        ActiveParticleCount = active;

        for (int i = 0; i < _rings.Length; i++)
        {
            ref var r = ref _rings[i];
            if (!r.Active) continue;
            r.Age += dt;
            if (r.Age >= r.Duration) r.Active = false;
        }

        for (int i = 0; i < _bolts.Length; i++)
        {
            ref var b = ref _bolts[i];
            if (!b.Active) continue;
            b.Timer -= dt;
            if (b.Timer <= 0f) b.Active = false;
        }

        for (int i = 0; i < _dragons.Length; i++)
        {
            ref var d = ref _dragons[i];
            if (!d.Active) continue;
            d.Age += dt;
            d.TravelDist += (d.IsGoldenSasra ? 34f : 28f) * dt;
            if (d.Age >= d.Duration) d.Active = false;
        }
    }

    public void Draw3D(float timeSec)
    {
        Raylib.BeginBlendMode(BlendMode.Additive);

        // 1. Particles
        for (int i = 0; i < _particles.Length; i++)
        {
            ref readonly var p = ref _particles[i];
            if (!p.Active) continue;
            float t = p.Age / p.Lifetime;
            byte r = (byte)(p.StartColor.R + (p.EndColor.R - p.StartColor.R) * t);
            byte g = (byte)(p.StartColor.G + (p.EndColor.G - p.StartColor.G) * t);
            byte b = (byte)(p.StartColor.B + (p.EndColor.B - p.StartColor.B) * t);
            byte a = (byte)((1f - t) * 235f);
            float sz = p.Size * (1f - t * 0.65f);
            Raylib.DrawCube(p.Position, sz, sz, sz, new Color(r, g, b, a));
        }

        // 2. Ancient Aksara / Batik Geometric Shockwave Rings
        for (int i = 0; i < _rings.Length; i++)
        {
            ref readonly var ring = ref _rings[i];
            if (!ring.Active) continue;
            float t = ring.Age / ring.Duration;
            float rad = ring.MaxRadius * (1f - MathF.Pow(1f - t, 2.5f));
            byte alpha = (byte)((1f - t) * 240f);
            Color col = new(ring.Color.R, ring.Color.G, ring.Color.B, alpha);

            const int segs = 24;
            for (int s = 0; s < segs; s++)
            {
                float a0 = (s / (float)segs) * MathF.Tau + timeSec * 1.5f;
                float a1 = ((s + 1) / (float)segs) * MathF.Tau + timeSec * 1.5f;
                Vector3 p0 = ring.Center + new Vector3(MathF.Cos(a0) * rad, 0f, MathF.Sin(a0) * rad);
                Vector3 p1 = ring.Center + new Vector3(MathF.Cos(a1) * rad, 0f, MathF.Sin(a1) * rad);
                Raylib.DrawLine3D(p0, p1, col);
                if (s % 3 == 0)
                {
                    // Aksara / Batik diamond rune nodes along the shockwave!
                    Raylib.DrawCube(p0 + new Vector3(0, 0.25f, 0), 0.22f, 0.35f, 0.22f, col);
                }
            }
        }

        // 3. Jagged Golok Petir & Grapple Lightning Arcs (Dual-strand electric plasma!)
        for (int i = 0; i < _bolts.Length; i++)
        {
            ref readonly var bolt = ref _bolts[i];
            if (!bolt.Active) continue;
            const int steps = 10;
            Vector3 prevA = bolt.Start;
            Vector3 prevB = bolt.Start;
            Vector3 span = bolt.End - bolt.Start;
            for (int s = 1; s <= steps; s++)
            {
                float frac = s / (float)steps;
                Vector3 basePt = bolt.Start + span * frac;
                Vector3 ptA = basePt;
                Vector3 ptB = basePt;
                if (s < steps)
                {
                    float env = MathF.Sin(frac * MathF.PI);
                    float jA = MathF.Sin(timeSec * 65f + s * 3.7f + i) * 0.34f * env;
                    float jB = MathF.Cos(timeSec * 52f + s * 4.3f + i * 2) * 0.24f * env;
                    ptA += new Vector3(jA, jB * 0.85f, -jA * 0.6f);
                    ptB += new Vector3(-jB * 0.65f, jA * 0.65f, jB * 0.5f);
                }
                Raylib.DrawLine3D(prevA, ptA, bolt.Color);
                Raylib.DrawLine3D(prevB, ptB, new Color((byte)235, (byte)250, (byte)255, (byte)215));
                prevA = ptA;
                prevB = ptB;
            }
        }

        // 4. Sleek Undulating Spectral Naga Energy Dragon (Keris Naga Sasra & Keris Naga Api!)
        for (int i = 0; i < _dragons.Length; i++)
        {
            ref readonly var drg = ref _dragons[i];
            if (!drg.Active) continue;
            Vector3 right = Vector3.Normalize(Vector3.Cross(drg.Forward, Vector3.UnitY));
            int segments = drg.IsGoldenSasra ? 26 : 16;
            float baseScale = drg.IsGoldenSasra ? 0.62f : 0.38f;
            float fade = Math.Clamp(1f - (drg.Age / drg.Duration) * 0.55f, 0.25f, 1f);

            Vector3 headPos = drg.Origin + drg.Forward * drg.TravelDist;
            Vector3 prevSeg = headPos;
            for (int s = 0; s < segments; s++)
            {
                float back = s * (drg.IsGoldenSasra ? 0.68f : 0.48f);
                float wavePhase = timeSec * 12f - s * 0.58f;
                Vector3 pos = headPos - drg.Forward * back
                            + right * (MathF.Sin(wavePhase) * 1.35f * baseScale)
                            + Vector3.UnitY * (MathF.Cos(wavePhase * 0.85f) * 0.65f * baseScale + 1.15f);

                float taper = (1f - s / (float)segments) * baseScale;
                Color bodyCol = drg.IsGoldenSasra
                    ? new Color((byte)255, (byte)(185 - s * 4), (byte)32, (byte)(175 * fade))
                    : new Color((byte)255, (byte)(88 - s * 3), (byte)18, (byte)(165 * fade));
                Color spineCol = drg.IsGoldenSasra
                    ? new Color((byte)255, (byte)232, (byte)130, (byte)(210 * fade))
                    : new Color((byte)255, (byte)175, (byte)65, (byte)(200 * fade));

                float segRad = MathF.Max(0.09f, 0.52f * taper);
                Raylib.DrawSphere(pos, segRad, bodyCol);
                if (s > 0)
                    Raylib.DrawLine3D(prevSeg, pos, spineCol);
                if (s % 4 == 0 && s > 0)
                {
                    // Wayang dorsal gold crest fins along the Naga's spine!
                    Raylib.DrawCubeWires(pos + Vector3.UnitY * (segRad * 1.15f), segRad * 0.65f, segRad * 1.25f, segRad * 0.65f, spineCol);
                }
                if (s == 0)
                {
                    // Dragon Jaws, Crown & Astral Horns!
                    Raylib.DrawSphere(pos + drg.Forward * 0.45f, segRad * 0.82f, spineCol);
                    Raylib.DrawLine3D(pos, pos - drg.Forward * 0.6f + Vector3.UnitY * 0.8f + right * 0.55f, spineCol);
                    Raylib.DrawLine3D(pos, pos - drg.Forward * 0.6f + Vector3.UnitY * 0.8f - right * 0.55f, spineCol);
                }
                prevSeg = pos;
            }
        }

        Raylib.EndBlendMode();
    }
}
